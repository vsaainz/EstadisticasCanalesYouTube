using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Login con Google (OAuth 2.0 para "aplicación de escritorio" + PKCE).
///
/// Cómo funciona:
///  1. FuncionUrlLogin crea la dirección de Google con los permisos y un "state" aleatorio.
///  2. Victor elige la cuenta (o la cuenta de marca / canal) y acepta.
///  3. Google vuelve a http://127.0.0.1:PUERTO/google/callback con un "code".
///  4. FuncionCanjearCodigoAsync cambia ese code por un access token (1 hora) y un refresh token (permanente).
///  5. El refresh token se guarda cifrado; con él FuncionTokenAccesoAsync saca tokens nuevos cuando hacen falta.
///
/// Un canal = una autorización: Google da acceso al canal que se elige en su pantalla. Para las cuentas
/// de marca hay que repetir «Conectar canal» y escoger cada una.
/// </summary>
public class GoogleAuthService
{
    // Permisos que se piden (todos de sólo lectura)
    private const string strPermisos =
        "openid email " +
        "https://www.googleapis.com/auth/youtube.readonly " +                // lista del canal y estadísticas públicas
        "https://www.googleapis.com/auth/yt-analytics.readonly " +           // visualizaciones, horas, suscriptores
        "https://www.googleapis.com/auth/yt-analytics-monetary.readonly";    // ingresos, RPM, CPM

    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly AlmacenService almacen;
    private readonly int iPuerto;

    // state → code_verifier de PKCE (en memoria: el login dura segundos)
    private readonly ConcurrentDictionary<string, (string strVerificador, DateTime dtCreado)> dicLoginsPendientes = new();

    // CanalId → (token de acceso, caducidad). Evita pedir uno nuevo en cada llamada.
    private readonly ConcurrentDictionary<string, (string strToken, DateTime dtCaduca)> dicTokens = new();

    public GoogleAuthService(AlmacenService almacen, IConfiguration configuracion)
    {
        this.almacen = almacen;
        iPuerto = configuracion.GetValue("YouTubeIngresos:Puerto", 5090);
    }

    /// <summary>Dirección a la que Google devuelve el login. Los clientes de escritorio aceptan 127.0.0.1 con cualquier puerto.</summary>
    public string strRedireccion => $"http://127.0.0.1:{iPuerto}/google/callback";

    /// <summary>Crea la URL de login de Google para conectar un canal nuevo.</summary>
    public virtual string FuncionUrlLogin()
    {
        // Limpieza de logins abandonados
        foreach (var kv in dicLoginsPendientes.Where(kv => kv.Value.dtCreado < DateTime.Now.AddMinutes(-15)).ToList())
            dicLoginsPendientes.TryRemove(kv.Key, out _);

        string strState = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        string strVerificador = FuncionBase64Url(RandomNumberGenerator.GetBytes(32));
        string strReto = FuncionBase64Url(SHA256.HashData(Encoding.ASCII.GetBytes(strVerificador)));
        dicLoginsPendientes[strState] = (strVerificador, DateTime.Now);

        var dicParametros = new Dictionary<string, string>
        {
            ["client_id"] = almacen.Claves.ClientId,
            ["redirect_uri"] = strRedireccion,
            ["response_type"] = "code",
            ["scope"] = strPermisos,
            ["access_type"] = "offline",                 // para recibir refresh token
            ["prompt"] = "select_account consent",       // siempre deja elegir cuenta/canal y devuelve refresh token
            ["include_granted_scopes"] = "true",
            ["state"] = strState,
            ["code_challenge"] = strReto,
            ["code_challenge_method"] = "S256"
        };
        return "https://accounts.google.com/o/oauth2/v2/auth?" +
               string.Join("&", dicParametros.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
    }

    /// <summary>
    /// Cambia el code de Google por tokens. Devuelve (token de acceso, refresh token, correo de la cuenta, permisos concedidos).
    /// </summary>
    public async Task<(string strAcceso, string strRefresh, string strCorreo, string strPermisosConcedidos)> FuncionCanjearCodigoAsync(string strCodigo, string strState)
    {
        if (!dicLoginsPendientes.TryRemove(strState, out var pendiente))
            throw new Exception("El login ha caducado o no se inició desde esta app. Vuelve a pulsar «Conectar canal».");

        var json = await FuncionPostTokenAsync(new Dictionary<string, string>
        {
            ["code"] = strCodigo,
            ["client_id"] = almacen.Claves.ClientId,
            ["client_secret"] = almacen.FuncionSecretoCliente(),
            ["redirect_uri"] = strRedireccion,
            ["grant_type"] = "authorization_code",
            ["code_verifier"] = pendiente.strVerificador
        });

        string strAcceso = json["access_token"]?.ToString() ?? "";
        string strRefresh = json["refresh_token"]?.ToString() ?? "";
        string strPermisosConcedidos = json["scope"]?.ToString() ?? "";
        string strCorreo = FuncionCorreoDeIdToken(json["id_token"]?.ToString() ?? "");
        return (strAcceso, strRefresh, strCorreo, strPermisosConcedidos);
    }

    /// <summary>Token de acceso válido para un canal (lo renueva con el refresh token si ha caducado).</summary>
    public virtual async Task<string> FuncionTokenAccesoAsync(CanalConectado canal)
    {
        if (dicTokens.TryGetValue(canal.CanalId, out var guardado) && guardado.dtCaduca > DateTime.Now.AddMinutes(2))
            return guardado.strToken;

        string strRefresh = almacen.FuncionRefreshToken(canal);
        if (strRefresh == "") throw new Exception("Este canal no tiene refresh token: vuelve a conectarlo.");

        var json = await FuncionPostTokenAsync(new Dictionary<string, string>
        {
            ["client_id"] = almacen.Claves.ClientId,
            ["client_secret"] = almacen.FuncionSecretoCliente(),
            ["refresh_token"] = strRefresh,
            ["grant_type"] = "refresh_token"
        });
        string strToken = json["access_token"]?.ToString() ?? "";
        int iSegundos = int.TryParse(json["expires_in"]?.ToString(), out int i) ? i : 3600;
        dicTokens[canal.CanalId] = (strToken, DateTime.Now.AddSeconds(iSegundos));
        return strToken;
    }

    /// <summary>Guarda en memoria el token recién obtenido en el login (así la primera lectura no pide otro).</summary>
    public void FuncionRecordarToken(string strCanalId, string strToken) =>
        dicTokens[strCanalId] = (strToken, DateTime.Now.AddMinutes(55));

    public void FuncionOlvidarToken(string strCanalId) => dicTokens.TryRemove(strCanalId, out _);

    // ------------------------------------------------------------------ Ayudas

    private static async Task<JsonNode> FuncionPostTokenAsync(Dictionary<string, string> dicCampos)
    {
        using var respuesta = await http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(dicCampos));
        string strCuerpo = await respuesta.Content.ReadAsStringAsync();
        var json = JsonNode.Parse(strCuerpo) ?? new JsonObject();
        if (!respuesta.IsSuccessStatusCode)
        {
            // Mensaje de Google sin datos sensibles (p. ej. invalid_grant = token revocado o caducado)
            string strError = json["error"]?.ToString() ?? respuesta.StatusCode.ToString();
            string strDetalle = json["error_description"]?.ToString() ?? "";
            if (strError == "invalid_grant") strDetalle += " (el acceso se revocó o caducó: vuelve a conectar el canal; en modo «Prueba» Google lo caduca a los 7 días)";
            throw new Exception($"Google: {strError} {strDetalle}".Trim());
        }
        return json;
    }

    /// <summary>Saca el correo del id_token (JWT). No se verifica la firma: sólo sirve de etiqueta para saber de qué cuenta es.</summary>
    private static string FuncionCorreoDeIdToken(string strIdToken)
    {
        try
        {
            string[] arrPartes = strIdToken.Split('.');
            if (arrPartes.Length < 2) return "";
            string strCarga = arrPartes[1].Replace('-', '+').Replace('_', '/');
            strCarga = strCarga.PadRight(strCarga.Length + (4 - strCarga.Length % 4) % 4, '=');
            var json = JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(strCarga)));
            return json?["email"]?.ToString() ?? "";
        }
        catch { return ""; }
    }

    private static string FuncionBase64Url(byte[] arrBytes) =>
        Convert.ToBase64String(arrBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

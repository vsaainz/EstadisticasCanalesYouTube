using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Guarda y lee la configuración local:
///  - Configuracion\claves.json  → ID y secreto del cliente OAuth (el secreto, cifrado).
///  - Configuracion\canales.json → canales autorizados con su refresh token (cifrado).
/// Nada de esto sale del PC. La carpeta Configuracion\ está en .gitignore.
/// </summary>
public class AlmacenService
{
    private static readonly JsonSerializerOptions jsonOpciones = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string strRutaClaves;
    private readonly string strRutaCanales;
    private readonly IDataProtector protector;
    private readonly object objBloqueo = new();

    private ClavesGoogle claves;
    private List<CanalConectado> lstCanales;

    /// <summary>Se lanza cuando cambian las claves o los canales (para refrescar pantallas).</summary>
    public event Action? OnCambio;

    public AlmacenService(IWebHostEnvironment entorno, IDataProtectionProvider proveedorCifrado)
    {
        string strCarpeta = Path.Combine(entorno.ContentRootPath, "Configuracion");
        Directory.CreateDirectory(strCarpeta);
        strRutaClaves = Path.Combine(strCarpeta, "claves.json");
        strRutaCanales = Path.Combine(strCarpeta, "canales.json");

        // El "propósito" separa este cifrado de cualquier otro de la app
        protector = proveedorCifrado.CreateProtector("YouTubeIngresos.Secretos");

        claves = FuncionLeerJson<ClavesGoogle>(strRutaClaves) ?? new ClavesGoogle();
        lstCanales = FuncionLeerJson<List<CanalConectado>>(strRutaCanales) ?? new List<CanalConectado>();

        // Primera vez: si junto a la app hay un client_secret*.json descargado de Google, se importa solo
        if (!bClavesListas)
        {
            foreach (string strCarpetaBuscar in new[] { strCarpeta, entorno.ContentRootPath })
            {
                string? strFichero = Directory.GetFiles(strCarpetaBuscar, "client_secret*.json").FirstOrDefault();
                if (strFichero == null) continue;
                FuncionImportarJsonCliente(File.ReadAllText(strFichero));
                break;
            }
        }
    }

    /// <summary>
    /// Importa el JSON del cliente OAuth que descarga Google Cloud ({"installed":{"client_id","client_secret"}}).
    /// Sólo se leen esos dos campos; el secreto se guarda cifrado. Devuelve "" si fue bien o el motivo del fallo.
    /// </summary>
    public string FuncionImportarJsonCliente(string strJson)
    {
        try
        {
            var json = System.Text.Json.Nodes.JsonNode.Parse(strJson);
            var nodo = json?["installed"] ?? json?["web"];
            string strId = nodo?["client_id"]?.ToString() ?? "";
            string strSecreto = nodo?["client_secret"]?.ToString() ?? "";
            if (strId == "" || strSecreto == "") return "Ese archivo no tiene client_id y client_secret. Descarga el JSON del cliente «App de escritorio».";
            FuncionGuardarClaves(strId, strSecreto, Claves.Moneda);
            return "";
        }
        catch (Exception ex) { return "No se pudo leer el archivo: " + ex.Message; }
    }

    /// <summary>Cambia sólo la moneda en la que se piden los ingresos.</summary>
    public void FuncionGuardarMoneda(string strMoneda) => FuncionGuardarClaves(Claves.ClientId, "", strMoneda);

    // ------------------------------------------------------------------ Claves

    public ClavesGoogle Claves { get { lock (objBloqueo) return claves; } }

    /// <summary>true cuando ya hay ID y secreto de cliente guardados.</summary>
    public bool bClavesListas => Claves.ClientId != "" && Claves.ClientSecretCifrado != "";

    /// <summary>Guarda el ID y el secreto del cliente. Si strSecreto viene vacío se mantiene el que había.</summary>
    public void FuncionGuardarClaves(string strClientId, string strSecreto, string strMoneda)
    {
        lock (objBloqueo)
        {
            claves.ClientId = strClientId.Trim();
            if (!string.IsNullOrWhiteSpace(strSecreto)) claves.ClientSecretCifrado = protector.Protect(strSecreto.Trim());
            claves.Moneda = string.IsNullOrWhiteSpace(strMoneda) ? "EUR" : strMoneda.Trim().ToUpperInvariant();
            FuncionEscribirJson(strRutaClaves, claves);
        }
        OnCambio?.Invoke();
    }

    /// <summary>Secreto del cliente en claro (sólo para hablar con Google; nunca se muestra ni se guarda así).</summary>
    public string FuncionSecretoCliente()
    {
        string strCifrado = Claves.ClientSecretCifrado;
        return strCifrado == "" ? "" : protector.Unprotect(strCifrado);
    }

    // ------------------------------------------------------------------ Canales

    public List<CanalConectado> Canales { get { lock (objBloqueo) return lstCanales.ToList(); } }

    /// <summary>Añade o sustituye un canal (si se vuelve a autorizar, se actualiza el token).</summary>
    public void FuncionGuardarCanal(CanalConectado canal, string strRefreshToken)
    {
        lock (objBloqueo)
        {
            var existente = lstCanales.FirstOrDefault(c => c.CanalId == canal.CanalId);
            // Google sólo da refresh token la primera vez (o con prompt=consent): si no llega, se conserva el anterior
            canal.RefreshTokenCifrado = strRefreshToken != "" ? protector.Protect(strRefreshToken) : existente?.RefreshTokenCifrado ?? "";
            lstCanales.RemoveAll(c => c.CanalId == canal.CanalId);
            lstCanales.Add(canal);
            FuncionEscribirJson(strRutaCanales, lstCanales);
        }
        OnCambio?.Invoke();
    }

    /// <summary>Actualiza sólo los datos públicos del canal (nombre, foto, suscriptores...).</summary>
    public void FuncionActualizarDatosCanal(string strCanalId, Action<CanalConectado> accion)
    {
        lock (objBloqueo)
        {
            var canal = lstCanales.FirstOrDefault(c => c.CanalId == strCanalId);
            if (canal == null) return;
            accion(canal);
            FuncionEscribirJson(strRutaCanales, lstCanales);
        }
    }

    public void FuncionQuitarCanal(string strCanalId)
    {
        lock (objBloqueo)
        {
            lstCanales.RemoveAll(c => c.CanalId == strCanalId);
            FuncionEscribirJson(strRutaCanales, lstCanales);
        }
        OnCambio?.Invoke();
    }

    /// <summary>Refresh token en claro de un canal ("" si no hay).</summary>
    public string FuncionRefreshToken(CanalConectado canal) =>
        canal.RefreshTokenCifrado == "" ? "" : protector.Unprotect(canal.RefreshTokenCifrado);

    // ------------------------------------------------------------------ JSON

    private static T? FuncionLeerJson<T>(string strRuta)
    {
        try { return File.Exists(strRuta) ? JsonSerializer.Deserialize<T>(File.ReadAllText(strRuta)) : default; }
        catch { return default; }
    }

    private static void FuncionEscribirJson<T>(string strRuta, T datos) =>
        File.WriteAllText(strRuta, JsonSerializer.Serialize(datos, jsonOpciones));
}

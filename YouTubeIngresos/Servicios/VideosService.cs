using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Vídeos de cada canal para la página «Vídeos».
///  - La lista con sus contadores públicos se guarda en Datos\videos_{canal}.json y se relee cada 6 h.
///  - Los datos de Analytics por periodo (visitas, horas, ingresos) se guardan 1 h en memoria.
/// </summary>
public class VideosService
{
    private static readonly JsonSerializerOptions jsonOpciones = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly AlmacenService almacen;
    private readonly GoogleAuthService google;
    private readonly YouTubeApiService api;
    private readonly IngresosService ingresos;
    private readonly string strCarpeta;

    private readonly ConcurrentDictionary<string, VideosCanal> dicVideos = new();
    private readonly ConcurrentDictionary<string, (DateTime dtLeido, Dictionary<string, AnaliticaVideo> dic)> dicAnalitica = new();
    // Una sola lectura a la vez por canal aunque haya varias pestañas abiertas
    private readonly ConcurrentDictionary<string, Task<VideosCanal>> dicLeyendo = new();

    public VideosService(AlmacenService almacen, GoogleAuthService google, YouTubeApiService api, IngresosService ingresos, IWebHostEnvironment entorno)
    {
        this.almacen = almacen;
        this.google = google;
        this.api = api;
        this.ingresos = ingresos;
        strCarpeta = Path.Combine(entorno.ContentRootPath, "Datos");
        Directory.CreateDirectory(strCarpeta);
    }

    /// <summary>Vídeos de un canal (de disco si se leyeron hace menos de 6 h, si no de YouTube).</summary>
    public Task<VideosCanal> FuncionVideosAsync(string strCanalId, bool bForzar = false)
    {
        if (!bForzar)
        {
            if (!dicVideos.ContainsKey(strCanalId) && FuncionLeerDisco(strCanalId) is VideosCanal enDisco) dicVideos[strCanalId] = enDisco;
            if (dicVideos.TryGetValue(strCanalId, out var guardado) && guardado.dtLeido > DateTime.Now.AddHours(-6)) return Task.FromResult(guardado);
        }
        return dicLeyendo.GetOrAdd(strCanalId, _ => FuncionLeerDeYouTubeAsync(strCanalId));
    }

    private async Task<VideosCanal> FuncionLeerDeYouTubeAsync(string strCanalId)
    {
        try
        {
            var canal = almacen.Canales.FirstOrDefault(c => c.CanalId == strCanalId);
            if (canal == null) return new VideosCanal { CanalId = strCanalId, strAviso = "Canal no conectado." };
            string strToken = await google.FuncionTokenAccesoAsync(canal);
            var resultado = new VideosCanal { CanalId = strCanalId, dtLeido = DateTime.Now, lstVideos = await api.FuncionTodosLosVideosAsync(strToken, strCanalId) };
            dicVideos[strCanalId] = resultado;
            File.WriteAllText(FuncionRuta(strCanalId), JsonSerializer.Serialize(resultado, jsonOpciones));
            return resultado;
        }
        catch (Exception ex)
        {
            // Si falla, se enseña lo último que hubiera con el aviso
            var anterior = dicVideos.GetValueOrDefault(strCanalId) ?? FuncionLeerDisco(strCanalId) ?? new VideosCanal { CanalId = strCanalId };
            anterior.strAviso = "No se pudieron leer los vídeos: " + ex.Message;
            return anterior;
        }
        finally { dicLeyendo.TryRemove(strCanalId, out _); }
    }

    /// <summary>Analytics por vídeo de un canal en un periodo (memoria 1 h).</summary>
    public async Task<Dictionary<string, AnaliticaVideo>> FuncionAnaliticaAsync(string strCanalId, DateTime dtDesde, DateTime dtHasta, bool bForzar = false)
    {
        string strClave = $"{strCanalId}|{dtDesde:yyyyMMdd}|{dtHasta:yyyyMMdd}";
        if (!bForzar && dicAnalitica.TryGetValue(strClave, out var guardado) && guardado.dtLeido > DateTime.Now.AddHours(-1)) return guardado.dic;
        try
        {
            var canal = almacen.Canales.FirstOrDefault(c => c.CanalId == strCanalId);
            if (canal == null) return new();
            string strToken = await google.FuncionTokenAccesoAsync(canal);
            var dic = await api.FuncionAnaliticaVideosAsync(strToken, dtDesde, dtHasta, almacen.Claves.Moneda, ingresos.FuncionDatos(strCanalId)?.bMonetizado == true);
            dicAnalitica[strClave] = (DateTime.Now, dic);
            return dic;
        }
        catch { return dicAnalitica.TryGetValue(strClave, out var viejo) ? viejo.dic : new(); }
    }

    public void FuncionOlvidarCanal(string strCanalId)
    {
        dicVideos.TryRemove(strCanalId, out _);
        try { File.Delete(FuncionRuta(strCanalId)); } catch { }
    }

    private string FuncionRuta(string strCanalId) => Path.Combine(strCarpeta, $"videos_{strCanalId}.json");

    private VideosCanal? FuncionLeerDisco(string strCanalId)
    {
        try { return File.Exists(FuncionRuta(strCanalId)) ? JsonSerializer.Deserialize<VideosCanal>(File.ReadAllText(FuncionRuta(strCanalId))) : null; }
        catch { return null; }
    }
}

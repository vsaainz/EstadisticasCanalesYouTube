using System.Text.Json;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Visitas «en directo»: cada minuto (configurable) lee los contadores públicos de YouTube
/// (visualizaciones y suscriptores de cada canal y visualizaciones de sus últimos vídeos) y guarda una foto.
/// Restando fotos salen las visitas de los últimos 60 minutos, de las últimas 48 horas, por minuto, etc.
///
/// Ojo: la API de YouTube NO da el «Tiempo real» de YouTube Studio. Estos contadores públicos se
/// actualizan con unos minutos de retraso y los suscriptores se redondean a 3 cifras a partir de 1.000.
///
/// Cuota de la API (10.000 unidades/día): 1 unidad por minuto para todos los canales + 1 por cada 50 vídeos
/// + 1 por canal cada 15 minutos para buscar vídeos nuevos. Sobra de largo.
/// </summary>
public class EnDirectoService : BackgroundService
{
    private static readonly JsonSerializerOptions jsonOpciones = new() { WriteIndented = false };

    private readonly AlmacenService almacen;
    private readonly GoogleAuthService google;
    private readonly YouTubeApiService api;
    private readonly ILogger<EnDirectoService> log;
    private readonly string strRutaGuardado;
    private readonly int iSegundos;
    private readonly int iVideosPorCanal;
    private readonly object objBloqueo = new();

    private List<Instantanea> lstFotos = new();
    private Dictionary<string, VideoReciente> dicVideos = new();
    /// <summary>VideoId → CanalId de todos los vídeos vigilados en los últimos días (aunque ya no estén entre los últimos).</summary>
    private Dictionary<string, string> dicCanalDeVideo = new();
    private DateTime dtUltimaBusquedaVideos = DateTime.MinValue;
    private DateTime dtUltimoGuardado = DateTime.MinValue;

    /// <summary>Se lanza tras cada lectura (para repintar).</summary>
    public event Action? OnCambio;

    /// <summary>Error de la última lectura ("" si fue bien).</summary>
    public string strError { get; private set; } = "";
    public DateTime? dtUltimaLectura { get; private set; }

    public EnDirectoService(AlmacenService almacen, GoogleAuthService google, YouTubeApiService api,
                            IWebHostEnvironment entorno, IConfiguration configuracion, ILogger<EnDirectoService> log)
    {
        this.almacen = almacen;
        this.google = google;
        this.api = api;
        this.log = log;
        iSegundos = Math.Max(30, configuracion.GetValue("YouTubeIngresos:SegundosDirecto", 60));
        iVideosPorCanal = configuracion.GetValue("YouTubeIngresos:VideosDirecto", 10);

        string strCarpeta = Path.Combine(entorno.ContentRootPath, "Datos");
        Directory.CreateDirectory(strCarpeta);
        strRutaGuardado = Path.Combine(strCarpeta, "directo.json");
        try
        {
            if (File.Exists(strRutaGuardado))
            {
                var guardado = JsonSerializer.Deserialize<Guardado>(File.ReadAllText(strRutaGuardado));
                lstFotos = guardado?.lstFotos ?? new();
                dicVideos = guardado?.lstVideos.ToDictionary(v => v.VideoId) ?? new();
                dicCanalDeVideo = guardado?.dicCanalDeVideo ?? new();
            }
        }
        catch { lstFotos = new(); }
    }

    private class Guardado
    {
        public List<Instantanea> lstFotos { get; set; } = new();
        public List<VideoReciente> lstVideos { get; set; } = new();
        public Dictionary<string, string> dicCanalDeVideo { get; set; } = new();
    }

    // ===================================================================== Bucle de lectura

    protected override async Task ExecuteAsync(CancellationToken cancelar)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), cancelar);
        while (!cancelar.IsCancellationRequested)
        {
            try { await FuncionLeerAsync(); }
            catch (Exception ex)
            {
                strError = ex.Message;
                log.LogWarning("En directo: {Error}", ex.Message);
                OnCambio?.Invoke();
            }
            await Task.Delay(TimeSpan.FromSeconds(iSegundos), cancelar);
        }
    }

    /// <summary>Lee los contadores de todos los canales conectados y guarda una foto.</summary>
    private async Task FuncionLeerAsync()
    {
        var lstCanales = almacen.Canales;
        if (lstCanales.Count == 0 || !almacen.bClavesListas) return;

        // Cualquier token sirve para leer datos públicos: se usa el primero que funcione
        string strToken = "";
        foreach (var canal in lstCanales)
        {
            try { strToken = await google.FuncionTokenAccesoAsync(canal); break; } catch { }
        }
        if (strToken == "") throw new Exception("Ningún canal tiene un acceso válido: vuelve a conectarlos en «Cuentas y canales».");

        var foto = new Instantanea { dtHora = DateTime.Now };

        // ---- Canales (1 llamada) ----
        var dicCanales = await api.FuncionEstadisticasCanalesAsync(strToken, lstCanales.Select(c => c.CanalId));
        foreach (var (strId, datos) in dicCanales)
        {
            foto.dicVistasCanal[strId] = datos.iVistas;
            foto.dicSuscriptores[strId] = datos.iSuscriptores;
        }

        // ---- Lista de vídeos recientes (cada 15 minutos) ----
        if (dtUltimaBusquedaVideos < DateTime.Now.AddMinutes(-15))
        {
            var lstIds = new List<string>();
            foreach (var canal in lstCanales)
            {
                try { lstIds.AddRange(await api.FuncionUltimosVideosAsync(strToken, canal.CanalId, iVideosPorCanal)); }
                catch (Exception ex) { log.LogInformation("Vídeos de {Canal}: {Error}", canal.Titulo, ex.Message); }
            }
            lock (objBloqueo)
            {
                foreach (string strId in dicVideos.Keys.Except(lstIds).ToList()) dicVideos.Remove(strId);
                foreach (string strId in lstIds) dicVideos.TryAdd(strId, new VideoReciente { VideoId = strId });
            }
            dtUltimaBusquedaVideos = DateTime.Now;
        }

        // ---- Contadores de esos vídeos ----
        List<string> lstVideoIds;
        lock (objBloqueo) lstVideoIds = dicVideos.Keys.ToList();
        if (lstVideoIds.Count > 0)
        {
            var lstDatos = await api.FuncionEstadisticasVideosAsync(strToken, lstVideoIds);
            lock (objBloqueo)
                foreach (var v in lstDatos)
                {
                    dicVideos[v.VideoId] = v;
                    dicCanalDeVideo[v.VideoId] = v.CanalId;
                    foto.dicVistasVideo[v.VideoId] = v.iVistas;
                }
        }

        lock (objBloqueo)
        {
            lstFotos.Add(foto);
            // Se guardan 3 días de fotos
            lstFotos.RemoveAll(f => f.dtHora < DateTime.Now.AddDays(-3));
            // Olvida vídeos que ya no aparecen en ninguna foto
            var setVistos = lstFotos.SelectMany(f => f.dicVistasVideo.Keys).ToHashSet();
            foreach (string strId in dicCanalDeVideo.Keys.Where(k => !setVistos.Contains(k)).ToList()) dicCanalDeVideo.Remove(strId);
        }

        // Suscriptores al día en la lista de canales
        foreach (var (strId, datos) in dicCanales)
            almacen.FuncionActualizarDatosCanal(strId, c => { c.iSuscriptores = datos.iSuscriptores; c.iVisualizacionesTotales = datos.iVistas; c.iVideos = datos.iVideos; });

        // A disco cada 2 minutos (para no perder la historia al reiniciar)
        if (dtUltimoGuardado < DateTime.Now.AddMinutes(-2)) FuncionGuardar();

        strError = "";
        dtUltimaLectura = DateTime.Now;
        OnCambio?.Invoke();
    }

    private void FuncionGuardar()
    {
        string strJson;
        lock (objBloqueo) strJson = JsonSerializer.Serialize(new Guardado { lstFotos = lstFotos, lstVideos = dicVideos.Values.ToList(), dicCanalDeVideo = dicCanalDeVideo }, jsonOpciones);
        File.WriteAllText(strRutaGuardado, strJson);
        dtUltimoGuardado = DateTime.Now;
    }

    public override async Task StopAsync(CancellationToken cancelar)
    {
        try { FuncionGuardar(); } catch { }
        await base.StopAsync(cancelar);
    }

    // ===================================================================== Cálculos
    //
    // YouTube actualiza los contadores públicos a saltos (a veces cada pocos minutos, a veces cada hora).
    // Si se restaran fotos tal cual saldrían minutos a 0 y de repente un pico. Por eso se hace una «curva»:
    // cuando un contador sube N visitas, esas N se reparten por igual entre todos los minutos desde la
    // última vez que había cambiado (que es cuando de verdad se fueron produciendo).
    // Se calcula por separado para cada canal y para cada vídeo; así un canal recién conectado no cuenta
    // su total como visitas nuevas. Al final, en cada minuto se toma lo mayor entre la curva de los canales
    // y la de los vídeos recientes (el contador de los vídeos suele ir más al día que el del canal).

    private (DateTime dtCalculado, string strClave, Dictionary<DateTime, double> dicMinutos)? cacheCurva;

    /// <summary>Visitas estimadas por minuto (clave = minuto redondeado hacia abajo) de los canales indicados.</summary>
    private Dictionary<DateTime, double> FuncionCurva(IEnumerable<string>? lstCanalIds)
    {
        var setCanales = (lstCanalIds ?? almacen.Canales.Select(c => c.CanalId)).ToHashSet();
        string strClave = string.Join(",", setCanales.OrderBy(x => x));
        var cache = cacheCurva;
        if (cache != null && cache.Value.strClave == strClave && cache.Value.dtCalculado > DateTime.Now.AddSeconds(-10))
            return cache.Value.dicMinutos;

        List<Instantanea> lst;
        Dictionary<string, string> dicCanalVideo;
        lock (objBloqueo) { lst = lstFotos.ToList(); dicCanalVideo = new(dicCanalDeVideo); }

        var dicCanales = new Dictionary<DateTime, double>();
        foreach (string strCanal in setCanales)
            FuncionRepartir(lst.Where(f => f.dicVistasCanal.ContainsKey(strCanal)).Select(f => (f.dtHora, f.dicVistasCanal[strCanal])), dicCanales);

        var dicVideosCurva = new Dictionary<DateTime, double>();
        foreach (string strVideo in dicCanalVideo.Where(kv => setCanales.Contains(kv.Value)).Select(kv => kv.Key))
            FuncionRepartir(lst.Where(f => f.dicVistasVideo.ContainsKey(strVideo)).Select(f => (f.dtHora, f.dicVistasVideo[strVideo])), dicVideosCurva);

        var dicMinutos = new Dictionary<DateTime, double>();
        foreach (var dtMinuto in dicCanales.Keys.Union(dicVideosCurva.Keys))
            dicMinutos[dtMinuto] = Math.Max(dicCanales.GetValueOrDefault(dtMinuto), dicVideosCurva.GetValueOrDefault(dtMinuto));

        cacheCurva = (DateTime.Now, strClave, dicMinutos);
        return dicMinutos;
    }

    /// <summary>Reparte cada subida de un contador entre los minutos transcurridos desde su cambio anterior.</summary>
    private static void FuncionRepartir(IEnumerable<(DateTime dtHora, long iValor)> serie, Dictionary<DateTime, double> dicMinutos)
    {
        DateTime? dtCambio = null;
        long iValorCambio = 0;
        foreach (var (dtHora, iValor) in serie)
        {
            if (dtCambio == null) { dtCambio = dtHora; iValorCambio = iValor; continue; }   // primera foto: sólo es la base
            if (iValor < iValorCambio) { dtCambio = dtHora; iValorCambio = iValor; continue; } // YouTube corrigió a la baja: nueva base
            if (iValor == iValorCambio) continue;                                               // sin cambios: se sigue acumulando tiempo

            // Sube: las visitas nuevas se reparten entre dtCambio y dtHora
            double dSegundos = Math.Max(1, (dtHora - dtCambio.Value).TotalSeconds);
            double dPorSegundo = (iValor - iValorCambio) / dSegundos;
            DateTime dtA = dtCambio.Value;
            while (dtA < dtHora)
            {
                DateTime dtMinuto = new(dtA.Year, dtA.Month, dtA.Day, dtA.Hour, dtA.Minute, 0, dtA.Kind);
                DateTime dtB = dtMinuto.AddMinutes(1) < dtHora ? dtMinuto.AddMinutes(1) : dtHora;
                dicMinutos[dtMinuto] = dicMinutos.GetValueOrDefault(dtMinuto) + dPorSegundo * (dtB - dtA).TotalSeconds;
                dtA = dtB;
            }
            dtCambio = dtHora;
            iValorCambio = iValor;
        }
    }

    /// <summary>Última vez que YouTube movió alguno de los contadores de visitas vigilados (null si nunca desde que se vigila).</summary>
    public DateTime? FuncionUltimoMovimiento(IEnumerable<string>? lstCanalIds = null)
    {
        var dicMinutos = FuncionCurva(lstCanalIds);
        List<Instantanea> lst;
        lock (objBloqueo) lst = lstFotos.ToList();
        if (dicMinutos.Count == 0) return null;
        // El reparto termina justo en la foto donde cambió el contador
        DateTime dtUltimoMinuto = dicMinutos.Keys.Max();
        return lst.FirstOrDefault(f => f.dtHora >= dtUltimoMinuto)?.dtHora ?? dtUltimoMinuto;
    }

    /// <summary>Hora de la primera foto (para saber desde cuándo hay historia).</summary>
    public DateTime? FuncionPrimeraFoto()
    {
        lock (objBloqueo) return lstFotos.Count > 0 ? lstFotos[0].dtHora : null;
    }

    /// <summary>
    /// Visitas en los últimos «tsVentana» (canales indicados o todos). Devuelve también desde qué hora
    /// hay datos (si la app lleva poco tiempo abierta, la ventana es más corta).
    /// </summary>
    public (long iVisitas, DateTime? dtDesde) FuncionVisitasUltimas(TimeSpan tsVentana, IEnumerable<string>? lstCanalIds = null)
    {
        var dtPrimera = FuncionPrimeraFoto();
        if (dtPrimera == null) return (0, null);
        DateTime dtDesde = DateTime.Now - tsVentana;
        DateTime dtMinutoDesde = new(dtDesde.Year, dtDesde.Month, dtDesde.Day, dtDesde.Hour, dtDesde.Minute, 0);
        double dTotal = FuncionCurva(lstCanalIds).Where(kv => kv.Key >= dtMinutoDesde).Sum(kv => kv.Value);
        return ((long)Math.Round(dTotal), dtPrimera > dtDesde ? dtPrimera : dtDesde);
    }

    /// <summary>
    /// Visitas por intervalo (p. ej. 60 barras de 1 minuto o 48 barras de 1 hora), la última termina ahora.
    /// </summary>
    public List<(DateTime dtInicio, long iVisitas)> FuncionSerie(TimeSpan tsIntervalo, int iCuantos, IEnumerable<string>? lstCanalIds = null)
    {
        var dicMinutos = FuncionCurva(lstCanalIds);
        DateTime dtAhora = DateTime.Now;
        // El final se alinea al minuto (o a la hora) siguiente para que las barras sean minutos/horas redondos
        DateTime dtFin = tsIntervalo >= TimeSpan.FromHours(1)
            ? new DateTime(dtAhora.Year, dtAhora.Month, dtAhora.Day, dtAhora.Hour, 0, 0).AddHours(1)
            : new DateTime(dtAhora.Year, dtAhora.Month, dtAhora.Day, dtAhora.Hour, dtAhora.Minute, 0).AddMinutes(1);
        var lstSerie = new List<(DateTime, long)>();
        for (int i = iCuantos; i >= 1; i--)
        {
            DateTime dtA = dtFin - tsIntervalo * i, dtB = dtA + tsIntervalo;
            double d = dicMinutos.Where(kv => kv.Key >= dtA && kv.Key < dtB).Sum(kv => kv.Value);
            lstSerie.Add((dtA, (long)Math.Round(d)));
        }
        return lstSerie;
    }

    /// <summary>Suscriptores ganados (o perdidos) en la ventana, canal a canal. Recuerda: YouTube los redondea.</summary>
    public (long iSuscriptores, DateTime? dtDesde) FuncionSuscriptoresUltimos(TimeSpan tsVentana, IEnumerable<string>? lstCanalIds = null)
    {
        long iTotal = 0;
        DateTime? dtDesde = null;
        foreach (string strCanal in lstCanalIds ?? almacen.Canales.Select(c => c.CanalId))
        {
            var (i, dt) = FuncionDiferencia(f => f.dicSuscriptores.TryGetValue(strCanal, out long l) ? l : null, tsVentana);
            iTotal += i;
            if (dt != null && (dtDesde == null || dt < dtDesde)) dtDesde = dt;
        }
        return (iTotal, dtDesde);
    }

    /// <summary>Visitas ganadas por un vídeo en la ventana.</summary>
    public (long iVisitas, DateTime? dtDesde) FuncionVisitasVideo(string strVideoId, TimeSpan tsVentana) =>
        FuncionDiferencia(f => f.dicVistasVideo.TryGetValue(strVideoId, out long l) ? l : null, tsVentana);

    /// <summary>Vídeos recientes vigilados, con sus visitas de la última hora y de las últimas 48 h.</summary>
    public List<(VideoReciente video, long i60Min, long i48H)> FuncionVideos(IEnumerable<string>? lstCanalIds = null)
    {
        List<VideoReciente> lst;
        lock (objBloqueo) lst = dicVideos.Values.Where(v => v.Titulo != "").ToList();
        if (lstCanalIds != null) { var set = lstCanalIds.ToHashSet(); lst = lst.Where(v => set.Contains(v.CanalId)).ToList(); }
        return lst.Select(v => (v, FuncionVisitasVideo(v.VideoId, TimeSpan.FromMinutes(60)).iVisitas, FuncionVisitasVideo(v.VideoId, TimeSpan.FromHours(48)).iVisitas))
                  .OrderByDescending(t => t.Item2).ThenByDescending(t => t.Item3).ThenByDescending(t => t.v.dtPublicado).ToList();
    }

    // ------------------------------------------------------------------ Ayudas

    /// <summary>Valor de ahora − valor de hace «tsVentana» de UN contador (o de su foto más antigua si no hay tanta historia).</summary>
    private (long, DateTime?) FuncionDiferencia(Func<Instantanea, long?> valor, TimeSpan tsVentana)
    {
        List<Instantanea> lst;
        lock (objBloqueo) lst = lstFotos.Where(f => valor(f) != null).ToList();
        if (lst.Count == 0) return (0, null);
        var ultima = lst[^1];
        DateTime dtObjetivo = DateTime.Now - tsVentana;
        var primera = lst.LastOrDefault(f => f.dtHora <= dtObjetivo) ?? lst[0];
        if (primera == ultima) return (0, primera.dtHora);
        return ((valor(ultima) ?? 0) - (valor(primera) ?? 0), primera.dtHora);
    }
}

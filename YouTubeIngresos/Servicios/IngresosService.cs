using System.Text.Encodings.Web;
using System.Text.Json;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Junta todo: descarga los datos de cada canal (13 meses día a día), los guarda en Datos\analiticas.json
/// y calcula los totales que enseña el panel (periodo, por mes, previsión del mes, RPM, CPM...).
///
/// Ojo: YouTube Analytics tarda 2-3 días en cerrar los datos de un día (sobre todo los ingresos),
/// así que los últimos días siempre salen más bajos de lo que serán.
/// </summary>
public class IngresosService
{
    private static readonly JsonSerializerOptions jsonOpciones = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly AlmacenService almacen;
    private readonly GoogleAuthService google;
    private readonly YouTubeApiService api;
    private readonly ILogger<IngresosService> log;
    private readonly string strRutaCache;
    private readonly int iHorasCache;
    private readonly object objBloqueo = new();
    private Dictionary<string, AnaliticaCanal> dicDatos;
    private Task? tareaActualizando;

    /// <summary>Se lanza al terminar una actualización (para repintar las pantallas).</summary>
    public event Action? OnCambio;

    /// <summary>Mensaje de progreso mientras se actualiza ("" si no está actualizando).</summary>
    public string strProgreso { get; private set; } = "";

    public IngresosService(AlmacenService almacen, GoogleAuthService google, YouTubeApiService api,
                           IWebHostEnvironment entorno, IConfiguration configuracion, ILogger<IngresosService> log)
    {
        this.almacen = almacen;
        this.google = google;
        this.api = api;
        this.log = log;
        iHorasCache = configuracion.GetValue("YouTubeIngresos:HorasCache", 6);

        string strCarpeta = Path.Combine(entorno.ContentRootPath, "Datos");
        Directory.CreateDirectory(strCarpeta);
        strRutaCache = Path.Combine(strCarpeta, "analiticas.json");
        try { dicDatos = File.Exists(strRutaCache) ? JsonSerializer.Deserialize<Dictionary<string, AnaliticaCanal>>(File.ReadAllText(strRutaCache)) ?? new() : new(); }
        catch { dicDatos = new(); }
    }

    public bool bActualizando => tareaActualizando is { IsCompleted: false };

    /// <summary>Datos guardados de un canal (null si aún no se han leído).</summary>
    public AnaliticaCanal? FuncionDatos(string strCanalId)
    {
        lock (objBloqueo) return dicDatos.GetValueOrDefault(strCanalId);
    }

    /// <summary>Fecha de la última actualización de todos los canales (la más antigua).</summary>
    public DateTime? FuncionUltimaActualizacion()
    {
        lock (objBloqueo)
        {
            var lst = almacen.Canales.Select(c => dicDatos.GetValueOrDefault(c.CanalId)?.dtActualizado).ToList();
            return lst.Count == 0 || lst.Any(d => d == null) ? null : lst.Min();
        }
    }

    /// <summary>Actualiza si los datos tienen más de iHorasCache horas (o si falta algún canal).</summary>
    public void FuncionRefrescarSiCaducado()
    {
        var dtUltima = FuncionUltimaActualizacion();
        if (almacen.Canales.Count > 0 && (dtUltima == null || dtUltima < DateTime.Now.AddHours(-iHorasCache)))
            _ = FuncionActualizarAsync();
    }

    /// <summary>Descarga de Google los datos de todos los canales (o de uno). Si ya hay una actualización en marcha, espera a esa.</summary>
    public Task FuncionActualizarAsync(string? strSoloCanal = null)
    {
        lock (objBloqueo)
        {
            if (bActualizando) return tareaActualizando!;
            tareaActualizando = Task.Run(() => FuncionActualizarInternoAsync(strSoloCanal));
            return tareaActualizando;
        }
    }

    private async Task FuncionActualizarInternoAsync(string? strSoloCanal)
    {
        DateTime dtHasta = DateTime.Today;
        string strMoneda = almacen.Claves.Moneda;

        var lstCanales = almacen.Canales.Where(c => strSoloCanal == null || c.CanalId == strSoloCanal).ToList();
        int iHecho = 0;
        foreach (var canal in lstCanales)
        {
            strProgreso = $"Leyendo {canal.Titulo} ({++iHecho}/{lstCanales.Count})...";
            OnCambio?.Invoke();
            AnaliticaCanal analitica;
            try
            {
                string strToken = await google.FuncionTokenAccesoAsync(canal);

                // Datos públicos (nombre, foto, suscriptores) por si han cambiado
                var canalActual = await api.FuncionMiCanalAsync(strToken);
                if (canalActual != null)
                    almacen.FuncionActualizarDatosCanal(canal.CanalId, c =>
                    {
                        c.Titulo = canalActual.Titulo; c.Miniatura = canalActual.Miniatura; c.UrlPersonalizada = canalActual.UrlPersonalizada;
                        c.iSuscriptores = canalActual.iSuscriptores; c.iVisualizacionesTotales = canalActual.iVisualizacionesTotales; c.iVideos = canalActual.iVideos;
                        c.dtCreado = canalActual.dtCreado;
                    });

                // Histórico completo desde que se creó el canal. La primera vez se descarga entero;
                // después sólo los últimos 45 días (YouTube va corrigiendo los días recientes) y se juntan.
                DateTime dtCreado = canalActual?.dtCreado ?? canal.dtCreado ?? new DateTime(2006, 1, 1);
                var anterior = FuncionDatos(canal.CanalId);
                bool bTieneHistorico = anterior?.dtDesdeHistorico != null && anterior.dtDesdeHistorico <= dtCreado && anterior.strMoneda == strMoneda && anterior.lstDias.Count > 0;
                DateTime dtDesde = bTieneHistorico ? DateTime.Today.AddDays(-45) : dtCreado;
                strProgreso = $"Leyendo {canal.Titulo} ({iHecho}/{lstCanales.Count}){(bTieneHistorico ? "" : " · histórico completo desde " + dtCreado.Year)}...";
                OnCambio?.Invoke();

                analitica = await api.FuncionAnaliticaAsync(canal.CanalId, strToken, dtDesde, dtHasta, strMoneda);
                if (bTieneHistorico)
                {
                    // Junta: días antiguos guardados + días recientes nuevos
                    analitica.lstDias = anterior!.lstDias.Where(d => d.dtDia < dtDesde).Concat(analitica.lstDias).OrderBy(d => d.dtDia).ToList();
                    analitica.dtDesdeHistorico = anterior.dtDesdeHistorico;
                    analitica.bMonetizado = analitica.bMonetizado || (anterior.bMonetizado && analitica.lstDias.Any(d => d.dIngresos > 0));
                }
            }
            catch (Exception ex)
            {
                log.LogWarning("No se pudo leer {Canal}: {Error}", canal.Titulo, ex.Message);
                // Se conservan los datos anteriores y se apunta el error
                analitica = FuncionDatos(canal.CanalId) ?? new AnaliticaCanal { CanalId = canal.CanalId, strMoneda = strMoneda };
                analitica.strAviso = "Error al actualizar: " + ex.Message;
                analitica.dtActualizado = DateTime.Now;
            }

            lock (objBloqueo) dicDatos[canal.CanalId] = analitica;
        }

        lock (objBloqueo)
        {
            // Quita datos de canales que ya no están conectados
            foreach (string strId in dicDatos.Keys.Where(k => almacen.Canales.All(c => c.CanalId != k)).ToList()) dicDatos.Remove(strId);
            File.WriteAllText(strRutaCache, JsonSerializer.Serialize(dicDatos, jsonOpciones));
        }
        strProgreso = "";
        log.LogInformation("Datos de YouTube actualizados: {N} canal(es).", lstCanales.Count);
        OnCambio?.Invoke();
    }

    // ===================================================================== Desgloses (vídeos, tráfico, países, dispositivos)

    // "canal|desde|hasta" → desgloses. Se guardan 1 hora en memoria para no repetir llamadas al cambiar de pantalla.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DesglosesCanal> dicDesgloses = new();

    /// <summary>Desgloses de un canal para un periodo (de memoria si se leyeron hace menos de 1 hora).</summary>
    public async Task<DesglosesCanal> FuncionDesglosesAsync(string strCanalId, DateTime dtDesde, DateTime dtHasta, bool bForzar = false)
    {
        string strClave = $"{strCanalId}|{dtDesde:yyyyMMdd}|{dtHasta:yyyyMMdd}";
        if (!bForzar && dicDesgloses.TryGetValue(strClave, out var guardado) && guardado.dtLeido > DateTime.Now.AddHours(-1))
            return guardado;

        var canal = almacen.Canales.FirstOrDefault(c => c.CanalId == strCanalId);
        if (canal == null) return new DesglosesCanal { strAviso = "Canal no conectado." };
        try
        {
            string strToken = await google.FuncionTokenAccesoAsync(canal);
            var desgloses = await api.FuncionDesglosesAsync(strToken, dtDesde, dtHasta, almacen.Claves.Moneda, FuncionDatos(strCanalId)?.bMonetizado == true);
            dicDesgloses[strClave] = desgloses;
            return desgloses;
        }
        catch (Exception ex)
        {
            return new DesglosesCanal { strAviso = "No se pudieron leer los desgloses: " + ex.Message };
        }
    }

    public void FuncionOlvidarCanal(string strCanalId)
    {
        lock (objBloqueo)
        {
            dicDatos.Remove(strCanalId);
            File.WriteAllText(strRutaCache, JsonSerializer.Serialize(dicDatos, jsonOpciones));
        }
    }

    // ===================================================================== Cálculos

    /// <summary>Días de uno o varios canales sumados por fecha (para totales y gráficas).</summary>
    public List<DiaCanal> FuncionDiasSumados(IEnumerable<string> lstCanalIds, DateTime dtDesde, DateTime dtHasta)
    {
        var lstIds = lstCanalIds.ToHashSet();
        List<DiaCanal> lstTodos;
        lock (objBloqueo) lstTodos = dicDatos.Values.Where(a => lstIds.Contains(a.CanalId)).SelectMany(a => a.lstDias).ToList();

        return lstTodos.Where(d => d.dtDia >= dtDesde && d.dtDia <= dtHasta)
            .GroupBy(d => d.dtDia.Date).OrderBy(g => g.Key)
            .Select(g => new DiaCanal
            {
                dtDia = g.Key,
                iVisualizaciones = g.Sum(d => d.iVisualizaciones),
                dMinutosVistos = g.Sum(d => d.dMinutosVistos),
                iSuscriptoresGanados = g.Sum(d => d.iSuscriptoresGanados),
                iSuscriptoresPerdidos = g.Sum(d => d.iSuscriptoresPerdidos),
                iMeGusta = g.Sum(d => d.iMeGusta),
                iComentarios = g.Sum(d => d.iComentarios),
                iCompartidos = g.Sum(d => d.iCompartidos),
                dIngresos = g.Sum(d => d.dIngresos),
                dIngresosAnuncios = g.Sum(d => d.dIngresosAnuncios),
                dIngresosPremium = g.Sum(d => d.dIngresosPremium),
                dIngresosBrutos = g.Sum(d => d.dIngresosBrutos),
                iReproduccionesMonetizadas = g.Sum(d => d.iReproduccionesMonetizadas),
                // CPM del día ponderado por reproducciones monetizadas de cada canal
                dCpm = g.Sum(d => d.iReproduccionesMonetizadas) > 0
                    ? g.Sum(d => d.dCpm * d.iReproduccionesMonetizadas) / g.Sum(d => d.iReproduccionesMonetizadas) : 0
            }).ToList();
    }

    /// <summary>Totales de una lista de días.</summary>
    public static ResumenPeriodo FuncionResumir(List<DiaCanal> lstDias)
    {
        long iMonetizadas = lstDias.Sum(d => d.iReproduccionesMonetizadas);
        return new ResumenPeriodo
        {
            dIngresos = lstDias.Sum(d => d.dIngresos),
            dIngresosBrutos = lstDias.Sum(d => d.dIngresosBrutos),
            iVisualizaciones = lstDias.Sum(d => d.iVisualizaciones),
            dHorasVistas = lstDias.Sum(d => d.dHorasVistas),
            iSuscriptoresNetos = lstDias.Sum(d => d.iSuscriptoresNetos),
            iReproduccionesMonetizadas = iMonetizadas,
            iSuscriptoresGanados = lstDias.Sum(d => d.iSuscriptoresGanados),
            iSuscriptoresPerdidos = lstDias.Sum(d => d.iSuscriptoresPerdidos),
            iMeGusta = lstDias.Sum(d => d.iMeGusta),
            iComentarios = lstDias.Sum(d => d.iComentarios),
            iCompartidos = lstDias.Sum(d => d.iCompartidos),
            dSegundosMedios = lstDias.Sum(d => d.iVisualizaciones) > 0 ? lstDias.Sum(d => d.dMinutosVistos) * 60 / lstDias.Sum(d => d.iVisualizaciones) : 0,
            dCpm = iMonetizadas > 0 ? lstDias.Sum(d => d.dCpm * d.iReproduccionesMonetizadas) / iMonetizadas : 0
        };
    }

    /// <summary>
    /// Previsión de ingresos del mes en curso: media diaria de los días ya cerrados × días del mes.
    /// Se ignoran los 2 últimos días porque YouTube aún no los ha cerrado (saldrían bajos).
    /// </summary>
    public double FuncionPrevisionMes(IEnumerable<string> lstCanalIds)
    {
        DateTime dtInicioMes = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        DateTime dtUltimoCerrado = DateTime.Today.AddDays(-3);
        int iDiasMes = DateTime.DaysInMonth(dtInicioMes.Year, dtInicioMes.Month);

        // A principios de mes aún no hay días cerrados: se usa la media de los últimos 28 días cerrados
        var lstDias = dtUltimoCerrado >= dtInicioMes
            ? FuncionDiasSumados(lstCanalIds, dtInicioMes, dtUltimoCerrado)
            : FuncionDiasSumados(lstCanalIds, dtUltimoCerrado.AddDays(-27), dtUltimoCerrado);
        if (lstDias.Count == 0) return 0;
        return lstDias.Average(d => d.dIngresos) * iDiasMes;
    }

    /// <summary>Totales por mes de los últimos 13 meses.</summary>
    public List<(DateTime dtMes, ResumenPeriodo resumen)> FuncionPorMes(IEnumerable<string> lstCanalIds)
    {
        DateTime dtFin = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        return FuncionPorMes(lstCanalIds, dtFin.AddMonths(-12), dtFin);
    }

    /// <summary>Totales por mes entre dos meses (ambos incluidos).</summary>
    public List<(DateTime dtMes, ResumenPeriodo resumen)> FuncionPorMes(IEnumerable<string> lstCanalIds, DateTime dtMesDesde, DateTime dtMesHasta)
    {
        dtMesDesde = new(dtMesDesde.Year, dtMesDesde.Month, 1);
        dtMesHasta = new(dtMesHasta.Year, dtMesHasta.Month, 1);
        var lstDias = FuncionDiasSumados(lstCanalIds, dtMesDesde, dtMesHasta.AddMonths(1).AddDays(-1));
        var lst = new List<(DateTime, ResumenPeriodo)>();
        for (var dtMes = dtMesDesde; dtMes <= dtMesHasta; dtMes = dtMes.AddMonths(1))
        {
            var dtMesFin = dtMes.AddMonths(1);
            lst.Add((dtMes, FuncionResumir(lstDias.Where(d => d.dtDia >= dtMes && d.dtDia < dtMesFin).ToList())));
        }
        return lst;
    }

    /// <summary>Hay visitas este mes o el pasado, pero ningún ingreso.</summary>
    public bool FuncionSinIngresosRecientes(IEnumerable<string> lstCanalIds)
    {
        var lstUltimos = FuncionPorMes(lstCanalIds).TakeLast(2).ToList();
        return lstUltimos.Any(m => m.resumen.iVisualizaciones > 0) && lstUltimos.All(m => m.resumen.dIngresos == 0);
    }

    /// <summary>Totales por año, desde el primer año con datos hasta el actual.</summary>
    public List<(int iAnio, ResumenPeriodo resumen)> FuncionPorAnio(IEnumerable<string> lstCanalIds)
    {
        var lstAnios = FuncionAniosConDatos(lstCanalIds);
        if (lstAnios.Count == 0) return new();
        var lstDias = FuncionDiasSumados(lstCanalIds, new DateTime(lstAnios.Min(), 1, 1), DateTime.Today);
        return lstAnios.OrderBy(a => a).Select(a => (a, FuncionResumir(lstDias.Where(d => d.dtDia.Year == a).ToList()))).ToList();
    }

    /// <summary>Años en los que hay algún día con visualizaciones o ingresos.</summary>
    public List<int> FuncionAniosConDatos(IEnumerable<string> lstCanalIds)
    {
        var lstIds = lstCanalIds.ToHashSet();
        lock (objBloqueo)
            return dicDatos.Values.Where(a => lstIds.Contains(a.CanalId)).SelectMany(a => a.lstDias)
                .Where(d => d.iVisualizaciones > 0 || d.dIngresos > 0).Select(d => d.dtDia.Year).Distinct().OrderByDescending(a => a).ToList();
    }
}

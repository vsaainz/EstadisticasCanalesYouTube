using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Llamadas a las APIs de Google:
///  - YouTube Data API v3   → qué canal es, foto, suscriptores y visualizaciones totales.
///  - YouTube Analytics API → por día: visualizaciones, minutos vistos, suscriptores y, si el canal
///                            está monetizado, ingresos estimados, CPM y reproducciones monetizadas.
/// </summary>
public class YouTubeApiService
{
    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };

    // Métricas de audiencia (las da cualquier canal)
    private static readonly string[] arrMetricasAudiencia =
        { "views", "estimatedMinutesWatched", "subscribersGained", "subscribersLost", "likes", "comments", "shares" };

    // Métricas de dinero (sólo canales del Programa de Partners y con el permiso yt-analytics-monetary)
    private static readonly string[] arrMetricasDinero =
        { "estimatedRevenue", "estimatedAdRevenue", "estimatedRedPartnerRevenue", "grossRevenue", "playbackBasedCpm", "monetizedPlaybacks" };

    /// <summary>Datos del canal autorizado ("mine=true" devuelve el canal elegido en la pantalla de Google).</summary>
    public virtual async Task<CanalConectado?> FuncionMiCanalAsync(string strToken)
    {
        var json = await FuncionGetAsync("https://www.googleapis.com/youtube/v3/channels?part=snippet,statistics&mine=true", strToken);
        var nodo = (json["items"] as JsonArray)?.FirstOrDefault();
        if (nodo == null) return null;
        var canal = new CanalConectado { CanalId = nodo["id"]?.ToString() ?? "" };
        FuncionCopiarDatosPublicos(nodo, canal);
        return canal;
    }

    /// <summary>Copia nombre, foto y estadísticas públicas de la respuesta de channels.list.</summary>
    public static void FuncionCopiarDatosPublicos(JsonNode nodo, CanalConectado canal)
    {
        canal.Titulo = nodo["snippet"]?["title"]?.ToString() ?? canal.Titulo;
        canal.UrlPersonalizada = nodo["snippet"]?["customUrl"]?.ToString() ?? canal.UrlPersonalizada;
        canal.Miniatura = nodo["snippet"]?["thumbnails"]?["default"]?["url"]?.ToString() ?? canal.Miniatura;
        canal.iSuscriptores = FuncionLargo(nodo["statistics"]?["subscriberCount"]);
        canal.iVisualizacionesTotales = FuncionLargo(nodo["statistics"]?["viewCount"]);
        canal.iVideos = FuncionLargo(nodo["statistics"]?["videoCount"]);
        if (DateTime.TryParse(nodo["snippet"]?["publishedAt"]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out DateTime dtCreado))
            canal.dtCreado = dtCreado.Date;
    }

    /// <summary>
    /// Lee YouTube Analytics día a día entre dos fechas. Primero la audiencia y luego el dinero;
    /// si el dinero falla (canal sin monetizar o sin permiso) se deja a 0 y se explica en strAviso.
    /// </summary>
    public virtual async Task<AnaliticaCanal> FuncionAnaliticaAsync(string strCanalId, string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda)
    {
        var analitica = new AnaliticaCanal { CanalId = strCanalId, dtActualizado = DateTime.Now, strMoneda = strMoneda, dtDesdeHistorico = dtDesde };
        var dicDias = new SortedDictionary<DateTime, DiaCanal>();
        var lstAvisos = new List<string>();
        bool bAlgunDinero = false;

        // Se pide por tramos de un año: con muchos años de historia una sola llamada sería enorme
        for (DateTime dtTramo = dtDesde; dtTramo <= dtHasta; dtTramo = dtTramo.AddYears(1))
        {
            DateTime dtFinTramo = dtTramo.AddYears(1).AddDays(-1) < dtHasta ? dtTramo.AddYears(1).AddDays(-1) : dtHasta;
            string strAvisoTramo = await FuncionTramoAsync(strToken, dtTramo, dtFinTramo, strMoneda, dicDias);
            if (strAvisoTramo == "") bAlgunDinero = true;
            else if (!lstAvisos.Contains(strAvisoTramo)) lstAvisos.Add(strAvisoTramo);
        }

        analitica.bMonetizado = bAlgunDinero;
        // Si algún tramo sí dio dinero (p. ej. años antes de monetizar fallan), no se avisa
        analitica.strAviso = bAlgunDinero ? "" : string.Join(" · ", lstAvisos);
        analitica.lstDias = dicDias.Values.ToList();
        return analitica;
    }

    /// <summary>Audiencia y dinero de un tramo. Devuelve "" si el dinero se leyó bien o el aviso si no.</summary>
    private async Task<string> FuncionTramoAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda, SortedDictionary<DateTime, DiaCanal> dicDias)
    {
        // ---- 1) Audiencia ----
        var jsonAudiencia = await FuncionInformeAsync(strToken, dtDesde, dtHasta, arrMetricasAudiencia, strMoneda: "");
        foreach (var (dtDia, dicValores) in FuncionFilas(jsonAudiencia))
        {
            var dia = FuncionDia(dicDias, dtDia);
            dia.iVisualizaciones = (long)dicValores.GetValueOrDefault("views");
            dia.dMinutosVistos = dicValores.GetValueOrDefault("estimatedMinutesWatched");
            dia.iSuscriptoresGanados = (long)dicValores.GetValueOrDefault("subscribersGained");
            dia.iSuscriptoresPerdidos = (long)dicValores.GetValueOrDefault("subscribersLost");
            dia.iMeGusta = (long)dicValores.GetValueOrDefault("likes");
            dia.iComentarios = (long)dicValores.GetValueOrDefault("comments");
            dia.iCompartidos = (long)dicValores.GetValueOrDefault("shares");
        }

        // ---- 2) Dinero ----
        try
        {
            var jsonDinero = await FuncionInformeAsync(strToken, dtDesde, dtHasta, arrMetricasDinero, strMoneda);
            foreach (var (dtDia, dicValores) in FuncionFilas(jsonDinero))
            {
                var dia = FuncionDia(dicDias, dtDia);
                dia.dIngresos = dicValores.GetValueOrDefault("estimatedRevenue");
                dia.dIngresosAnuncios = dicValores.GetValueOrDefault("estimatedAdRevenue");
                dia.dIngresosPremium = dicValores.GetValueOrDefault("estimatedRedPartnerRevenue");
                dia.dIngresosBrutos = dicValores.GetValueOrDefault("grossRevenue");
                dia.dCpm = dicValores.GetValueOrDefault("playbackBasedCpm");
                dia.iReproduccionesMonetizadas = (long)dicValores.GetValueOrDefault("monetizedPlaybacks");
            }
            return "";
        }
        catch (Exception ex)
        {
            return ex.Message.Contains("Forbidden", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("403")
                ? "YouTube no da ingresos de este canal: no está en el Programa de Partners (sin monetizar) o falta el permiso de ingresos."
                : "Ingresos: " + ex.Message;
        }
    }

    // ===================================================================== Desgloses de un periodo

    /// <summary>
    /// Mejores vídeos, fuentes de tráfico, países y dispositivos de un canal entre dos fechas.
    /// Cada desglose va por separado: si uno falla, los demás se enseñan igual.
    /// </summary>
    public virtual async Task<DesglosesCanal> FuncionDesglosesAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda, bool bMonetizado)
    {
        var desgloses = new DesglosesCanal();
        var lstAvisos = new List<string>();
        string[] arrMetricas = { "views", "estimatedMinutesWatched", "subscribersGained" };

        // ---- Vídeos con más visualizaciones ----
        try
        {
            desgloses.lstVideos = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "video", arrMetricas, 15);
            if (bMonetizado && desgloses.lstVideos.Count > 0)
            {
                // Ingresos de esos mismos vídeos (llamada aparte: necesita el permiso de ingresos)
                try
                {
                    string strFiltro = "video==" + string.Join(",", desgloses.lstVideos.Select(v => v.strClave));
                    var lstDinero = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "video", new[] { "estimatedRevenue" }, 50, strMoneda, strFiltro, "-estimatedRevenue");
                    foreach (var v in desgloses.lstVideos)
                        v.dIngresos = lstDinero.FirstOrDefault(d => d.strClave == v.strClave)?.dIngresos ?? 0;
                }
                catch { /* sin ingresos por vídeo: se enseñan sólo las visualizaciones */ }
            }
            await FuncionPonerTitulosAsync(strToken, desgloses.lstVideos);
        }
        catch (Exception ex) { lstAvisos.Add("Vídeos: " + ex.Message); }

        // ---- Fuentes de tráfico ----
        try
        {
            desgloses.lstTrafico = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "insightTrafficSourceType", arrMetricas.Take(2).ToArray(), 25);
            foreach (var f in desgloses.lstTrafico) f.strNombre = FuncionNombreTrafico(f.strClave);
        }
        catch (Exception ex) { lstAvisos.Add("Tráfico: " + ex.Message); }

        // ---- Países ----
        try
        {
            desgloses.lstPaises = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "country", arrMetricas, 15);
            foreach (var f in desgloses.lstPaises) f.strNombre = FuncionNombrePais(f.strClave);
        }
        catch (Exception ex) { lstAvisos.Add("Países: " + ex.Message); }

        // ---- Dispositivos ----
        try
        {
            desgloses.lstDispositivos = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "deviceType", arrMetricas.Take(2).ToArray(), 10);
            foreach (var f in desgloses.lstDispositivos) f.strNombre = FuncionNombreDispositivo(f.strClave);
        }
        catch (Exception ex) { lstAvisos.Add("Dispositivos: " + ex.Message); }

        desgloses.strAviso = string.Join(" · ", lstAvisos);
        return desgloses;
    }

    /// <summary>Un informe de Analytics agrupado por una dimensión (vídeo, país...), ordenado por visualizaciones.</summary>
    private static async Task<List<FilaDesglose>> FuncionDesgloseAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string strDimension,
        string[] arrMetricas, int iMaximo, string strMoneda = "", string strFiltro = "", string strOrden = "-views")
    {
        string strUrl = "https://youtubeanalytics.googleapis.com/v2/reports" +
                        "?ids=channel==MINE" +
                        $"&startDate={dtDesde:yyyy-MM-dd}&endDate={dtHasta:yyyy-MM-dd}" +
                        $"&metrics={string.Join(",", arrMetricas)}" +
                        $"&dimensions={strDimension}&sort={strOrden}&maxResults={iMaximo}" +
                        (strFiltro != "" ? "&filters=" + Uri.EscapeDataString(strFiltro) : "") +
                        (strMoneda != "" ? $"&currency={strMoneda}" : "");
        var json = await FuncionGetAsync(strUrl, strToken);

        var lstColumnas = (json["columnHeaders"] as JsonArray ?? new JsonArray()).Select(c => c?["name"]?.ToString() ?? "").ToList();
        var lst = new List<FilaDesglose>();
        foreach (var fila in json["rows"] as JsonArray ?? new JsonArray())
        {
            if (fila is not JsonArray arrFila) continue;
            var f = new FilaDesglose();
            for (int i = 0; i < lstColumnas.Count && i < arrFila.Count; i++)
            {
                string strValor = arrFila[i]?.ToString() ?? "";
                double d = double.TryParse(strValor, NumberStyles.Any, CultureInfo.InvariantCulture, out double x) ? x : 0;
                switch (lstColumnas[i])
                {
                    case "views": f.iVisualizaciones = (long)d; break;
                    case "estimatedMinutesWatched": f.dMinutosVistos = d; break;
                    case "subscribersGained": f.iSuscriptoresGanados = (long)d; break;
                    case "estimatedRevenue": f.dIngresos = d; break;
                    default: if (lstColumnas[i] == strDimension) f.strClave = f.strNombre = strValor; break;
                }
            }
            lst.Add(f);
        }
        return lst;
    }

    /// <summary>Pone título y miniatura a las filas de vídeos (videos.list, hasta 50 de golpe).</summary>
    private async Task FuncionPonerTitulosAsync(string strToken, List<FilaDesglose> lstVideos)
    {
        if (lstVideos.Count == 0) return;
        var lstDatos = await FuncionEstadisticasVideosAsync(strToken, lstVideos.Select(v => v.strClave));
        foreach (var v in lstVideos)
            if (lstDatos.FirstOrDefault(d => d.VideoId == v.strClave) is VideoReciente datos)
            {
                v.strNombre = datos.Titulo;
                v.strMiniatura = datos.Miniatura;
            }
    }

    private static string FuncionNombreTrafico(string strClave) => strClave switch
    {
        "YT_SEARCH" => "Búsqueda de YouTube",
        "RELATED_VIDEO" => "Vídeos sugeridos",
        "SUBSCRIBER" => "Funciones de navegación (inicio, suscripciones)",
        "SHORTS" => "Feed de Shorts",
        "EXT_URL" => "Webs y apps externas",
        "NO_LINK_OTHER" => "Directo o desconocido",
        "PLAYLIST" => "Listas de reproducción",
        "YT_CHANNEL" => "Páginas de canal",
        "YT_OTHER_PAGE" => "Otras páginas de YouTube",
        "NOTIFICATION" => "Notificaciones",
        "END_SCREEN" => "Pantallas finales",
        "ANNOTATION" => "Tarjetas y anotaciones",
        "ADVERTISING" => "Publicidad de YouTube",
        "CAMPAIGN_CARD" => "Campañas",
        "HASHTAGS" => "Páginas de hashtags",
        "SOUND_PAGE" => "Páginas de sonido (Shorts)",
        "VIDEO_REMIXES" => "Remixes de vídeos",
        "LIVE_REDIRECT" => "Redirecciones de directos",
        "PRODUCT_PAGE" => "Páginas de producto",
        "SHORTS_CONTENT_LINKS" => "Enlaces en Shorts",
        "IMMERSIVE_LIVE" => "Directos inmersivos",
        _ => strClave
    };

    private static string FuncionNombrePais(string strCodigo)
    {
        try { return new RegionInfo(strCodigo).DisplayName; } catch { return strCodigo; }
    }

    private static string FuncionNombreDispositivo(string strClave) => strClave switch
    {
        "MOBILE" => "Móvil",
        "DESKTOP" => "Ordenador",
        "TABLET" => "Tablet",
        "TV" => "Televisión",
        "GAME_CONSOLE" => "Consola",
        _ => "Otros"
    };

    // ===================================================================== Contadores públicos (en directo)

    /// <summary>Visualizaciones totales y suscriptores de varios canales en una sola llamada (1 unidad de cuota).</summary>
    public virtual async Task<Dictionary<string, (long iVistas, long iSuscriptores, long iVideos)>> FuncionEstadisticasCanalesAsync(string strToken, IEnumerable<string> lstCanalIds)
    {
        var dic = new Dictionary<string, (long, long, long)>();
        foreach (var lote in lstCanalIds.Chunk(50))
        {
            var json = await FuncionGetAsync("https://www.googleapis.com/youtube/v3/channels?part=statistics&maxResults=50&id=" + string.Join(",", lote), strToken);
            foreach (var nodo in json["items"] as JsonArray ?? new JsonArray())
                if (nodo?["id"]?.ToString() is string strId)
                    dic[strId] = (FuncionLargo(nodo["statistics"]?["viewCount"]), FuncionLargo(nodo["statistics"]?["subscriberCount"]), FuncionLargo(nodo["statistics"]?["videoCount"]));
        }
        return dic;
    }

    /// <summary>Últimos vídeos subidos de un canal (lista «uploads» = UU + id del canal sin «UC»).</summary>
    public virtual async Task<List<string>> FuncionUltimosVideosAsync(string strToken, string strCanalId, int iCuantos)
    {
        string strLista = strCanalId.StartsWith("UC") ? "UU" + strCanalId[2..] : strCanalId;
        var json = await FuncionGetAsync($"https://www.googleapis.com/youtube/v3/playlistItems?part=contentDetails&maxResults={iCuantos}&playlistId={strLista}", strToken);
        return (json["items"] as JsonArray ?? new JsonArray())
            .Select(n => n?["contentDetails"]?["videoId"]?.ToString() ?? "").Where(s => s != "").ToList();
    }

    /// <summary>Título, miniatura, fecha y contadores de varios vídeos (videos.list, 1 unidad por cada 50).</summary>
    public virtual async Task<List<VideoReciente>> FuncionEstadisticasVideosAsync(string strToken, IEnumerable<string> lstVideoIds)
    {
        var lst = new List<VideoReciente>();
        foreach (var lote in lstVideoIds.Distinct().Chunk(50))
        {
            var json = await FuncionGetAsync("https://www.googleapis.com/youtube/v3/videos?part=snippet,statistics&maxResults=50&id=" + string.Join(",", lote), strToken);
            foreach (var nodo in json["items"] as JsonArray ?? new JsonArray())
            {
                if (nodo == null) continue;
                DateTime.TryParse(nodo["snippet"]?["publishedAt"]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out DateTime dtPublicado);
                lst.Add(new VideoReciente
                {
                    VideoId = nodo["id"]?.ToString() ?? "",
                    CanalId = nodo["snippet"]?["channelId"]?.ToString() ?? "",
                    Titulo = nodo["snippet"]?["title"]?.ToString() ?? "",
                    Miniatura = nodo["snippet"]?["thumbnails"]?["default"]?["url"]?.ToString() ?? "",
                    dtPublicado = dtPublicado.ToLocalTime(),
                    iVistas = FuncionLargo(nodo["statistics"]?["viewCount"]),
                    iMeGusta = FuncionLargo(nodo["statistics"]?["likeCount"]),
                    iComentarios = FuncionLargo(nodo["statistics"]?["commentCount"])
                });
            }
        }
        return lst;
    }

    // ===================================================================== Todos los vídeos de un canal

    /// <summary>
    /// Todos los vídeos subidos por un canal: recorre la lista «uploads» de 50 en 50 y luego pide
    /// título, miniatura, duración y contadores (1 unidad de cuota por cada 50 en cada paso).
    /// </summary>
    public virtual async Task<List<VideoCompleto>> FuncionTodosLosVideosAsync(string strToken, string strCanalId)
    {
        string strLista = strCanalId.StartsWith("UC") ? "UU" + strCanalId[2..] : strCanalId;
        var lstIds = new List<string>();
        string strPagina = "";
        do
        {
            var json = await FuncionGetAsync("https://www.googleapis.com/youtube/v3/playlistItems?part=contentDetails&maxResults=50" +
                                             $"&playlistId={strLista}" + (strPagina != "" ? "&pageToken=" + strPagina : ""), strToken);
            lstIds.AddRange((json["items"] as JsonArray ?? new JsonArray()).Select(n => n?["contentDetails"]?["videoId"]?.ToString() ?? "").Where(x => x != ""));
            strPagina = json["nextPageToken"]?.ToString() ?? "";
        } while (strPagina != "" && lstIds.Count < 20000);

        var lst = new List<VideoCompleto>();
        foreach (var lote in lstIds.Distinct().Chunk(50))
        {
            var json = await FuncionGetAsync("https://www.googleapis.com/youtube/v3/videos?part=snippet,statistics,contentDetails,status&maxResults=50&id=" + string.Join(",", lote), strToken);
            foreach (var nodo in json["items"] as JsonArray ?? new JsonArray())
            {
                if (nodo == null) continue;
                DateTime.TryParse(nodo["snippet"]?["publishedAt"]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out DateTime dtPublicado);
                var miniaturas = nodo["snippet"]?["thumbnails"];
                int iSegundos = 0;
                try { iSegundos = (int)System.Xml.XmlConvert.ToTimeSpan(nodo["contentDetails"]?["duration"]?.ToString() ?? "PT0S").TotalSeconds; } catch { }
                lst.Add(new VideoCompleto
                {
                    VideoId = nodo["id"]?.ToString() ?? "",
                    CanalId = strCanalId,
                    Titulo = nodo["snippet"]?["title"]?.ToString() ?? "",
                    Miniatura = (miniaturas?["medium"] ?? miniaturas?["high"] ?? miniaturas?["default"])?["url"]?.ToString() ?? "",
                    dtPublicado = dtPublicado.ToLocalTime(),
                    iDuracionSegundos = iSegundos,
                    strPrivacidad = nodo["status"]?["privacyStatus"]?.ToString() ?? "public",
                    iVistas = FuncionLargo(nodo["statistics"]?["viewCount"]),
                    iMeGusta = FuncionLargo(nodo["statistics"]?["likeCount"]),
                    iComentarios = FuncionLargo(nodo["statistics"]?["commentCount"])
                });
            }
        }
        return lst;
    }

    /// <summary>
    /// Analytics por vídeo en un periodo. YouTube sólo devuelve los 200 primeros por cada orden,
    /// así que se piden los 200 con más visitas y, si está monetizado, los 200 que más ganan.
    /// </summary>
    public virtual async Task<Dictionary<string, AnaliticaVideo>> FuncionAnaliticaVideosAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda, bool bMonetizado)
    {
        var dic = new Dictionary<string, AnaliticaVideo>();
        var lstAudiencia = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "video", new[] { "views", "estimatedMinutesWatched", "subscribersGained" }, 200);
        foreach (var f in lstAudiencia)
            dic[f.strClave] = new AnaliticaVideo { iVisualizaciones = f.iVisualizaciones, dMinutosVistos = f.dMinutosVistos, iSuscriptoresGanados = f.iSuscriptoresGanados };

        if (!bMonetizado) return dic;
        try
        {
            var lstDinero = await FuncionDesgloseAsync(strToken, dtDesde, dtHasta, "video", new[] { "estimatedRevenue", "views" }, 200, strMoneda, "", "-estimatedRevenue");
            foreach (var f in lstDinero)
            {
                if (!dic.TryGetValue(f.strClave, out var a)) dic[f.strClave] = a = new AnaliticaVideo { iVisualizaciones = f.iVisualizaciones };
                a.dIngresos = f.dIngresos;
            }
            // Los que están en la lista de visitas pero no en la de dinero ganaron menos que el último de esa lista
            foreach (var a in dic.Values) a.dIngresos ??= lstDinero.Count < 200 ? 0 : null;
        }
        catch { /* sin permiso de ingresos: sólo audiencia */ }
        return dic;
    }

    // ------------------------------------------------------------------ Ayudas

    /// <summary>Una llamada a youtubeAnalytics.reports.query agrupada por día.</summary>
    private static async Task<JsonNode> FuncionInformeAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string[] arrMetricas, string strMoneda)
    {
        string strUrl = "https://youtubeanalytics.googleapis.com/v2/reports" +
                        "?ids=channel==MINE" +
                        $"&startDate={dtDesde:yyyy-MM-dd}&endDate={dtHasta:yyyy-MM-dd}" +
                        $"&metrics={string.Join(",", arrMetricas)}" +
                        "&dimensions=day&sort=day" +
                        (strMoneda != "" ? $"&currency={strMoneda}" : "");
        return await FuncionGetAsync(strUrl, strToken);
    }

    /// <summary>Convierte la respuesta (columnHeaders + rows) en (día, {métrica: valor}).</summary>
    private static IEnumerable<(DateTime, Dictionary<string, double>)> FuncionFilas(JsonNode json)
    {
        var lstColumnas = (json["columnHeaders"] as JsonArray ?? new JsonArray()).Select(c => c?["name"]?.ToString() ?? "").ToList();
        foreach (var fila in json["rows"] as JsonArray ?? new JsonArray())
        {
            if (fila is not JsonArray arrFila) continue;
            var dicValores = new Dictionary<string, double>();
            DateTime dtDia = DateTime.MinValue;
            for (int i = 0; i < lstColumnas.Count && i < arrFila.Count; i++)
            {
                if (lstColumnas[i] == "day") DateTime.TryParse(arrFila[i]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out dtDia);
                else dicValores[lstColumnas[i]] = double.TryParse(arrFila[i]?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double d) ? d : 0;
            }
            if (dtDia != DateTime.MinValue) yield return (dtDia, dicValores);
        }
    }

    private static DiaCanal FuncionDia(SortedDictionary<DateTime, DiaCanal> dicDias, DateTime dtDia)
    {
        if (!dicDias.TryGetValue(dtDia, out var dia)) dicDias[dtDia] = dia = new DiaCanal { dtDia = dtDia };
        return dia;
    }

    /// <summary>GET con el token; si Google responde con error, lanza su mensaje (sin el token).</summary>
    private static async Task<JsonNode> FuncionGetAsync(string strUrl, string strToken)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Get, strUrl);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", strToken);
        using var respuesta = await http.SendAsync(peticion);
        string strCuerpo = await respuesta.Content.ReadAsStringAsync();
        JsonNode? json = null;
        try { json = JsonNode.Parse(strCuerpo); } catch { }
        if (!respuesta.IsSuccessStatusCode)
        {
            string strMensaje = json?["error"]?["message"]?.ToString() ?? strCuerpo;
            throw new Exception($"{(int)respuesta.StatusCode} {respuesta.StatusCode}: {strMensaje}");
        }
        return json ?? new JsonObject();
    }

    private static long FuncionLargo(JsonNode? nodo) =>
        long.TryParse(nodo?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out long l) ? l : 0;
}

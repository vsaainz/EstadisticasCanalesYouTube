using System.Text.Json;

namespace YouTubeIngresos.Servicios;

/// <summary>
/// Datos INVENTADOS de la demo. Todo sale de un único sitio: las visitas de cada vídeo en cada día.
/// Las del canal, los meses, los ingresos, los desgloses y el directo son sumas de eso, y por eso
/// las cifras cuadran de una página a otra. Los nombres de canal y los vídeos no existen.
/// </summary>
public class DatosDemo
{
    /// <summary>Cómo se comporta un canal inventado.</summary>
    public record CanalDemo(string CanalId, string Titulo, string Url, string Cuenta, DateTime dtCreado, DateTime dtMonetizado,
        double dDiasEntreVideos, double dShorts, long iVistas28, double dRpm, double dRpmShort, double dSubsPorMil, double dPierde,
        double dMeGusta, double dComentarios, double dCompartidos, string[] arrPlantillas, string[] arrTemas,
        (string strClave, string strNombre, double dPeso, double dRetencion)[] arrTrafico, (string strPais, double dPeso)[] arrPaises, (string strNombre, double dPeso, double dRetencion)[] arrDispositivos);

    /// <summary>Un vídeo inventado con sus visitas día a día desde que se publicó.</summary>
    private class VideoDemo
    {
        public string VideoId = "", CanalId = "", Titulo = "", strPrivacidad = "public";
        public DateTime dtPublicado;
        public int iDuracion;
        public double dRpm, dMinutosPorVista;
        public double[] arrVistas = Array.Empty<double>();
    }

    /// <summary>Canal que hace como si Google hubiera caducado su acceso (--DemoEstado=reconectar).</summary>
    public string strCanalCaducado = "";

    public readonly List<CanalDemo> lstCanales = new()
    {
        new("UCdemo-cuneta", "Kilómetro Cuneta", "@kilometrocuneta", "rutas@example.com", new(2019, 3, 9), new(2020, 2, 1), 8.6, 0.12, 912_000, 3.35, 0.11, 2.6, 0.21,
            0.043, 0.0042, 0.0061,
            new[] { "De {0} al mar en bici, sin prisa", "Duermo en la furgoneta en {0}", "{0} por la vía verde: ¿merece la pena?", "Tres días por {0} con 60 euros", "Me pierdo en {0} y acaba bien",
                    "La cuesta más dura de {0}", "{0} en invierno: lo que nadie cuenta", "Ruta fácil por {0} para empezar", "Pinchazo en {0} a 40 km de todo", "Amanece en {0}", "Pregunto en el bar de {0} por dónde seguir", "{0} con lluvia y sin plan B" },
            new[] { "Soria", "la Alpujarra", "Sanabria", "el Maestrazgo", "Babia", "la Ribeira Sacra", "Cazorla", "las Hurdes", "Tierra de Campos", "Albarracín", "la Vera", "Urbasa", "el Bierzo", "Gredos",
                    "la Garrotxa", "Doñana", "Ordesa", "los Ancares", "el Jerte", "Cabo de Gata", "la Mancha", "Las Merindades", "Somiedo", "la Sierra Norte", "el Priorat", "Guadarrama", "Matarraña", "Valdeón", "la Axarquía", "Liébana", "el Rincón de Ademuz", "Oñati", "la Serranía de Ronda", "Sayago" },
            new[] { ("RELATED_VIDEO", "Vídeos sugeridos", 34, 1.1), ("SUBSCRIBER", "Funciones de navegación (inicio, suscripciones)", 27, 1.15), ("YT_SEARCH", "Búsqueda de YouTube", 19, 0.95), ("SHORTS", "Feed de Shorts", 7, 0.1),
                    ("EXT_URL", "Webs y apps externas", 5, 0.7), ("PLAYLIST", "Listas de reproducción", 3.4, 1.2), ("YT_CHANNEL", "Páginas de canal", 2.3, 0.9), ("NOTIFICATION", "Notificaciones", 1.4, 1.1), ("END_SCREEN", "Pantallas finales", 0.9, 1) },
            new[] { ("ES", 58d), ("MX", 11), ("AR", 7), ("CO", 5), ("CL", 4), ("PE", 2.6), ("FR", 2), ("US", 1.9), ("PT", 1.5), ("DE", 1.1), ("IT", 0.9), ("UY", 0.7) },
            new[] { ("TV", 38d, 1.35), ("MOBILE", 41, 0.75), ("DESKTOP", 14, 1), ("TABLET", 6, 1.05), ("GAME_CONSOLE", 1, 1.1) }),

        new("UCdemo-migas", "Migas y Candil", "@migasycandil", "cocina@example.com", new(2021, 5, 2), new(2022, 3, 1), 7.4, 0.22, 438_000, 2.15, 0.09, 3.1, 0.17,
            0.051, 0.0066, 0.0125,
            new[] { "{0} como las hacía mi abuela", "El truco para que salgan bien: {0}", "{0} con cuatro ingredientes", "{0} para 12 sin volverse loco", "Pruebo tres recetas de {0} y gana una",
                    "{0} en olla vieja, a fuego lento", "Mi versión rápida: {0}", "¿Se pueden congelar? {0}", "{0} para el domingo", "El error que arruina esta receta: {0}", "Aprovecho las sobras: {0}", "Receta de feria: {0}" },
            new[] { "migas del pastor", "torrijas de vino", "gachas manchegas", "patatas a la importancia", "croquetas de cocido", "rosquillas de anís", "judías con perdiz", "sopas de ajo", "pestiños de miel", "lentejas viudas",
                    "manitas en salsa", "empanadillas de atún", "buñuelos de calabaza", "alcachofas con jamón", "albóndigas en caldo", "flores fritas", "berenjenas rellenas", "tortas de aceite", "natillas caseras", "habas tiernas", "pisto con huevo", "cardo con almendras", "arroz con costra", "leche frita", "boquerones en vinagre", "potaje de vigilia", "magdalenas de pueblo", "calabacines rebozados" },
            new[] { ("YT_SEARCH", "Búsqueda de YouTube", 41, 1.05), ("RELATED_VIDEO", "Vídeos sugeridos", 22, 1.1), ("SUBSCRIBER", "Funciones de navegación (inicio, suscripciones)", 15, 1.15), ("SHORTS", "Feed de Shorts", 11, 0.12),
                    ("EXT_URL", "Webs y apps externas", 6, 0.8), ("PLAYLIST", "Listas de reproducción", 3, 1.2), ("YT_CHANNEL", "Páginas de canal", 1.4, 0.9), ("NOTIFICATION", "Notificaciones", 0.6, 1) },
            new[] { ("ES", 71d), ("MX", 7), ("AR", 5), ("US", 3.4), ("CO", 2.8), ("CL", 2.2), ("FR", 1.5), ("PE", 1.3), ("DE", 1), ("CH", 0.6), ("VE", 0.6) },
            new[] { ("MOBILE", 57d, 0.9), ("TABLET", 17, 1.2), ("TV", 16, 1.3), ("DESKTOP", 10, 1) }),

        new("UCdemo-tuerca", "Tuerca Menuda", "@tuercamenuda", "taller@example.com", new(2023, 2, 11), new(2023, 11, 1), 3.6, 0.9, 2_310_000, 2.4, 0.085, 1.5, 0.28,
            0.062, 0.0021, 0.0052,
            new[] { "Arreglado en 40 segundos: {0}", "No tires {0}, hay arreglo", "{0} con una goma y un tornillo", "El fallo tonto de {0}", "Un minuto con {0}", "{0} por menos de 2 euros", "Abro {0} y mira qué había",
                    "Lo que nunca debes hacer con {0}", "Me traen {0} y esto pasa", "{0}: tres cosas que mirar antes de comprar otro", "La pieza que siempre falla en {0}", "Truco de taller para {0}" },
            new[] { "el grifo que gotea", "la persiana atascada", "un paraguas roto", "la lámpara que parpadea", "un cajón que no cierra", "la bisagra suelta", "una silla coja", "el mando de la tele", "la cremallera rebelde", "un enchufe flojo",
                    "la batidora muerta", "el tirador del armario", "una maleta sin rueda", "la cisterna que no para", "un reloj de pared", "la plancha que gotea", "el timbre mudo", "una linterna vieja", "la tostadora", "el ventilador que vibra",
                    "un pomo que baila", "la aspiradora sin fuerza", "el cable pelado", "una cerradura dura", "un taburete flojo", "la cafetera atascada", "una caja de música", "el secador sin aire", "la mesa que baila", "un candado oxidado", "el espejo del baño", "una bici sin frenos", "la radio del abuelo", "un patinete parado" },
            new[] { ("SHORTS", "Feed de Shorts", 83, 0.98), ("YT_SEARCH", "Búsqueda de YouTube", 6.5, 1.6), ("SUBSCRIBER", "Funciones de navegación (inicio, suscripciones)", 4.3, 1.3), ("YT_CHANNEL", "Páginas de canal", 3.1, 1), ("RELATED_VIDEO", "Vídeos sugeridos", 1.8, 1.9),
                    ("EXT_URL", "Webs y apps externas", 0.9, 0.9), ("SOUND_PAGE", "Páginas de sonido (Shorts)", 0.4, 0.8) },
            new[] { ("MX", 29d), ("ES", 22), ("CO", 11), ("AR", 10), ("PE", 7), ("CL", 5), ("EC", 4), ("US", 3), ("VE", 2.4), ("GT", 1.6), ("BO", 1.3), ("DO", 1) },
            new[] { ("MOBILE", 91d, 0.97), ("TV", 4, 1.5), ("TABLET", 3, 1.1), ("DESKTOP", 2, 1.3) })
    };

    private readonly Dictionary<string, List<VideoDemo>> dicVideos = new();
    private readonly double[] arrReparto = FuncionRepartoDelDia();

    public DatosDemo()
    {
        int iSemilla = 7;
        foreach (var c in lstCanales) dicVideos[c.CanalId] = FuncionInventarVideos(c, new Random(iSemilla++));
    }

    // ===================================================================== Inventar

    private static List<VideoDemo> FuncionInventarVideos(CanalDemo c, Random azar)
    {
        var lst = new List<VideoDemo>();
        var setTitulos = new HashSet<string>();
        DateTime dtFinal = DateTime.Today.AddDays(3);   // unos días de margen por si la demo se queda abierta
        int iNumero = 0;
        for (DateTime dt = c.dtCreado.AddHours(18); dt < DateTime.Now.AddHours(-7); dt = dt.AddDays(c.dDiasEntreVideos * (0.6 + azar.NextDouble() * 0.8)))
        {
            iNumero++;
            bool bShort = azar.NextDouble() < c.dShorts;
            string strTitulo;
            int iIntentos = 0;
            do
            {
                strTitulo = string.Format(c.arrPlantillas[azar.Next(c.arrPlantillas.Length)], c.arrTemas[azar.Next(c.arrTemas.Length)]);
                strTitulo = strTitulo.Replace(" de el ", " del ").Replace(" a el ", " al ");
                if (iIntentos++ > 30) strTitulo += $" (parte {azar.Next(2, 9)})";
            } while (!setTitulos.Add(strTitulo));
            strTitulo = char.ToUpper(strTitulo[0]) + strTitulo[1..];

            var v = new VideoDemo
            {
                VideoId = $"{c.CanalId[7..]}-{iNumero:0000}", CanalId = c.CanalId, Titulo = strTitulo,
                dtPublicado = dt.Date.AddHours(azar.Next(12, 20)).AddMinutes(azar.Next(0, 4) * 15),
                iDuracion = bShort ? azar.Next(19, 58) : azar.Next(290, 1480),
                strPrivacidad = azar.NextDouble() switch { < 0.012 => "private", < 0.03 => "unlisted", _ => "public" }
            };
            if (v.dtPublicado > DateTime.Now.AddHours(-6)) v.dtPublicado = dt.Date.AddHours(dt.Date == DateTime.Today ? 0 : 18);
            v.dMinutosPorVista = bShort ? v.iDuracion / 60.0 * 0.82 : v.iDuracion / 60.0 * (0.34 + azar.NextDouble() * 0.16);
            v.dRpm = (bShort ? c.dRpmShort : c.dRpm) * (0.7 + azar.NextDouble() * 0.6);

            // Éxito del vídeo: la mayoría normales, unos pocos muy por encima
            double dExito = Math.Exp(FuncionNormal(azar) * 0.85) * (bShort ? 1.6 : 1) * (v.strPrivacidad == "public" ? 1 : v.strPrivacidad == "unlisted" ? 0.02 : 0);
            double dPerenne = Math.Exp(FuncionNormal(azar) * 1.1);
            double dEdadCanal = (dt - c.dtCreado).TotalDays / 365.0;
            double dCrecimiento = 0.12 + 1 - Math.Exp(-dEdadCanal / 2.2);
            int iDias = (dtFinal - v.dtPublicado.Date).Days + 1;
            v.arrVistas = new double[Math.Max(1, iDias)];
            for (int i = 0; i < v.arrVistas.Length; i++)
            {
                DateTime dtDia = v.dtPublicado.Date.AddDays(i);
                double dCurva = 0.30 * Math.Exp(-i / 3.0) + 0.09 * Math.Exp(-i / 24.0) + 0.0042 * dPerenne * Math.Exp(-i / 520.0);
                double dSemana = dtDia.DayOfWeek switch { DayOfWeek.Saturday => 1.17, DayOfWeek.Sunday => 1.26, DayOfWeek.Monday => 0.92, DayOfWeek.Tuesday => 0.88, _ => 0.96 };
                double dVerano = c.CanalId.EndsWith("migas") ? (dtDia.Month is 7 or 8 ? 0.7 : dtDia.Month is 12 or 4 ? 1.35 : 1) : (dtDia.Month is 6 or 7 or 8 ? 1.25 : 1);
                v.arrVistas[i] = dExito * dCrecimiento * dCurva * dSemana * dVerano * (0.85 + azar.NextDouble() * 0.3);
            }
            v.arrVistas[0] *= Math.Max(0.15, (24 - v.dtPublicado.Hour) / 24.0);
            lst.Add(v);
        }

        // Ajusta la escala para que los últimos 28 días den las visitas previstas
        double dSuma = lst.Sum(v => Enumerable.Range(0, 28).Sum(i => FuncionValor(v, DateTime.Today.AddDays(-i))));
        double dEscala = c.iVistas28 / dSuma;
        foreach (var v in lst) for (int i = 0; i < v.arrVistas.Length; i++) v.arrVistas[i] = Math.Round(v.arrVistas[i] * dEscala);
        return lst;
    }

    private static double FuncionNormal(Random azar) => Math.Sqrt(-2 * Math.Log(1 - azar.NextDouble())) * Math.Cos(2 * Math.PI * azar.NextDouble());

    /// <summary>Parte del día (0..1) que ya ha pasado, en visitas, en cada minuto: poca gente de madrugada, mucha por la noche.</summary>
    private static double[] FuncionRepartoDelDia()
    {
        double[] arrHoras = { 3.2, 2, 1.2, 0.8, 0.7, 0.9, 1.6, 2.6, 3.4, 3.7, 3.9, 4.2, 4.6, 5.2, 5.8, 5.4, 4.9, 5, 5.5, 6.2, 7, 7.6, 7.1, 5.2 };
        var azar = new Random(99);
        var arr = new double[1441];
        for (int i = 0; i < 1440; i++)
        {
            double dSiguiente = arrHoras[(i / 60 + 1) % 24], dEntre = i % 60 / 60.0;
            arr[i + 1] = arr[i] + (arrHoras[i / 60] * (1 - dEntre) + dSiguiente * dEntre) * (0.62 + azar.NextDouble() * 0.76);
        }
        for (int i = 0; i <= 1440; i++) arr[i] /= arr[1440];
        return arr;
    }

    // ===================================================================== Preguntas

    private static double FuncionValor(VideoDemo v, DateTime dtDia)
    {
        int i = (dtDia.Date - v.dtPublicado.Date).Days;
        return i >= 0 && i < v.arrVistas.Length ? v.arrVistas[i] : 0;
    }

    /// <summary>Visitas que enseña Analytics: los últimos días aún no están cerrados, como en la realidad.</summary>
    private static long FuncionVistasAnalitica(VideoDemo v, DateTime dtDia)
    {
        double dCerrado = (DateTime.Today - dtDia.Date).Days switch { <= 0 => 0.12, 1 => 0.48, 2 => 0.86, _ => 1 };
        return (long)Math.Round(FuncionValor(v, dtDia) * dCerrado);
    }

    private static double FuncionCambio(string strMoneda) => strMoneda switch { "USD" => 1.1, "GBP" => 0.85, "MXN" => 20, _ => 1 };

    /// <summary>Lo que gana un vídeo un día: el anuncio se paga mejor a final de año y peor en enero.</summary>
    private static double FuncionIngresosDia(CanalDemo c, VideoDemo v, DateTime dtDia, string strMoneda)
    {
        if (dtDia < c.dtMonetizado) return 0;
        double dTemporada = dtDia.Month switch { 1 => 0.72, 2 => 0.8, 3 => 0.92, 10 => 1.1, 11 => 1.3, 12 => 1.36, _ => 1 };
        return FuncionVistasAnalitica(v, dtDia) / 1000.0 * v.dRpm * dTemporada * FuncionCambio(strMoneda);
    }

    private CanalDemo FuncionCanal(string strId) => lstCanales.First(c => c.CanalId == strId);

    /// <summary>Contador público de un vídeo en un momento (sube minuto a minuto a lo largo del día).</summary>
    private long FuncionContador(VideoDemo v, DateTime dtHora)
    {
        if (dtHora < v.dtPublicado) return 0;
        int iDias = (dtHora.Date - v.dtPublicado.Date).Days;
        double dTotal = 0;
        for (int i = 0; i < Math.Min(iDias, v.arrVistas.Length); i++) dTotal += v.arrVistas[i];
        return (long)(dTotal + FuncionValor(v, dtHora) * arrReparto[(int)dtHora.TimeOfDay.TotalMinutes]);
    }

    private long FuncionSuscriptores(CanalDemo c, DateTime dtHora)
    {
        double d = dicVideos[c.CanalId].Sum(v => (double)FuncionContador(v, dtHora)) / 1000 * c.dSubsPorMil * (1 - c.dPierde);
        if (d < 1000) return (long)d;
        double dUnidad = Math.Pow(10, Math.Floor(Math.Log10(d)) - 2);   // YouTube redondea a 3 cifras
        return (long)(Math.Floor(d / dUnidad) * dUnidad);
    }

    public CanalConectado FuncionCanalPublico(string strId)
    {
        var c = FuncionCanal(strId);
        return new CanalConectado
        {
            CanalId = c.CanalId, Titulo = c.Titulo, UrlPersonalizada = c.Url, CuentaGoogle = c.Cuenta, Miniatura = "demo/avatar/" + c.CanalId, dtCreado = c.dtCreado,
            iSuscriptores = FuncionSuscriptores(c, DateTime.Now), iVisualizacionesTotales = dicVideos[strId].Sum(v => FuncionContador(v, DateTime.Now)),
            iVideos = dicVideos[strId].Count(v => v.strPrivacidad == "public")
        };
    }

    public List<DiaCanal> FuncionDias(string strId, DateTime dtDesde, DateTime dtHasta, string strMoneda)
    {
        var c = FuncionCanal(strId);
        var lst = new List<DiaCanal>();
        for (DateTime dt = dtDesde.Date < c.dtCreado ? c.dtCreado : dtDesde.Date; dt <= dtHasta.Date; dt = dt.AddDays(1))
        {
            long iVistas = 0;
            double dMinutos = 0, dIngresos = 0;
            foreach (var v in dicVideos[strId])
            {
                if (v.dtPublicado.Date > dt) break;
                long i = FuncionVistasAnalitica(v, dt);
                iVistas += i;
                dMinutos += i * v.dMinutosPorVista;
                dIngresos += FuncionIngresosDia(c, v, dt, strMoneda);
            }
            double dGanados = iVistas / 1000.0 * c.dSubsPorMil;
            long iMonetizadas = dIngresos > 0 ? (long)(iVistas * (c.dShorts > 0.5 ? 0.11 : 0.47)) : 0;
            double dAnuncios = dIngresos * 0.89, dBrutos = dAnuncios / 0.55;
            lst.Add(new DiaCanal
            {
                dtDia = dt, iVisualizaciones = iVistas, dMinutosVistos = Math.Round(dMinutos),
                iSuscriptoresGanados = (long)Math.Round(dGanados), iSuscriptoresPerdidos = (long)Math.Round(dGanados * c.dPierde),
                iMeGusta = (long)(iVistas * c.dMeGusta), iComentarios = (long)(iVistas * c.dComentarios), iCompartidos = (long)(iVistas * c.dCompartidos),
                dIngresos = dIngresos, dIngresosAnuncios = dAnuncios, dIngresosPremium = dIngresos - dAnuncios, dIngresosBrutos = dBrutos,
                iReproduccionesMonetizadas = iMonetizadas, dCpm = iMonetizadas > 0 ? dBrutos / iMonetizadas * 1000 : 0
            });
        }
        return lst;
    }

    public List<VideoCompleto> FuncionVideos(string strId)
    {
        var c = FuncionCanal(strId);
        return dicVideos[strId].Select(v =>
        {
            long iVistas = FuncionContador(v, DateTime.Now);
            return new VideoCompleto
            {
                VideoId = v.VideoId, CanalId = strId, Titulo = v.Titulo, Miniatura = "demo/miniatura/" + v.VideoId, dtPublicado = v.dtPublicado, iDuracionSegundos = v.iDuracion,
                strPrivacidad = v.strPrivacidad, iVistas = iVistas, iMeGusta = (long)(iVistas * c.dMeGusta), iComentarios = (long)(iVistas * c.dComentarios)
            };
        }).ToList();
    }

    public Dictionary<string, AnaliticaVideo> FuncionAnaliticaVideos(string strId, DateTime dtDesde, DateTime dtHasta, string strMoneda)
    {
        var lst = FuncionFilasVideos(strId, dtDesde, dtHasta, strMoneda);
        var dic = lst.OrderByDescending(f => f.iVisualizaciones).Take(200).Concat(lst.OrderByDescending(f => f.dIngresos).Take(200)).DistinctBy(f => f.strClave)
            .ToDictionary(f => f.strClave, f => new AnaliticaVideo { iVisualizaciones = f.iVisualizaciones, dMinutosVistos = f.dMinutosVistos, iSuscriptoresGanados = f.iSuscriptoresGanados, dIngresos = f.dIngresos });
        return dic;
    }

    private List<FilaDesglose> FuncionFilasVideos(string strId, DateTime dtDesde, DateTime dtHasta, string strMoneda)
    {
        var c = FuncionCanal(strId);
        var lst = new List<FilaDesglose>();
        foreach (var v in dicVideos[strId])
        {
            var f = new FilaDesglose { strClave = v.VideoId, strNombre = v.Titulo, strMiniatura = "demo/miniatura/" + v.VideoId };
            for (DateTime dt = v.dtPublicado.Date > dtDesde ? v.dtPublicado.Date : dtDesde; dt <= dtHasta; dt = dt.AddDays(1))
            {
                f.iVisualizaciones += FuncionVistasAnalitica(v, dt);
                f.dIngresos += FuncionIngresosDia(c, v, dt, strMoneda);
            }
            f.dMinutosVistos = Math.Round(f.iVisualizaciones * v.dMinutosPorVista);
            f.iSuscriptoresGanados = (long)Math.Round(f.iVisualizaciones / 1000.0 * c.dSubsPorMil);
            if (f.iVisualizaciones > 0) lst.Add(f);
        }
        return lst;
    }

    public DesglosesCanal FuncionDesgloses(string strId, DateTime dtDesde, DateTime dtHasta, string strMoneda)
    {
        var c = FuncionCanal(strId);
        var lstDias = FuncionDias(strId, dtDesde, dtHasta, strMoneda);
        long iVistas = lstDias.Sum(d => d.iVisualizaciones), iSubs = lstDias.Sum(d => d.iSuscriptoresGanados);
        double dMinutos = lstDias.Sum(d => d.dMinutosVistos);

        // Reparte el total del periodo según el peso de cada fila (la suma sigue siendo el total)
        List<FilaDesglose> Repartir(IEnumerable<(string strClave, string strNombre, double dPeso, double dRetencion)> filas, double dTotalPesos)
        {
            var arr = filas.ToArray();
            double dRetenciones = arr.Sum(f => f.dPeso * f.dRetencion) / arr.Sum(f => f.dPeso);
            return arr.Select(f => new FilaDesglose
            {
                strClave = f.strClave, strNombre = f.strNombre, iVisualizaciones = (long)Math.Round(iVistas * f.dPeso / dTotalPesos),
                dMinutosVistos = dMinutos * f.dPeso / dTotalPesos * f.dRetencion / dRetenciones, iSuscriptoresGanados = (long)Math.Round(iSubs * f.dPeso / dTotalPesos)
            }).Where(f => f.iVisualizaciones > 0).OrderByDescending(f => f.iVisualizaciones).ToList();
        }

        return new DesglosesCanal
        {
            lstVideos = FuncionFilasVideos(strId, dtDesde, dtHasta, strMoneda).OrderByDescending(f => f.iVisualizaciones).Take(15).ToList(),
            lstTrafico = Repartir(c.arrTrafico, c.arrTrafico.Sum(f => f.dPeso)),
            lstPaises = Repartir(c.arrPaises.Select(p => (p.strPais, new System.Globalization.RegionInfo(p.strPais).DisplayName, p.dPeso, 1.0)), 100),
            lstDispositivos = Repartir(c.arrDispositivos.Select(d => (d.strNombre, d.strNombre switch { "MOBILE" => "Móvil", "DESKTOP" => "Ordenador", "TABLET" => "Tablet", "TV" => "Televisión", _ => "Consola" }, d.dPeso, d.dRetencion)), c.arrDispositivos.Sum(f => f.dPeso))
        };
    }

    // ===================================================================== En directo

    private IEnumerable<VideoDemo> Ultimos(string strId, int iCuantos) => dicVideos[strId].Where(v => v.strPrivacidad == "public" && v.dtPublicado <= DateTime.Now).OrderByDescending(v => v.dtPublicado).Take(iCuantos);

    public List<VideoCompleto> FuncionUltimos(string strId, int iCuantos) => Ultimos(strId, iCuantos).Select(v => new VideoCompleto { VideoId = v.VideoId }).ToList();

    public List<VideoReciente> FuncionRecientes(IEnumerable<string> lstIds, DateTime dtHora)
    {
        var set = lstIds.ToHashSet();
        return lstCanales.SelectMany(c => dicVideos[c.CanalId].Where(v => set.Contains(v.VideoId)).Select(v =>
        {
            long iVistas = FuncionContador(v, dtHora);
            return new VideoReciente { VideoId = v.VideoId, CanalId = c.CanalId, Titulo = v.Titulo, Miniatura = "demo/miniatura/" + v.VideoId, dtPublicado = v.dtPublicado,
                iVistas = iVistas, iMeGusta = (long)(iVistas * c.dMeGusta), iComentarios = (long)(iVistas * c.dComentarios) };
        })).ToList();
    }

    /// <summary>Escribe tres días de lecturas (como si la app hubiera estado abierta) en la carpeta temporal.</summary>
    public void FuncionEscribirDirecto(string strRuta)
    {
        var lstVideos = lstCanales.SelectMany(c => Ultimos(c.CanalId, 10)).ToList();
        var lstFotos = new List<Instantanea>();
        DateTime dtAhora = DateTime.Now;
        // Minuto a minuto las dos últimas horas; cada 10 minutos lo anterior
        for (DateTime dt = dtAhora.AddHours(-71); dt < dtAhora; dt = dt.AddMinutes(dt > dtAhora.AddHours(-2) ? 1 : 10))
        {
            var foto = new Instantanea { dtHora = dt };
            foreach (var c in lstCanales)
            {
                foto.dicVistasCanal[c.CanalId] = dicVideos[c.CanalId].Sum(v => FuncionContador(v, dt));
                foto.dicSuscriptores[c.CanalId] = FuncionSuscriptores(c, dt);
            }
            foreach (var v in lstVideos.Where(v => v.dtPublicado <= dt)) foto.dicVistasVideo[v.VideoId] = FuncionContador(v, dt);
            lstFotos.Add(foto);
        }
        // Mismo formato que guarda EnDirectoService en Datos\directo.json
        File.WriteAllText(strRuta, JsonSerializer.Serialize(new
        {
            lstFotos,
            lstVideos = FuncionRecientes(lstVideos.Select(v => v.VideoId), dtAhora),
            dicCanalDeVideo = lstVideos.ToDictionary(v => v.VideoId, v => v.CanalId)
        }));
    }
}

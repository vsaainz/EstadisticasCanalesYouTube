namespace YouTubeIngresos.Servicios;

// =====================================================================================
//  Modelos de datos de la aplicación. Se guardan en JSON dentro de Configuracion\ y Datos\
// =====================================================================================

/// <summary>Credenciales del cliente OAuth de Google Cloud (Configuracion\claves.json).</summary>
public class ClavesGoogle
{
    /// <summary>ID de cliente OAuth (termina en .apps.googleusercontent.com). No es secreto.</summary>
    public string ClientId { get; set; } = "";

    /// <summary>Secreto del cliente, cifrado con DataProtection (sólo se puede leer en este PC y con este usuario).</summary>
    public string ClientSecretCifrado { get; set; } = "";

    /// <summary>Moneda en la que se piden los ingresos a YouTube Analytics (ISO 4217: EUR, USD...).</summary>
    public string Moneda { get; set; } = "EUR";
}

/// <summary>Un canal de YouTube autorizado (Configuracion\canales.json). Cada canal = una autorización de Google.</summary>
public class CanalConectado
{
    public string CanalId { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Miniatura { get; set; } = "";
    public string UrlPersonalizada { get; set; } = "";

    /// <summary>Correo de la cuenta de Google con la que se autorizó (para saber de qué cuenta es).</summary>
    public string CuentaGoogle { get; set; } = "";

    /// <summary>Refresh token de Google cifrado con DataProtection. Con él se piden tokens de acceso sin volver a hacer login.</summary>
    public string RefreshTokenCifrado { get; set; } = "";

    public DateTime dtConectadoEn { get; set; } = DateTime.Now;

    /// <summary>Fecha de creación del canal en YouTube (de ahí parte el histórico).</summary>
    public DateTime? dtCreado { get; set; }

    // Estadísticas públicas (YouTube Data API), se refrescan con cada actualización
    public long iSuscriptores { get; set; }
    public long iVisualizacionesTotales { get; set; }
    public long iVideos { get; set; }
}

/// <summary>Un día de YouTube Analytics para un canal.</summary>
public class DiaCanal
{
    public DateTime dtDia { get; set; }

    // ---- Audiencia (todos los canales) ----
    public long iVisualizaciones { get; set; }
    public double dMinutosVistos { get; set; }
    public long iSuscriptoresGanados { get; set; }
    public long iSuscriptoresPerdidos { get; set; }
    public long iMeGusta { get; set; }
    public long iComentarios { get; set; }
    public long iCompartidos { get; set; }

    // ---- Dinero (sólo canales del Programa de Partners) ----
    /// <summary>Ingresos estimados netos para el creador (lo que YouTube te paga).</summary>
    public double dIngresos { get; set; }
    /// <summary>Parte de los ingresos que viene de anuncios.</summary>
    public double dIngresosAnuncios { get; set; }
    /// <summary>Parte que viene de YouTube Premium.</summary>
    public double dIngresosPremium { get; set; }
    /// <summary>Ingresos brutos (lo que pagan los anunciantes, antes del reparto con YouTube).</summary>
    public double dIngresosBrutos { get; set; }
    /// <summary>CPM basado en reproducciones: lo que pagan los anunciantes por cada 1.000 reproducciones con anuncio.</summary>
    public double dCpm { get; set; }
    public long iReproduccionesMonetizadas { get; set; }

    public long iSuscriptoresNetos => iSuscriptoresGanados - iSuscriptoresPerdidos;
    public double dHorasVistas => dMinutosVistos / 60.0;
}

/// <summary>Datos de Analytics de un canal (Datos\analiticas.json).</summary>
public class AnaliticaCanal
{
    public string CanalId { get; set; } = "";
    public DateTime dtActualizado { get; set; }
    public string strMoneda { get; set; } = "EUR";

    /// <summary>true si YouTube devuelve ingresos (canal monetizado y permiso concedido).</summary>
    public bool bMonetizado { get; set; }

    /// <summary>Último aviso al leer los datos (permiso que falta, canal sin monetizar, error de Google...).</summary>
    public string strAviso { get; set; } = "";

    /// <summary>Primer día descargado. Si ya llega a la creación del canal, en las siguientes
    /// actualizaciones sólo se piden los últimos días (mucho más rápido).</summary>
    public DateTime? dtDesdeHistorico { get; set; }

    public List<DiaCanal> lstDias { get; set; } = new();
}

/// <summary>Totales de un periodo (calculados a partir de los días). Sirven igual para un canal que para la suma de todos.</summary>
public class ResumenPeriodo
{
    public double dIngresos { get; set; }
    public double dIngresosBrutos { get; set; }
    public long iVisualizaciones { get; set; }
    public double dHorasVistas { get; set; }
    public long iSuscriptoresNetos { get; set; }
    public long iReproduccionesMonetizadas { get; set; }
    public long iSuscriptoresGanados { get; set; }
    public long iSuscriptoresPerdidos { get; set; }
    public long iMeGusta { get; set; }
    public long iComentarios { get; set; }
    public long iCompartidos { get; set; }

    /// <summary>Duración media de cada visualización, en segundos (minutos vistos / visualizaciones).</summary>
    public double dSegundosMedios { get; set; }

    /// <summary>RPM: lo que te queda a ti por cada 1.000 visualizaciones (ingresos / visualizaciones × 1.000).</summary>
    public double dRpm => iVisualizaciones > 0 ? dIngresos / iVisualizaciones * 1000 : 0;

    /// <summary>CPM medio ponderado por reproducciones monetizadas.</summary>
    public double dCpm { get; set; }
}

/// <summary>Una fila de un desglose (vídeo, fuente de tráfico, país o dispositivo) en un periodo.</summary>
public class FilaDesglose
{
    /// <summary>Clave que da YouTube (id del vídeo, código de país, tipo de tráfico...).</summary>
    public string strClave { get; set; } = "";
    /// <summary>Nombre para enseñar (título del vídeo, nombre del país...).</summary>
    public string strNombre { get; set; } = "";
    public string strMiniatura { get; set; } = "";
    public long iVisualizaciones { get; set; }
    public double dMinutosVistos { get; set; }
    public double dIngresos { get; set; }
    public long iSuscriptoresGanados { get; set; }
}

/// <summary>Desgloses de un canal para un periodo (se piden a YouTube al abrir el canal y se guardan 1 hora en memoria).</summary>
public class DesglosesCanal
{
    public DateTime dtLeido { get; set; } = DateTime.Now;
    public List<FilaDesglose> lstVideos { get; set; } = new();
    public List<FilaDesglose> lstTrafico { get; set; } = new();
    public List<FilaDesglose> lstPaises { get; set; } = new();
    public List<FilaDesglose> lstDispositivos { get; set; } = new();
    public string strAviso { get; set; } = "";
}

/// <summary>Foto de los contadores públicos en un momento (para calcular las visitas «en directo»).</summary>
public class Instantanea
{
    public DateTime dtHora { get; set; }
    /// <summary>CanalId → visualizaciones totales del canal.</summary>
    public Dictionary<string, long> dicVistasCanal { get; set; } = new();
    /// <summary>CanalId → suscriptores (YouTube los redondea a 3 cifras a partir de 1.000).</summary>
    public Dictionary<string, long> dicSuscriptores { get; set; } = new();
    /// <summary>VideoId → visualizaciones del vídeo (sólo los vídeos recientes que se vigilan).</summary>
    public Dictionary<string, long> dicVistasVideo { get; set; } = new();
}

/// <summary>Vídeo reciente que se vigila en directo.</summary>
public class VideoReciente
{
    public string VideoId { get; set; } = "";
    public string CanalId { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Miniatura { get; set; } = "";
    public DateTime dtPublicado { get; set; }
    public long iVistas { get; set; }
    public long iMeGusta { get; set; }
    public long iComentarios { get; set; }
}

/// <summary>Un vídeo del canal con sus contadores públicos (de siempre) y, si se han leído, los de Analytics del periodo elegido.</summary>
public class VideoCompleto
{
    public string VideoId { get; set; } = "";
    public string CanalId { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Miniatura { get; set; } = "";
    public DateTime dtPublicado { get; set; }
    public int iDuracionSegundos { get; set; }
    /// <summary>"public", "unlisted" o "private".</summary>
    public string strPrivacidad { get; set; } = "public";
    public long iVistas { get; set; }
    public long iMeGusta { get; set; }
    public long iComentarios { get; set; }

    /// <summary>Short según duración: hasta 60 s siempre; hasta 3 min desde que YouTube los alargó (15/10/2024).</summary>
    public bool bShort => iDuracionSegundos > 0 && (iDuracionSegundos <= 60 || (iDuracionSegundos <= 180 && dtPublicado >= new DateTime(2024, 10, 15)));
}

/// <summary>Lista de vídeos de un canal guardada en disco (se relee cada pocas horas).</summary>
public class VideosCanal
{
    public string CanalId { get; set; } = "";
    public DateTime dtLeido { get; set; }
    public List<VideoCompleto> lstVideos { get; set; } = new();
    public string strAviso { get; set; } = "";
}

/// <summary>Analytics de un vídeo en un periodo (sólo los 200 con más visitas y los 200 con más ingresos: límite de YouTube).</summary>
public class AnaliticaVideo
{
    public long iVisualizaciones { get; set; }
    public double dMinutosVistos { get; set; }
    public long iSuscriptoresGanados { get; set; }
    public double? dIngresos { get; set; }
}

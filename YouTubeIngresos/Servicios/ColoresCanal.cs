namespace YouTubeIngresos.Servicios;

/// <summary>
/// El color de cada canal, siempre el mismo en toda la web (butacas, barras, listas).
/// Depende de la antigüedad del canal en YouTube, no de su puesto ni de cuándo se conectó: ni al subir o bajar
/// ni al reconectarlo cambia de color.
/// Los colores están en panel.css (--canal-1 … --canal-6); del séptimo en adelante va en gris con su nombre.
/// </summary>
public static class ColoresCanal
{
    public const int iMaximo = 6;

    /// <summary>Del canal más antiguo al más nuevo: el orden de los colores, de las barras y de la leyenda.</summary>
    public static List<CanalConectado> FuncionOrdenar(IEnumerable<CanalConectado> lstCanales) =>
        lstCanales.OrderBy(c => c.dtCreado ?? DateTime.MaxValue).ThenBy(c => c.CanalId, StringComparer.Ordinal).ToList();

    public static string FuncionColor(IEnumerable<CanalConectado> lstCanales, string strCanalId)
    {
        int i = FuncionOrdenar(lstCanales).FindIndex(c => c.CanalId == strCanalId);
        return i is >= 0 and < iMaximo ? $"var(--canal-{i + 1})" : "var(--canal-resto)";
    }
}

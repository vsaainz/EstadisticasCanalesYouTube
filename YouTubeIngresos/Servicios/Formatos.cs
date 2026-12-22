using System.Globalization;

namespace YouTubeIngresos.Servicios;

/// <summary>Formatos de números y dinero en español (1.234,56 €).</summary>
public static class Formatos
{
    private static readonly CultureInfo culturaEs = new("es-ES");

    /// <summary>Importe con 2 decimales y el símbolo de la moneda (€ para EUR, $ para USD, el código para el resto).</summary>
    public static string FuncionDinero(double dImporte, string strMoneda)
    {
        string strSimbolo = strMoneda switch { "EUR" => "€", "USD" => "$", "GBP" => "£", _ => strMoneda };
        return dImporte.ToString("N2", culturaEs) + " " + strSimbolo;
    }
}

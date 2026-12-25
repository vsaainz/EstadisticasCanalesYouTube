using System.Globalization;
using System.Text;

namespace YouTubeIngresos.Servicios;

/// <summary>Miniaturas y avatares de la demo dibujados en SVG por código (cada vídeo sale siempre igual).</summary>
public static class DibujosDemo
{
    private static string F(double d) => d.ToString("0.#", CultureInfo.InvariantCulture);
    private static string Hsl(double h, double s, double l) => $"hsl({F((h % 360 + 360) % 360)} {F(s)}% {F(l)}%)";
    private static int FuncionSemilla(string str) => str.Aggregate(17, (i, c) => unchecked(i * 31 + c)) & 0x7fffffff;

    public static string FuncionMiniatura(string strId)
    {
        var azar = new Random(FuncionSemilla(strId));
        for (int i = 0; i < 4; i++) azar.Next();
        string strDibujo = strId.StartsWith("cuneta") ? Carretera(azar) : strId.StartsWith("migas") ? Plato(azar) : Taller(azar);
        return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 320 180'>{strDibujo}</svg>";
    }

    public static string FuncionAvatar(string strId) => "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 80 80'>" + (strId switch
    {
        "UCdemo-cuneta" => "<rect width='80' height='80' fill='#F6C48A'/><circle cx='56' cy='25' r='10' fill='#FFF3DC'/><path d='M0 46 24 28 44 44 62 34 80 46V80H0Z' fill='#7C4A2B'/><path d='M34 80 42 46h4l14 34Z' fill='#33241C'/><path d='m43.5 76 .7-9h2l1.3 9Zm1-15 .4-7h1l.8 7Z' fill='#FFF3DC'/>",
        "UCdemo-migas" => "<rect width='80' height='80' fill='#123E44'/><circle cx='40' cy='30' r='22' fill='#1D5A60'/><path d='M40 12c9 11 10 17 6 22-3 4-9 4-12 0-4-5-2-10 6-22Z' fill='#FFC65C'/><path d='M40 23c4 5 4 8 2 10s-4 1-5-1c-1-3 0-5 3-9Z' fill='#FFF4D6'/><rect x='34' y='38' width='12' height='18' rx='2' fill='#F3E6D0'/><path d='M20 56h40l-5 10H25Z' fill='#E9B872'/>",
        _ => "<rect width='80' height='80' fill='#B9C2F2'/><path d='M40 12 64 26v28L40 68 16 54V26Z' fill='#2F3A8F'/><circle cx='40' cy='40' r='13' fill='#B9C2F2'/><path d='M40 12 64 26 40 40 16 26Z' fill='#fff' opacity='.14'/>"
    }) + "</svg>";

    /// <summary>Paisaje con montes, sol y una carretera.</summary>
    private static string Carretera(Random azar)
    {
        double dTono = new[] { 25, 200, 340, 45, 175, 265 }[azar.Next(6)] + azar.Next(-8, 9);
        double dLuz = azar.Next(3) == 0 ? 26 : 74;                      // de noche o de día
        double dSol = 40 + azar.Next(240), dFuga = 90 + azar.Next(140);
        var sb = new StringBuilder($"<rect width='320' height='180' fill='{Hsl(dTono, 62, dLuz)}'/><circle cx='{F(dSol)}' cy='{40 + azar.Next(35)}' r='{14 + azar.Next(14)}' fill='{Hsl(dTono + 20, 90, 90)}'/>");
        for (int i = 0; i < 3; i++)
        {
            double dBase = 84 + i * 17;
            sb.Append($"<path d='M0 180V{F(dBase + azar.Next(-14, 15))}");
            for (int x = 40; x <= 320; x += 40) sb.Append($"L{x} {F(dBase + azar.Next(-22, 13) + i * 4)}");
            sb.Append($"V180Z' fill='{Hsl(dTono + 150 - i * 12, 26 + i * 5, dLuz * (0.72 - i * 0.17))}'/>");
        }
        sb.Append($"<path d='M{F(dFuga - 4)} 126h8L{F(dFuga + 130)} 180H{F(dFuga - 70)}Z' fill='#2B2A2E'/><path d='M{F(dFuga)} 132l2 0 6 12h-5Zm6 22h7l14 26h-13Z' fill='#F7EBD0'/>");
        return sb.ToString();
    }

    /// <summary>Mesa vista desde arriba con un plato lleno.</summary>
    private static string Plato(Random azar)
    {
        double dTono = new[] { 12, 32, 95, 185, 350, 48 }[azar.Next(6)], dX = 120 + azar.Next(80);
        var sb = new StringBuilder($"<rect width='320' height='180' fill='{Hsl(dTono + 170, 28, 34 + azar.Next(40))}'/>");
        for (int x = 0; x < 320; x += 46) sb.Append($"<path d='M{x} 0v180' stroke='#000' stroke-opacity='.08' stroke-width='16'/>");
        sb.Append($"<circle cx='{F(dX)}' cy='92' r='78' fill='#000' opacity='.16'/><circle cx='{F(dX)}' cy='88' r='76' fill='#F6F1E8'/><circle cx='{F(dX)}' cy='88' r='58' fill='{Hsl(dTono, 58, 46)}'/>");
        for (int i = 0; i < 22; i++)
        {
            double dAngulo = azar.NextDouble() * Math.PI * 2, dRadio = Math.Sqrt(azar.NextDouble()) * 48;
            sb.Append($"<ellipse cx='{F(dX + Math.Cos(dAngulo) * dRadio)}' cy='{F(88 + Math.Sin(dAngulo) * dRadio)}' rx='{5 + azar.Next(8)}' ry='{4 + azar.Next(6)}' transform='rotate({azar.Next(180)} {F(dX + Math.Cos(dAngulo) * dRadio)} {F(88 + Math.Sin(dAngulo) * dRadio)})' fill='{Hsl(dTono + azar.Next(-25, 45), 66, 34 + azar.Next(38))}'/>");
        }
        sb.Append($"<g fill='#D8D4CC'><rect x='{F(dX + 98)}' y='30' width='7' height='120' rx='3.5'/><ellipse cx='{F(dX + 101.5)}' cy='40' rx='11' ry='17'/></g>");
        return sb.ToString();
    }

    /// <summary>Banco de trabajo con una pieza grande y tornillos.</summary>
    private static string Taller(Random azar)
    {
        double dTono = azar.Next(360), dX = 95 + azar.Next(130);
        var sb = new StringBuilder($"<rect width='320' height='180' fill='{Hsl(dTono, 54, 58)}'/><path d='M0 128H320V180H0Z' fill='{Hsl(dTono, 40, 26)}'/>");
        string strPieza = Hsl(dTono + 180, 22, 92), strSombra = Hsl(dTono + 180, 20, 24);
        switch (azar.Next(4))
        {
            case 0: // tuerca
                sb.Append($"<path transform='translate({F(dX)} 88) rotate({azar.Next(60)})' d='M0-62 54-31V31L0 62-54 31V-31Z' fill='{strPieza}'/><circle cx='{F(dX)}' cy='88' r='29' fill='{strSombra}'/>"); break;
            case 1: // llave
                sb.Append($"<g transform='translate({F(dX)} 90) rotate({-50 + azar.Next(100)})'><rect x='-13' y='-52' width='26' height='120' rx='12' fill='{strPieza}'/><circle cy='-52' r='34' fill='{strPieza}'/><path d='M-13-90h26v40l-13 9-13-9Z' fill='{Hsl(dTono, 54, 58)}'/></g>"); break;
            case 2: // bombilla
                sb.Append($"<circle cx='{F(dX)}' cy='70' r='46' fill='#FFE79A'/><path d='M{F(dX - 20)} 108h40v28q-20 14-40 0Z' fill='{strSombra}'/><path d='M{F(dX - 14)} 80l8-18 6 18 6-18 8 18' fill='none' stroke='{strSombra}' stroke-width='4'/>"); break;
            default: // tornillo
                sb.Append($"<g transform='translate({F(dX)} 82) rotate({-30 + azar.Next(60)})'><path d='M-40-58h80v20q-40 16-80 0Z' fill='{strPieza}'/><path d='M-14-34h28V52L0 74-14 52Z' fill='{strPieza}'/><path d='M-18-14 18-24M-18 6 18-4M-18 26 18 16M-18 46 18 36' stroke='{strSombra}' stroke-width='6'/></g>"); break;
        }
        for (int i = 0; i < 5; i++) sb.Append($"<circle cx='{azar.Next(320)}' cy='{140 + azar.Next(34)}' r='{3 + azar.Next(4)}' fill='{strPieza}' opacity='.7'/>");
        return sb.ToString();
    }
}

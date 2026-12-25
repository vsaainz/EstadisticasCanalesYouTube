using System.Text.Json;
using Microsoft.Extensions.FileProviders;

namespace YouTubeIngresos.Servicios;

// =====================================================================================
//  MODO DEMO (dotnet run -- --demo, o "Demo": true en la configuración)
//
//  Enseña la app con tres canales INVENTADOS. Los servicios y los cálculos son los de verdad;
//  sólo se cambian tres piezas:
//    - la carpeta de trabajo → una temporal que se borra al cerrar (no toca Configuracion\ ni Datos\)
//    - GoogleAuthService     → da un «token» de mentira, sin internet
//    - YouTubeApiService     → contesta con los datos de DatosDemo.cs, sin internet
//
//  Para ver los estados raros: --DemoEstado=vacio | nuevo | reconectar | lento
// =====================================================================================
public static class ModoDemo
{
    /// <summary>Sustituye los servicios por los de la demo (se llama después de registrar los normales).</summary>
    public static void FuncionRegistrar(IServiceCollection servicios)
    {
        servicios.AddSingleton<DatosDemo>();
        servicios.AddSingleton<EntornoDemo>();
        servicios.AddSingleton<GoogleAuthService, GoogleAuthDemo>();
        servicios.AddSingleton<YouTubeApiService, YouTubeApiDemo>();
        // Mismas clases de siempre, pero con la carpeta temporal
        servicios.AddSingleton(sp => ActivatorUtilities.CreateInstance<AlmacenService>(sp, (IWebHostEnvironment)sp.GetRequiredService<EntornoDemo>()));
        servicios.AddSingleton(sp => ActivatorUtilities.CreateInstance<IngresosService>(sp, (IWebHostEnvironment)sp.GetRequiredService<EntornoDemo>()));
        servicios.AddSingleton(sp => ActivatorUtilities.CreateInstance<VideosService>(sp, (IWebHostEnvironment)sp.GetRequiredService<EntornoDemo>()));
        servicios.AddSingleton(sp => ActivatorUtilities.CreateInstance<EnDirectoService>(sp, (IWebHostEnvironment)sp.GetRequiredService<EntornoDemo>()));
    }

    /// <summary>Crea los canales inventados, tres días de lecturas «en directo» y las direcciones de las miniaturas.</summary>
    public static void FuncionPreparar(WebApplication app)
    {
        var entorno = app.Services.GetRequiredService<EntornoDemo>();
        var datos = app.Services.GetRequiredService<DatosDemo>();
        string strEstado = app.Configuration["DemoEstado"] ?? "";

        // Dibujos hechos por código (ninguna imagen es de nadie)
        app.MapGet("/demo/miniatura/{strId}", (string strId) => Results.Content(DibujosDemo.FuncionMiniatura(strId), "image/svg+xml"));
        app.MapGet("/demo/avatar/{strId}", (string strId) => Results.Content(DibujosDemo.FuncionAvatar(strId), "image/svg+xml"));
        app.Lifetime.ApplicationStopped.Register(entorno.FuncionBorrar);

        Console.WriteLine();
        Console.WriteLine("  MODO DEMO: canales y cifras inventados. No se conecta con Google ni toca tus datos.");
        Console.WriteLine();

        if (strEstado == "nuevo") return;                       // primera vez: sin acceso a Google configurado

        // La historia del directo tiene que estar escrita antes de crear EnDirectoService
        if (strEstado != "vacio") datos.FuncionEscribirDirecto(Path.Combine(entorno.ContentRootPath, "Datos", "directo.json"));

        var almacen = app.Services.GetRequiredService<AlmacenService>();
        almacen.FuncionGuardarClaves("demo", "demo", "EUR");
        if (strEstado == "vacio") return;                       // acceso configurado pero ningún canal

        foreach (var canal in datos.lstCanales) almacen.FuncionGuardarCanal(datos.FuncionCanalPublico(canal.CanalId), "demo");
        var ingresos = app.Services.GetRequiredService<IngresosService>();
        if (strEstado == "lento") return;                       // se deja que lo lea al abrir el panel
        ingresos.FuncionActualizarAsync().GetAwaiter().GetResult();

        if (strEstado == "reconectar")
        {
            datos.strCanalCaducado = datos.lstCanales[1].CanalId;
            ingresos.FuncionActualizarAsync().GetAwaiter().GetResult();
        }
    }
}

/// <summary>El entorno normal con otra carpeta raíz: una temporal, propia de esta ejecución.</summary>
public class EntornoDemo : IWebHostEnvironment
{
    public EntornoDemo(IWebHostEnvironment entorno)
    {
        // Restos de demos que se cerraron de golpe
        foreach (string strVieja in Directory.GetDirectories(Path.GetTempPath(), "Sainziviwer-demo-*"))
            if (Directory.GetLastWriteTime(strVieja) < DateTime.Now.AddDays(-1)) try { Directory.Delete(strVieja, recursive: true); } catch { }

        ContentRootPath = Path.Combine(Path.GetTempPath(), $"Sainziviwer-demo-{Environment.ProcessId}");
        Directory.CreateDirectory(Path.Combine(ContentRootPath, "Datos"));
        ContentRootFileProvider = new NullFileProvider();
        WebRootPath = entorno.WebRootPath;
        WebRootFileProvider = entorno.WebRootFileProvider;
        ApplicationName = entorno.ApplicationName;
        EnvironmentName = entorno.EnvironmentName;
    }

    public string ContentRootPath { get; set; }
    public IFileProvider ContentRootFileProvider { get; set; }
    public string WebRootPath { get; set; }
    public IFileProvider WebRootFileProvider { get; set; }
    public string ApplicationName { get; set; }
    public string EnvironmentName { get; set; }

    public void FuncionBorrar() { try { Directory.Delete(ContentRootPath, recursive: true); } catch { } }
}

/// <summary>Login de mentira: el «token» es el id del canal y el botón de Google sólo explica que es una demo.</summary>
public class GoogleAuthDemo(AlmacenService almacen, IConfiguration configuracion, DatosDemo datos) : GoogleAuthService(almacen, configuracion)
{
    public override string FuncionUrlLogin() =>
        "/cuentas?aviso=" + Uri.EscapeDataString("Esto es la demo: aquí no se conecta con Google. Arranca la app sin --demo para añadir tus canales.");

    public override Task<string> FuncionTokenAccesoAsync(CanalConectado canal) =>
        canal.CanalId == datos.strCanalCaducado
            ? throw new Exception("Google: invalid_grant Token has been expired or revoked. (el acceso se revocó o caducó: vuelve a conectar el canal; en modo «Prueba» Google lo caduca a los 7 días)")
            : Task.FromResult(canal.CanalId);
}

/// <summary>Contesta a las mismas preguntas que las APIs de YouTube con los datos inventados. No usa internet.</summary>
public class YouTubeApiDemo(DatosDemo datos, IConfiguration configuracion) : YouTubeApiService
{
    // Con --DemoEstado=lento cada respuesta tarda, para ver las pantallas de carga
    private readonly int iEspera = configuracion["DemoEstado"] == "lento" ? 9000 : 0;

    public override async Task<CanalConectado?> FuncionMiCanalAsync(string strToken)
    {
        await Task.Delay(iEspera);
        return datos.FuncionCanalPublico(strToken);
    }

    public override async Task<AnaliticaCanal> FuncionAnaliticaAsync(string strCanalId, string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda)
    {
        await Task.Delay(iEspera);
        return new AnaliticaCanal
        {
            CanalId = strCanalId, dtActualizado = DateTime.Now, strMoneda = strMoneda, bMonetizado = true, dtDesdeHistorico = dtDesde,
            lstDias = datos.FuncionDias(strCanalId, dtDesde, dtHasta, strMoneda)
        };
    }

    public override async Task<DesglosesCanal> FuncionDesglosesAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda, bool bMonetizado)
    {
        await Task.Delay(iEspera);
        return datos.FuncionDesgloses(strToken, dtDesde, dtHasta, strMoneda);
    }

    public override Task<Dictionary<string, (long iVistas, long iSuscriptores, long iVideos)>> FuncionEstadisticasCanalesAsync(string strToken, IEnumerable<string> lstCanalIds) =>
        Task.FromResult(lstCanalIds.Select(datos.FuncionCanalPublico).ToDictionary(c => c.CanalId, c => (c.iVisualizacionesTotales, c.iSuscriptores, c.iVideos)));

    public override Task<List<string>> FuncionUltimosVideosAsync(string strToken, string strCanalId, int iCuantos) =>
        Task.FromResult(datos.FuncionUltimos(strCanalId, iCuantos).Select(v => v.VideoId).ToList());

    public override Task<List<VideoReciente>> FuncionEstadisticasVideosAsync(string strToken, IEnumerable<string> lstVideoIds) =>
        Task.FromResult(datos.FuncionRecientes(lstVideoIds, DateTime.Now));

    public override async Task<List<VideoCompleto>> FuncionTodosLosVideosAsync(string strToken, string strCanalId)
    {
        await Task.Delay(iEspera);
        return datos.FuncionVideos(strCanalId);
    }

    public override async Task<Dictionary<string, AnaliticaVideo>> FuncionAnaliticaVideosAsync(string strToken, DateTime dtDesde, DateTime dtHasta, string strMoneda, bool bMonetizado)
    {
        await Task.Delay(iEspera);
        return datos.FuncionAnaliticaVideos(strToken, dtDesde, dtHasta, strMoneda);
    }
}

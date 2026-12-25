using Microsoft.AspNetCore.DataProtection;
using YouTubeIngresos.Components;
using YouTubeIngresos.Servicios;

// =====================================================================================
//  YouTubeIngresos · panel local de ingresos de todos los canales de YouTube
//  Abrir: http://localhost:5090
// =====================================================================================

// Fechas y números en español (meses «diciembre», 1.234,56)
// Tildes bien en la ventana negra del .exe
Console.OutputEncoding = System.Text.Encoding.UTF8;
var culturaEs = new System.Globalization.CultureInfo("es-ES");
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culturaEs;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culturaEs;

// En Visual Studio / dotnet run (Development) se trabaja desde la carpeta del proyecto.
// Como ejecutable (Sainziviwer.exe) todo cuelga de la carpeta del .exe, se abra como se abra.
// Modo demo (--demo o "Demo": true): canales inventados, sin tocar Configuracion\ ni Datos\ y sin llamar a Google.
// Se quita de los argumentos porque «--demo» no lleva valor y .NET se comería el argumento siguiente.
bool bDemo = args.Contains("--demo");
args = args.Where(a => a != "--demo").ToArray();

bool bDesarrollo = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development";
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = bDesarrollo ? null : AppContext.BaseDirectory
});

bDemo = bDemo || builder.Configuration.GetValue("Demo", false);
builder.Configuration["Demo"] = bDemo ? "true" : "false";

// Puerto fijo: Google devuelve el login a http://127.0.0.1:{puerto}/google/callback
// La demo va en otro puerto (5091 o el de --urls) para poder abrirla con la app de verdad en marcha.
if (bDemo) builder.Configuration["YouTubeIngresos:Puerto"] =
    Uri.TryCreate(builder.Configuration["urls"], UriKind.Absolute, out var uriDemo) ? uriDemo.Port.ToString() : "5091";
int iPuerto = builder.Configuration.GetValue("YouTubeIngresos:Puerto", 5090);
string strUrlApp = $"http://localhost:{iPuerto}";
if (string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls(strUrlApp);

// Si ya hay otra copia abierta, en vez de fallar se abre el navegador y se sale
if (!bDesarrollo && FuncionPuertoOcupado(iPuerto))
{
    Console.WriteLine($"Sainziviwer ya está abierta. Abriendo {strUrlApp} ...");
    FuncionAbrirNavegador(strUrlApp);
    return;
}

// ---------- Cifrado de secretos y tokens ----------
// Nombre fijo para poder descifrar aunque la app se ejecute desde otra carpeta.
// Las llaves quedan en el perfil de Windows del usuario (sólo este PC y este usuario pueden descifrar).
// En la demo las llaves son de usar y tirar: no se leen ni se guardan las del usuario.
if (bDemo) builder.Services.AddDataProtection().SetApplicationName("SainziviwerDemo").UseEphemeralDataProtectionProvider();
else builder.Services.AddDataProtection().SetApplicationName("YouTubeIngresos");

// ---------- Interfaz ----------
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// ---------- Servicios (uno para toda la app) ----------
builder.Services.AddSingleton<AlmacenService>();      // claves.json y canales.json
builder.Services.AddSingleton<GoogleAuthService>();   // login con Google y tokens
builder.Services.AddSingleton<YouTubeApiService>();   // llamadas a YouTube Data y Analytics
builder.Services.AddSingleton<IngresosService>();     // caché de datos y cálculos del panel
builder.Services.AddSingleton<VideosService>();       // lista de vídeos de cada canal y sus estadísticas
// Visitas «en directo»: lee los contadores públicos cada minuto en segundo plano
builder.Services.AddSingleton<EnDirectoService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<EnDirectoService>());
// Demo: cambia los servicios de arriba por los de datos inventados (los cálculos son los mismos)
if (bDemo) ModoDemo.FuncionRegistrar(builder.Services);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

app.UseAntiforgery();
app.MapStaticAssets();
if (bDemo) ModoDemo.FuncionPreparar(app);

// ---------- Login con Google ----------
// 1) Botón «Conectar canal» → aquí → Google
app.MapGet("/google/login", (AlmacenService almacen, GoogleAuthService google) =>
    almacen.bClavesListas ? Results.Redirect(google.FuncionUrlLogin()) : Results.Redirect("/cuentas?error=" + Uri.EscapeDataString("Primero guarda el ID y el secreto del cliente.")));

// 2) Google vuelve aquí (por 127.0.0.1, que es lo que admite un cliente de escritorio) con el código
app.MapGet("/google/callback", async (string? code, string? state, string? error,
    AlmacenService almacen, GoogleAuthService google, YouTubeApiService api, IngresosService ingresos, IConfiguration cfg) =>
{
    // Se vuelve siempre a localhost (es donde está abierta la app)
    string strVolver = $"http://localhost:{cfg.GetValue("YouTubeIngresos:Puerto", 5090)}/cuentas";
    if (!string.IsNullOrEmpty(error)) return Results.Redirect($"{strVolver}?error={Uri.EscapeDataString("Google: " + error)}");
    if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state)) return Results.Redirect($"{strVolver}?error=" + Uri.EscapeDataString("Google no devolvió el código."));

    try
    {
        var (strAcceso, strRefresh, strCorreo, strPermisos) = await google.FuncionCanjearCodigoAsync(code, state);

        var canal = await api.FuncionMiCanalAsync(strAcceso);
        if (canal == null)
            return Results.Redirect($"{strVolver}?error=" + Uri.EscapeDataString($"La cuenta {strCorreo} no tiene canal de YouTube. Si es una cuenta de marca, elígela en la pantalla de Google."));

        canal.CuentaGoogle = strCorreo;
        canal.dtConectadoEn = DateTime.Now;
        almacen.FuncionGuardarCanal(canal, strRefresh);
        google.FuncionRecordarToken(canal.CanalId, strAcceso);

        // Lee ya sus datos en segundo plano
        _ = ingresos.FuncionActualizarAsync(canal.CanalId);

        string strAviso = strPermisos.Contains("yt-analytics-monetary") ? "" : "&aviso=" + Uri.EscapeDataString("No se concedió el permiso de ingresos: verás audiencia pero no dinero. Vuelve a conectar y marca todas las casillas.");
        return Results.Redirect($"{strVolver}?ok={Uri.EscapeDataString(canal.Titulo)}{strAviso}");
    }
    catch (Exception ex)
    {
        return Results.Redirect($"{strVolver}?error={Uri.EscapeDataString(ex.Message)}");
    }
});

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// Como ejecutable: aviso en la ventana y navegador abierto en la app
if (!bDesarrollo)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        Console.WriteLine();
        Console.WriteLine("  Sainziviwer está en marcha:  " + strUrlApp);
        Console.WriteLine("  No cierres esta ventana mientras la uses. Para salir, ciérrala.");
        Console.WriteLine();
        FuncionAbrirNavegador(strUrlApp);
    });
}

app.Run();

/// <summary>true si algo escucha ya en el puerto (otra copia de la app).</summary>
static bool FuncionPuertoOcupado(int iPuerto)
{
    try
    {
        var oyente = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, iPuerto);
        oyente.Start();
        oyente.Stop();
        return false;
    }
    catch { return true; }
}

/// <summary>Abre la URL en el navegador predeterminado.</summary>
static void FuncionAbrirNavegador(string strUrl)
{
    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(strUrl) { UseShellExecute = true }); }
    catch { Console.WriteLine("Abre en el navegador: " + strUrl); }
}

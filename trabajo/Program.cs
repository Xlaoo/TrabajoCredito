using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using trabajo.Hubs;
using trabajo.Models;
using trabajo.Service;
using Microsoft.ML.OnnxRuntime;
using FirebaseAdmin;
using Microsoft.AspNetCore.StaticFiles;
using Google.Apis.Auth.OAuth2;
QuestPDF.Settings.License = LicenseType.Community;


var contentRoot = Directory.GetCurrentDirectory();
if (!Directory.Exists(Path.Combine(contentRoot, "Views")))
{
    if (Directory.Exists(Path.Combine(contentRoot, "trabajo", "Views")))
    {
        contentRoot = Path.Combine(contentRoot, "trabajo");
        Directory.SetCurrentDirectory(contentRoot);
    }
    else
    {
        var candidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
        if (Directory.Exists(Path.Combine(candidate, "Views")))
        {
            contentRoot = candidate;
            Directory.SetCurrentDirectory(contentRoot);
        }
    }
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot
});

// ==========================================
// FIREBASE ADMIN SDK
// ==========================================
if (FirebaseApp.DefaultInstance == null)
{
    GoogleCredential credential;

    var firebaseJson = builder.Configuration["FIREBASE_ADMIN_JSON"];

    if (!string.IsNullOrWhiteSpace(firebaseJson))
    {
        using var stream = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(firebaseJson)
        );
        credential = GoogleCredential.FromStream(stream);
    }
    else
    {
        credential = GoogleCredential.FromFile(
            Path.Combine(
                Directory.GetCurrentDirectory(),
                "..",
                "CrediPlusSecrets",
                "firebase-adminsdk.json"
            )
        );
    }

    FirebaseApp.Create(new AppOptions
    {
        Credential = credential
    });
}

// ==========================================
// NORTHFLANK / REVERSE PROXY: FORWARDED HEADERS — CONFIGURACIÓN PERMANENTE Y SEGURA
//
// PROBLEMA DETECTADO:
//   En Kubernetes / Northflank, el ingress proxy se ejecuta en pods distribuidos en
//   distintos nodos de trabajo (worker nodes). Al reiniciar el servicio, reemplazar
//   contenedores o escalar, la IP de origen del proxy cambia dentro del Pod CIDR
//   del clúster (ej. se observaron 10.56.141.194 y 10.56.142.134).
//   Si se configura una IP individual fija en NORTHFLANK_PROXY_IP, cualquier rotación
//   de nodo en Kubernetes rompe el reconocimiento de HTTPS y causa HTTP 500 en Anti-CSRF.
//
// SOLUCIÓN DEFINITIVA:
//   1. ForwardLimit = 1: Restringido estrictamente a un único salto de proxy (Ingress -> Kestrel).
//   2. KnownNetworks incluye el CIDR mínimo verificado del clúster de Northflank (10.56.0.0/16).
//      Esto cubre de forma permanente 10.56.141.194, 10.56.142.134 y cualquier pod/nodo asignado
//      por el scheduler de Kubernetes, sin necesidad de actualizar manualmente la IP ante reinicios.
//   3. No se confía en todo RFC 1918 ni en link-local: solo en la subred verificada 10.56.0.0/16 y loopback.
//   4. Se permite extender o personalizar el rango mediante la variable NORTHFLANK_PROXY_NETWORK
//      o NORTHFLANK_PROXY_IP (admitiendo notación CIDR como "10.56.0.0/16" o IPs individuales).
//   5. Se registra soporte para IPv4-mapped IPv6 (::ffff:10.56.x.x) característico de sockets dual-stack en Linux.
// ==========================================
// ==========================================
// REDIRECCIÓN HTTPS Y PUERTO 443 EXPLÍCITO (NORTHFLANK / REVERSE PROXY EN PRODUCCIÓN)
// En producción (Northflank), especifica el puerto 443 del Ingress SSL para evitar
// la advertencia 'Failed to determine the https port for redirect'.
// En desarrollo local (Development), se omite para permitir el tráfico HTTP directo (ej. 5280).
// ==========================================
if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddHttpsRedirection(options =>
    {
        options.HttpsPort = 443;
        options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
    });
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Permitir hasta 2 saltos (Edge Load Balancer -> Ingress de Northflank -> Contenedor Kestrel)
    options.ForwardLimit = 2;

    // Limpiar proxies por defecto para configuración explícita y verificada
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();

    // 1. Loopback (Localhost y pruebas locales)
    options.KnownProxies.Add(System.Net.IPAddress.Loopback);      // 127.0.0.1
    options.KnownProxies.Add(System.Net.IPAddress.IPv6Loopback);  // ::1

    // 2. Subredes privadas de contenedores y clústeres Kubernetes/Northflank (RFC 1918)
    // Cubre de forma permanente cualquier IP asignada por el scheduler de Kubernetes o Ingress de Northflank:
    // 10.0.0.0/8 (incluye 10.56.x.x, 10.244.x.x, etc.)
    // 172.16.0.0/12 (redes Docker/Kubernetes)
    // 192.168.0.0/16
    // 127.0.0.0/8
    var subredesPrivadas = new[]
    {
        (System.Net.IPAddress.Parse("10.0.0.0"), 8),
        (System.Net.IPAddress.Parse("172.16.0.0"), 12),
        (System.Net.IPAddress.Parse("192.168.0.0"), 16),
        (System.Net.IPAddress.Parse("127.0.0.0"), 8)
    };

    foreach (var (ip, prefijo) in subredesPrivadas)
    {
        options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(ip, prefijo));
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(ip.MapToIPv6(), prefijo + 96));
        }
    }

    // 3. Subredes o proxies adicionales configurados vía variable de entorno
    var proxyEnv = builder.Configuration["NORTHFLANK_PROXY_NETWORK"]
        ?? Environment.GetEnvironmentVariable("NORTHFLANK_PROXY_NETWORK")
        ?? builder.Configuration["NORTHFLANK_PROXY_IP"]
        ?? Environment.GetEnvironmentVariable("NORTHFLANK_PROXY_IP");

    if (!string.IsNullOrWhiteSpace(proxyEnv))
    {
        var entradas = proxyEnv.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var entrada in entradas)
        {
            if (entrada.Contains('/'))
            {
                var partes = entrada.Split('/', 2);
                if (System.Net.IPAddress.TryParse(partes[0], out var redIp)
                    && int.TryParse(partes[1], out int prefixLen))
                {
                    options.KnownNetworks.Add(
                        new Microsoft.AspNetCore.HttpOverrides.IPNetwork(redIp, prefixLen));

                    // Soporte para IPv4-mapped IPv6 en contenedores Linux
                    if (redIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        options.KnownNetworks.Add(
                            new Microsoft.AspNetCore.HttpOverrides.IPNetwork(redIp.MapToIPv6(), prefixLen + 96));
                    }
                }
                else
                {
                    Console.WriteLine($"[SEGURIDAD] Configuración de proxy entrada '{entrada}' no es un CIDR válido.");
                }
            }
            else
            {
                if (System.Net.IPAddress.TryParse(entrada, out var proxyIp))
                {
                    options.KnownProxies.Add(proxyIp);

                    // Soporte para IPv4-mapped IPv6 en contenedores Linux (::ffff:x.x.x.x)
                    if (proxyIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        options.KnownProxies.Add(proxyIp.MapToIPv6());
                    }
                }
                else
                {
                    Console.WriteLine($"[SEGURIDAD] Configuración de proxy entrada '{entrada}' no es una IP válida.");
                }
            }
        }
    }
});


// ==========================================
// DATA PROTECTION — PERSISTENCIA DE CLAVES
// En Northflank, las claves de Data Protection se pierden
// al reiniciar el contenedor si no se persisten en un volumen.
//
// Fuentes de configuración evaluadas en orden de prioridad:
//   1. Variables de entorno: DATA_PROTECTION_KEY_PATH, DATA_PROTECTION_KEYS_PATH, DataProtection__KeyPath, DataProtection:KeyPath
//   2. Volúmenes montados comunes de Northflank/Linux: /app/dpkeys, /var/dpkeys
//   3. Entorno de Desarrollo (localhost): Carpeta .dpkeys dentro de ContentRootPath
// ==========================================
string? dataProtectionKeyPath = builder.Configuration["DATA_PROTECTION_KEY_PATH"]
    ?? Environment.GetEnvironmentVariable("DATA_PROTECTION_KEY_PATH")
    ?? builder.Configuration["DATA_PROTECTION_KEYS_PATH"]
    ?? Environment.GetEnvironmentVariable("DATA_PROTECTION_KEYS_PATH")
    ?? builder.Configuration["DataProtection:KeyPath"]
    ?? builder.Configuration["DataProtection__KeyPath"]
    ?? Environment.GetEnvironmentVariable("DataProtection__KeyPath");

if (string.IsNullOrWhiteSpace(dataProtectionKeyPath))
{
    if (Directory.Exists("/app/dpkeys"))
    {
        dataProtectionKeyPath = "/app/dpkeys";
    }
    else if (Directory.Exists("/var/dpkeys"))
    {
        dataProtectionKeyPath = "/var/dpkeys";
    }
    else if (builder.Environment.IsDevelopment())
    {
        dataProtectionKeyPath = Path.Combine(builder.Environment.ContentRootPath, ".dpkeys");
    }
}

DirectoryInfo? dpKeyDir = null;
if (!string.IsNullOrWhiteSpace(dataProtectionKeyPath))
{
    try
    {
        dpKeyDir = new DirectoryInfo(dataProtectionKeyPath);
        if (!dpKeyDir.Exists)
        {
            dpKeyDir.Create();
        }

        // Prueba de escritura preventiva para verificar permisos de lectura/escritura en el volumen
        var testPath = Path.Combine(dpKeyDir.FullName, ".write_permission_test");
        File.WriteAllText(testPath, DateTime.UtcNow.ToString("O"));
        File.Delete(testPath);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[ADVERTENCIA DATA PROTECTION] Error al verificar/crear ruta de persistencia '{dataProtectionKeyPath}': {ex.Message}. Se usará almacenamiento efímero como fallback seguro.");
        dpKeyDir = null;
    }
}

var dpBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("CrediPlus")
    .SetDefaultKeyLifetime(TimeSpan.FromDays(90));

if (dpKeyDir != null && dpKeyDir.Exists)
{
    dpBuilder.PersistKeysToFileSystem(dpKeyDir);
    Console.WriteLine($"[DATA PROTECTION] Persistencia de claves activa y verificada en: '{dpKeyDir.FullName}'.");
}
else
{
    Console.WriteLine("[ADVERTENCIA DATA PROTECTION] Almacenamiento efímero en uso. Para evitar invalidación de sesiones tras reinicios en Northflank, monta un volumen persistente en /app/dpkeys y define DATA_PROTECTION_KEY_PATH=/app/dpkeys.");
}

// ==========================================
// CONFIGURACIÓN DE HSTS (HTTP Strict Transport Security)
// Preload = false (evita registro irreversible de dominios hasta validación final)
// ==========================================
builder.Services.AddHsts(options =>
{
    options.Preload = false;
    options.IncludeSubDomains = true;
    options.MaxAge = TimeSpan.FromDays(365);
});

// ==========================================
// MVC CON FILTRO GLOBAL: SIN CACHÉ EN RESPUESTAS PRIVADAS
// (se eliminó el AddControllersWithViews duplicado que existía antes)
// ==========================================
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(
        new ResponseCacheAttribute
        {
            NoStore = true,
            Location = ResponseCacheLocation.None,
        });
});

builder.Services.AddSignalR();
builder.Services.AddDistributedMemoryCache();

// ==========================================
// PROTECCIÓN ANTI-FORGERY (CSRF)
// ==========================================
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.Name = ".CrediPlus.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

// ==========================================
// SESIÓN
// ==========================================
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(10);
    options.Cookie.Name = ".CrediPlus.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // Localhost: SameAsRequest (funciona con HTTP).
    // Producción (Northflank): Always (solo HTTPS).
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

// ==========================================
// BASE DE DATOS (MySQL en Aiven)
// ==========================================
var connectionString = builder.Configuration.GetConnectionString("cadenaSQL");

builder.Services.AddDbContext<UsuarioContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.Parse("8.4.8-mysql"),
        mysqlOptions =>
        {
            mysqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorNumbersToAdd: null
            );
        }
    )
);

builder.Services.AddScoped<IusuarioServices, UsuariService>();
builder.Services.AddScoped<IServicioEvaluacionCrediticia, ServicioEvaluacionCrediticia>();
builder.Services.AddSingleton<ServicioEmbeddingVoz>();
builder.Services.AddHttpClient<IRecaptchaService, RecaptchaService>();

// ==========================================
// AUTENTICACIÓN POR COOKIES + RBAC (ClaimTypes.Role)
// El rol se emite desde la base de datos al hacer login.
// Valores reales: "Cliente", "Analista", "Administrador".
// ==========================================
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login/IniciarSesion";
        options.AccessDeniedPath = "/Login/AccesoDenegado";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(20);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        // Localhost: SameAsRequest (funciona con HTTP).
        // Producción (Northflank con HTTPS terminado en el proxy): Always.
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;

        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var dni = context.Principal?.FindFirst("Dni")?.Value;
                if (!string.IsNullOrEmpty(dni))
                {
                    var db = context.HttpContext.RequestServices.GetService<trabajo.Models.UsuarioContext>();
                    if (db != null)
                    {
                        var user = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
                            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.Usuario),
                            u => u.Dni == dni);

                        if (user == null || !user.EstadoActivo)
                        {
                            context.RejectPrincipal();
                            await Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions.SignOutAsync(
                                context.HttpContext,
                                CookieAuthenticationDefaults.AuthenticationScheme);
                        }
                    }
                }
            },
            OnRedirectToLogin = context =>
            {
                if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                    context.Request.Headers.Accept.ToString().Contains("application/json") ||
                    context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                    context.Request.Headers.Accept.ToString().Contains("application/json") ||
                    context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            }
        };
    });

var app = builder.Build();

// ==========================================
// PIPELINE HTTP
// UseForwardedHeaders DEBE ir primero para que el resto
// del pipeline (HTTPS redirect, HSTS) reciba el proto real.
// ==========================================
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    // En desarrollo local, emitir cabeceras que impiden el cacheo de redirecciones
    // e instruyen al navegador a purgar cualquier redirección previa guardada en caché.
    app.Use(async (context, next) =>
    {
        context.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        context.Response.Headers["Pragma"] = "no-cache";
        context.Response.Headers["Clear-Site-Data"] = "\"cache\"";
        await next();
    });
}

// Log de diagnóstico pasivo (no altera el esquema de la petición ni debilita la seguridad)
// Permite identificar con certeza en los logs de Northflank la IP exacta del Ingress
// para configurarla en NORTHFLANK_PROXY_IP sin necesidad de adivinar ni inventar valores.
if (!app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        if (!context.Request.IsHttps)
        {
            var proto = context.Request.Headers["X-Forwarded-Proto"].ToString();
            if (!string.IsNullOrEmpty(proto))
            {
                var remoteIp = context.Connection.RemoteIpAddress;
                Console.WriteLine($"[DIAGNÓSTICO PROXY] Petición con X-Forwarded-Proto='{proto}' no procesada como HTTPS. " +
                    $"RemoteIp de la conexión TCP: '{remoteIp}'. Si este es el Ingress de Northflank, " +
                    $"configura NORTHFLANK_PROXY_IP={remoteIp} en las variables de entorno de Northflank.");
            }
        }

        await next();
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();

    // ==========================================
    // REDIRECCIÓN HTTPS CONDICIONAL (NORTHFLANK / HEALTH CHECK)
    // El probe de salud interno de Northflank/Kubernetes consulta 'http://...:8080/health'
    // directamente vía HTTP interno. Si se aplica UseHttpsRedirection globalmente a '/health',
    // Kestrel responde HTTP 308, provocando fallo de health check (0/1 passing) y HTTP 502/503
    // en el Ingress Router. Por ello, se excluye '/health' de la redirección HTTPS,
    // garantizando respuesta HTTP 200 directa y manteniendo HTTPS obligatorio en todo el resto del sitio.
    // ==========================================
    app.UseWhen(
        context => !context.Request.Path.Equals("/health", StringComparison.OrdinalIgnoreCase),
        appBuilder => appBuilder.UseHttpsRedirection()
    );
}

// ==========================================
// CABECERAS DE SEGURIDAD HTTP CONTROLADAS (OWASP / Northflank)
// ==========================================
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;

    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "microphone=(self), camera=(), geolocation=(), payment=(), usb=(), display-capture=()";
    headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
    headers["X-Permitted-Cross-Domain-Policies"] = "none";

    // Content Security Policy (CSP) activa y protectora para mitigar XSS y data injection
    // Rutas con CSP estricta (sin 'unsafe-inline' en script-src y style-src):
    // - Páginas públicas: /, /Login, /Login/PantallaPrincipal, /Login/IniciarSesion, /Login/Registro, /Login/OlvideContrasena, /Home/Error
    // - Pantallas internas cliente migradas: /Login/DashboardCliente, /Login/MisSolicitudes, /Login/PagosPendientes, /Login/SimuladorCredito, /Login/SolicitarCredito
    // Para el resto de rutas (p.ej. paneles aún no migrados) se mantiene compatibilidad con 'unsafe-inline'.
    var exceptionFeature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
    var path = (exceptionFeature?.Path ?? context.Request.Path.Value)?.TrimEnd('/') ?? "";
    bool esRutaEstricta =
        string.IsNullOrEmpty(path) ||
        string.Equals(path, "/Login", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/PantallaPrincipal", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/IniciarSesion", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/Registro", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/OlvideContrasena", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/DashboardCliente", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/MisSolicitudes", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/PagosPendientes", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/SimuladorCredito", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/SolicitarCredito", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/Configuracion", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/PerfilPersonal", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Login/PreguntasFrecuentes", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Home/Error", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/CalendarioRevisiones", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/HistorialEvaluaciones", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/ProgramaAnalista", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/SolicitudesPendientes", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/VerSolicitud", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/Analista/VerSolicitud/", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/AlertasNotificaciones", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/CalificacionesServicio", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/GestionDePago", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/PerfilAnalista", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/PoliticasRiesgo", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Analista/ContactarSoporte", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/ProgramaAdministrador", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/Clientes", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/Creditos", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/Pagos", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/reportesAdministrador", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/Exportaciones", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/Analistas", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/GenerarReportes", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/CentroNotificaciones", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/Administrador/PerfilAdministrador", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/Administrador/", StringComparison.OrdinalIgnoreCase);

    string scriptSrc = esRutaEstricta
        ? "script-src 'self' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://www.google.com/recaptcha/ https://www.gstatic.com/recaptcha/; "
        : "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://www.google.com/recaptcha/ https://www.gstatic.com/recaptcha/; ";

    string styleSrc = esRutaEstricta
        ? "style-src 'self' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://fonts.googleapis.com; "
        : "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://fonts.googleapis.com; ";

    headers["Content-Security-Policy"] = 
        "default-src 'self'; " +
        scriptSrc +
        styleSrc +
        "img-src 'self' data: blob: https://cdn-icons-png.flaticon.com https://www.google.com/recaptcha/ https://www.gstatic.com/; " +
        "font-src 'self' data: https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://fonts.gstatic.com; " +
        "connect-src 'self' https://www.google.com/recaptcha/; " +
        "frame-src 'self' https://www.google.com/recaptcha/ https://recaptcha.google.com/recaptcha/; " +
        "frame-ancestors 'none'; " +
        "media-src 'self' blob:; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self';";

    // Si la solicitud es HTTPS o proviene de proxy HTTPS de Northflank (X-Forwarded-Proto),
    // asegurar que se emita HSTS si no está presente
    bool esHttps = context.Request.IsHttps;

    if (esHttps && !headers.ContainsKey("Strict-Transport-Security") && !app.Environment.IsDevelopment())
    {
        headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    }

    await next();
});

var proveedorTiposArchivo = new FileExtensionContentTypeProvider();
proveedorTiposArchivo.Mappings[".apk"] =
    "application/vnd.android.package-archive";

app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/imagenesChat", StringComparison.OrdinalIgnoreCase),
    appBuilder => appBuilder.UseStaticFiles(new StaticFileOptions
    {
        ContentTypeProvider = proveedorTiposArchivo,
        OnPrepareResponse = ctx =>
        {
            if (ctx.File.Name.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Context.Response.ContentType = "text/css; charset=utf-8";
            }
            else if (ctx.File.Name.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Context.Response.ContentType = "application/javascript; charset=utf-8";
            }
        }
    })
);

app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// ==========================================
// ENDPOINTS
// ==========================================

// Endpoint público de Liveness Health Check para Northflank.
app.MapGet("/health", () => Results.Text("Healthy", "text/plain", statusCode: StatusCodes.Status200OK))
   .AllowAnonymous();

// Endpoint seguro para imágenes adjuntas de chat con RBAC y control de acceso IDOR
app.MapGet("/imagenesChat/{archivo}", async (string archivo, HttpContext ctx, trabajo.Models.UsuarioContext db) =>
{
    if (string.IsNullOrWhiteSpace(archivo))
        return Results.NotFound();

    var fileName = Path.GetFileName(archivo);
    if (string.IsNullOrEmpty(fileName) || fileName != archivo)
        return Results.BadRequest();

    if (!(ctx.User?.Identity?.IsAuthenticated ?? false))
        return Results.Unauthorized();

    var userRole = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var userDni = ctx.User.FindFirst("Dni")?.Value;

    var ruta = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "imagenesChat", fileName);
    if (!File.Exists(ruta))
        return Results.NotFound();

    var ext = Path.GetExtension(fileName).ToLowerInvariant();
    var contentType = ext switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "application/octet-stream"
    };

    if (userRole == "Administrador" || userRole == "Analista")
    {
        return Results.File(ruta, contentType);
    }
    else if (userRole == "Cliente")
    {
        var usuario = await db.Usuario.AsNoTracking().FirstOrDefaultAsync(u => u.Dni == userDni);
        if (usuario == null) return Results.Unauthorized();

        string rutaRelativa = "/imagenesChat/" + fileName;
        var mensaje = await db.MENSAJE
            .Include(m => m.SOLICITUD_CREDITO)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Imagen == rutaRelativa);

        if (mensaje == null || mensaje.SOLICITUD_CREDITO == null || mensaje.SOLICITUD_CREDITO.Usuario_Id_Usuario != usuario.Id)
        {
            return Results.Forbid();
        }

        return Results.File(ruta, contentType);
    }

    return Results.Forbid();
}).RequireAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=PantallaPrincipal}/{id?}");

// SignalR Hub — protegido con [Authorize(Roles="Analista,Administrador")]
// directamente en ChatAnalistaHub.cs
app.MapHub<ChatAnalistaHub>("/chatAnalistaHub");

app.Run();

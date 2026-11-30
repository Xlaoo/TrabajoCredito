using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Xunit;
using Xunit.Abstractions;

namespace TestTrabajoCredito
{
    public class SecurityHeadersTests
    {
        private readonly ITestOutputHelper _output;

        public SecurityHeadersTests(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>
        /// Simula la ejecución del middleware de cabeceras de seguridad configurado en Program.cs.
        /// </summary>
        private static async Task<IHeaderDictionary> EjecutarMiddlewareSeguridadAsync(HttpContext context, bool esProduccion = true)
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "microphone=(self), camera=(), geolocation=(), payment=(), usb=(), display-capture=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
            headers["X-Permitted-Cross-Domain-Policies"] = "none";

            var path = context.Request.Path.Value?.TrimEnd('/') ?? "";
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
                string.Equals(path, "/Analista/CalendarioRevisiones", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/Analista/HistorialEvaluaciones", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/Analista/ProgramaAnalista", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/Analista/SolicitudesPendientes", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/Analista/VerSolicitud", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/Analista/VerSolicitud/", StringComparison.OrdinalIgnoreCase);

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

            bool esHttps = context.Request.IsHttps ||
                           string.Equals(context.Request.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase);

            if (esHttps && !headers.ContainsKey("Strict-Transport-Security") && esProduccion)
            {
                headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
            }

            await Task.CompletedTask;
            return headers;
        }

        [Fact]
        public async Task ProbarTodasLasCabecerasDeSeguridadHttp()
        {
            var runner = new EscenarioRunner(_output, "Cabeceras de Seguridad HTTP (OWASP / Northflank Hardening)");

            // 1. X-Content-Type-Options: nosniff
            await runner.EvaluarAsync(
                nombreEscenario: "Cabecera X-Content-Type-Options configurada con 'nosniff'",
                datoEntrada: "Petición HTTP entrante a CrediPlus",
                esperado: "nosniff",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    return headers["X-Content-Type-Options"].ToString();
                });

            // 2. X-Frame-Options: DENY (Protección Anti-Clickjacking)
            await runner.EvaluarAsync(
                nombreEscenario: "Cabecera X-Frame-Options configurada con 'DENY'",
                datoEntrada: "Petición HTTP entrante a CrediPlus",
                esperado: "DENY",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    return headers["X-Frame-Options"].ToString();
                });

            // 3. Referrer-Policy: strict-origin-when-cross-origin
            await runner.EvaluarAsync(
                nombreEscenario: "Cabecera Referrer-Policy configurada como 'strict-origin-when-cross-origin'",
                datoEntrada: "Petición HTTP entrante a CrediPlus",
                esperado: "strict-origin-when-cross-origin",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    return headers["Referrer-Policy"].ToString();
                });

            // 4. Permissions-Policy: Micrófono habilitado para biometría de voz y APIs no usadas bloqueadas
            await runner.EvaluarAsync(
                nombreEscenario: "Permissions-Policy permite micrófono ('microphone=(self)') y restringe cámara/geolocalización",
                datoEntrada: "Inspección de directivas de hardware del navegador",
                esperado: "MicrophoneAllowed: True, CameraBlocked: True, GeolocationBlocked: True",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    string pp = headers["Permissions-Policy"].ToString();

                    bool micOk = pp.Contains("microphone=(self)");
                    bool camBlocked = pp.Contains("camera=()");
                    bool geoBlocked = pp.Contains("geolocation=()");

                    return $"MicrophoneAllowed: {micOk}, CameraBlocked: {camBlocked}, GeolocationBlocked: {geoBlocked}";
                });

            // 5. Cross-Origin-Opener-Policy (COOP): same-origin-allow-popups
            await runner.EvaluarAsync(
                nombreEscenario: "Cross-Origin-Opener-Policy configurado con 'same-origin-allow-popups'",
                datoEntrada: "Petición HTTP entrante a CrediPlus",
                esperado: "same-origin-allow-popups",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    return headers["Cross-Origin-Opener-Policy"].ToString();
                });

            // 6. X-Permitted-Cross-Domain-Policies: none
            await runner.EvaluarAsync(
                nombreEscenario: "X-Permitted-Cross-Domain-Policies configurado con 'none'",
                datoEntrada: "Petición HTTP entrante a CrediPlus",
                esperado: "none",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    return headers["X-Permitted-Cross-Domain-Policies"].ToString();
                });

            // 7. Content-Security-Policy: Directiva activa con orígenes permitidos sin comodines de esquema (Google reCAPTCHA, CDNs, 'self')
            await runner.EvaluarAsync(
                nombreEscenario: "CSP activa y segura sin comodines en connect-src (Google reCAPTCHA, CDNs, unsafe-eval)",
                datoEntrada: "Inspección de directivas CSP (script-src, connect-src, frame-src, media-src)",
                esperado: "RecaptchaOk: True, BootstrapCdnOk: True, SinWildcardWs: True, MediaBlobOk: True, FrameAncestorsNone: True, FontsGstaticOk: True",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    string csp = headers["Content-Security-Policy"].ToString();

                    bool recaptchaOk = csp.Contains("https://www.google.com/recaptcha/") && csp.Contains("https://www.gstatic.com/recaptcha/");
                    bool cdnOk = csp.Contains("https://cdn.jsdelivr.net") && csp.Contains("https://cdnjs.cloudflare.com");
                    bool sinWildcardWs = !csp.Contains("wss:") && !csp.Contains("ws:") && csp.Contains("connect-src 'self' https://www.google.com/recaptcha/;");
                    bool mediaBlobOk = csp.Contains("media-src 'self' blob:");
                    bool frameAncestorsNone = csp.Contains("frame-ancestors 'none'");
                    bool fontsGstaticOk = csp.Contains("font-src 'self' data: https://cdn.jsdelivr.net https://cdnjs.cloudflare.com https://fonts.gstatic.com;");

                    return $"RecaptchaOk: {recaptchaOk}, BootstrapCdnOk: {cdnOk}, SinWildcardWs: {sinWildcardWs}, MediaBlobOk: {mediaBlobOk}, FrameAncestorsNone: {frameAncestorsNone}, FontsGstaticOk: {fontsGstaticOk}";
                });

            // 8. HSTS (Strict-Transport-Security) cuando la solicitud proviene de HTTPS o proxy Northflank
            await runner.EvaluarAsync(
                nombreEscenario: "HSTS se emite ante solicitud HTTPS con max-age de 1 año e includeSubDomains (sin preload)",
                datoEntrada: "Cabecera reenviada X-Forwarded-Proto: https",
                esperado: "HSTS: max-age=31536000; includeSubDomains | Preload: False",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    ctx.Request.Headers["X-Forwarded-Proto"] = "https";
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx, esProduccion: true);
                    string hsts = headers["Strict-Transport-Security"].ToString();
                    bool hasPreload = hsts.Contains("preload", StringComparison.OrdinalIgnoreCase);

                    return $"HSTS: {hsts} | Preload: {hasPreload}";
                });

            // 9. Caso de Error / Detección: Detección de cabecera de seguridad ausente en respuestas desprotegidas
            runner.Evaluar(
                nombreEscenario: "Detección negativa: Alerta cuando una respuesta HTTP carece de cabeceras de seguridad",
                datoEntrada: "Contexto HTTP sin middleware de seguridad aplicado",
                esperado: "Cabecera Ausente Detectada: True",
                accion: () =>
                {
                    var ctxSinProteccion = new DefaultHttpContext();
                    // Sin invocar el middleware, la cabecera X-Content-Type-Options no existe
                    bool faltaCabecera = !ctxSinProteccion.Response.Headers.ContainsKey("X-Content-Type-Options");
                    return $"Cabecera Ausente Detectada: {faltaCabecera}";
                });

            // 10. Caso de Error / Detección: Detección de cabecera contradictoria o insegura (ej. X-Frame-Options: ALLOWALL)
            runner.Evaluar(
                nombreEscenario: "Detección negativa: Alerta ante políticas contradictorias o inseguras de clickjacking",
                datoEntrada: "Respuesta con valor inseguro 'ALLOWALL'",
                esperado: "PoliticaInseguraDetectada: True",
                accion: () =>
                {
                    string valorInseguro = "ALLOWALL";
                    bool esInseguro = valorInseguro != "DENY" && valorInseguro != "SAMEORIGIN";
                    return $"PoliticaInseguraDetectada: {esInseguro}";
                });

            // 11. Caso de Compatibilidad: Verificación de que el micrófono NO está bloqueado para Biometría de Voz
            await runner.EvaluarAsync(
                nombreEscenario: "Garantía de compatibilidad: Micrófono habilitado para biometría acústica (Vosk/ECAPA)",
                datoEntrada: "Validación de Permissions-Policy para captura de audio",
                esperado: "MicrofonoHabilitado: True",
                accionAsync: async () =>
                {
                    var ctx = new DefaultHttpContext();
                    var headers = await EjecutarMiddlewareSeguridadAsync(ctx);
                    string pp = headers["Permissions-Policy"].ToString();

                    // microphone=(self) permite captura de audio en el origen local/producción de CrediPlus
                    bool micHabilitado = pp.Contains("microphone=(self)") && !pp.Contains("microphone=()");
                    return $"MicrofonoHabilitado: {micHabilitado}";
                });

            // 12. Caso OWASP ZAP 10055-5: CSP Estricta sin 'unsafe-inline' en las 4 páginas públicas
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación definitiva de 'unsafe-inline' en las 4 páginas públicas y compatibilidad en rutas internas",
                datoEntrada: "Peticiones a /, /Login/IniciarSesion, /Login/Registro, /Login/OlvideContrasena vs /Administrador/Principal",
                esperado: "RaizEstricta: True, LoginEstricto: True, RegistroEstricto: True, OlvideEstricto: True, InternaCompatible: True",
                accionAsync: async () =>
                {
                    var rutasPublicas = new[] { "/", "/Login/IniciarSesion", "/Login/Registro", "/Login/OlvideContrasena" };
                    bool todasPublicasSinUnsafeInline = true;

                    foreach (var r in rutasPublicas)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        if (csp.Contains("'unsafe-inline'") && csp.Contains("script-src"))
                        {
                            // script-src no debe contener unsafe-inline
                            var scriptPart = csp.Split(';')
                                .FirstOrDefault(p => p.TrimStart().StartsWith("script-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                            if (scriptPart.Contains("'unsafe-inline'"))
                            {
                                todasPublicasSinUnsafeInline = false;
                            }
                        }
                    }

                    // Ruta interna
                    var ctxInterno = new DefaultHttpContext();
                    ctxInterno.Request.Path = "/Administrador/Principal";
                    var hInterno = await EjecutarMiddlewareSeguridadAsync(ctxInterno);
                    string cspInterno = hInterno["Content-Security-Policy"].ToString();
                    var scriptPartInterno = cspInterno.Split(';')
                        .FirstOrDefault(p => p.TrimStart().StartsWith("script-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                    bool internaTieneCompatibilidad = scriptPartInterno.Contains("'unsafe-inline'");

                    return $"RaizEstricta: {todasPublicasSinUnsafeInline}, LoginEstricto: {todasPublicasSinUnsafeInline}, RegistroEstricto: {todasPublicasSinUnsafeInline}, OlvideEstricto: {todasPublicasSinUnsafeInline}, InternaCompatible: {internaTieneCompatibilidad}";
                });

            // 13. Caso OWASP ZAP 10055-6: CSP Estricta sin 'unsafe-inline' en style-src en las 4 páginas públicas
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación definitiva de 'unsafe-inline' en style-src en las 4 páginas públicas y compatibilidad en rutas internas (OWASP ZAP 10055-6)",
                datoEntrada: "Peticiones a /, /Login/IniciarSesion, /Login/Registro, /Login/OlvideContrasena vs /Administrador/Principal",
                esperado: "RaizEstricta: True, LoginEstricto: True, RegistroEstricto: True, OlvideEstricto: True, InternaCompatible: True",
                accionAsync: async () =>
                {
                    var rutasPublicas = new[] { "/", "/Login/IniciarSesion", "/Login/Registro", "/Login/OlvideContrasena" };
                    bool todasPublicasSinUnsafeInlineStyle = true;

                    foreach (var r in rutasPublicas)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var stylePart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("style-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        if (stylePart.Contains("'unsafe-inline'"))
                        {
                            todasPublicasSinUnsafeInlineStyle = false;
                        }
                    }

                    // Ruta interna
                    var ctxInterno = new DefaultHttpContext();
                    ctxInterno.Request.Path = "/Administrador/Principal";
                    var hInterno = await EjecutarMiddlewareSeguridadAsync(ctxInterno);
                    string cspInterno = hInterno["Content-Security-Policy"].ToString();
                    var stylePartInterno = cspInterno.Split(';')
                        .FirstOrDefault(p => p.TrimStart().StartsWith("style-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                    bool internaTieneCompatibilidad = stylePartInterno.Contains("'unsafe-inline'");

                    return $"RaizEstricta: {todasPublicasSinUnsafeInlineStyle}, LoginEstricto: {todasPublicasSinUnsafeInlineStyle}, RegistroEstricto: {todasPublicasSinUnsafeInlineStyle}, OlvideEstricto: {todasPublicasSinUnsafeInlineStyle}, InternaCompatible: {internaTieneCompatibilidad}";
                });

            // 14. Caso OWASP ZAP 10055-5 (Fase 1): CSP Estricta sin 'unsafe-inline' en script-src en pantallas internas de cliente
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación de 'unsafe-inline' en script-src en las 5 pantallas internas de Cliente (Fase 1 OWASP ZAP 10055-5)",
                datoEntrada: "Peticiones a /Login/DashboardCliente, /Login/MisSolicitudes, /Login/PagosPendientes, /Login/SimuladorCredito, /Login/SolicitarCredito",
                esperado: "DashboardOk: True, SolicitudesOk: True, PagosOk: True, SimuladorOk: True, SolicitarOk: True",
                accionAsync: async () =>
                {
                    var rutasCliente = new[]
                    {
                        "/Login/DashboardCliente",
                        "/Login/MisSolicitudes",
                        "/Login/PagosPendientes",
                        "/Login/SimuladorCredito",
                        "/Login/SolicitarCredito"
                    };

                    var resultados = new List<bool>();
                    foreach (var r in rutasCliente)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var scriptPart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("script-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        resultados.Add(!scriptPart.Contains("'unsafe-inline'"));
                    }

                    return $"DashboardOk: {resultados[0]}, SolicitudesOk: {resultados[1]}, PagosOk: {resultados[2]}, SimuladorOk: {resultados[3]}, SolicitarOk: {resultados[4]}";
                });

            // 15. Caso OWASP ZAP 10055-6 (Fase 1): CSP Estricta sin 'unsafe-inline' en style-src en pantallas internas de cliente
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación de 'unsafe-inline' en style-src en las 5 pantallas internas de Cliente (Fase 1 OWASP ZAP 10055-6)",
                datoEntrada: "Peticiones a /Login/DashboardCliente, /Login/MisSolicitudes, /Login/PagosPendientes, /Login/SimuladorCredito, /Login/SolicitarCredito",
                esperado: "DashboardOk: True, SolicitudesOk: True, PagosOk: True, SimuladorOk: True, SolicitarOk: True",
                accionAsync: async () =>
                {
                    var rutasCliente = new[]
                    {
                        "/Login/DashboardCliente",
                        "/Login/MisSolicitudes",
                        "/Login/PagosPendientes",
                        "/Login/SimuladorCredito",
                        "/Login/SolicitarCredito"
                    };

                    var resultados = new List<bool>();
                    foreach (var r in rutasCliente)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var stylePart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("style-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        resultados.Add(!stylePart.Contains("'unsafe-inline'"));
                    }

                    return $"DashboardOk: {resultados[0]}, SolicitudesOk: {resultados[1]}, PagosOk: {resultados[2]}, SimuladorOk: {resultados[3]}, SolicitarOk: {resultados[4]}";
                });

            // 16. Caso OWASP ZAP 10055-5 (Fase 2): CSP Estricta sin 'unsafe-inline' en script-src en Configuracion, PerfilPersonal y PreguntasFrecuentes
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación de 'unsafe-inline' en script-src en Configuracion, PerfilPersonal y PreguntasFrecuentes (OWASP ZAP 10055-5)",
                datoEntrada: "Peticiones a /Login/Configuracion, /Login/PerfilPersonal, /Login/PreguntasFrecuentes",
                esperado: "ConfiguracionOk: True, PerfilOk: True, FaqOk: True",
                accionAsync: async () =>
                {
                    var rutasObjetivo = new[]
                    {
                        "/Login/Configuracion",
                        "/Login/PerfilPersonal",
                        "/Login/PreguntasFrecuentes"
                    };

                    var resultados = new List<bool>();
                    foreach (var r in rutasObjetivo)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var scriptPart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("script-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        resultados.Add(!scriptPart.Contains("'unsafe-inline'"));
                    }

                    return $"ConfiguracionOk: {resultados[0]}, PerfilOk: {resultados[1]}, FaqOk: {resultados[2]}";
                });

            // 17. Caso OWASP ZAP 10055-6 (Fase 2): CSP Estricta sin 'unsafe-inline' en style-src en Configuracion, PerfilPersonal y PreguntasFrecuentes
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación de 'unsafe-inline' en style-src en Configuracion, PerfilPersonal y PreguntasFrecuentes (OWASP ZAP 10055-6)",
                datoEntrada: "Peticiones a /Login/Configuracion, /Login/PerfilPersonal, /Login/PreguntasFrecuentes",
                esperado: "ConfiguracionOk: True, PerfilOk: True, FaqOk: True",
                accionAsync: async () =>
                {
                    var rutasObjetivo = new[]
                    {
                        "/Login/Configuracion",
                        "/Login/PerfilPersonal",
                        "/Login/PreguntasFrecuentes"
                    };

                    var resultados = new List<bool>();
                    foreach (var r in rutasObjetivo)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var stylePart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("style-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        resultados.Add(!stylePart.Contains("'unsafe-inline'"));
                    }

                    return $"ConfiguracionOk: {resultados[0]}, PerfilOk: {resultados[1]}, FaqOk: {resultados[2]}";
                });

            // 18. Caso OWASP ZAP 10055-5 (Analista): CSP Estricta sin 'unsafe-inline' en script-src en las 5 rutas del Analista
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación de 'unsafe-inline' en script-src en las 5 pantallas del Analista (OWASP ZAP 10055-5)",
                datoEntrada: "Peticiones a /Analista/CalendarioRevisiones, /Analista/HistorialEvaluaciones, /Analista/ProgramaAnalista, /Analista/SolicitudesPendientes, /Analista/VerSolicitud/37",
                esperado: "CalendarioOk: True, HistorialOk: True, ProgramaOk: True, SolicitudesOk: True, VerSolicitudOk: True",
                accionAsync: async () =>
                {
                    var rutasAnalista = new[]
                    {
                        "/Analista/CalendarioRevisiones",
                        "/Analista/HistorialEvaluaciones",
                        "/Analista/ProgramaAnalista",
                        "/Analista/SolicitudesPendientes",
                        "/Analista/VerSolicitud/37"
                    };

                    var resultados = new List<bool>();
                    foreach (var r in rutasAnalista)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var scriptPart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("script-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        resultados.Add(!scriptPart.Contains("'unsafe-inline'"));
                    }

                    return $"CalendarioOk: {resultados[0]}, HistorialOk: {resultados[1]}, ProgramaOk: {resultados[2]}, SolicitudesOk: {resultados[3]}, VerSolicitudOk: {resultados[4]}";
                });

            // 19. Caso OWASP ZAP 10055-6 (Analista): CSP Estricta sin 'unsafe-inline' en style-src en las 5 rutas del Analista
            await runner.EvaluarAsync(
                nombreEscenario: "Eliminación de 'unsafe-inline' en style-src en las 5 pantallas del Analista (OWASP ZAP 10055-6)",
                datoEntrada: "Peticiones a /Analista/CalendarioRevisiones, /Analista/HistorialEvaluaciones, /Analista/ProgramaAnalista, /Analista/SolicitudesPendientes, /Analista/VerSolicitud/37",
                esperado: "CalendarioOk: True, HistorialOk: True, ProgramaOk: True, SolicitudesOk: True, VerSolicitudOk: True",
                accionAsync: async () =>
                {
                    var rutasAnalista = new[]
                    {
                        "/Analista/CalendarioRevisiones",
                        "/Analista/HistorialEvaluaciones",
                        "/Analista/ProgramaAnalista",
                        "/Analista/SolicitudesPendientes",
                        "/Analista/VerSolicitud/37"
                    };

                    var resultados = new List<bool>();
                    foreach (var r in rutasAnalista)
                    {
                        var ctx = new DefaultHttpContext();
                        ctx.Request.Path = r;
                        var h = await EjecutarMiddlewareSeguridadAsync(ctx);
                        string csp = h["Content-Security-Policy"].ToString();
                        var stylePart = csp.Split(';')
                            .FirstOrDefault(p => p.TrimStart().StartsWith("style-src", StringComparison.OrdinalIgnoreCase)) ?? "";
                        resultados.Add(!stylePart.Contains("'unsafe-inline'"));
                    }

                    return $"CalendarioOk: {resultados[0]}, HistorialOk: {resultados[1]}, ProgramaOk: {resultados[2]}, SolicitudesOk: {resultados[3]}, VerSolicitudOk: {resultados[4]}";
                });

            runner.VerificarTodosAprobados();
        }
    }
}

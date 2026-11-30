using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using Xunit;
using Xunit.Abstractions;
using trabajo.Service;

namespace TestTrabajoCredito
{
    public class RecaptchaServiceTests
    {
        private readonly ITestOutputHelper _output;

        public RecaptchaServiceTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private (RecaptchaService Service, Mock<HttpMessageHandler> HttpMock) CrearServicio(
            string? siteKey = "6LeIxAcTAAAAAJcZVRqyHh71UMIEGNQ_MXjiZKhI",
            string? secretKey = "6LeIxAcTAAAAAGG-vFI1TnRWxMZNFuojJ4WifJWe",
            string? scoreMinimo = "0.5",
            string? hostnameEsperado = null,
            bool esProduccion = false)
        {
            var configData = new Dictionary<string, string?>();
            if (siteKey != null) configData["RECAPTCHA_SITE_KEY"] = siteKey;
            if (secretKey != null) configData["RECAPTCHA_SECRET_KEY"] = secretKey;
            if (scoreMinimo != null) configData["RECAPTCHA_SCORE_MINIMO"] = scoreMinimo;
            if (hostnameEsperado != null) configData["RECAPTCHA_HOSTNAME_ESPERADO"] = hostnameEsperado;

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(configData)
                .Build();

            var mockEnv = new Mock<IWebHostEnvironment>();
            mockEnv.Setup(e => e.EnvironmentName)
                .Returns(esProduccion ? "Production" : "Development");

            var httpMock = new Mock<HttpMessageHandler>();
            var httpClient = new HttpClient(httpMock.Object);
            var logger = NullLogger<RecaptchaService>.Instance;

            var service = new RecaptchaService(httpClient, configuration, mockEnv.Object, logger);
            return (service, httpMock);
        }

        [Fact]
        public async Task ProbarTodasLasValidacionesDeGoogleRecaptcha()
        {
            var runner = new EscenarioRunner(_output, "Verificación CAPTCHA Google reCAPTCHA v3 (RecaptchaService)");

            // 1. Detección de estado no configurado en desarrollo (fallback)
            runner.Evaluar(
                nombreEscenario: "Detección de estado no configurado cuando faltan claves",
                datoEntrada: "SiteKey=null, SecretKey=null",
                esperado: "Configurado: False, SiteKey: ''",
                accion: () =>
                {
                    var (service, _) = CrearServicio(siteKey: null, secretKey: null);
                    return $"Configurado: {service.EstaConfigurado()}, SiteKey: '{service.ObtenerSiteKey()}'";
                });

            // 2. Detección de estado configurado
            runner.Evaluar(
                nombreEscenario: "Detección de estado configurado con claves provistas",
                datoEntrada: "SiteKey='6LeTestSiteKey', SecretKey='6LeTestSecretKey'",
                esperado: "Configurado: True, SiteKey: '6LeTestSiteKey'",
                accion: () =>
                {
                    var (service, _) = CrearServicio(siteKey: "6LeTestSiteKey", secretKey: "6LeTestSecretKey");
                    return $"Configurado: {service.EstaConfigurado()}, SiteKey: '{service.ObtenerSiteKey()}'";
                });

            // 3. Fallback permisivo en desarrollo sin credenciales
            await runner.EvaluarAsync(
                nombreEscenario: "Modo simulado / Fallback permisivo en desarrollo local sin credenciales",
                datoEntrada: "Token: 'tokenEnLocal' con servicio no configurado en Development",
                esperado: "Valido: True, ModoFallback: True, Score: 1",
                accionAsync: async () =>
                {
                    var (service, _) = CrearServicio(siteKey: null, secretKey: null, esProduccion: false);
                    var res = await service.ValidarTokenAsync("tokenEnLocal", "iniciar_sesion");
                    return $"Valido: {res.Valido}, ModoFallback: {res.ModoSimuladoOFallback}, Score: {res.Score}";
                });

            // 4. Rechazo estricto en producción si faltan credenciales
            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo seguro en producción cuando faltan credenciales (Anti-Bypass)",
                datoEntrada: "Token: 'tokenCualquiera' con servicio no configurado en Production",
                esperado: "Rechazado: El servicio de verificación de seguridad no está configurado adecuadamente en el servidor.",
                accionAsync: async () =>
                {
                    var (service, _) = CrearServicio(siteKey: null, secretKey: null, esProduccion: true);
                    var res = await service.ValidarTokenAsync("tokenCualquiera", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 5-7. Token nulo, vacío o espacios en blanco
            string?[] tokensVacios = new[] { null, "", "   " };
            foreach (var tok in tokensVacios)
            {
                await runner.EvaluarAsync(
                    nombreEscenario: $"Rechazo inmediato de token vacío: '{tok ?? "null"}'",
                    datoEntrada: tok ?? "[null]",
                    esperado: "Rechazado: Por favor completa la verificación de seguridad.",
                    accionAsync: async () =>
                    {
                        var (service, _) = CrearServicio();
                        var res = await service.ValidarTokenAsync(tok, "iniciar_sesion");
                        return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                    });
            }

            // 8. Validación exitosa: Google responde success=true con score alto y acción correcta
            await runner.EvaluarAsync(
                nombreEscenario: "Verificación exitosa con respuesta positiva de Google reCAPTCHA v3",
                datoEntrada: "Token válido con IP cliente: '190.237.1.50', score: 0.9, accion: 'iniciar_sesion'",
                esperado: "Valido: True, Score: 0.9, Accion: iniciar_sesion",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio();
                    var jsonRespuesta = JsonSerializer.Serialize(new
                    {
                        success = true,
                        score = 0.9,
                        action = "iniciar_sesion",
                        challenge_ts = "2026-11-29T20:00:00Z",
                        hostname = "localhost"
                    });

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ReturnsAsync(new HttpResponseMessage
                        {
                            StatusCode = HttpStatusCode.OK,
                            Content = new StringContent(jsonRespuesta)
                        });

                    var res = await service.ValidarTokenAsync("token_valido_google", "iniciar_sesion", "190.237.1.50");
                    return $"Valido: {res.Valido}, Score: {res.Score.ToString(System.Globalization.CultureInfo.InvariantCulture)}, Accion: {res.Accion}";
                });

            // 9. Score insuficiente (< 0.5)
            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo de solicitud por puntuación (score) insuficiente en reCAPTCHA v3",
                datoEntrada: "Score devuelto por Google: 0.2 (menor al umbral 0.5)",
                esperado: "Rechazado: Se ha detectado actividad sospechosa. Por favor intenta nuevamente.",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio(scoreMinimo: "0.5");
                    var jsonRespuesta = JsonSerializer.Serialize(new
                    {
                        success = true,
                        score = 0.2,
                        action = "iniciar_sesion",
                        challenge_ts = "2026-11-29T20:00:00Z",
                        hostname = "localhost"
                    });

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ReturnsAsync(new HttpResponseMessage
                        {
                            StatusCode = HttpStatusCode.OK,
                            Content = new StringContent(jsonRespuesta)
                        });

                    var res = await service.ValidarTokenAsync("token_bot", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 10. Acción discordante (ataque de reproducción entre formularios)
            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo por acción reCAPTCHA no concordante (Replay cross-form)",
                datoEntrada: "Acción esperada: 'iniciar_sesion', acción devuelta por Google: 'recuperar_clave'",
                esperado: "Rechazado: La acción de seguridad no coincide con el formulario enviado.",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio();
                    var jsonRespuesta = JsonSerializer.Serialize(new
                    {
                        success = true,
                        score = 0.9,
                        action = "recuperar_clave",
                        challenge_ts = "2026-11-29T20:00:00Z",
                        hostname = "localhost"
                    });

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ReturnsAsync(new HttpResponseMessage
                        {
                            StatusCode = HttpStatusCode.OK,
                            Content = new StringContent(jsonRespuesta)
                        });

                    var res = await service.ValidarTokenAsync("token_accion_invalida", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 11. Token duplicado o expirado (timeout-or-duplicate)
            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo de token expirado o reutilizado (timeout-or-duplicate)",
                datoEntrada: "error-codes: ['timeout-or-duplicate']",
                esperado: "Rechazado: El token de seguridad ha expirado o ya fue utilizado. Por favor completa la verificación nuevamente.",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio();
                    var jsonRespuesta = "{\"success\":false,\"error-codes\":[\"timeout-or-duplicate\"]}";

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ReturnsAsync(new HttpResponseMessage
                        {
                            StatusCode = HttpStatusCode.OK,
                            Content = new StringContent(jsonRespuesta)
                        });

                    var res = await service.ValidarTokenAsync("token_duplicado", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 12. Token manipulado o inválido (invalid-input-response)
            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo de token manipulado o con formato inválido",
                datoEntrada: "error-codes: ['invalid-input-response']",
                esperado: "Rechazado: La verificación de seguridad es inválida o ha sido manipulada.",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio();
                    var jsonRespuesta = "{\"success\":false,\"error-codes\":[\"invalid-input-response\"]}";

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ReturnsAsync(new HttpResponseMessage
                        {
                            StatusCode = HttpStatusCode.OK,
                            Content = new StringContent(jsonRespuesta)
                        });

                    var res = await service.ValidarTokenAsync("token_manipulado", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 13. Hostname esperado en producción vs hostname devuelto
            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo por hostname no autorizado en producción",
                datoEntrada: "Hostname esperado: 'crediplus.northflank.app', devuelto: 'sitio-malicioso.com'",
                esperado: "Rechazado: El origen del token de seguridad no corresponde a este sitio.",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio(hostnameEsperado: "crediplus.northflank.app", esProduccion: true);
                    var jsonRespuesta = JsonSerializer.Serialize(new
                    {
                        success = true,
                        score = 0.9,
                        action = "iniciar_sesion",
                        hostname = "sitio-malicioso.com"
                    });

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ReturnsAsync(new HttpResponseMessage
                        {
                            StatusCode = HttpStatusCode.OK,
                            Content = new StringContent(jsonRespuesta)
                        });

                    var res = await service.ValidarTokenAsync("token_origen_invalido", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 14. Tolerancia de timeout en desarrollo vs rechazo seguro en producción
            await runner.EvaluarAsync(
                nombreEscenario: "Resiliencia ante timeout de red en desarrollo (Fallback controlado)",
                datoEntrada: "TaskCanceledException en Development",
                esperado: "Valido: True, ModoFallback: True",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio(esProduccion: false);

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ThrowsAsync(new TaskCanceledException("Timeout de red"));

                    var res = await service.ValidarTokenAsync("token_con_timeout", "iniciar_sesion");
                    return $"Valido: {res.Valido}, ModoFallback: {res.ModoSimuladoOFallback}";
                });

            await runner.EvaluarAsync(
                nombreEscenario: "Rechazo seguro ante timeout de red en producción (Sin bypass silencioso)",
                datoEntrada: "TaskCanceledException en Production",
                esperado: "Rechazado: No fue posible verificar la seguridad debido a un tiempo de espera agotado. Intenta de nuevo.",
                accionAsync: async () =>
                {
                    var (service, httpMock) = CrearServicio(esProduccion: true);

                    httpMock.Protected()
                        .Setup<Task<HttpResponseMessage>>(
                            "SendAsync",
                            ItExpr.IsAny<HttpRequestMessage>(),
                            ItExpr.IsAny<CancellationToken>()
                        )
                        .ThrowsAsync(new TaskCanceledException("Timeout de red"));

                    var res = await service.ValidarTokenAsync("token_con_timeout_prod", "iniciar_sesion");
                    return !res.Valido ? $"Rechazado: {res.Mensaje}" : "Aceptado";
                });

            // 15. Compatibilidad de variables de entorno de Northflank (Recaptcha__SiteKey, Recaptcha__SecretKey, Recaptcha__ScoreMinimo)
            runner.Evaluar(
                nombreEscenario: "Soporte de sintaxis de variables de entorno Northflank/Docker (Recaptcha__*)",
                datoEntrada: "Recaptcha__SiteKey='6LeNorthflankSiteKey', Recaptcha__SecretKey='6LeNorthflankSecret', Recaptcha__ScoreMinimo='0.7'",
                esperado: "Configurado: True, SiteKey: '6LeNorthflankSiteKey', ScoreMinimo: 0.70",
                accion: () =>
                {
                    var configData = new Dictionary<string, string?>
                    {
                        { "Recaptcha__SiteKey", "6LeNorthflankSiteKey" },
                        { "Recaptcha__SecretKey", "6LeNorthflankSecret" },
                        { "Recaptcha__ScoreMinimo", "0.7" }
                    };

                    var configuration = new ConfigurationBuilder()
                        .AddInMemoryCollection(configData)
                        .Build();

                    var mockEnv = new Mock<IWebHostEnvironment>();
                    mockEnv.Setup(e => e.EnvironmentName).Returns("Production");

                    var httpMock = new Mock<HttpMessageHandler>();
                    var httpClient = new HttpClient(httpMock.Object);
                    var logger = NullLogger<RecaptchaService>.Instance;

                    var service = new RecaptchaService(httpClient, configuration, mockEnv.Object, logger);
                    return $"Configurado: {service.EstaConfigurado()}, SiteKey: '{service.ObtenerSiteKey()}', ScoreMinimo: {service.ObtenerScoreMinimo():F2}";
                });

            runner.VerificarTodosAprobados();
        }
    }
}

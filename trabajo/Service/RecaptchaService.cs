using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace trabajo.Service
{
    /// <summary>
    /// Servicio de verificación de seguridad y mitigación de ataques automatizados mediante Google reCAPTCHA v3.
    /// Ejecuta la comunicación server-to-server contra el endpoint siteverify oficial de Google,
    /// evaluando puntuación de comportamiento humano, correspondencia estricta de acciones y validación de hostnames.
    /// </summary>
    public class RecaptchaService : IRecaptchaService
    {
        private const string SiteverifyUrl = "https://www.google.com/recaptcha/api/siteverify";
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<RecaptchaService> _logger;

        private readonly string _siteKey;
        private readonly string _secretKey;
        private readonly double _scoreMinimo;
        private readonly string _hostnameEsperado;

        public RecaptchaService(
            HttpClient httpClient,
            IConfiguration configuration,
            IWebHostEnvironment environment,
            ILogger<RecaptchaService> logger)
        {
            _httpClient = httpClient;
            _httpClient.Timeout = TimeSpan.FromSeconds(6);
            _configuration = configuration;
            _environment = environment;
            _logger = logger;

            // Leer configuración con máxima resiliencia ante variantes de nombres (Northflank/Docker/Kubernetes/appsettings)
            _siteKey = ObtenerValorConfiguracion(
                "Recaptcha:SiteKey",
                "Recaptcha__SiteKey",
                "RECAPTCHA_SITE_KEY",
                "RECAPTCHA__SITE_KEY",
                "Recaptcha:Site_Key",
                "Recaptcha__Site_Key");

            _secretKey = ObtenerValorConfiguracion(
                "Recaptcha:SecretKey",
                "Recaptcha__SecretKey",
                "RECAPTCHA_SECRET_KEY",
                "RECAPTCHA__SECRET_KEY",
                "Recaptcha:Secret_Key",
                "Recaptcha__Secret_Key");

            _hostnameEsperado = ObtenerValorConfiguracion(
                "Recaptcha:HostnameEsperado",
                "Recaptcha__HostnameEsperado",
                "RECAPTCHA_HOSTNAME_ESPERADO",
                "RECAPTCHA__HOSTNAME_ESPERADO");

            string scoreConfig = ObtenerValorConfiguracion(
                "Recaptcha:ScoreMinimo",
                "Recaptcha__ScoreMinimo",
                "RECAPTCHA_SCORE_MINIMO",
                "RECAPTCHA__SCORE_MINIMO",
                "Recaptcha:Score_Minimo",
                "Recaptcha__Score_Minimo");

            if (double.TryParse(scoreConfig, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedScore) && parsedScore >= 0.0 && parsedScore <= 1.0)
            {
                _scoreMinimo = parsedScore;
            }
            else
            {
                _scoreMinimo = 0.5; // Umbral estándar recomendado por Google para reCAPTCHA v3
            }
        }

        private string ObtenerValorConfiguracion(params string[] claves)
        {
            foreach (var clave in claves)
            {
                var valConfig = _configuration[clave];
                if (!string.IsNullOrWhiteSpace(valConfig))
                    return valConfig.Trim();

                var valEnv = Environment.GetEnvironmentVariable(clave);
                if (!string.IsNullOrWhiteSpace(valEnv))
                    return valEnv.Trim();
            }

            // Búsqueda insensible a mayúsculas/minúsculas en variables de entorno del sistema operativo (Linux/Windows)
            try
            {
                var envVars = Environment.GetEnvironmentVariables();
                foreach (var clave in claves)
                {
                    string claveNorm = clave.Replace("__", ":");
                    foreach (System.Collections.DictionaryEntry de in envVars)
                    {
                        var k = de.Key?.ToString();
                        if (k == null) continue;
                        string kNorm = k.Replace("__", ":");
                        if (string.Equals(k, clave, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(kNorm, claveNorm, StringComparison.OrdinalIgnoreCase))
                        {
                            var v = de.Value?.ToString();
                            if (!string.IsNullOrWhiteSpace(v))
                                return v.Trim();
                        }
                    }
                }
            }
            catch
            {
                // Ignorar excepciones al enumerar variables
            }

            return string.Empty;
        }

        public string ObtenerSiteKey()
        {
            return _siteKey;
        }

        public bool EstaConfigurado()
        {
            return !string.IsNullOrWhiteSpace(_siteKey) && !string.IsNullOrWhiteSpace(_secretKey);
        }

        public double ObtenerScoreMinimo()
        {
            return _scoreMinimo;
        }

        public async Task<RecaptchaVerificationResult> ValidarTokenAsync(
            string? token,
            string? accionEsperada = null,
            string? ipRemota = null)
        {
            var resultado = new RecaptchaVerificationResult();

            // 1. Manejo seguro de credenciales no configuradas
            if (!EstaConfigurado())
            {
                if (_environment.IsDevelopment())
                {
                    _logger.LogWarning("Google reCAPTCHA no está configurado (faltan RECAPTCHA_SITE_KEY o RECAPTCHA_SECRET_KEY). Operando en modo fallback permisivo para desarrollo local.");
                    resultado.Valido = true;
                    resultado.ModoSimuladoOFallback = true;
                    resultado.Score = 1.0;
                    resultado.Accion = accionEsperada;
                    return resultado;
                }
                else
                {
                    // En producción (Northflank), la falta de configuración NUNCA debe permitir eludir la seguridad
                    _logger.LogCritical("Google reCAPTCHA no está configurado en producción. Se rechaza la solicitud por seguridad.");
                    resultado.Valido = false;
                    resultado.Mensaje = "El servicio de verificación de seguridad no está configurado adecuadamente en el servidor.";
                    return resultado;
                }
            }

            // 2. Token nulo o vacío
            if (string.IsNullOrWhiteSpace(token))
            {
                resultado.Valido = false;
                resultado.Mensaje = "Por favor completa la verificación de seguridad.";
                return resultado;
            }

            // 3. Comunicación con el endpoint oficial de verificación de Google
            try
            {
                var parametros = new Dictionary<string, string>
                {
                    { "secret", _secretKey.Trim() },
                    { "response", token.Trim() }
                };

                if (!string.IsNullOrWhiteSpace(ipRemota))
                {
                    parametros.Add("remoteip", ipRemota.Trim());
                }

                using var contenido = new FormUrlEncodedContent(parametros);
                var respuesta = await _httpClient.PostAsync(SiteverifyUrl, contenido);

                if (!respuesta.IsSuccessStatusCode)
                {
                    _logger.LogError("El servicio de Google reCAPTCHA respondió con código HTTP no exitoso: {StatusCode}", respuesta.StatusCode);
                    resultado.Valido = false;
                    resultado.Mensaje = "Error temporal al conectar con el servicio de verificación de seguridad. Intenta nuevamente.";
                    return resultado;
                }

                var cuerpoJson = await respuesta.Content.ReadAsStringAsync();
                var opciones = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var respuestaApi = JsonSerializer.Deserialize<RecaptchaApiResponse>(cuerpoJson, opciones);

                if (respuestaApi == null)
                {
                    _logger.LogError("Respuesta nula o malformada al deserializar respuesta de Google reCAPTCHA.");
                    resultado.Valido = false;
                    resultado.Mensaje = "Respuesta no válida del servicio de verificación de seguridad.";
                    return resultado;
                }

                resultado.CodigosError = respuestaApi.ErrorCodes ?? Array.Empty<string>();
                resultado.Hostname = respuestaApi.Hostname;
                resultado.Accion = respuestaApi.Action;
                resultado.Score = respuestaApi.Score ?? 1.0;

                // 4. Comprobar resultado booleano de Google
                if (!respuestaApi.Success)
                {
                    resultado.Valido = false;

                    if (Array.Exists(resultado.CodigosError, err => err == "timeout-or-duplicate"))
                    {
                        resultado.Mensaje = "El token de seguridad ha expirado o ya fue utilizado. Por favor completa la verificación nuevamente.";
                    }
                    else if (Array.Exists(resultado.CodigosError, err => err == "invalid-input-response"))
                    {
                        resultado.Mensaje = "La verificación de seguridad es inválida o ha sido manipulada.";
                    }
                    else
                    {
                        resultado.Mensaje = "Verificación de seguridad no completada. Por favor intenta nuevamente.";
                    }

                    _logger.LogWarning("Verificación Google reCAPTCHA rechazada: {Errores}", string.Join(", ", resultado.CodigosError));
                    return resultado;
                }

                // 5. Validación de Score (reCAPTCHA v3)
                if (respuestaApi.Score.HasValue && respuestaApi.Score.Value < _scoreMinimo)
                {
                    _logger.LogWarning("Puntuación reCAPTCHA insuficiente: {Score:F2} (umbral mínimo: {Umbral:F2}) para la acción '{Accion}'",
                        respuestaApi.Score.Value, _scoreMinimo, respuestaApi.Action ?? "N/A");
                    resultado.Valido = false;
                    resultado.Mensaje = "Se ha detectado actividad sospechosa. Por favor intenta nuevamente.";
                    return resultado;
                }

                // 6. Validación de Acción esperada (reCAPTCHA v3)
                if (!string.IsNullOrWhiteSpace(accionEsperada) && !string.IsNullOrWhiteSpace(respuestaApi.Action))
                {
                    if (!string.Equals(respuestaApi.Action, accionEsperada, StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("Acción reCAPTCHA discordante: recibida '{Recibida}', esperada '{Esperada}'",
                            respuestaApi.Action, accionEsperada);
                        resultado.Valido = false;
                        resultado.Mensaje = "La acción de seguridad no coincide con el formulario enviado.";
                        return resultado;
                    }
                }

                // 7. Validación de Hostname (si está configurado)
                if (!string.IsNullOrWhiteSpace(_hostnameEsperado) && !string.IsNullOrWhiteSpace(respuestaApi.Hostname))
                {
                    bool hostnameValido = string.Equals(respuestaApi.Hostname, _hostnameEsperado, StringComparison.OrdinalIgnoreCase);

                    // En desarrollo local tolerar localhost / 127.0.0.1 / testkey
                    if (!hostnameValido && _environment.IsDevelopment())
                    {
                        hostnameValido = string.Equals(respuestaApi.Hostname, "localhost", StringComparison.OrdinalIgnoreCase)
                                         || string.Equals(respuestaApi.Hostname, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                                         || string.Equals(respuestaApi.Hostname, "testkey.google.com", StringComparison.OrdinalIgnoreCase);
                    }

                    if (!hostnameValido)
                    {
                        _logger.LogWarning("Hostname reCAPTCHA no autorizado: recibido '{Recibido}', esperado '{Esperado}'",
                            respuestaApi.Hostname, _hostnameEsperado);
                        resultado.Valido = false;
                        resultado.Mensaje = "El origen del token de seguridad no corresponde a este sitio.";
                        return resultado;
                    }
                }

                // Verificación exitosa
                resultado.Valido = true;
                return resultado;
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, "Tiempo de espera agotado al conectar con Google reCAPTCHA.");
                // En timeout de red, permitir fallback controlado solo en desarrollo; en producción rechazar
                if (_environment.IsDevelopment())
                {
                    resultado.Valido = true;
                    resultado.ModoSimuladoOFallback = true;
                    resultado.Mensaje = "Verificación omitida por timeout de conexión con Google reCAPTCHA en desarrollo.";
                    return resultado;
                }
                else
                {
                    resultado.Valido = false;
                    resultado.Mensaje = "No fue posible verificar la seguridad debido a un tiempo de espera agotado. Intenta de nuevo.";
                    return resultado;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Excepción inesperada al validar token de Google reCAPTCHA.");
                resultado.Valido = false;
                resultado.Mensaje = "Ocurrió un error inesperado al procesar la verificación de seguridad.";
                return resultado;
            }
        }

        private class RecaptchaApiResponse
        {
            [JsonPropertyName("success")]
            public bool Success { get; set; }

            [JsonPropertyName("score")]
            public double? Score { get; set; }

            [JsonPropertyName("action")]
            public string? Action { get; set; }

            [JsonPropertyName("challenge_ts")]
            public string? ChallengeTs { get; set; }

            [JsonPropertyName("hostname")]
            public string? Hostname { get; set; }

            [JsonPropertyName("error-codes")]
            public string[] ErrorCodes { get; set; } = Array.Empty<string>();
        }
    }
}

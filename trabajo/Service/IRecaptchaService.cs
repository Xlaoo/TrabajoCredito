using System;
using System.Threading.Tasks;

namespace trabajo.Service
{
    /// <summary>
    /// Resultado estructurado de la verificación de un token de Google reCAPTCHA v3 emitido por el cliente.
    /// Contiene el estado de validez, la puntuación calculada por el modelo de riesgo de Google (0.0 a 1.0),
    /// la acción evaluada y los diagnósticos correspondientes.
    /// </summary>
    public class RecaptchaVerificationResult
    {
        /// <summary>Indica si el token superó todas las validaciones (éxito de Google, score >= umbral, acción y hostname).</summary>
        public bool Valido { get; set; }

        /// <summary>Mensaje informativo o de error asociado al proceso de validación.</summary>
        public string Mensaje { get; set; } = string.Empty;

        /// <summary>Puntuación de riesgo asignada por Google reCAPTCHA v3 (1.0 = interacción muy probablemente humana; 0.0 = bot).</summary>
        public double Score { get; set; }

        /// <summary>Nombre de la acción ejecutada en el cliente según fue reportada por Google.</summary>
        public string? Accion { get; set; }

        /// <summary>Nombre de dominio o hostname de origen desde el cual se generó el token.</summary>
        public string? Hostname { get; set; }

        /// <summary>Códigos de error retornados por la API siteverify de Google si la verificación falló.</summary>
        public string[] CodigosError { get; set; } = Array.Empty<string>();

        /// <summary>Indica si se aplicó un modo de fallback simulado permitido únicamente en entornos de desarrollo local.</summary>
        public bool ModoSimuladoOFallback { get; set; }
    }

    /// <summary>
    /// Interfaz del servicio de verificación de integridad y prevención de tráfico automatizado malicioso
    /// basado en Google reCAPTCHA v3 para operaciones sensibles (inicio de sesión, registro y recuperación de clave).
    /// </summary>
    public interface IRecaptchaService
    {
        /// <summary>
        /// Valida un token de respuesta reCAPTCHA v3 de forma asíncrona contra la API oficial siteverify de Google.
        /// </summary>
        /// <param name="token">Token generado por el SDK cliente en el navegador.</param>
        /// <param name="accionEsperada">Nombre de la acción que debe coincidir obligatoriamente (ej. "iniciar_sesion").</param>
        /// <param name="ipRemota">Dirección IP de origen de la conexión del cliente (opcional).</param>
        /// <returns>Objeto <see cref="RecaptchaVerificationResult"/> con los detalles de la evaluación.</returns>
        Task<RecaptchaVerificationResult> ValidarTokenAsync(string? token, string? accionEsperada = null, string? ipRemota = null);

        /// <summary>Obtiene la clave pública (Site Key) configurada para su uso en el frontend.</summary>
        string ObtenerSiteKey();

        /// <summary>Determina si las claves pública y privada de reCAPTCHA están correctamente configuradas.</summary>
        bool EstaConfigurado();

        /// <summary>Obtiene el umbral de puntuación mínima aceptada para considerar una interacción legítima.</summary>
        double ObtenerScoreMinimo();
    }
}

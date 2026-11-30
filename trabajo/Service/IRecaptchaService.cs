using System;
using System.Threading.Tasks;

namespace trabajo.Service
{
    public class RecaptchaVerificationResult
    {
        public bool Valido { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public double Score { get; set; }
        public string? Accion { get; set; }
        public string? Hostname { get; set; }
        public string[] CodigosError { get; set; } = Array.Empty<string>();
        public bool ModoSimuladoOFallback { get; set; }
    }

    public interface IRecaptchaService
    {
        Task<RecaptchaVerificationResult> ValidarTokenAsync(string? token, string? accionEsperada = null, string? ipRemota = null);
        string ObtenerSiteKey();
        bool EstaConfigurado();
        double ObtenerScoreMinimo();
    }
}

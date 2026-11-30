using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using trabajo.Models;

namespace trabajo.Controllers
{
    /// <summary>
    /// Controlador base para vistas estándar, políticas de privacidad y gestión centralizada de errores no controlados.
    /// </summary>
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        /// <summary>
        /// Inicializa el controlador inyectando el registrador de eventos del sistema.
        /// </summary>
        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Presenta la vista principal por defecto para usuarios autenticados.
        /// </summary>
        public IActionResult Index()
        {
            // Obtiene la identidad del usuario actual desde el contexto HTTP
            ClaimsPrincipal claimsUser = HttpContext.User;
            String nombreUsuario = "";

            // Si el usuario está autenticado, extrae su nombre registrado en los claims
            if (claimsUser.Identity.IsAuthenticated)
            {
                nombreUsuario = claimsUser.Claims.Where(c => c.Type == ClaimTypes.Name)
                    .Select(c => c.Value).SingleOrDefault();
            }

            // Pasa el nombre a la vista para su visualización
            ViewData["nombreUsuario"] = nombreUsuario;

            // Retorna la vista correspondiente
            return View();
        }

        /// <summary>
        /// Presenta las políticas de privacidad y tratamiento de datos de la plataforma.
        /// </summary>
        public IActionResult Privacy()
        {
            // Retorna la vista informativa de privacidad
            return View();
        }

        /// <summary>
        /// Manejador global de excepciones HTTP 500 y fallos de ejecución.
        /// Emite un identificador de seguimiento único (TraceIdentifier) sin exponer detalles internos de la infraestructura.
        /// </summary>
        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            // Retorna la vista de error encapsulando el ID de traza de la solicitud fallida
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        /// <summary>
        /// Finaliza la sesión del usuario desvinculando la cookie de autenticación.
        /// </summary>
        public async Task<IActionResult> CerrarSeccion()
        {
            // Revoca y elimina la cookie de autenticación del esquema por defecto
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            // Redirige al usuario hacia la pantalla de inicio de sesión
            return RedirectToAction("IniciarSesion", "Login");
        }
    }
}

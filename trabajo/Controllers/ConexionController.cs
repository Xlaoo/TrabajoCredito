using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using trabajo.Models;

namespace trabajo.Controllers
{
    /// <summary>
    /// Controlador responsable del latido (heartbeat) y sincronización del estado de conexión de los usuarios activos.
    /// Actualiza periódicamente la marca de tiempo de 'UltimaConexion' en la base de datos y expulsa sesiones de usuarios desactivados.
    /// </summary>
    [Authorize]
    public class ConexionController : Controller
    {
        private readonly UsuarioContext _context;

        /// <summary>
        /// Inicializa el controlador con el contexto de datos.
        /// </summary>
        public ConexionController(UsuarioContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Endpoint invocado periódicamente vía AJAX para renovar la presencia en línea del usuario autenticado.
        /// Valida que la cuenta permanezca activa en la base de datos; si fue bloqueada, revoca la sesión de inmediato.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Actualizar()
        {
            // Extrae el correo del usuario autenticado a partir de las claims de la cookie
            var correo =
                User.FindFirst(ClaimTypes.Email)?.Value ??
                User.FindFirst("Correo")?.Value ??
                User.FindFirst("correo")?.Value ??
                User.Identity?.Name;

            // Si no se encuentra un identificador válido en las claims, deniega la petición
            if (string.IsNullOrWhiteSpace(correo))
            {
                return Unauthorized();
            }

            // Localiza la cuenta del usuario en la base de datos MySQL
            var usuario = await _context.Usuario
                .FirstOrDefaultAsync(x => x.Correo == correo);

            // Si el registro ya no existe en el sistema, responde con Unauthorized
            if (usuario == null)
            {
                return Unauthorized();
            }

            // Si la cuenta ha sido deshabilitada administrativamente, revoca la autenticación
            if (!usuario.EstadoActivo)
            {
                await HttpContext.SignOutAsync();
                return Unauthorized();
            }

            // Actualiza la estampa de tiempo indicando presencia activa
            usuario.UltimaConexion = DateTime.Now;

            // Persiste la fecha de última conexión en MySQL
            await _context.SaveChangesAsync();

            // Retorna confirmación exitosa con la información de estado actualizada
            return Json(new
            {
                ok = true,
                idUsuario = usuario.Id,
                rol = usuario.Rol,
                ultimaConexion = usuario.UltimaConexion
            });
        }
    }
}
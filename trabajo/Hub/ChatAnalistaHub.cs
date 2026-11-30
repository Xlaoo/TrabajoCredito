using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;
using trabajo.Models;

namespace trabajo.Hubs
{
    /// <summary>
    /// Hub de SignalR para la comunicación bidireccional y en tiempo real entre el Administrador y los Analistas.
    /// Restringido estrictamente a los roles "Analista" y "Administrador" para evitar accesos no autorizados.
    /// </summary>
    [Authorize(Roles = "Analista,Administrador")]
    public class ChatAnalistaHub : Hub
    {
        private readonly UsuarioContext _context;

        public ChatAnalistaHub(UsuarioContext context)
        {
            _context = context;
        }

        public async Task UnirseConversacion(int idAdministrador, int idAnalista)
        {
            var dni = Context.User?.FindFirst("Dni")?.Value;
            var usuarioActual = _context.Usuario.FirstOrDefault(x => x.Dni == dni);

            if (Context.User?.IsInRole("Analista") == true)
            {
                if (usuarioActual != null)
                {
                    idAnalista = usuarioActual.Id;
                }
                if (idAdministrador <= 0)
                {
                    idAdministrador = _context.Usuario.FirstOrDefault(x => x.Rol == "Administrador")?.Id ?? 0;
                }
            }
            else if (Context.User?.IsInRole("Administrador") == true)
            {
                if (usuarioActual != null)
                {
                    idAdministrador = usuarioActual.Id;
                }
                if (idAnalista <= 0)
                {
                    idAnalista = _context.Usuario.FirstOrDefault(x => x.Rol == "Analista")?.Id ?? 0;
                }
            }
            else
            {
                return;
            }

            string grupo = $"admin_{idAdministrador}_analista_{idAnalista}";
            await Groups.AddToGroupAsync(Context.ConnectionId, grupo);
        }

        // ==========================================
        // SEGURIDAD: remitenteRol se determina en el SERVIDOR
        // desde ClaimTypes.Role. No se acepta como parámetro del cliente
        // para evitar suplantación de rol en mensajes del Hub.
        // ==========================================
        public async Task EnviarMensaje(int idAdministrador, int idAnalista, string mensaje)
        {
            if (string.IsNullOrWhiteSpace(mensaje) || mensaje.Trim().Length > 2000) return;

            var dni = Context.User?.FindFirst("Dni")?.Value;
            var usuarioActual = _context.Usuario.FirstOrDefault(x => x.Dni == dni);

            if (Context.User?.IsInRole("Analista") == true)
            {
                if (usuarioActual != null)
                {
                    idAnalista = usuarioActual.Id;
                }
                if (idAdministrador <= 0)
                {
                    idAdministrador = _context.Usuario.FirstOrDefault(x => x.Rol == "Administrador")?.Id ?? 0;
                }
            }
            else if (Context.User?.IsInRole("Administrador") == true)
            {
                if (usuarioActual != null)
                {
                    idAdministrador = usuarioActual.Id;
                }
                if (idAnalista <= 0)
                {
                    idAnalista = _context.Usuario.FirstOrDefault(x => x.Rol == "Analista")?.Id ?? 0;
                }
            }
            else
            {
                return;
            }

            // El rol del remitente lo determina el servidor, no el cliente.
            string remitenteRol = Context.User?.IsInRole("Administrador") == true ? "Administrador" : "Analista";

            var nuevoMensaje = new MensajeAdminAnalista
            {
                IdAdministrador = idAdministrador,
                IdAnalista = idAnalista,
                RemitenteRol = remitenteRol,
                Mensaje = mensaje.Trim(),
                FechaEnvio = DateTime.Now,
                Leido = false
            };

            _context.MENSAJE_ADMIN_ANALISTA.Add(nuevoMensaje);
            await _context.SaveChangesAsync();

            string grupo = $"admin_{idAdministrador}_analista_{idAnalista}";

            await Clients.Group(grupo).SendAsync("RecibirMensaje", new
            {
                idMensaje = nuevoMensaje.IdMensaje,
                remitenteRol = nuevoMensaje.RemitenteRol,
                mensaje = nuevoMensaje.Mensaje,
                fechaEnvio = nuevoMensaje.FechaEnvio.ToString("dd/MM/yyyy hh:mm tt")
            });
        }
    }
}
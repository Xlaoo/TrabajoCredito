using Microsoft.EntityFrameworkCore;
using trabajo.Models;

namespace trabajo.Service
{
    /// <summary>
    /// Implementación de los servicios de gestión de usuarios sobre Entity Framework Core.
    /// Ejecuta autenticación segura mediante BCrypt y actualiza dinámicamente hashes legados hacia estándares modernos.
    /// </summary>
    public class UsuariService : IusuarioServices
    {
        private readonly UsuarioContext _Context;

        /// <summary>
        /// Inicializa el servicio inyectando el contexto de base de datos MySQL.
        /// </summary>
        /// <param name="context">Instancia de <see cref="UsuarioContext"/>.</param>
        public UsuariService(UsuarioContext context)
        {
            _Context = context;
        }

        /// <summary>
        /// Localiza un usuario por correo y valida su contraseña mediante verificación criptográfica resistente a ataques de diccionario.
        /// </summary>
        public async Task<Usuario?> GetUsuario(string Correo, string Clave)
        {
            // Consulta asíncrona en la tabla de usuarios buscando por dirección de correo
            var usuario = await _Context.Usuario
                .FirstOrDefaultAsync(u => u.Correo == Correo);

            // Verifica si el usuario existe y si la contraseña ingresada coincide con el hash
            if (usuario != null && utilidades.VerifyPassword(Clave, usuario.clave))
            {
                // Comprueba si el hash almacenado pertenece al formato legado SHA-256 para migrarlo
                if (!utilidades.EsHashBCrypt(usuario.clave))
                {
                    try
                    {
                        // Regenera el hash usando BCrypt moderno (Work Factor 12)
                        usuario.clave = utilidades.HashPassword(Clave);

                        // Persiste la actualización de seguridad en MySQL
                        await _Context.SaveChangesAsync();
                    }
                    catch
                    {
                        // Se omite el error de actualización para no interrumpir el inicio de sesión del usuario
                    }
                }
                return usuario;
            }

            // Credenciales incorrectas o usuario inexistente
            return null;
        }

        public async Task<Usuario> SaveUsuario(Usuario usuario)
        {
            // Agrega la nueva entidad de usuario al ChangeTracker del contexto
            _Context.Usuario.Add(usuario);

            // Confirma y ejecuta la inserción en la base de datos MySQL
            await _Context.SaveChangesAsync();

            // Retorna la entidad persistida con su ID autogenerado
            return usuario;
        }
    }
}

using trabajo.Models;

namespace trabajo.Service
{
    /// <summary>
    /// Contrato de operaciones de acceso a datos y autenticación de usuarios.
    /// Define los métodos para la búsqueda de credenciales y la persistencia de nuevos perfiles en la base de datos.
    /// </summary>
    public interface IusuarioServices
    {
        /// <summary>
        /// Busca un usuario por correo electrónico y verifica su contraseña mediante el algoritmo BCrypt.
        /// </summary>
        /// <param name="Correo">Correo electrónico del usuario.</param>
        /// <param name="Clave">Contraseña en texto plano a verificar contra el hash almacenado.</param>
        /// <returns>Entidad <see cref="Usuario"/> autenticada o null si las credenciales son incorrectas.</returns>
        Task<Usuario?> GetUsuario(String Correo, String Clave);

        /// <summary>
        /// Registra y persiste una nueva entidad de usuario en la base de datos.
        /// </summary>
        /// <param name="usuario">Instancia del usuario a guardar con sus datos normalizados.</param>
        /// <returns>Instancia persistida del usuario.</returns>
        Task<Usuario> SaveUsuario(Usuario usuario);
       
    }
}

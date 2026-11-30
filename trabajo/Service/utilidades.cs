using System;
using System.Security.Cryptography;
using System.Text;

namespace trabajo.Service
{
    /// <summary>
    /// Utilidades criptográficas globales para la protección de secretos de autenticación.
    /// Provee hashing con sal independiente mediante BCrypt (Work Factor 12) y migración segura desde SHA-256.
    /// </summary>
    public class utilidades
    {
        private const int BCRYPT_WORK_FACTOR = 12;

        /// <summary>
        /// Genera un hash seguro utilizando BCrypt con factor de costo 12 y sal aleatoria independiente.
        /// </summary>
        public static string HashPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new ArgumentException("La contraseña no puede estar vacía.", nameof(password));
            }
            return BCrypt.Net.BCrypt.HashPassword(password, workFactor: BCRYPT_WORK_FACTOR);
        }

        /// <summary>
        /// Determina si un hash almacenado corresponde al formato modular de BCrypt ($2a$, $2b$, $2y$, $2x$).
        /// </summary>
        public static bool EsHashBCrypt(string? hash)
        {
            if (string.IsNullOrWhiteSpace(hash))
            {
                return false;
            }
            return hash.Length == 60 && (hash.StartsWith("$2a$") || hash.StartsWith("$2b$") || hash.StartsWith("$2y$") || hash.StartsWith("$2x$"));
        }

        /// <summary>
        /// Comprueba la contraseña contra el hash almacenado.
        /// Soporta tanto BCrypt moderno como SHA-256 legado para permitir migración transparente.
        /// </summary>
        public static bool VerifyPassword(string password, string? hashAlmacenado)
        {
            // Rechaza inmediatamente si la contraseña o el hash están vacíos
            if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(hashAlmacenado))
            {
                return false;
            }

            // 1. Evaluación mediante BCrypt con verificación de sal embebida
            if (EsHashBCrypt(hashAlmacenado))
            {
                try
                {
                    // Comprobación criptográfica del algoritmo BCrypt
                    return BCrypt.Net.BCrypt.Verify(password, hashAlmacenado);
                }
                catch
                {
                    return false;
                }
            }

            // 2. Compatibilidad con SHA-256 legado usando comparación en tiempo constante (Anti-Timing Attacks)
            if (hashAlmacenado.Length == 64)
            {
                // Calcula el hash SHA-256 de la contraseña ingresada
                string hashSha256 = EncriptarClave(password);

                // Compara bytes con FixedTimeEquals para mitigar ataques de canal lateral por análisis de tiempo
                return CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(hashSha256),
                    Encoding.UTF8.GetBytes(hashAlmacenado)
                );
            }

            // Hash no reconocido o formato incompatible
            return false;
        }

        /// <summary>
        /// Función heredada para generar hash SHA-256.
        /// Se conserva para soporte de tokens OTP temporales de sesión y verificación de hashes legados.
        /// </summary>
        public static string EncriptarClave(string clave)
        {
            if (clave == null) return string.Empty;
            StringBuilder sb = new StringBuilder();

            using (SHA256 hash = SHA256.Create())
            {
                Encoding enc = Encoding.UTF8;

                byte[] result = hash.ComputeHash(enc.GetBytes(clave));

                foreach (byte b in result)
                {
                    sb.Append(b.ToString("x2"));
                }
            }

            return sb.ToString();
        }
    }
}

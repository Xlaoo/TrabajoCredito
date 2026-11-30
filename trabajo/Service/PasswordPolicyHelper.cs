using System;
using System.Collections.Generic;
using System.Linq;

namespace trabajo.Service
{
    /// <summary>
    /// Representa el resultado detallado de la evaluación de políticas de seguridad sobre una contraseña.
    /// Contiene indicadores individuales para cada requisito y un mensaje explicativo en caso de incumplimiento.
    /// </summary>
    public class PasswordValidationResult
    {
        /// <summary>Indica si la contraseña cumple de forma satisfactoria con todos los criterios de seguridad exigidos.</summary>
        public bool EsValida { get; set; }

        /// <summary>Indica si la contraseña posee al menos la longitud mínima requerida (12 caracteres).</summary>
        public bool LongitudMinima { get; set; }

        /// <summary>Indica si la contraseña incluye al menos un carácter alfabético en mayúscula.</summary>
        public bool TieneMayuscula { get; set; }

        /// <summary>Indica si la contraseña incluye al menos un carácter alfabético en minúscula.</summary>
        public bool TieneMinuscula { get; set; }

        /// <summary>Indica si la contraseña incluye al menos un carácter numérico (0-9).</summary>
        public bool TieneNumero { get; set; }

        /// <summary>Indica si la contraseña incluye al menos un símbolo o carácter especial no alfanumérico.</summary>
        public bool TieneSimbolo { get; set; }

        /// <summary>Indica si la contraseña coincide con un diccionario conocido de contraseñas débiles o comprometidas.</summary>
        public bool EsComunOComprometida { get; set; }

        /// <summary>Mensaje de error descriptivo presentado al usuario cuando la contraseña no es válida.</summary>
        public string MensajeError { get; set; } = string.Empty;
    }

    /// <summary>
    /// Asistente utilitario para la validación y aplicación estricta de políticas de contraseñas seguras
    /// conforme a las directrices de seguridad OWASP ASVS (Mínimo 12 caracteres, complejidad y verificación de diccionario).
    /// </summary>
    public static class PasswordPolicyHelper
    {
        public const int MinimoCaracteres = 12;

        private static readonly HashSet<string> ContrasenasComunes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Password1234!",
            "Contrasena123!",
            "123456789012!",
            "CrediPlus123!",
            "CrediPlus1234!",
            "Admin1234567!",
            "Bienvenido123!",
            "Password2026!"
        };

        /// <summary>
        /// Evalúa una contraseña contra el conjunto de políticas de seguridad corporativas:
        /// longitud mínima de 12 caracteres, mayúscula, minúscula, número, símbolo y ausencia en listas de contraseñas débiles.
        /// </summary>
        /// <param name="clave">Texto en claro de la contraseña proporcionada por el usuario.</param>
        /// <returns>Objeto <see cref="PasswordValidationResult"/> con el desglose del cumplimiento de cada regla.</returns>
        public static PasswordValidationResult Validar(string? clave)
        {
            // Inicializa la estructura de resultados de evaluación
            var resultado = new PasswordValidationResult();

            // Comprueba que la contraseña contenga caracteres válidos y no sea nula o vacía
            if (string.IsNullOrWhiteSpace(clave))
            {
                resultado.EsValida = false;
                resultado.MensajeError = "La contraseña no puede estar vacía.";
                return resultado;
            }

            // Evalúa individualmente cada una de las directrices de complejidad técnica
            resultado.LongitudMinima = clave.Length >= MinimoCaracteres;
            resultado.TieneMayuscula = clave.Any(char.IsUpper);
            resultado.TieneMinuscula = clave.Any(char.IsLower);
            resultado.TieneNumero = clave.Any(char.IsDigit);
            resultado.TieneSimbolo = clave.Any(ch => !char.IsLetterOrDigit(ch) && !char.IsWhiteSpace(ch));
            resultado.EsComunOComprometida = ContrasenasComunes.Contains(clave.Trim());

            // Valida el cumplimiento del estándar de longitud mínima (12 caracteres)
            if (!resultado.LongitudMinima)
            {
                resultado.EsValida = false;
                resultado.MensajeError = $"La contraseña debe tener mínimo {MinimoCaracteres} caracteres.";
                return resultado;
            }

            // Valida la existencia de al menos un carácter alfabético en mayúscula
            if (!resultado.TieneMayuscula)
            {
                resultado.EsValida = false;
                resultado.MensajeError = "La contraseña debe incluir al menos una letra mayúscula.";
                return resultado;
            }

            // Valida la existencia de al menos un carácter alfabético en minúscula
            if (!resultado.TieneMinuscula)
            {
                resultado.EsValida = false;
                resultado.MensajeError = "La contraseña debe incluir al menos una letra minúscula.";
                return resultado;
            }

            // Valida la existencia de al menos un número del 0 al 9
            if (!resultado.TieneNumero)
            {
                resultado.EsValida = false;
                resultado.MensajeError = "La contraseña debe incluir al menos un número.";
                return resultado;
            }

            // Valida la presencia de símbolos o caracteres especiales
            if (!resultado.TieneSimbolo)
            {
                resultado.EsValida = false;
                resultado.MensajeError = "La contraseña debe incluir al menos un carácter especial o símbolo (!@#$%&*?_-+).";
                return resultado;
            }

            // Valida que no pertenezca a la lista de contraseñas débiles o comúnmente atacadas
            if (resultado.EsComunOComprometida)
            {
                resultado.EsValida = false;
                resultado.MensajeError = "Esta contraseña es demasiado común o insegura. Por favor elige otra combinación.";
                return resultado;
            }

            // Contraseña aprobada exitosamente según la política de seguridad
            resultado.EsValida = true;
            return resultado;
        }
    }
}

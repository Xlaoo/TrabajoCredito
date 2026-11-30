using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace trabajo.Models
{
    /// <summary>
    /// Entidad de dominio que representa a los usuarios del sistema CrediPlus.
    /// Almacena datos biográficos, credenciales cifradas con BCrypt, roles RBAC ("Cliente", "Analista", "Administrador"),
    /// configuración de notificaciones y parámetros de seguridad biométrica de voz y TOTP.
    /// </summary>
    [Table("usuario")]
    public class Usuario
    {
        /// <summary>Identificador único autonumérico del usuario en la base de datos MySQL.</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Nombres completos del usuario.</summary>
        public string Nombre { get; set; } = null!;

        /// <summary>Apellidos completos del usuario.</summary>
        public string Apellido { get; set; } = null!;

        /// <summary>Documento Nacional de Identidad (8 dígitos numéricos peruanos).</summary>
        public string Dni { get; set; } = null!;

        /// <summary>Número de teléfono celular (9 dígitos peruanos, comenzando con 9).</summary>
        public string Celular { get; set; } = null!;

        /// <summary>Correo electrónico institucional o personal para notificaciones y recuperación.</summary>
        public string Correo { get; set; } = null!;

        /// <summary>Hash modular seguro de la contraseña generado mediante BCrypt.</summary>
        public string clave { get; set; } = null!;

        /// <summary>Rol de autorización del usuario en el sistema: "Cliente", "Analista" o "Administrador".</summary>
        public string Rol { get; set; } = null!;

        /// <summary>Fecha y hora de registro del usuario en la plataforma.</summary>
        public DateTime FechaRegistro { get; set; }

        /// <summary>Género declarado por el usuario ("Masculino" o "Femenino").</summary>
        public string? Genero { get; set; }

        /// <summary>Estado de habilitación del usuario. Si es false, se deniega el acceso a la plataforma.</summary>
        public bool EstadoActivo { get; set; }

        /// <summary>Fecha y hora del último inicio de sesión registrado.</summary>
        public DateTime? UltimaConexion { get; set; }

        /// <summary>Preferencia para recibir alertas transaccionales por correo electrónico.</summary>
        public bool NotificacionCorreo { get; set; } = true;

        /// <summary>Preferencia para recibir notificaciones en la campana del sistema.</summary>
        public bool NotificacionSistema { get; set; } = true;

        /// <summary>Preferencia para recibir recordatorios de vencimiento de cuotas.</summary>
        public bool NotificacionRecordatorio { get; set; } = false;

        // ==========================================
        // SEGURIDAD POR VOZ Y TOTP
        // ==========================================

        /// <summary>Clave secreta en Base32 para la generación de códigos TOTP.</summary>
        public string? TotpSecret { get; set; }

        /// <summary>Indica si el segundo factor por TOTP está activado.</summary>
        public bool TotpHabilitado { get; set; }

        /// <summary>Frase de desafío grabada por el usuario para su biometría vocal.</summary>
        public string? FraseVoz { get; set; }

        /// <summary>Ruta relativa al archivo de audio patrón de referencia.</summary>
        public string? AudioRegistro { get; set; }

        /// <summary>Vector numérico de embedding vocal generado por el modelo de IA ONNX.</summary>
        public byte[]? EmbeddingVoz { get; set; }

        /// <summary>Indica si la verificación biométrica de voz es obligatoria para iniciar sesión.</summary>
        public bool VozHabilitadaLogin { get; set; }
    }
}

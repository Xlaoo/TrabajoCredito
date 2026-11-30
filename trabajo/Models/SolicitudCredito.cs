using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad de dominio que representa una solicitud formal de crédito formulada por un cliente.
    /// Registra el capital solicitado, el plazo acordado, la tasa de interés, el estado transaccional
    /// ("Pendiente", "En Evaluación", "Aprobado", "Rechazado", "Cancelado") y sus relaciones financieras.
    /// </summary>
    [Table("solicitud_credito")]
    public class SolicitudCredito
    {
        /// <summary>Identificador primario de la solicitud en la base de datos MySQL.</summary>
        [Key]
        public int Id_Solicitud { get; set; }

        /// <summary>Código comercial público asignado correlativamente a la solicitud (ej. "SOL-2026-0001").</summary>
        public string NumeroSolicitud { get; set; }

        /// <summary>Monto monetario de capital requerido por el cliente en Soles (S/).</summary>
        public decimal MontoSolicitado { get; set; }

        /// <summary>Plazo de amortización acordado en meses.</summary>
        public int PlazoMeses { get; set; }

        /// <summary>Tasa de interés total proyectada aplicada a la operación.</summary>
        public decimal InteresEstimado { get; set; }

        /// <summary>Fecha y hora de registro de la solicitud.</summary>
        public DateTime FechaSolicitud { get; set; }

        /// <summary>Estado del ciclo de vida de la solicitud: "Pendiente", "En Evaluación", "Aprobado", "Rechazado" o "Cancelado".</summary>
        public string Estado { get; set; }

        /// <summary>Identificador del cliente titular de la solicitud (clave foránea a Usuario).</summary>
        public int Usuario_Id_Usuario { get; set; }

        /// <summary>Navegación al usuario titular.</summary>
        [ForeignKey("Usuario_Id_Usuario")]
        public Usuario USUARIO { get; set; }

        /// <summary>Perfil financiero e ingresos acreditados asociados a esta solicitud.</summary>
        public PerfilFinanciero PERFIL_FINANCIERO { get; set; }

        /// <summary>Indicador de alerta visual para el analista ante nuevas revisiones.</summary>
        public bool NotificacionVistaAnalista { get; set; }

        /// <summary>Indicador de revisión pendiente para el panel de gestión.</summary>
        public bool RevisionPendienteVista { get; set; }

        /// <summary>Indicador de edición de propuestas visualizada.</summary>
        public bool NotificacionEdicionVista { get; set; }

        /// <summary>Colección de registros de historial crediticio referenciados.</summary>
        public virtual ICollection<HistorialCredito> HISTORIAL_CREDITOS { get; set; }

        /// <summary>Trazabilidad histórica de cambios de estado auditados.</summary>
        public virtual ICollection<HistorialEstado> HISTORIAL_ESTADOS { get; set; } = new List<HistorialEstado>();

        /// <summary>Conversaciones y mensajes de soporte o analista asociados a la solicitud.</summary>
        public virtual ICollection<Mensaje> MENSAJES { get; set; } = new List<Mensaje>();
    }
}
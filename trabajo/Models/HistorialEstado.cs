using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad de trazabilidad y auditoría cronológica de los cambios de estado experimentados por una solicitud de crédito.
    /// Registra cada transición ("Pendiente", "En Evaluación", "Aprobado", "Rechazado", "Cancelado"), el motivo y la marca de tiempo.
    /// </summary>
    [Table("historial_estado")]
    public class HistorialEstado
    {
        /// <summary>Identificador correlativo del evento histórico.</summary>
        [Key]
        public int Id_Historial { get; set; }

        /// <summary>Estado transaccional asignado en este punto del ciclo de vida.</summary>
        public string EstadoActual { get; set; }

        /// <summary>Explicación o fundamento del cambio de estado (ej. "Aprobado por comité", "Desistimiento voluntario").</summary>
        public string MotivoCambio { get; set; }

        /// <summary>Fecha y hora exacta en que se registró la transición de estado.</summary>
        public DateTime FechaCambio { get; set; }

        /// <summary>Identificador de la solicitud crediticia afectada.</summary>
        public int? SOLICITUD_CREDITO_Id_Solicitud { get; set; }

        /// <summary>Referencia de navegación a la solicitud principal.</summary>
        [ForeignKey("SOLICITUD_CREDITO_Id_Solicitud")]
        public virtual SolicitudCredito SOLICITUD_CREDITO { get; set; }
    }
}
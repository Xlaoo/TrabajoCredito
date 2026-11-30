using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad de auditoría para el registro de cancelaciones de solicitudes de crédito en etapa de evaluación.
    /// Almacena el motivo de desistimiento, la fecha exacta y el rol responsable ("Cliente" o "Analista").
    /// </summary>
    [Table("cancelacion_evaluacion")]
    public class CancelacionEvaluacion
    {
        /// <summary>Identificador único de la cancelación.</summary>
        [Key]
        public int Id_Cancelacion { get; set; }

        /// <summary>Identificador de la solicitud de crédito cancelada.</summary>
        public int? IdSolicitud { get; set; }

        /// <summary>Monto monetario de la solicitud al momento de ser cancelada.</summary>
        public decimal MontoSolicitado { get; set; }

        /// <summary>Motivo o justificación declarada para la cancelación.</summary>
        public string MotivoCancelacion { get; set; }

        /// <summary>Fecha y hora en que se consumó la cancelación.</summary>
        public DateTime FechaCancelacion { get; set; }

        /// <summary>Rol del usuario que originó la cancelación ("Cliente", "Analista" o "Administrador").</summary>
        public string Responsable { get; set; }
    }
}
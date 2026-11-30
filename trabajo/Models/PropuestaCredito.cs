using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad que representa las alternativas crediticias formuladas por el analista durante la evaluación.
    /// Define combinaciones de capital prestable y plazos, destacando la opción recomendada según scoring.
    /// </summary>
    [Table("PROPUESTA_CREDITO")]
    public class PropuestaCredito
    {
        /// <summary>Identificador correlativo de la propuesta formulada.</summary>
        [Key]
        public int Id_Propuesta { get; set; }

        /// <summary>Identificador de la solicitud crediticia evaluada.</summary>
        public int SOLICITUD_CREDITO_Id_Solicitud { get; set; }

        /// <summary>Monto de crédito propuesto en Soles (S/).</summary>
        public decimal Monto { get; set; }

        /// <summary>Plazo de amortización sugerido en meses.</summary>
        public int PlazoMeses { get; set; }

        /// <summary>Indica si el analista marca esta opción como la óptima para la capacidad de pago del cliente.</summary>
        public bool EsRecomendada { get; set; }

        /// <summary>Fecha y hora de registro de la propuesta.</summary>
        public DateTime FechaRegistro { get; set; }

        /// <summary>Navegación hacia la solicitud de crédito vinculada.</summary>
        [ForeignKey("SOLICITUD_CREDITO_Id_Solicitud")]
        public virtual SolicitudCredito SOLICITUD_CREDITO { get; set; }
    }
}
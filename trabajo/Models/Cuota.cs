using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad de dominio que representa cada una de las cuotas periódicas de amortización del cronograma de crédito.
    /// Almacena capital, interés, seguros, saldo remanente, fecha de vencimiento y estado de pago ("Pendiente", "Pagado", "Vencido").
    /// </summary>
    [Table("cuota")]
    public class Cuota
    {
        /// <summary>Identificador único de la cuota.</summary>
        [Key]
        public int Id_Cuota { get; set; }

        /// <summary>Número correlativo de cuota dentro del cronograma (ej. 1, 2, 3...).</summary>
        public int NumeroCuota { get; set; }

        /// <summary>Monto monetario exigible de la cuota en Soles (S/).</summary>
        public decimal? MontoCuota { get; set; }

        /// <summary>Saldo deudor remanente posterior a este periodo.</summary>
        public decimal? SaldoPendiente { get; set; }

        /// <summary>Fecha oficial de vencimiento programado de la cuota.</summary>
        public DateTime FechaVencimiento { get; set; }

        /// <summary>Días de cómputo del periodo correspondiente.</summary>
        public int? Dias { get; set; }

        /// <summary>Porción de la cuota destinada a amortización de capital.</summary>
        public decimal? Capital { get; set; }

        /// <summary>Porción de la cuota correspondiente a intereses compensatorios.</summary>
        public decimal? Interes { get; set; }

        /// <summary>Cargos adicionales o comisiones operativas.</summary>
        public decimal? Comisiones { get; set; }

        /// <summary>Cargos correspondientes a seguro de desgravamen u otros.</summary>
        public decimal? Seguros { get; set; }

        /// <summary>Fecha límite y perentoria para el abono sin penalidad.</summary>
        public DateTime FechaLimitePago { get; set; }

        /// <summary>Estado de recaudación de la cuota: "Pendiente", "Pagado" o "Vencido".</summary>
        public string Estado { get; set; }

        /// <summary>Clave foránea hacia la solicitud de crédito originadora.</summary>
        public int SOLICITUD_CREDITO_Id_Solicitud { get; set; }

        /// <summary>Navegación a la solicitud de crédito vinculada.</summary>
        [ForeignKey("SOLICITUD_CREDITO_Id_Solicitud")]
        public SolicitudCredito SOLICITUD_CREDITO { get; set; }
    }
} 
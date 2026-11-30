using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace prestamoscreditos.Models
{
    /// <summary>
    /// Entidad transaccional que registra los abonos y pagos de cuotas efectuados por los clientes.
    /// Contiene el código de operación bancario, monto amortizado, medio de pago y estado de conciliación ("Pendiente validación", "Aprobado", "Rechazado").
    /// </summary>
    [Table("pago_cuota")]
    public class PagoCuota
    {
        /// <summary>Identificador primario de la transacción de pago.</summary>
        [Key]
        public int Id_PagoCuota { get; set; }

        /// <summary>Identificador de la cuota amortizada.</summary>
        public int Id_Cuota { get; set; }

        /// <summary>Monto monetario abonado por el cliente (S/).</summary>
        public decimal MontoPagado { get; set; }

        /// <summary>Canal de pago utilizado (ej. "Transferencia", "Yape", "Plin").</summary>
        public string MetodoPago { get; set; }

        /// <summary>Código o número de operación único emitido por la entidad receptora.</summary>
        public string CodigoOperacion { get; set; }

        /// <summary>Institución bancaria receptora del abono.</summary>
        public string EntidadPago { get; set; }

        /// <summary>Fecha y hora en que se registró el comprobante de pago.</summary>
        public DateTime FechaPago { get; set; }

        /// <summary>Estado de validación operativa: "Pendiente validación", "Aprobado" o "Rechazado".</summary>
        public string Estado { get; set; }
    }
}
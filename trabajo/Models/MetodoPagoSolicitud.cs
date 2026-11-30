using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad que registra los datos de la cuenta de destino o billetera electrónica elegida por el cliente
    /// para el desembolso de los fondos en caso de aprobación de su solicitud de crédito.
    /// </summary>
    [Table("metodo_pago_solicitud")]
    public class MetodoPagoSolicitud
    {
        /// <summary>Identificador primario del método de desembolso.</summary>
        [Key]
        public int Id_MetodoPago { get; set; }

        /// <summary>Canal de desembolso seleccionado (ej. "Transferencia bancaria", "Yape", "Plin").</summary>
        public string MetodoPago { get; set; }

        /// <summary>Institución financiera o entidad receptora (ej. "BCP", "BBVA", "Interbank", "Yape", "Plin").</summary>
        public string EntidadPago { get; set; }

        /// <summary>Número de cuenta bancaria, CCI o número telefónico asociado a la billetera.</summary>
        public string NumeroCuentaPago { get; set; }

        /// <summary>Nombre y apellidos completos del titular de la cuenta de destino.</summary>
        public string TitularCuenta { get; set; }

        /// <summary>Identificador de la solicitud de crédito asociada.</summary>
        public int SOLICITUD_CREDITO_Id_Solicitud { get; set; }
    }
}
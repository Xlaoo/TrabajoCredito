using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad que representa los mensajes de chat interactivo intercambiados entre el cliente y el analista de crédito.
    /// Soporta texto enriquecido, adjuntos de imágenes con control de acceso IDOR, estado de lectura y fecha de envío.
    /// </summary>
    public class Mensaje
    {
        /// <summary>Identificador correlativo del mensaje.</summary>
        [Key]
        public int Id_Mensaje { get; set; }

        /// <summary>Identificador de la solicitud crediticia en torno a la cual se produce la conversación.</summary>
        public int SOLICITUD_CREDITO_Id_Solicitud { get; set; }

        /// <summary>Rol o identificador del remitente ("Cliente" o "Analista").</summary>
        public string Remitente { get; set; }

        /// <summary>Contenido textual del mensaje.</summary>
        [Column("Mensaje")]
        public string MensajeTexto { get; set; }

        /// <summary>Ruta relativa al archivo de imagen adjunto (si se envió un comprobante o foto).</summary>
        public string? Imagen { get; set; }

        /// <summary>Fecha y hora de transmisión del mensaje.</summary>
        public DateTime FechaEnvio { get; set; }

        /// <summary>Indica si el destinatario ha visualizado el mensaje.</summary>
        public bool Leido { get; set; }

        /// <summary>Navegación hacia la solicitud de crédito asociada.</summary>
        [ForeignKey("SOLICITUD_CREDITO_Id_Solicitud")]
        public SolicitudCredito SOLICITUD_CREDITO { get; set; }
    }
}
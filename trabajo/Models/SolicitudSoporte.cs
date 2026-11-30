using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad que registra los requerimientos o solicitudes de soporte técnico elevadas por analistas hacia el administrador.
    /// </summary>
    [Table("solicitud_soporte")]
    public class SolicitudSoporte
    {
        /// <summary>Identificador primario de la solicitud de soporte.</summary>
        [Key]
        public int Id_Soporte { get; set; }

        /// <summary>Identificador del analista solicitante.</summary>
        public int Id_Analista { get; set; }

        /// <summary>Asunto descriptivo del requerimiento.</summary>
        public string Asunto { get; set; } = "";

        /// <summary>Detalle o mensaje con la explicación del soporte solicitado.</summary>
        public string Mensaje { get; set; } = "";

        /// <summary>Estado de atención: "Pendiente", "En Atención" o "Resuelto".</summary>
        public string Estado { get; set; } = "Pendiente";

        /// <summary>Fecha y hora de emisión del ticket de soporte.</summary>
        public DateTime FechaEnvio { get; set; }

        /// <summary>Indica si el administrador ha visualizado la solicitud.</summary>
        public bool Leido { get; set; } = false;
    }
}
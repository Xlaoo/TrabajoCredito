using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace prestamoscreditos.Models
{
    /// <summary>
    /// Entidad que registra las reseñas, retroalimentación y calificaciones de servicio emitidas por los clientes (1 a 5 estrellas).
    /// </summary>
    [Table("comentario_cliente")]
    public class ComentarioCliente
    {
        /// <summary>Identificador correlativo del comentario.</summary>
        [Key]
        public int Id_Comentario { get; set; }

        /// <summary>Puntuación otorgada del 1 al 5.</summary>
        public int Calificacion { get; set; }

        /// <summary>Texto del testimonio o retroalimentación del cliente.</summary>
        public string Comentario { get; set; }

        /// <summary>Fecha y hora en que se publicó la reseña.</summary>
        public DateTime FechaComentario { get; set; }

        /// <summary>Identificador del cliente autor del comentario.</summary>
        public int Usuario_Id { get; set; }

        /// <summary>Indica si el analista ya visualizó la reseña en su panel de calificaciones.</summary>
        public bool VistaAnalista { get; set; }
    }
}
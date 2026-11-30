using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using trabajo.Models;

/// <summary>
/// Entidad que representa los registros históricos de créditos previos del solicitante en el sistema bancario.
/// Proporciona los datos de comportamiento de pago que consume el motor de evaluación crediticia.
/// </summary>
[Table("historial_crediticio")]
public class HistorialCredito
{
    /// <summary>Identificador primario del antecedente crediticio.</summary>
    [Key]
    public int Id_Historial { get; set; }

    /// <summary>Nombre de la entidad bancaria o financiera otorgante (ej. "BCP", "BBVA", "Interbank").</summary>
    public string Banco { get; set; }

    /// <summary>Capital prestado en la operación histórica (S/).</summary>
    public decimal Monto { get; set; }

    /// <summary>Plazo original contratado en meses.</summary>
    public int PlazoMeses { get; set; }

    /// <summary>Estado del crédito histórico: "Pagado", "Activo" o "Vencido".</summary>
    public string EstadoCredito { get; set; }

    /// <summary>Modalidad o categoría crediticia (ej. "Personal", "Hipotecario", "Vehicular").</summary>
    public string TipoCredito { get; set; }

    /// <summary>Cantidad de cuotas debidamente amortizadas a la fecha.</summary>
    public int CuotasPagadas { get; set; }

    /// <summary>Fecha de desembolso original del crédito.</summary>
    public DateTime? FechaInicio { get; set; }

    /// <summary>Fecha de término o liquidación de la obligación.</summary>
    public DateTime? FechaFin { get; set; }

    /// <summary>Clave foránea hacia la solicitud de crédito analizada.</summary>
    public int SOLICITUD_CREDITO_Id_Solicitud { get; set; }

    /// <summary>Navegación hacia la solicitud de crédito vinculada.</summary>
    [ForeignKey("SOLICITUD_CREDITO_Id_Solicitud")]
    public SolicitudCredito SOLICITUD_CREDITO { get; set; }
}
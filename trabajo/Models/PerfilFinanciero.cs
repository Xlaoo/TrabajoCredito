using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace trabajo.Models
{
    /// <summary>
    /// Entidad que almacena los antecedentes socioeconómicos y financieros declarados por el cliente al postular a un crédito.
    /// Incluye ingresos, egresos, créditos vigentes, actividad laboral, destino del financiamiento y nivel de riesgo asignado.
    /// </summary>
    [Table("perfil_financiero")]
    public class PerfilFinanciero
    {
        /// <summary>Identificador único del perfil financiero.</summary>
        [Key]
        public int Id_PerfilFinanciero { get; set; }

        /// <summary>Ingreso económico mensual neto comprobado o declarado por el cliente (S/).</summary>
        public decimal IngresoMensual { get; set; }

        /// <summary>Gastos y obligaciones fijas mensuales declaradas (S/).</summary>
        public decimal EgresoMensual { get; set; }

        /// <summary>Indica si el solicitante mantiene otras obligaciones o deudas activas en el sistema financiero.</summary>
        public bool OtrosCreditos { get; set; }

        /// <summary>Profesión, oficio o rubro de ocupación principal del solicitante.</summary>
        public string Ocupacion { get; set; }

        /// <summary>Destino comercial o personal del crédito solicitado (ej. "Negocio", "Educación", "Consumo").</summary>
        public string MotivoPrestamo { get; set; }

        /// <summary>Fecha y hora de creación del perfil financiero.</summary>
        public DateTime FechaRegistro { get; set; }

        /// <summary>Nivel de riesgo crediticio calculado por el motor de evaluación ("Bajo", "Medio", "Alto", "Crítico").</summary>
        public string? NivelRiesgo { get; set; }

        /// <summary>Clave foránea hacia la solicitud de crédito relacionada.</summary>
        public int SOLICITUD_CREDITO_Id_Solicitud { get; set; }

        /// <summary>Navegación a la solicitud de crédito titular.</summary>
        [ForeignKey("SOLICITUD_CREDITO_Id_Solicitud")]
        public SolicitudCredito SOLICITUD_CREDITO { get; set; }
    }
}
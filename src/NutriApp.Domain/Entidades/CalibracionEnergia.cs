namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-12 - 08.1 · Cada vez que se evaluó la calibración del gasto: con qué datos, qué se esperaba, qué pasó en la
/// báscula y qué factor quedó. Sirve para explicar cada cambio de meta y para medir el error de la predicción
/// (con y sin calibrar) en la evaluación con usuarios. Tabla: "CalibracionesEnergia".
/// </summary>
public class CalibracionEnergia
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Perfil</summary>
    public int PerfilId { get; set; }

    /// <summary>Día de la evaluación (fin de la ventana; uno por día)</summary>
    public DateOnly Fecha { get; set; }

    /// <summary>Inicio de la ventana evaluada</summary>
    public DateOnly Desde { get; set; }

    /// <summary>Pesos registrados dentro de la ventana</summary>
    public int PesosUsados { get; set; }

    /// <summary>Días con las 4 comidas registradas ÷ días de la ventana (0 a 1)</summary>
    public decimal Adherencia { get; set; }

    /// <summary>Promedio de kcal registradas en los días completos (vacío si no hubo)</summary>
    public decimal? KcalConsumidasPromedio { get; set; }

    /// <summary>Gasto calculado sin calibrar (TMB × actividad) con el peso medio de la ventana [kcal/día]</summary>
    public decimal GastoEstimadoKcal { get; set; }

    /// <summary>Gasto que explica el peso real: kcal consumidas + kg perdidos × 7700 / días (vacío si no se calculó)</summary>
    public decimal? GastoRealKcal { get; set; }

    /// <summary>Cambio de peso real en la ventana según la tendencia [kg] (negativo = bajó)</summary>
    public decimal? CambioRealKg { get; set; }

    /// <summary>Cambio que predecía el factor que estaba vigente [kg]</summary>
    public decimal? CambioPredichoKg { get; set; }

    /// <summary>Cambio que predecía la fórmula sin calibrar (factor 1) [kg]</summary>
    public decimal? CambioPredichoSinCalibrarKg { get; set; }

    /// <summary>Factor antes de esta evaluación</summary>
    public decimal FactorAnterior { get; set; }

    /// <summary>Factor después (igual al anterior si no hubo cambio)</summary>
    public decimal Factor { get; set; }

    /// <summary>"ajustado", "sin_cambio", "en_limite", "poca_adherencia" o "bajada_rapida"</summary>
    public string Motivo { get; set; } = string.Empty;

    /// <summary>Texto que se muestra a la persona</summary>
    public string Explicacion { get; set; } = string.Empty;

    /// <summary>Momento del cálculo</summary>
    public DateTime CreadoEn { get; set; }

    // Navegación
    public PerfilUsuario Perfil { get; set; } = null!;
}

/// <summary>Valores de CalibracionesEnergia.Motivo (CHECK en la base).</summary>
public static class MotivoCalibracion
{
    public const string Ajustado = "ajustado";
    public const string SinCambio = "sin_cambio";
    public const string PocaAdherencia = "poca_adherencia";
    public const string BajadaRapida = "bajada_rapida";
    /// <summary>La fórmula sigue fallando pero el factor ya está en factor_min o factor_max.</summary>
    public const string EnLimite = "en_limite";
    /// <summary>No se guarda: se vuelve a intentar con el siguiente peso.</summary>
    public const string PocosPesos = "pocos_pesos";
}

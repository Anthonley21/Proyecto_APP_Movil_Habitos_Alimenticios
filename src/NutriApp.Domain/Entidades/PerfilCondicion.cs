namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-09.2 · Condiciones de salud sin regla que tiene la persona, con lo que le indicó su médico (varios a varios).
/// Es un dato de salud sensible (LOPDP): sale en "mis datos" y se borra con la cuenta.
/// Tabla: "PerfilesCondiciones".
/// </summary>
public class PerfilCondicion
{
    /// <summary>Perfil</summary>
    public int PerfilId { get; set; }

    /// <summary>Condición (CondicionesSalud)</summary>
    public int CondicionId { get; set; }

    /// <summary>Lo que indicó el médico, en palabras de la persona (opcional, máximo 300 caracteres)</summary>
    public string? IndicacionMedica { get; set; }

    /// <summary>Día en que se marcó la condición (no cambia si solo se edita la indicación)</summary>
    public DateOnly RegistradaEn { get; set; }

    // Navegación
    public PerfilUsuario Perfil { get; set; } = null!;
    public CondicionSalud Condicion { get; set; } = null!;
}

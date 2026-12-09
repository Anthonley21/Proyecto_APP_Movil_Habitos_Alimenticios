namespace NutriApp.Mobile.Core.Catalogos;

/// <summary>Una opción de una lista: clave que se envía a la API, título y descripción para la pantalla.</summary>
public sealed record OpcionCatalogo(string Clave, string Titulo, string Descripcion = "");

/// <summary>
/// ACT-13 · Listas fijas que la pantalla del perfil necesita. Son las mismas de la API:
/// niveles de actividad (parametros_motor.json, "factores_actividad"), objetivos (PerfilSolicitud.Objetivo)
/// y los 9 alérgenos de la tabla Alergenos (ACT-03; la API no tiene un endpoint para listarlos).
/// </summary>
public static class Catalogos
{
    public static readonly IReadOnlyList<OpcionCatalogo> NivelesActividad =
    [
        new("sedentario", "Sedentaria", "Trabajo sentado, sin ejercicio"),
        new("ligero", "Ligera", "Ejercicio ligero 1 a 3 días por semana"),
        new("moderado", "Moderada", "Ejercicio moderado 3 a 5 días por semana"),
        new("activo", "Activa", "Ejercicio intenso 6 a 7 días por semana"),
        new("muy_activo", "Muy activa", "Trabajo físico pesado o entrenamiento dos veces al día"),
    ];

    public static readonly IReadOnlyList<OpcionCatalogo> Objetivos =
    [
        new("bajar", "Bajar", "Bajar de peso"),
        new("mantener", "Mantener", "Mantener mi peso"),
        new("subir", "Subir", "Subir de peso"),
    ];

    /// <summary>Id de la tabla Alergenos → nombre.</summary>
    public static readonly IReadOnlyList<(int Id, string Nombre)> Alergenos =
    [
        (1, "gluten"), (2, "lácteos"), (3, "huevo"), (4, "maní"), (5, "frutos secos"),
        (6, "pescado"), (7, "mariscos"), (8, "soya"), (9, "ajonjolí"),
    ];

    public static string TituloNivel(string clave) =>
        NivelesActividad.FirstOrDefault(n => n.Clave == clave)?.Titulo ?? clave;

    public static string DescripcionNivel(string clave) =>
        NivelesActividad.FirstOrDefault(n => n.Clave == clave)?.Descripcion ?? "";

    public static string TextoObjetivo(string clave) =>
        Objetivos.FirstOrDefault(o => o.Clave == clave)?.Descripcion ?? clave;
}

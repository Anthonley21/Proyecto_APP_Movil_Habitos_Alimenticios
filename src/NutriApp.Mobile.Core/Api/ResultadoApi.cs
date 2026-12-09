namespace NutriApp.Mobile.Core.Api;

/// <summary>
/// Resultado de una llamada a la API, sin excepciones: la pantalla decide qué mostrar.
/// <see cref="Errores"/> trae los errores por campo (clave en minúsculas: "edad", "contrasena"…).
/// </summary>
public sealed class ResultadoApi<T>
{
    public bool Exito { get; private init; }
    public T? Datos { get; private init; }
    /// <summary>Código HTTP (0 = no hubo respuesta).</summary>
    public int Estado { get; private init; }
    /// <summary>Mensaje para la persona (vacío si todo salió bien).</summary>
    public string Mensaje { get; private init; } = "";
    public IReadOnlyDictionary<string, string> Errores { get; private init; } = new Dictionary<string, string>();
    public bool SinConexion => Estado == 0;

    public static ResultadoApi<T> Bien(T datos, int estado) => new() { Exito = true, Datos = datos, Estado = estado };

    public static ResultadoApi<T> Fallo(int estado, string mensaje, IReadOnlyDictionary<string, string>? errores = null) =>
        new() { Estado = estado, Mensaje = mensaje, Errores = errores ?? new Dictionary<string, string>() };

    /// <summary>Primer error de uno de los campos indicados, o "".</summary>
    public string ErrorDe(params string[] campos)
    {
        foreach (var c in campos)
            if (Errores.TryGetValue(c.ToLowerInvariant(), out var m))
                return m;
        return "";
    }
}

using System.Security.Cryptography;
using System.Text;

namespace NutriApp.Api.Seguridad;

/// <summary>
/// ACT-23 · Claves del equipo que viven solo en variables de entorno del servidor (nunca en el repo): la del estudio
/// (<c>Estudio__Clave</c>, ACT-21) y la de administración de avisos (<c>Admin__Clave</c>). Se comparan en tiempo
/// constante para que no se pueda adivinar la clave midiendo cuánto tarda la respuesta.
/// </summary>
public static class ClaveServidor
{
    /// <summary>Largo mínimo: con menos, la clave se considera no configurada y el endpoint no existe (404).</summary>
    public const int LargoMinimo = 24;

    public static bool Configurada(string? clave) => !string.IsNullOrWhiteSpace(clave) && clave.Length >= LargoMinimo;

    public static bool Coincide(string clave, string? enviada)
    {
        var a = Encoding.UTF8.GetBytes(clave);
        var b = Encoding.UTF8.GetBytes(enviada ?? "");
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }
}

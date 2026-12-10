using System.Globalization;
using System.Security.Cryptography;

namespace NutriApp.Mobile.Core.Agua;

/// <summary>
/// ACT-19 · Huella de la foto del vaso (la imagen no sale del teléfono). La API la guarda en FotosAgua y no acepta la
/// misma foto dos veces: el mismo archivo (SHA-256), la misma fecha de toma del EXIF o, sin EXIF, la misma imagen
/// guardada otra vez (hash perceptual).
/// </summary>
public sealed record HuellaFoto(
    string Sha256, long? HashPerceptual, DateTimeOffset? FechaToma, string? Marca, string? Modelo,
    int AnchoPx, int AltoPx, int TamanoBytes)
{
    public static string Sha256Hex(byte[] archivo) => Convert.ToHexString(SHA256.HashData(archivo)).ToLowerInvariant();

    /// <summary>
    /// dHash de 64 bits: la imagen en gris reducida a 9×8; cada bit dice si un píxel es más claro que el de su derecha.
    /// Resiste recompresión, cambio de tamaño y pequeños recortes.
    /// </summary>
    public static long DHash(IReadOnlyList<int> gris9x8)
    {
        if (gris9x8.Count != 72) throw new ArgumentException("Se esperan 9×8 = 72 valores de gris.", nameof(gris9x8));
        ulong h = 0;
        int bit = 0;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++, bit++)
                if (gris9x8[y * 9 + x] > gris9x8[y * 9 + x + 1])
                    h |= 1UL << bit;
        return unchecked((long)h);
    }

    /// <summary>
    /// Fecha del EXIF («2026:12:10 12:41:05», hora del teléfono, sin zona) con la zona del teléfono. null si no hay
    /// o no se entiende (capturas de pantalla, imágenes descargadas).
    /// </summary>
    public static DateTimeOffset? LeerFechaExif(string? valor, TimeSpan desfase)
    {
        if (string.IsNullOrWhiteSpace(valor) ||
            !DateTime.TryParseExact(valor.Trim(), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return null;
        return new DateTimeOffset(d, desfase);
    }
}

/// <summary>Calcula la huella de una foto (en Android también lee el EXIF y el hash perceptual).</summary>
public interface IHuellaFoto
{
    Task<HuellaFoto> CalcularAsync(byte[] archivo);
}

/// <summary>Huella mínima (sin EXIF ni hash perceptual): donde no hay Android y en las pruebas.</summary>
public sealed class HuellaBasica : IHuellaFoto
{
    public Task<HuellaFoto> CalcularAsync(byte[] archivo) =>
        Task.FromResult(new HuellaFoto(HuellaFoto.Sha256Hex(archivo), null, null, null, null, 1, 1, Math.Max(1, archivo.Length)));
}

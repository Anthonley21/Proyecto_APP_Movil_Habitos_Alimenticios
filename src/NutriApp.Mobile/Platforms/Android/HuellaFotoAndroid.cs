using Android.Graphics;
using Android.Media;
using NutriApp.Mobile.Core.Agua;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-19 · Huella de la foto en Android: SHA-256 del archivo, fecha de toma, marca y modelo del EXIF, tamaño y hash
/// perceptual (dHash 9×8 en gris). La imagen no sale del teléfono; solo la huella va a la API.
/// </summary>
public sealed class HuellaFotoAndroid : IHuellaFoto
{
    public async Task<HuellaFoto> CalcularAsync(byte[] archivo)
    {
        var sha = HuellaFoto.Sha256Hex(archivo);
        DateTimeOffset? fecha = null;
        string? marca = null, modelo = null;

        // ExifInterface(Stream) es de Android 7; con minSdk 23 se lee desde un archivo temporal
        var temporal = System.IO.Path.Combine(FileSystem.CacheDirectory, $"huella_{Guid.NewGuid():N}.jpg");
        try
        {
            await File.WriteAllBytesAsync(temporal, archivo);
            var exif = new ExifInterface(temporal);
            var desfase = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);
            fecha = HuellaFoto.LeerFechaExif(exif.GetAttribute(ExifInterface.TagDatetimeOriginal), desfase)
                 ?? HuellaFoto.LeerFechaExif(exif.GetAttribute(ExifInterface.TagDatetime), desfase);
            marca = Recortar(exif.GetAttribute(ExifInterface.TagMake));
            modelo = Recortar(exif.GetAttribute(ExifInterface.TagModel));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo leer el EXIF: {ex.Message}");   // la foto sigue sin fecha
        }
        finally
        {
            try { File.Delete(temporal); } catch { /* caché */ }
        }

        var medidas = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeByteArray(archivo, 0, archivo.Length, medidas);
        int ancho = Math.Max(1, medidas.OutWidth), alto = Math.Max(1, medidas.OutHeight);

        return new HuellaFoto(sha, HashPerceptual(archivo, ancho, alto), fecha, marca, modelo, ancho, alto, Math.Max(1, archivo.Length));
    }

    private static long? HashPerceptual(byte[] archivo, int ancho, int alto)
    {
        int muestra = 1;
        while (Math.Max(ancho, alto) / muestra > 512)
            muestra *= 2;
        using var reducida = BitmapFactory.DecodeByteArray(archivo, 0, archivo.Length, new BitmapFactory.Options { InSampleSize = muestra });
        if (reducida is null)
            return null;
        using var mini = Bitmap.CreateScaledBitmap(reducida, 9, 8, true)!;
        var px = new int[72];
        mini.GetPixels(px, 0, 9, 0, 0, 9, 8);
        var gris = px.Select(c => (((c >> 16) & 0xFF) * 299 + ((c >> 8) & 0xFF) * 587 + (c & 0xFF) * 114) / 1000).ToArray();
        return HuellaFoto.DHash(gris);
    }

    private static string? Recortar(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > 100 ? s.Trim()[..100] : s.Trim());
}

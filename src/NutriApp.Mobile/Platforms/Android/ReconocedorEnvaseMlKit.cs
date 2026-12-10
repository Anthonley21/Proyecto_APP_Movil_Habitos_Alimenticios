using Android.Runtime;
using NutriApp.Mobile.Core.Agua;
using Xamarin.Google.MLKit.Vision.Common;
using Xamarin.Google.MLKit.Vision.Label;
using Xamarin.Google.MLKit.Common.Model;
using Xamarin.Google.MLKit.Vision.Label.Custom;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-18 · Reconoce el envase con Google ML Kit Image Labeling y un modelo propio YA ENTRENADO
/// (paquete Xamarin.Google.MLKit.ImageLabeling.Custom). El modelo es Resources/Raw/modelo_envases.tflite: el MobileNetV2
/// de los ejemplos oficiales de ML Kit (github.com/googlesamples/mlkit, Apache 2.0), 631 clases entre ellas Water bottle,
/// Bottle, cup, Mug, Tumbler, Teacup. (El modelo base de ML Kit no tiene «Bottle»: por eso no reconocía las botellas.)
/// Corre en el teléfono, sin internet, sin clave y sin entrenar nada. Devuelve las etiquetas con su confianza;
/// la decisión (¿es un envase con agua?) está en <see cref="VerificacionAgua.Evaluar"/>, que se prueba sin teléfono.
/// </summary>
public sealed class ReconocedorEnvaseMlKit : IReconocedorEnvase
{
    private const int LadoMaximo = 1280;   // px: suficiente para reconocer y no gasta memoria
    private const string Modelo = "modelo_envases.tflite";
    private static string? _rutaModelo;

    /// <summary>Copia el modelo del paquete de la app a la caché una vez (ML Kit lo lee como archivo).</summary>
    private static async Task<string> RutaModeloAsync()
    {
        if (_rutaModelo is not null && File.Exists(_rutaModelo))
            return _rutaModelo;
        var ruta = Path.Combine(FileSystem.CacheDirectory, Modelo);
        await using (var origen = await FileSystem.OpenAppPackageFileAsync(Modelo))
        await using (var destino = File.Create(ruta))
            await origen.CopyToAsync(destino);
        return _rutaModelo = ruta;
    }

    private static async Task<IImageLabeler> CrearEtiquetadorAsync()
    {
        var modelo = new LocalModel.Builder();
        modelo.SetAbsoluteFilePath(await RutaModeloAsync());
        var opciones = new CustomImageLabelerOptions.Builder(modelo.Build());
        opciones.SetConfidenceThreshold(0.2f);   // devuelve también las dudosas; el umbral real está en VerificacionAgua
        opciones.SetMaxResultCount(10);
        return ImageLabeling.GetClient(opciones.Build());
    }

    public bool Disponible => true;

    public async Task<IReadOnlyList<EtiquetaImagen>> EtiquetarAsync(Stream foto, CancellationToken ct = default)
    {
        using var memoria = new MemoryStream();
        await foto.CopyToAsync(memoria, ct);
        var bytes = memoria.ToArray();

        // La foto de la cámara puede tener 12 MP: se lee reducida
        var medidas = new global::Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
        global::Android.Graphics.BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, medidas);
        int muestra = 1;
        while (Math.Max(medidas.OutWidth, medidas.OutHeight) / muestra > LadoMaximo)
            muestra *= 2;
        var bitmap = global::Android.Graphics.BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length,
                         new global::Android.Graphics.BitmapFactory.Options { InSampleSize = muestra })
                     ?? throw new InvalidOperationException("No se pudo leer la foto.");

        var etiquetador = await CrearEtiquetadorAsync();
        var recortes = new List<global::Android.Graphics.Bitmap>();
        try
        {
            // La cámara del emulador (y algunos celulares) deja bandas negras arriba o abajo; con ellas el modelo
            // cree que es una pantalla («Display device», «Television»). Se quitan y luego se mira la foto entera y
            // recortes, porque el vaso o la botella suele ocupar poco espacio en la foto (probado con la foto de una
            // botella: entera → «Whiteboard 24 %»; recorte central → «Water bottle 97 %»).
            var limpia = SinBandasOscuras(bitmap);
            recortes.Add(limpia);
            recortes.Add(RecorteCentral(limpia, 0.7));
            recortes.Add(RecorteCentral(limpia, 0.45));
            // Cuadrícula 3×3 de recortes de la mitad del tamaño, por si el envase no está en el centro
            foreach (var fy in new[] { 0.0, 0.5, 1.0 })
                foreach (var fx in new[] { 0.0, 0.5, 1.0 })
                    recortes.Add(Recorte(limpia, 0.5, fx, fy));

            var resultados = new List<IReadOnlyList<EtiquetaImagen>>();
            foreach (var r in recortes)
                resultados.Add(await EtiquetarUnaAsync(etiquetador, r, ct));
            return VerificacionAgua.Combinar(resultados);
        }
        finally
        {
            try { (etiquetador as Java.IO.ICloseable)?.Close(); } catch { /* ya cerrado */ }
            foreach (var r in recortes.Where(r => r != bitmap).Distinct())
                r.Recycle();
            bitmap.Recycle();
        }
    }

    private static async Task<IReadOnlyList<EtiquetaImagen>> EtiquetarUnaAsync(
        IImageLabeler etiquetador, global::Android.Graphics.Bitmap bitmap, CancellationToken ct)
    {
        var imagen = InputImage.FromBitmap(bitmap, 0);
        var listo = new TaskCompletionSource<Java.Lang.Object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        etiquetador.Process(imagen)
            .AddOnSuccessListener(new AlTerminar(listo))
            .AddOnFailureListener(new AlFallar(listo));
        using var cancelar = ct.Register(() => listo.TrySetCanceled(ct));
        var resultado = await listo.Task;

        var etiquetas = new List<EtiquetaImagen>();
        if (resultado is not null)
        {
            var lista = resultado.JavaCast<Java.Util.IList>()!;
            for (int i = 0; i < lista.Size(); i++)
            {
                var e = lista.Get(i)!.JavaCast<ImageLabel>()!;
                etiquetas.Add(new EtiquetaImagen(e.Text ?? "", e.Confidence));
            }
        }
        return etiquetas;
    }

    /// <summary>Un recorte centrado que ocupa esta fracción del ancho y del alto.</summary>
    private static global::Android.Graphics.Bitmap RecorteCentral(global::Android.Graphics.Bitmap b, double fraccion) =>
        Recorte(b, fraccion, 0.5, 0.5);

    /// <summary>Un recorte de esta fracción del tamaño; fx/fy dicen dónde (0 = izquierda/arriba, 1 = derecha/abajo).</summary>
    private static global::Android.Graphics.Bitmap Recorte(global::Android.Graphics.Bitmap b, double fraccion, double fx, double fy)
    {
        int w = Math.Max(1, (int)(b.Width * fraccion)), h = Math.Max(1, (int)(b.Height * fraccion));
        return global::Android.Graphics.Bitmap.CreateBitmap(b, (int)((b.Width - w) * fx), (int)((b.Height - h) * fy), w, h)!;
    }

    /// <summary>Quita las filas y columnas casi negras de los bordes (bandas que deja la cámara).</summary>
    private static global::Android.Graphics.Bitmap SinBandasOscuras(global::Android.Graphics.Bitmap b)
    {
        int w = b.Width, h = b.Height;
        var px = new int[w * h];
        b.GetPixels(px, 0, w, 0, 0, w, h);

        bool FilaOscura(int y)
        {
            long suma = 0; int n = 0;
            for (int x = 0; x < w; x += 4) { suma += Brillo(px[y * w + x]); n++; }
            return suma / Math.Max(1, n) < 40;
        }
        bool ColumnaOscura(int x)
        {
            long suma = 0; int n = 0;
            for (int y = 0; y < h; y += 4) { suma += Brillo(px[y * w + x]); n++; }
            return suma / Math.Max(1, n) < 40;
        }

        int arriba = 0, abajo = h - 1, izq = 0, der = w - 1;
        while (arriba < abajo && FilaOscura(arriba)) arriba++;
        while (abajo > arriba && FilaOscura(abajo)) abajo--;
        while (izq < der && ColumnaOscura(izq)) izq++;
        while (der > izq && ColumnaOscura(der)) der--;

        int nw = der - izq + 1, nh = abajo - arriba + 1;
        // Si casi todo es oscuro (foto de noche) o no hay bandas, se deja como está
        if (nw < w / 4 || nh < h / 4 || (nw == w && nh == h))
            return b;
        return global::Android.Graphics.Bitmap.CreateBitmap(b, izq, arriba, nw, nh)!;
    }

    private static int Brillo(int argb) => (((argb >> 16) & 0xFF) * 3 + ((argb >> 8) & 0xFF) * 6 + (argb & 0xFF)) / 10;

    private sealed class AlTerminar(TaskCompletionSource<Java.Lang.Object?> listo)
        : Java.Lang.Object, global::Android.Gms.Tasks.IOnSuccessListener
    {
        public void OnSuccess(Java.Lang.Object? resultado) => listo.TrySetResult(resultado);
    }

    private sealed class AlFallar(TaskCompletionSource<Java.Lang.Object?> listo)
        : Java.Lang.Object, global::Android.Gms.Tasks.IOnFailureListener
    {
        public void OnFailure(Java.Lang.Exception e) =>
            listo.TrySetException(new InvalidOperationException("No se pudo analizar la foto: " + e.Message));
    }
}

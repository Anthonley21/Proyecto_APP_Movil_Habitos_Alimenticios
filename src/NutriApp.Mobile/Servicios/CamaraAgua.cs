using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Media;
using NutriApp.Mobile.Core.Agua;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-18 · Cámara y galería del teléfono (MediaPicker de .NET MAUI). La foto se copia a memoria y no se guarda en
/// ningún lado: solo se usa para reconocer el envase en el teléfono.
/// </summary>
public sealed class CamaraAgua : ICamaraAgua
{
    public bool PuedeTomarFoto => MediaPicker.Default.IsCaptureSupported;

    public async Task<Stream?> TomarFotoAsync()
    {
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            return null;
        return await Copiar(await MediaPicker.Default.CapturePhotoAsync());
    }

    public async Task<Stream?> ElegirFotoAsync()
    {
#pragma warning disable CS0618 // en .NET 10 existe PickPhotosAsync (varias); aquí basta una
        return await Copiar(await MediaPicker.Default.PickPhotoAsync());
#pragma warning restore CS0618
    }

    private static async Task<Stream?> Copiar(FileResult? archivo)
    {
        if (archivo is null)
            return null;   // la persona canceló
        await using var origen = await archivo.OpenReadAsync();
        var copia = new MemoryStream();
        await origen.CopyToAsync(copia);
        copia.Position = 0;
        return copia;
    }
}

/// <summary>Donde no hay modelo de reconocimiento (Windows): la app avisa y no registra nada.</summary>
/// <summary>ACT-19 · Donde no hay avisos del celular (Windows): la tarjeta de recordatorios lo dice.</summary>
public sealed class AvisosNoDisponibles : IAvisosAgua
{
    public bool Disponible => false;
    public Task<bool> PedirPermisoAsync() => Task.FromResult(false);
    public void Programar(TimeOnly inicio, TimeOnly fin, int intervaloMin) { }
    public void Cancelar() { }
}

/// <summary>ACT-21 · Donde no hay avisos del celular (Windows): la tarjeta de recordatorios de comidas lo dice.</summary>
public sealed class AvisosComidaNoDisponibles : NutriApp.Mobile.Core.Comidas.IAvisosComida
{
    public bool Disponible => false;
    public Task<bool> PedirPermisoAsync() => Task.FromResult(false);
    public NutriApp.Mobile.Core.Comidas.ConfiguracionAvisosComida Leer() =>
        new(false, NutriApp.Mobile.Core.Comidas.RecordatorioComida.Predeterminados);
    public void Programar(IReadOnlyList<NutriApp.Mobile.Core.Comidas.HorarioComida> horarios) { }
    public void Cancelar() { }
}

public sealed class ReconocedorNoDisponible : IReconocedorEnvase
{
    public bool Disponible => false;

    public Task<IReadOnlyList<EtiquetaImagen>> EtiquetarAsync(Stream foto, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<EtiquetaImagen>>([]);
}

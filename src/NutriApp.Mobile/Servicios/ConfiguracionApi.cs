namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-13 · Dirección de la API. En desarrollo la API corre en la PC con `dotnet run --project src/NutriApp.Api`
/// (http://localhost:5222). El emulador de Android llega a la PC por la IP especial 10.0.2.2.
/// Para un teléfono real conectado a la misma red Wi-Fi, cambia <see cref="DireccionTelefonoReal"/> por la IP de la PC
/// (ipconfig → IPv4, por ejemplo http://192.168.1.20:5222/) y pon <see cref="UsarTelefonoReal"/> en true.
/// </summary>
public static class ConfiguracionApi
{
    public const bool UsarTelefonoReal = false;
    public const string DireccionTelefonoReal = "http://192.168.1.20:5222/";

    public static readonly TimeSpan Espera = TimeSpan.FromSeconds(20);

    public static Uri Direccion =>
#if ANDROID
        new(UsarTelefonoReal ? DireccionTelefonoReal : "http://10.0.2.2:5222/");
#else
        new(UsarTelefonoReal ? DireccionTelefonoReal : "http://localhost:5222/");
#endif
}

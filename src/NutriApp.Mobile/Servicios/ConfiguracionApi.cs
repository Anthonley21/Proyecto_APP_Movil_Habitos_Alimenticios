namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-13 · Dirección de la API. En desarrollo la API corre en la PC con `dotnet run --project src/NutriApp.Api`
/// (http://localhost:5222).
///
/// ACT-17 · Cómo llega cada dispositivo a la PC (cambia <see cref="Modo"/> y vuelve a instalar la app):
///   • <see cref="Conexion.Emulador"/>: el emulador de Android llega a la PC por la IP especial 10.0.2.2.
///   • <see cref="Conexion.CableUsb"/>: celular real conectado por USB con depuración activada. Antes de abrir la app,
///     en la PC: `adb reverse tcp:5222 tcp:5222`. Así el localhost del celular es el de la PC (no hace falta Wi-Fi,
///     firewall ni IP).
///   • <see cref="Conexion.Wifi"/>: celular real en la misma red Wi-Fi que la PC. Pon la IP de la PC (ipconfig → IPv4) en
///     <see cref="IpPcWifi"/> y también en Platforms/Android/Resources/xml/network_security_config.xml, y arranca la API
///     con el perfil «red»: `dotnet run --project src/NutriApp.Api --launch-profile red`.
///   • <see cref="Conexion.Render"/>: la API publicada en Render (HTTPS), para el APK: funciona en cualquier celular con
///     internet, sin la PC. Pon la dirección del servicio en <see cref="UrlRender"/>. El plan gratuito se duerme tras
///     15 minutos sin uso y tarda cerca de un minuto en despertar: por eso la espera es mayor.
/// </summary>
public static class ConfiguracionApi
{
    public enum Conexion { Emulador, CableUsb, Wifi, Render }

    public const Conexion Modo = Conexion.Emulador;
    public const string IpPcWifi = "192.168.1.20";
    public const string UrlRender = "https://nutriapp-api.onrender.com/";

    public static readonly TimeSpan Espera = TimeSpan.FromSeconds(Modo == Conexion.Render ? 90 : 20);

    public static Uri Direccion => Modo switch
    {
        Conexion.Render => new(UrlRender),
        Conexion.Wifi => new($"http://{IpPcWifi}:5222/"),
#if ANDROID
        Conexion.Emulador => new("http://10.0.2.2:5222/"),
#endif
        _ => new("http://localhost:5222/"),
    };
}

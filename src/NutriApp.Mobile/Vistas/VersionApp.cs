namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-21.1 · La versión de la app para mostrarla en Perfil y en Ayuda: «NutriApp · versión 0.21.1». Sale de
/// ApplicationDisplayVersion en el .csproj, así que basta con cambiarla ahí.
/// </summary>
public static class VersionApp
{
    public static string Texto => $"NutriApp · versión {AppInfo.Current.VersionString}";
}

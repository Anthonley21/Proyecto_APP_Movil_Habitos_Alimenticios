using Android.App;
using Android.Content.PM;
using Android.OS;

namespace NutriApp.Mobile
{
    // ACT-16 · Arranca directo con el tema de la app (Material). Con Maui.SplashTheme, Android a veces creaba la barra de
    // pestañas (BottomNavigationView) antes de que MAUI cambiara al tema normal y la app se cerraba con
    // «This component requires that you specify a valid TextAppearance attribute». En Android 12 o más, el sistema igual
    // muestra el ícono de la app al abrirla.
    [Activity(Theme = "@style/Maui.MainTheme.NoActionBar", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
    }
}

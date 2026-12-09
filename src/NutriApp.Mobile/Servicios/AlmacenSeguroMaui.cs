using Microsoft.Maui.Storage;
using NutriApp.Mobile.Core.Sesion;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// Guarda el token con SecureStorage (Android Keystore, iOS Keychain, Windows DPAPI). Si el dispositivo no lo permite
/// (por ejemplo, un emulador sin bloqueo de pantalla configurado en algunos Android), la sesión queda solo en memoria:
/// la app funciona, pero hay que iniciar sesión cada vez que se abre.
/// </summary>
public sealed class AlmacenSeguroMaui : IAlmacenSeguro
{
    private readonly Dictionary<string, string> _memoria = new();

    public async Task<string?> LeerAsync(string clave)
    {
        try
        {
            return await SecureStorage.Default.GetAsync(clave) ?? (_memoria.TryGetValue(clave, out var v) ? v : null);
        }
        catch (Exception)
        {
            return _memoria.TryGetValue(clave, out var v) ? v : null;
        }
    }

    public async Task GuardarAsync(string clave, string valor)
    {
        _memoria[clave] = valor;
        try
        {
            await SecureStorage.Default.SetAsync(clave, valor);
        }
        catch (Exception)
        {
            // queda en memoria
        }
    }

    public void Borrar(string clave)
    {
        _memoria.Remove(clave);
        try
        {
            SecureStorage.Default.Remove(clave);
        }
        catch (Exception)
        {
            // nada que borrar
        }
    }
}

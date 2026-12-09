using NutriApp.Mobile.Core.Api;

namespace NutriApp.Mobile.Core.Sesion;

/// <summary>Almacenamiento cifrado del teléfono (en la app: SecureStorage de MAUI → Keystore / Keychain).</summary>
public interface IAlmacenSeguro
{
    Task<string?> LeerAsync(string clave);
    Task GuardarAsync(string clave, string valor);
    void Borrar(string clave);
}

/// <summary>
/// ACT-13 · Sesión de la persona: el token JWT (30 minutos) y su vencimiento, guardados en el almacenamiento
/// cifrado del teléfono. Nunca se guarda la contraseña.
/// </summary>
public sealed class SesionUsuario(IAlmacenSeguro almacen, TimeProvider? reloj = null)
{
    private const string ClaveToken = "nutriapp_token";
    private const string ClaveExpira = "nutriapp_token_expira";
    private const string ClaveCorreo = "nutriapp_correo";

    /// <summary>Margen para no usar un token que vence mientras viaja la petición.</summary>
    public static readonly TimeSpan Margen = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    public string? Token { get; private set; }
    public DateTimeOffset ExpiraEn { get; private set; }
    public string? Correo { get; private set; }

    public bool EstaActiva => Token is not null && ExpiraEn - _reloj.GetUtcNow() > Margen;

    /// <summary>Lee la sesión guardada al abrir la app. Si ya venció, la borra.</summary>
    public async Task CargarAsync()
    {
        Token = await almacen.LeerAsync(ClaveToken);
        Correo = await almacen.LeerAsync(ClaveCorreo);
        var expira = await almacen.LeerAsync(ClaveExpira);
        ExpiraEn = DateTimeOffset.TryParse(expira, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out var e) ? e : DateTimeOffset.MinValue;
        if (!EstaActiva)
            Cerrar(conservarCorreo: true);
    }

    public async Task IniciarAsync(TokenEmitido token, string correo)
    {
        Token = token.Token;
        ExpiraEn = token.ExpiraEn;
        Correo = correo;
        await almacen.GuardarAsync(ClaveToken, token.Token);
        await almacen.GuardarAsync(ClaveExpira, token.ExpiraEn.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        await almacen.GuardarAsync(ClaveCorreo, correo);
    }

    /// <summary>Borra el token. El correo se puede conservar para rellenar el inicio de sesión.</summary>
    public void Cerrar(bool conservarCorreo = false)
    {
        Token = null;
        ExpiraEn = DateTimeOffset.MinValue;
        almacen.Borrar(ClaveToken);
        almacen.Borrar(ClaveExpira);
        if (!conservarCorreo)
        {
            Correo = null;
            almacen.Borrar(ClaveCorreo);
        }
    }
}

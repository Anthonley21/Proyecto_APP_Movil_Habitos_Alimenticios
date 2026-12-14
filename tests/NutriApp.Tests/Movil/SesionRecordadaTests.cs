using System.Net;
using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-21 · «Mantener mi sesión iniciada» en la app: se envía, se guarda y se renueva.</summary>
public class SesionRecordadaTests
{
    private static TokenEmitido Token(string valor, TimeSpan dura, bool recordar) =>
        new(valor, Entorno.Hoy.Add(dura), "Bearer", recordar);

    [Fact]
    public async Task Login_con_la_casilla_marcada_la_envia_y_la_recuerda()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.OK, Token("largo", TimeSpan.FromDays(60), true));
        var vm = new LoginViewModel(e.Api, e.Navegacion, e.Sesion)
        {
            Correo = "ana@ejemplo.com", Contrasena = "ClaveSegura2026", Recordar = true,
        };

        await vm.IngresarAsync();

        using var json = JsonDocument.Parse(e.Servidor.Peticiones.Single().Cuerpo!);
        Assert.True(json.RootElement.GetProperty("recordar").GetBoolean());
        Assert.True(e.Sesion.Recordar);
        Assert.Equal("1", e.Almacen.Datos["nutriapp_recordar"]);
        Assert.Equal(Rutas.Inicio, e.Navegacion.Ultima);
    }

    [Fact]
    public async Task Sin_marcar_la_casilla_no_se_recuerda()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.OK, Token("corto", TimeSpan.FromMinutes(30), false));
        var vm = new LoginViewModel(e.Api, e.Navegacion, e.Sesion) { Correo = "ana@ejemplo.com", Contrasena = "ClaveSegura2026" };

        await vm.IngresarAsync();

        using var json = JsonDocument.Parse(e.Servidor.Peticiones.Single().Cuerpo!);
        Assert.False(json.RootElement.GetProperty("recordar").GetBoolean());
        Assert.False(e.Sesion.Recordar);
        Assert.False(e.Sesion.DebeRenovar);
    }

    [Fact]
    public async Task Al_abrir_la_app_la_sesion_recordada_sigue_y_se_renueva_cuando_le_queda_poco()
    {
        var e = new Entorno();
        await e.Sesion.IniciarAsync(Token("largo", TimeSpan.FromDays(60), true), "ana@ejemplo.com");

        // Otra apertura de la app, 10 días después: sigue la sesión y todavía no hace falta renovar
        e.Reloj.Ahora = Entorno.Hoy.AddDays(10);
        var otra = new SesionUsuario(e.Almacen, e.Reloj);
        await otra.CargarAsync();
        Assert.True(otra.EstaActiva);
        Assert.True(otra.Recordar);
        Assert.False(otra.DebeRenovar);

        // 35 días después: le quedan menos de 30, toca renovar
        e.Reloj.Ahora = Entorno.Hoy.AddDays(35);
        Assert.True(otra.DebeRenovar);
    }

    [Fact]
    public async Task Renovar_guarda_el_token_nuevo()
    {
        var e = new Entorno();
        await e.Sesion.IniciarAsync(Token("viejo", TimeSpan.FromDays(60), true), "ana@ejemplo.com");
        e.Servidor.Responder("POST", "api/cuenta/renovar", HttpStatusCode.OK, Token("nuevo", TimeSpan.FromDays(95), true));

        var r = await e.Api.RenovarSesionAsync();

        Assert.True(r.Exito);
        Assert.Equal("nuevo", e.Sesion.Token);
        Assert.True(e.Sesion.Recordar);
        Assert.Equal("viejo", e.Servidor.Peticiones.Single().Token);   // se pidió con el token que tenía
    }

    [Fact]
    public async Task Cerrar_sesion_olvida_que_era_recordada()
    {
        var e = new Entorno();
        await e.Sesion.IniciarAsync(Token("largo", TimeSpan.FromDays(60), true), "ana@ejemplo.com");

        e.Sesion.Cerrar(conservarCorreo: true);

        Assert.False(e.Sesion.Recordar);
        Assert.False(e.Almacen.Datos.ContainsKey("nutriapp_recordar"));
    }

    [Fact]
    public async Task Al_crear_la_cuenta_tambien_se_puede_recordar()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/registro", HttpStatusCode.Created, new { mensaje = "ok" });
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.OK, Token("largo", TimeSpan.FromDays(60), true));
        var vm = new RegistroViewModel(e.Api, e.Navegacion)
        {
            Correo = "ana@ejemplo.com", Contrasena = "ClaveSegura2026", AceptaDatos = true, Recordar = true,
        };

        await vm.CrearCuentaAsync();

        var login = e.Servidor.Peticiones.Single(p => p.Ruta == "api/auth/login");
        using var json = JsonDocument.Parse(login.Cuerpo!);
        Assert.True(json.RootElement.GetProperty("recordar").GetBoolean());
        Assert.True(e.Sesion.Recordar);
    }
}

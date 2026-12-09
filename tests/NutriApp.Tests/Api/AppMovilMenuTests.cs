using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.ViewModels;
using NutriApp.Tests.Movil;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-15 · Criterio del plan: «Menú del día visible en la app con la explicación de cada alternativa, que cambia según
/// lo elegido en los días anteriores». Los ViewModels y el cliente de la app contra la API completa en memoria (con el
/// catálogo real), así que también comprueba que los contratos copiados en NutriApp.Mobile.Core leen bien el menú.
/// </summary>
public class AppMovilMenuTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private async Task<(ClienteNutriApp Cliente, NavegacionFalsa Nav)> ConPerfil()
    {
        var sesion = new SesionUsuario(new AlmacenFalso());
        var cliente = new ClienteNutriApp(api.CreateClient(), sesion);
        var correo = FabricaApi.CorreoNuevo();
        Assert.True((await cliente.RegistrarAsync(new RegistroSolicitud(correo, FabricaApi.ContrasenaValida, true))).Exito);
        Assert.True((await cliente.IniciarSesionAsync(new LoginSolicitud(correo, FabricaApi.ContrasenaValida))).Exito);
        var perfil = await cliente.CrearPerfilAsync(new PerfilSolicitud("F", 30, 160m, 70m, "ligero", "bajar",
            false, false, [2], []));
        Assert.True(perfil.Exito, perfil.Mensaje);
        return (cliente, new NavegacionFalsa());
    }

    [Fact]
    public async Task Criterio_ACT15_menu_explicacion_y_elegir_desde_la_app()
    {
        var (cliente, nav) = await ConPerfil();

        // 1. Hoy: 4 comidas, sin nada elegido
        var hoy = new MenuDiaViewModel(cliente, nav);
        await hoy.AlAparecerAsync();
        Assert.Equal("", hoy.MensajeError);
        Assert.True(hoy.HayMenu);
        Assert.Equal(new[] { "Desayuno", "Almuerzo", "Merienda", "Cena" }, hoy.Comidas.Select(c => c.Titulo));
        Assert.All(hoy.Comidas, c => Assert.False(c.Elegida));
        Assert.Equal("Tu menú: Sin lácteos", hoy.Restricciones);
        Assert.Equal("0", hoy.Consumido);

        // 2. Abrir el almuerzo: de 3 a 5 tarjetas, cada una con su «¿Por qué?»
        await ((ComandoAsync)hoy.AbrirComidaComando).EjecutarAsync(hoy.Comidas[1]);
        var almuerzo = new ComidaMenuViewModel(cliente, nav);
        almuerzo.AplicarParametros(nav.Visitas[^1].Parametros!);
        await almuerzo.AlAparecerAsync();
        Assert.Equal("", almuerzo.MensajeError);
        Assert.InRange(almuerzo.Opciones.Count, 3, 5);
        foreach (var o in almuerzo.Opciones)
        {
            o.PorqueComando.Execute(null);
            Assert.True(o.MostrarPorque);
            Assert.StartsWith("Encaja en tu almuerzo", o.Resumen);
            Assert.Contains(o.Puntos, p => p.StartsWith("No contiene lácteos"));
            Assert.False(o.HayRotacion);
        }

        // 3. Elegir la segunda
        var segunda = almuerzo.Opciones[1];
        await ((ComandoAsync)segunda.ElegirComando).EjecutarAsync();
        Assert.Equal("", almuerzo.MensajeError);
        Assert.True(almuerzo.HayConfirmacion);
        Assert.True(almuerzo.HayRegistrado);
        Assert.Equal(segunda.Nombre, almuerzo.Opciones.Single(o => o.EsElegida).Nombre);

        // 4. De vuelta en Hoy: el almuerzo aparece elegido y suma a lo consumido
        await hoy.AlAparecerAsync();
        Assert.True(hoy.Comidas[1].Elegida);
        Assert.Equal(segunda.Nombre, hoy.Comidas[1].Plato);
        Assert.NotEqual("0", hoy.Consumido);
    }

    [Fact]
    public async Task El_menu_de_hoy_cambia_segun_lo_elegido_ayer()
    {
        var (cliente, nav) = await ConPerfil();
        var ayer = FabricaApi.Hoy.AddDays(-1);

        // Ayer eligió la primera opción de la cena
        var menuAyer = await cliente.ObtenerMenuAsync(ayer);
        Assert.True(menuAyer.Exito, menuAyer.Mensaje);
        var cenaAyer = menuAyer.Datos!.Comidas.Single(c => c.Comida == "cena");
        var primera = cenaAyer.Alternativas[0];
        var r = await cliente.ElegirAsync(new ElegirSolicitud(ayer, "cena", primera.Tipo, primera.Id));
        Assert.True(r.Exito, r.Mensaje);

        // Hoy la app ya no la propone. La que era segunda sigue (no necesariamente primera: al salir la elegida,
        // su grupo queda libre y puede entrar otra opción de ese grupo con mejor similitud).
        var cena = new ComidaMenuViewModel(cliente, nav);
        cena.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamComida] = "cena" });
        await cena.AlAparecerAsync();
        Assert.DoesNotContain(cena.Opciones, o => o.Datos.Tipo == primera.Tipo && o.Datos.Id == primera.Id);
        Assert.NotEqual(primera.Nombre, cena.Opciones[0].Nombre);
        Assert.Contains(cena.Opciones, o => o.Nombre == cenaAyer.Alternativas[1].Nombre);
        Assert.InRange(cena.Opciones.Count, 3, 5);
    }
}

using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.ViewModels;
using NutriApp.Tests.Movil;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-13 · Criterio del plan: «Usuario nuevo que se registra, inicia sesión y guarda su perfil».
/// Usa los mismos ViewModels y el mismo cliente HTTP de la app contra la API completa en memoria, así que también
/// comprueba que los contratos copiados en NutriApp.Mobile.Core coinciden con los de la API.
/// </summary>
public class AppMovilFlujoTests(FabricaApi api) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Criterio_ACT13_registro_login_y_perfil_desde_la_app()
    {
        var nav = new NavegacionFalsa();
        var sesion = new SesionUsuario(new AlmacenFalso());
        var cliente = new ClienteNutriApp(api.CreateClient(), sesion);
        var correo = FabricaApi.CorreoNuevo();

        // 1. Crear cuenta
        var registro = new RegistroViewModel(cliente, nav)
        {
            Correo = correo, Contrasena = FabricaApi.ContrasenaValida, AceptaDatos = true,
        };
        await registro.CrearCuentaAsync();
        Assert.Equal("", registro.MensajeError);
        // ACT-19.1: al crear la cuenta se inicia sesión sola
        Assert.Equal(Rutas.Inicio, nav.Ultima);
        Assert.True(sesion.EstaActiva);

        // 2. Iniciar sesión otra vez (cerrar y volver a entrar con el correo que recuerda el teléfono)
        sesion.Cerrar(conservarCorreo: true);
        var login = new LoginViewModel(cliente, nav, sesion);
        Assert.Equal(correo, login.Correo);
        login.Contrasena = FabricaApi.ContrasenaValida;
        await login.IngresarAsync();
        Assert.Equal("", login.MensajeError);
        Assert.Equal(Rutas.Inicio, nav.Ultima);
        Assert.True(sesion.EstaActiva);

        // 3. Sin perfil: la pantalla de inicio lleva al formulario
        var miPerfil = new MiPerfilViewModel(cliente, nav, sesion);
        await miPerfil.AlAparecerAsync();
        Assert.True(miPerfil.SinPerfil);
        Assert.Equal(Rutas.Perfil, nav.Ultima);

        // 4. Perfil en 3 pasos (el del plan: mujer, 30 años, 160 cm, 70 kg, ligera, bajar, lácteos + hipoglucemia)
        var perfil = new PerfilViewModel(cliente, nav);
        await perfil.AlAparecerAsync();
        Assert.Equal("", perfil.MensajeError);
        Assert.Equal(2, perfil.Condiciones.Count);
        perfil.ElegirSexoComando.Execute(perfil.Sexos.Single(s => s.Clave == "F"));
        perfil.EdadTexto = "30";
        perfil.EstaturaTexto = "160";
        perfil.PesoTexto = "70";
        await perfil.ContinuarAsync();
        perfil.ElegirNivelComando.Execute(perfil.NivelesActividad.Single(n => n.Clave == "ligero"));
        perfil.ElegirObjetivoComando.Execute(perfil.Objetivos.Single(o => o.Clave == "bajar"));
        await perfil.ContinuarAsync();
        perfil.AlternarAlergenoComando.Execute(perfil.Alergenos.Single(a => a.Clave == "2"));
        var hipo = perfil.Condiciones.Single(c => c.Clave == "hipoglucemia");
        hipo.Seleccionada = true;
        hipo.Indicacion = "Comer cada 3 horas";
        await perfil.ContinuarAsync();
        Assert.Equal("", perfil.MensajeError);
        Assert.Equal(Rutas.Atras, nav.Ultima);

        // 5. Resumen guardado, con la energía diaria del plan (1 410 kcal)
        await miPerfil.AlAparecerAsync();
        Assert.True(miPerfil.TienePerfil);
        Assert.Equal("Mujer", miPerfil.Sexo);
        Assert.Equal("Ligera", miPerfil.Actividad);
        Assert.Equal("lácteos", miPerfil.Alergias);
        Assert.Equal("Comer cada 3 horas", Assert.Single(miPerfil.Condiciones).Indicacion);
        Assert.Equal("1410", new string(miPerfil.KcalDia.Where(char.IsDigit).ToArray()));

        // 6. Editar: se rellena con lo guardado y se actualiza con PUT
        var editar = new PerfilViewModel(cliente, nav);
        editar.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamModo] = Rutas.ModoEditar });
        await editar.AlAparecerAsync();
        Assert.Equal("70", editar.PesoTexto);
        editar.PesoTexto = "69,5";
        for (var i = 0; i < 3; i++)
            await editar.ContinuarAsync();
        Assert.Equal("", editar.MensajeError);
        await miPerfil.AlAparecerAsync();
        Assert.Equal("69,5", miPerfil.Peso);
    }

    [Fact]
    public async Task Contrasena_debil_la_rechaza_la_api_con_su_mensaje_junto_al_campo()
    {
        var nav = new NavegacionFalsa();
        var cliente = new ClienteNutriApp(api.CreateClient(), new SesionUsuario(new AlmacenFalso()));
        // La app no deja enviarla (botón deshabilitado); aquí se envía directo para ver la respuesta de la API.
        var r = await cliente.RegistrarAsync(new RegistroSolicitud(FabricaApi.CorreoNuevo(), "debil", true));

        Assert.False(r.Exito);
        Assert.Equal(400, r.Estado);
        Assert.NotEqual("", r.ErrorDe("contrasena"));
        Assert.Empty(nav.Visitas);
    }

    [Fact]
    public async Task Token_falso_cierra_la_sesion_de_la_app()
    {
        var sesion = new SesionUsuario(new AlmacenFalso());
        await sesion.IniciarAsync(new TokenEmitido("no-es-un-jwt", DateTimeOffset.UtcNow.AddMinutes(30)), "x@pruebas.ec");
        var cliente = new ClienteNutriApp(api.CreateClient(), sesion);
        var avisos = 0;
        cliente.SesionExpirada += (_, _) => avisos++;

        var r = await cliente.ObtenerPerfilAsync();

        Assert.Equal(401, r.Estado);
        Assert.Equal(1, avisos);
        Assert.False(sesion.EstaActiva);
    }
}

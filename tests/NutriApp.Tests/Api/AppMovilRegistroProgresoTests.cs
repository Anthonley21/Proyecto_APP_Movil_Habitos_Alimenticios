using NutriApp.Mobile.Core.Agua;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.ViewModels;
using NutriApp.Tests.Movil;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-16 · Criterio del plan: «Registro de comidas y gráfico de progreso conectados a la API». Los ViewModels y el
/// cliente de la app contra la API completa en memoria (con el catálogo real): buscar → registrar → agua → progreso → peso.
/// También comprueba que los contratos copiados en NutriApp.Mobile.Core leen bien las respuestas de la API.
/// </summary>
public class AppMovilRegistroProgresoTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static readonly DateTime Mediodia = DateTime.Today.AddHours(12.5);

    private async Task<ClienteNutriApp> ConPerfil()
    {
        var cliente = new ClienteNutriApp(api.CreateClient(), new SesionUsuario(new AlmacenFalso()));
        var correo = FabricaApi.CorreoNuevo();
        Assert.True((await cliente.RegistrarAsync(new RegistroSolicitud(correo, FabricaApi.ContrasenaValida, true))).Exito);
        Assert.True((await cliente.IniciarSesionAsync(new LoginSolicitud(correo, FabricaApi.ContrasenaValida))).Exito);
        var perfil = await cliente.CrearPerfilAsync(new PerfilSolicitud("F", 30, 160m, 70m, "ligero", "bajar",
            false, false, [2], []));
        Assert.True(perfil.Exito, perfil.Mensaje);
        return cliente;
    }

    [Fact]
    public async Task Criterio_ACT16_registrar_comida_y_agua_y_verlo_en_el_progreso()
    {
        var cliente = await ConPerfil();

        // 1. Registrar: buscar «arroz» para el almuerzo y registrar 1½ porciones del primero
        var reg = new RegistrarViewModel(cliente, () => Mediodia);
        await reg.AlAparecerAsync();
        Assert.Equal("", reg.MensajeError);
        Assert.Equal("almuerzo", reg.ComidaElegida);
        Assert.False(reg.HayRegistrosHoy);

        reg.TextoBusqueda = "arroz";
        await reg.BuscarAsync();
        Assert.NotEmpty(reg.Resultados);
        Assert.All(reg.Resultados, r => Assert.Contains("arroz", r.Nombre.ToLowerInvariant()));
        var elegido = reg.Resultados[0];
        reg.SeleccionarComando.Execute(elegido);
        reg.ElegirPorcionComando.Execute(reg.Porciones.Single(p => p.Texto == "1½"));
        await ((ComandoAsync)reg.RegistrarComando).EjecutarAsync();
        Assert.Equal("", reg.MensajeError);
        Assert.StartsWith("Listo: " + elegido.Nombre, reg.Confirmacion);
        var registro = Assert.Single(reg.RegistrosHoy);
        Assert.Equal("Almuerzo · " + elegido.Nombre, registro.Titulo);

        // 2. Agua (ACT-18): dos fotos en las que se reconoce un vaso → dos vasos verificados
        var conFoto = new RegistrarViewModel(cliente, () => Mediodia, new ReconocedorDeVaso(), new CamaraDePrueba());
        await conFoto.AlAparecerAsync();
        await ((ComandoAsync)conFoto.TomarFotoAguaComando).EjecutarAsync();
        await ((ComandoAsync)conFoto.TomarFotoAguaComando).EjecutarAsync();
        Assert.Equal("", conFoto.ErrorAgua);
        Assert.Equal("2 vasos", conFoto.AguaConsumida);
        Assert.Equal(2, conFoto.AguaHoy.Count);

        // 3. Progreso: las kcal del registro, el agua y el almuerzo con su registro
        var progreso = new ProgresoViewModel(cliente);
        await progreso.AlAparecerAsync();
        Assert.Equal("", progreso.MensajeError);
        Assert.True(progreso.HayDatos);
        var kcal = (await cliente.ObtenerRegistrosAsync()).Datos!.KcalTotal;
        Assert.Equal(TextosMenu.Entero(kcal).ToString("#,0", TextosMenu.Ec), progreso.KcalConsumidas);
        Assert.StartsWith("2 de ", progreso.Agua);
        Assert.Equal(3, progreso.Macros.Count);
        Assert.Equal(4, progreso.Comidas.Count);
        Assert.True(progreso.Comidas[1].Progreso > 0);
        Assert.Equal(7, progreso.Semana.Count);
        Assert.NotEqual("—", progreso.Semana[^1].Valor);

        // 4. Peso: se registra en Registrar → Peso y se ve en Progreso
        reg.VerPesoComando.Execute(null);
        Assert.Equal("70,0 kg", reg.PesoActual);                 // el del perfil
        reg.PesoTexto = "69,5";
        await ((ComandoAsync)reg.RegistrarPesoComando).EjecutarAsync();
        Assert.Equal("", reg.ErrorPeso);
        Assert.Equal("69,5 kg", reg.PesoActual);
        await progreso.CargarAsync();
        Assert.Equal("69,5 kg", progreso.PesoActual);
        Assert.Contains(progreso.Pesos, p => p.EndsWith("69,5 kg"));

        // 5. Borrar el registro: el progreso vuelve a 0
        await ((ComandoAsync)reg.RegistrosHoy[0].BorrarComando).EjecutarAsync();
        Assert.False(reg.HayRegistrosHoy);
        await progreso.CargarAsync();
        Assert.Equal("0", progreso.KcalConsumidas);
        Assert.Equal("Aún no registras comidas hoy.", progreso.Estado);
    }

    [Fact]
    public async Task Lo_elegido_en_el_menu_aparece_en_registrar_y_en_progreso()
    {
        var cliente = await ConPerfil();
        var menu = (await cliente.ObtenerMenuAsync()).Datos!;
        var cena = menu.Comidas.Single(c => c.Comida == "cena");
        var primera = cena.Alternativas[0];
        Assert.True((await cliente.ElegirAsync(new ElegirSolicitud(null, "cena", primera.Tipo, primera.Id))).Exito);

        var reg = new RegistrarViewModel(cliente, () => Mediodia);
        await reg.AlAparecerAsync();
        Assert.Contains(reg.RegistrosHoy, r => r.Titulo.StartsWith("Cena · "));

        var progreso = new ProgresoViewModel(cliente);
        await progreso.AlAparecerAsync();
        Assert.True(progreso.Comidas[3].Progreso > 0);
    }

    private sealed class CamaraDePrueba : ICamaraAgua
    {
        // ACT-19: cada foto es distinta (la API no acepta la misma foto dos veces)
        private byte _siguiente;
        public bool PuedeTomarFoto => true;
        public Task<Stream?> TomarFotoAsync() => Task.FromResult<Stream?>(new MemoryStream([++_siguiente]));
        public Task<Stream?> ElegirFotoAsync() => TomarFotoAsync();
    }

    private sealed class ReconocedorDeVaso : IReconocedorEnvase
    {
        public bool Disponible => true;
        public Task<IReadOnlyList<EtiquetaImagen>> EtiquetarAsync(Stream foto, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<EtiquetaImagen>>([new EtiquetaImagen("Cup", 0.9)]);
    }
}

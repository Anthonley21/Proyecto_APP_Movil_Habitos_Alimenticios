using System.Net;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-20 · Guía de la primera vez: recorre las pestañas, se puede saltar y se recuerda por persona.</summary>
public class GuiaTests
{
    private const string Clave = GuiaViewModel.PrefijoClave + "ana@ejemplo.com";

    private static async Task<(Entorno E, GuiaViewModel Guia)> Crear()
    {
        var e = await new Entorno().ConSesionAsync();
        return (e, new GuiaViewModel(e.Almacen, e.Sesion, e.Navegacion));
    }

    [Fact]
    public async Task La_primera_vez_empieza_en_Hoy()
    {
        var (_, guia) = await Crear();

        await guia.IniciarSiCorrespondeAsync();

        Assert.True(guia.Activa);
        Assert.Equal(0, guia.Indice);
        Assert.Equal(0, guia.Pestana);
        Assert.Equal($"Paso 1 de {GuiaViewModel.Pasos.Count}", guia.Contador);
        Assert.Equal("Comenzar", guia.TextoSiguiente);   // el primer paso es la bienvenida
        Assert.Equal("", guia.Foco);                         // sin nada iluminado: solo la tarjeta
    }

    [Fact]
    public async Task Recorre_las_5_pestanas_y_al_final_queda_guardada()
    {
        var (e, guia) = await Crear();
        await guia.IniciarSiCorrespondeAsync();

        while (!guia.EsUltimo)
            await guia.SiguienteAsync();

        // Solo navega cuando cambia de pantalla: entra a las opciones del desayuno, vuelve atrás, recorre Registrar,
        // Agua, Progreso y Perfil, y regresa a Hoy
        Assert.Equal(new[] { Rutas.Comida, Rutas.Atras, Rutas.PestanaRegistrar, Rutas.PestanaAgua, Rutas.PestanaProgreso,
                Rutas.PestanaPerfil, Rutas.PestanaHoy },
            e.Navegacion.Visitas.Select(v => v.Ruta));
        Assert.Equal(GuiaViewModel.ComidaDeEjemplo, e.Navegacion.Visitas[0].Parametros![Rutas.ParamComida]);
        Assert.Equal("Listo", guia.TextoSiguiente);
        Assert.False(guia.NoEsUltimo);

        await guia.SiguienteAsync();   // «Listo»

        Assert.False(guia.Activa);
        Assert.Equal("vista", e.Almacen.Datos[Clave]);
    }

    [Fact]
    public async Task Saltar_la_cierra_y_no_vuelve_a_salir_sola()
    {
        var (e, guia) = await Crear();
        await guia.IniciarSiCorrespondeAsync();
        await guia.SiguienteAsync();

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)guia.SaltarComando).EjecutarAsync();
        Assert.False(guia.Activa);

        await guia.IniciarSiCorrespondeAsync();
        Assert.False(guia.Activa);
        Assert.Empty(e.Navegacion.Visitas);
    }

    [Fact]
    public async Task Otra_persona_en_el_mismo_celular_si_la_ve()
    {
        var (e, guia) = await Crear();
        e.Almacen.Datos[GuiaViewModel.PrefijoClave + "luis@ejemplo.com"] = "vista";

        await guia.IniciarSiCorrespondeAsync();

        Assert.True(guia.Activa);
    }

    [Fact]
    public async Task Ver_otra_vez_empieza_desde_el_primer_paso_en_Hoy()
    {
        var (e, guia) = await Crear();
        e.Almacen.Datos[Clave] = "vista";

        await guia.VerOtraVezAsync();

        Assert.True(guia.Activa);
        Assert.Equal(0, guia.Indice);
        Assert.Equal(Rutas.PestanaHoy, e.Navegacion.Ultima);
    }

    [Fact]
    public async Task En_las_opciones_ilumina_Por_que_y_Elegir()
    {
        var (_, guia) = await Crear();
        await guia.IniciarSiCorrespondeAsync();
        while (guia.Paso.Ruta != Rutas.Comida)
            await guia.SiguienteAsync();

        Assert.Equal("¿Por qué?", guia.Titulo);
        Assert.Equal("GuiaOpciones>GuiaPorque", guia.Foco);
        await guia.SiguienteAsync();
        Assert.Equal("Elegir", guia.Titulo);
        Assert.Equal("GuiaOpciones>GuiaElegir", guia.Foco);
    }

    [Fact]
    public async Task Sin_sesion_no_empieza()
    {
        var e = new Entorno();
        var guia = new GuiaViewModel(e.Almacen, e.Sesion, e.Navegacion);

        await guia.IniciarSiCorrespondeAsync();

        Assert.False(guia.Activa);
    }

    [Fact]
    public async Task Hoy_inicia_la_guia_cuando_ya_hay_menu()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/recomendaciones/menu", HttpStatusCode.OK, MenuTests.Ejemplo());
        var guia = new GuiaViewModel(e.Almacen, e.Sesion, e.Navegacion);
        var hoy = new MenuDiaViewModel(e.Api, e.Navegacion, null, guia);

        await hoy.AlAparecerAsync();

        Assert.True(guia.Activa);
    }

    [Fact]
    public async Task Sin_perfil_la_guia_espera()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/recomendaciones/menu", HttpStatusCode.NotFound,
            ServidorFalso.Problema(404, "Perfil no encontrado", "Primero completa tu perfil."));
        var guia = new GuiaViewModel(e.Almacen, e.Sesion, e.Navegacion);
        var hoy = new MenuDiaViewModel(e.Api, e.Navegacion, null, guia);

        await hoy.AlAparecerAsync();

        Assert.False(guia.Activa);
        Assert.Equal(Rutas.Perfil, e.Navegacion.Ultima);
    }

    [Fact]
    public void Ningun_paso_muestra_cantidades_de_agua_en_ml()
    {
        Assert.DoesNotContain(GuiaViewModel.Pasos, p => p.Texto.Contains(" ml", StringComparison.OrdinalIgnoreCase));
        Assert.All(GuiaViewModel.Pasos, p => Assert.InRange(p.Pestana, 0, 4));
    }

    [Fact]
    public void En_las_otras_pestanas_se_ilumina_el_icono_y_en_Hoy_sus_elementos()
    {
        Assert.All(GuiaViewModel.Pasos.Where(p => p.Pestana != 0), p => Assert.Equal(GuiaViewModel.FocoPestana, p.Foco));
        Assert.Equal("", GuiaViewModel.Pasos[0].Foco);              // bienvenida
        Assert.Equal("GuiaResumen", GuiaViewModel.Pasos[1].Foco);
        Assert.Equal("GuiaComidas", GuiaViewModel.Pasos[2].Foco);
        Assert.Equal("", GuiaViewModel.Pasos[^1].Foco);             // «¡Listo!»: solo la tarjeta
    }
}

using System.Net;
using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Avisos;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-23 · La ventana de avisos en la app: cuándo sale y qué hace cada botón.</summary>
public class AvisosAppTests
{
    private sealed class EnlacesFalsos : IAbrirEnlace
    {
        public List<Uri> Abiertos { get; } = [];
        public Task AbrirAsync(Uri enlace) { Abiertos.Add(enlace); return Task.CompletedTask; }
    }

    private static AvisoRespuesta Aviso(int id, bool unaSolaVez = false, params BotonAviso[] botones) =>
        new(id, $"Aviso {id}", "Mensaje", botones.Length > 0 ? botones : [new BotonAviso("Entendido", "cerrar", null, "principal")], unaSolaVez);

    [Fact]
    public async Task Muestra_el_primer_aviso_y_no_lo_repite_en_la_misma_sesion()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/avisos", HttpStatusCode.OK, new List<AvisoRespuesta> { Aviso(1), Aviso(2) });
        var centro = new CentroAvisos(e.Api);
        var mostrados = new List<int>();
        centro.Mostrar += (_, a) => mostrados.Add(a.Id);

        await centro.RevisarAsync();
        await centro.RevisarAsync();   // la ventana sigue abierta: no abre otra encima
        Assert.Equal(new[] { 1 }, mostrados);

        centro.Cerrado();              // la cerró con «atrás», sin responder
        await centro.RevisarAsync();   // en esta sesión ya no repite el 1: sigue con el 2
        Assert.Equal(new[] { 1, 2 }, mostrados);
    }

    [Fact]
    public async Task Nunca_sale_encima_de_la_guia()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/avisos", HttpStatusCode.OK, new List<AvisoRespuesta> { Aviso(1) });
        var guia = new GuiaViewModel(e.Almacen, e.Sesion, e.Navegacion);
        await guia.IniciarSiCorrespondeAsync();
        var centro = new CentroAvisos(e.Api, guia);
        var mostrados = 0;
        centro.Mostrar += (_, _) => mostrados++;

        await centro.RevisarAsync();
        Assert.Equal(0, mostrados);
        Assert.Empty(e.Servidor.Peticiones);   // ni siquiera pregunta

        await guia.TerminarAsync();
        await centro.RevisarAsync();
        Assert.Equal(1, mostrados);
    }

    [Fact]
    public async Task Los_de_una_sola_vez_avisan_que_se_vieron()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/avisos", HttpStatusCode.OK, new List<AvisoRespuesta> { Aviso(7, unaSolaVez: true) });
        e.Servidor.Responder("POST", "api/avisos/7/visto", HttpStatusCode.NoContent);
        var centro = new CentroAvisos(e.Api);
        centro.Mostrar += (_, _) => { };

        await centro.RevisarAsync();
        await Task.Delay(50);

        Assert.Contains(e.Servidor.Peticiones, p => p.Metodo == "POST" && p.Ruta == "api/avisos/7/visto");
    }

    [Fact]
    public async Task El_boton_de_enlace_guarda_la_respuesta_cierra_y_abre_el_enlace()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("POST", "api/avisos/3/respuesta", HttpStatusCode.NoContent);
        var enlaces = new EnlacesFalsos();
        var cerrada = false;
        var vm = new AvisoViewModel(
            Aviso(3, false, new BotonAviso("Responder encuesta", "enlace", "https://forms.gle/abc", "principal"),
                new BotonAviso("Ahora no", "cerrar", null, "secundario")),
            e.Api, e.Navegacion, enlaces, () => { cerrada = true; return Task.CompletedTask; });

        Assert.True(vm.Botones[0].EsPrincipal);
        Assert.True(vm.Botones[1].EsSecundario);
        await vm.TocarAsync(0);

        var post = e.Servidor.Peticiones.Single(p => p.Ruta == "api/avisos/3/respuesta");
        using var json = JsonDocument.Parse(post.Cuerpo!);
        Assert.Equal(0, json.RootElement.GetProperty("boton").GetInt32());
        Assert.True(cerrada);
        Assert.Equal(new Uri("https://forms.gle/abc"), enlaces.Abiertos.Single());
    }

    [Fact]
    public async Task El_boton_de_pestana_lleva_a_esa_pestana()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("POST", "api/avisos/4/respuesta", HttpStatusCode.NoContent);
        var vm = new AvisoViewModel(Aviso(4, false, new BotonAviso("Ver mi progreso", "pestana", "progreso", "principal")),
            e.Api, e.Navegacion, new EnlacesFalsos(), () => Task.CompletedTask);

        await vm.TocarAsync(0);

        Assert.Equal("//inicio/progreso", e.Navegacion.Ultima);
    }

    [Fact]
    public async Task Sin_internet_igual_se_cierra()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.SinRed = true;
        var cerrada = false;
        var vm = new AvisoViewModel(Aviso(5), e.Api, e.Navegacion, new EnlacesFalsos(), () => { cerrada = true; return Task.CompletedTask; });

        await vm.TocarAsync(0);

        Assert.True(cerrada);
    }

    [Fact]
    public async Task Hoy_revisa_los_avisos_al_cargar()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/recomendaciones/menu", HttpStatusCode.OK, MenuTests.Ejemplo());
        e.Servidor.Responder("GET", "api/avisos", HttpStatusCode.OK, new List<AvisoRespuesta> { Aviso(9) });
        var centro = new CentroAvisos(e.Api);
        AvisoRespuesta? mostrado = null;
        centro.Mostrar += (_, a) => mostrado = a;
        var hoy = new MenuDiaViewModel(e.Api, e.Navegacion, null, null, centro);

        await hoy.AlAparecerAsync();

        Assert.Equal(9, mostrado?.Id);
    }
}

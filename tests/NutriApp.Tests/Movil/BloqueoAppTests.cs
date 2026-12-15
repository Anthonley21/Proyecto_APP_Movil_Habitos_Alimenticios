using System.Net;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Avisos;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-23.1 · Mantenimiento / fin del servicio en la app, y avisos normales sin botones.</summary>
public class BloqueoAppTests
{
    private sealed class EnlacesFalsos : IAbrirEnlace
    {
        public List<Uri> Abiertos { get; } = [];
        public Task AbrirAsync(Uri enlace) { Abiertos.Add(enlace); return Task.CompletedTask; }
    }

    private static AvisoBloqueoRespuesta Bloqueo(string tipo = "mantenimiento", params BotonAviso[] botones) =>
        new(1, tipo, "Estamos en mantenimiento", "Volvemos a las 18:00.", botones);

    [Fact]
    public async Task Se_revisa_sin_sesion_y_bloquea_si_el_servidor_lo_manda()
    {
        var e = new Entorno();   // sin iniciar sesión
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo() });
        var estado = new EstadoServicio(e.Api);
        var cambios = 0;
        estado.Cambio += (_, _) => cambios++;

        Assert.True(await estado.RevisarAsync());
        await estado.RevisarAsync();   // mismo aviso: no vuelve a avisar

        Assert.True(estado.Bloqueado);
        Assert.Equal(1, cambios);
        Assert.Null(e.Servidor.Peticiones[0].Token);
    }

    [Fact]
    public async Task Cuando_el_servidor_ya_no_lo_manda_se_desbloquea()
    {
        var e = new Entorno();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo() });
        var estado = new EstadoServicio(e.Api);
        await estado.RevisarAsync();

        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta>());
        await estado.RevisarAsync();

        Assert.False(estado.Bloqueado);
    }

    [Fact]
    public async Task Sin_internet_no_bloquea_ni_desbloquea()
    {
        var e = new Entorno();
        e.Servidor.SinRed = true;
        var estado = new EstadoServicio(e.Api);

        Assert.False(await estado.RevisarAsync());
        Assert.False(estado.Bloqueado);

        e.Servidor.SinRed = false;
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo() });
        await estado.RevisarAsync();
        e.Servidor.SinRed = true;
        await estado.RevisarAsync();

        Assert.True(estado.Bloqueado);   // se queda como estaba
    }

    [Fact]
    public async Task Si_llego_con_internet_sigue_saliendo_al_abrir_la_app_sin_internet()
    {
        var e = new Entorno();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo("fin") });
        await new EstadoServicio(e.Api, e.Almacen, e.Reloj).RevisarAsync();

        // Cierra la app; la vuelve a abrir sin internet
        e.Servidor.SinRed = true;
        var otraVez = new EstadoServicio(e.Api, e.Almacen, e.Reloj);
        await otraVez.CargarGuardadoAsync();
        Assert.False(await otraVez.RevisarAsync());

        Assert.True(otraVez.Bloqueado);
        Assert.Equal("fin", otraVez.Bloqueo!.Tipo);
    }

    [Fact]
    public async Task Cuando_el_servidor_dice_que_termino_se_borra_lo_guardado()
    {
        var e = new Entorno();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo() });
        var estado = new EstadoServicio(e.Api, e.Almacen, e.Reloj);
        await estado.RevisarAsync();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta>());
        await estado.RevisarAsync();

        var otraVez = new EstadoServicio(e.Api, e.Almacen, e.Reloj);
        await otraVez.CargarGuardadoAsync();

        Assert.False(otraVez.Bloqueado);
        Assert.False(e.Almacen.Datos.ContainsKey(EstadoServicio.ClaveGuardado));
    }

    [Fact]
    public async Task Lo_guardado_deja_de_salir_al_pasar_su_fecha_hasta_aunque_no_haya_internet()
    {
        var e = new Entorno();
        var hasta = Entorno.Hoy.AddHours(2);
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK,
            new List<AvisoBloqueoRespuesta> { Bloqueo() with { Hasta = hasta } });
        var estado = new EstadoServicio(e.Api, e.Almacen, e.Reloj);
        await estado.RevisarAsync();
        Assert.True(estado.Bloqueado);

        e.Servidor.SinRed = true;
        e.Reloj.Ahora = hasta.AddMinutes(1);
        var cambios = 0;
        estado.Cambio += (_, _) => cambios++;
        await estado.RevisarAsync();

        Assert.False(estado.Bloqueado);
        Assert.Equal(1, cambios);
        var otraVez = new EstadoServicio(e.Api, e.Almacen, e.Reloj);
        await otraVez.CargarGuardadoAsync();
        Assert.False(otraVez.Bloqueado);
    }

    [Fact]
    public async Task Con_la_app_bloqueada_no_salen_los_avisos_normales()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo() });
        e.Servidor.Responder("GET", "api/avisos", HttpStatusCode.OK,
            new List<AvisoRespuesta> { new(3, "Hola", "x", [new BotonAviso("Ok", "cerrar", null, "principal")], false) });
        var estado = new EstadoServicio(e.Api);
        await estado.RevisarAsync();
        var centro = new CentroAvisos(e.Api, null, estado);
        var mostrados = 0;
        centro.Mostrar += (_, _) => mostrados++;

        await centro.RevisarAsync();

        Assert.Equal(0, mostrados);
    }

    [Fact]
    public async Task Un_aviso_normal_sin_botones_tambien_sale()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/avisos", HttpStatusCode.OK, new List<AvisoRespuesta> { new(4, "Solo texto", "x", [], true) });
        e.Servidor.Responder("POST", "api/avisos/4/visto", HttpStatusCode.NoContent);
        var centro = new CentroAvisos(e.Api);
        AvisoRespuesta? mostrado = null;
        centro.Mostrar += (_, a) => mostrado = a;

        await centro.RevisarAsync();

        Assert.Equal(4, mostrado?.Id);
        Assert.Empty(mostrado!.Botones);
    }

    [Fact]
    public async Task La_pantalla_solo_tiene_botones_de_enlace_y_los_abre()
    {
        var e = new Entorno();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta>
        {
            Bloqueo("fin",
                new BotonAviso("Descargar mis datos", "enlace", "https://espe.edu.ec/nutriapp", "principal"),
                new BotonAviso("Cerrar", "cerrar", null, "secundario")),   // por si acaso: nunca se dibuja
        });
        var estado = new EstadoServicio(e.Api);
        await estado.RevisarAsync();
        var enlaces = new EnlacesFalsos();
        var vm = new BloqueoViewModel(estado, enlaces);

        Assert.False(vm.EsMantenimiento);
        Assert.Equal("👋", vm.Icono);
        var boton = Assert.Single(vm.Botones);
        boton.Comando.Execute(null);
        await Task.Delay(50);

        Assert.Equal("https://espe.edu.ec/nutriapp", enlaces.Abiertos.Single().ToString());
    }

    [Fact]
    public async Task Volver_a_comprobar_dice_si_todavia_no_termina()
    {
        var e = new Entorno();
        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta> { Bloqueo() });
        var estado = new EstadoServicio(e.Api);
        await estado.RevisarAsync();
        var vm = new BloqueoViewModel(estado, new EnlacesFalsos());
        Assert.True(vm.EsMantenimiento);

        await vm.ComprobarComando.EjecutarAsync();
        Assert.True(vm.HayResultado);

        e.Servidor.Responder("GET", "api/estado", HttpStatusCode.OK, new List<AvisoBloqueoRespuesta>());
        await vm.ComprobarComando.EjecutarAsync();
        Assert.False(estado.Bloqueado);
        Assert.False(vm.HayResultado);
    }
}

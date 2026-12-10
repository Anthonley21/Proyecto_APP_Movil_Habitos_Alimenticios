using System.Net;
using NutriApp.Mobile.Core.Agua;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-19 · Recordatorios de agua: cuándo toca el aviso y la tarjeta de la pestaña Agua.</summary>
public class RecordatoriosAguaTests
{
    private sealed class AvisosFalsos(bool permiso = true, bool disponible = true) : IAvisosAgua
    {
        public bool Disponible => disponible;
        public (TimeOnly Inicio, TimeOnly Fin, int Intervalo)? Programado { get; private set; }
        public bool Cancelado { get; private set; }
        public Task<bool> PedirPermisoAsync() => Task.FromResult(permiso);
        public void Programar(TimeOnly inicio, TimeOnly fin, int intervaloMin) { Programado = (inicio, fin, intervaloMin); Cancelado = false; }
        public void Cancelar() { Programado = null; Cancelado = true; }
    }

    private static RecordatorioAguaRespuesta Guardado(bool activo = true, int intervalo = 120) =>
        new(activo, new TimeOnly(8, 0), new TimeOnly(20, 0), intervalo, new TimeOnly(7, 0), new TimeOnly(12, 30), new TimeOnly(19, 0), true);

    private static async Task<(Entorno E, RecordatoriosAguaViewModel Vm, AvisosFalsos A)> Tarjeta(
        RecordatorioAguaRespuesta? guardado = null, bool permiso = true)
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/agua/recordatorios", HttpStatusCode.OK,
            guardado ?? Guardado(activo: true) with { Activo = true, Guardado = false });
        var a = new AvisosFalsos(permiso);
        var vm = new RecordatoriosAguaViewModel(e.Api, a);
        await vm.AlAparecerAsync();
        return (e, vm, a);
    }

    [Theory]
    [InlineData("2026-12-10 06:00", "2026-12-10 08:00")]   // antes del inicio → al inicio
    [InlineData("2026-12-10 08:00", "2026-12-10 10:00")]   // justo al inicio → el siguiente
    [InlineData("2026-12-10 11:15", "2026-12-10 12:00")]
    [InlineData("2026-12-10 19:59", "2026-12-10 20:00")]   // el fin cuenta
    [InlineData("2026-12-10 20:00", "2026-12-11 08:00")]   // después del último → mañana
    public void El_proximo_aviso_cae_en_el_horario(string ahora, string esperado) =>
        Assert.Equal(DateTime.Parse(esperado), RecordatorioAgua.ProximoAviso(DateTime.Parse(ahora), new TimeOnly(8, 0), new TimeOnly(20, 0), 120));

    [Theory]
    [InlineData(30, "Cada 30 minutos")]
    [InlineData(60, "Cada hora")]
    [InlineData(90, "Cada 1 h 30 min")]
    [InlineData(120, "Cada 2 horas")]
    public void El_intervalo_se_lee_facil(int min, string texto) => Assert.Equal(texto, RecordatorioAgua.TextoIntervalo(min));

    [Fact]
    public void Se_cuentan_los_avisos_del_dia() =>
        Assert.Equal(7, RecordatorioAgua.AvisosPorDia(new TimeOnly(8, 0), new TimeOnly(20, 0), 120));

    [Fact]
    public async Task Sin_guardar_aun_empieza_apagado_y_no_programa_nada()
    {
        var (_, vm, a) = await Tarjeta();
        Assert.False(vm.Activo);
        Assert.Null(a.Programado);
        Assert.Equal("Cada 2 horas", vm.Intervalos[vm.IndiceIntervalo]);
    }

    [Fact]
    public async Task Si_estaban_encendidos_en_la_cuenta_se_vuelven_a_programar()
    {
        var (_, vm, a) = await Tarjeta(Guardado(activo: true, intervalo: 60));
        Assert.True(vm.Activo);
        Assert.Equal((new TimeOnly(8, 0), new TimeOnly(20, 0), 60), a.Programado);
    }

    [Fact]
    public async Task Encender_guarda_en_la_cuenta_y_programa_los_avisos()
    {
        var (e, vm, a) = await Tarjeta();
        e.Servidor.Responder("PUT", "api/agua/recordatorios", HttpStatusCode.OK, Guardado());
        vm.Activo = true;
        await ((ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.Equal("Listo: te recordaremos tomar agua cada 2 horas, de 08:00 a 20:00 (7 avisos al día).", vm.Confirmacion);
        Assert.Equal((new TimeOnly(8, 0), new TimeOnly(20, 0), 120), a.Programado);
        var put = Assert.Single(e.Servidor.Peticiones, p => p.Metodo == "PUT");
        Assert.Contains("\"activo\":true", put.Cuerpo);
        Assert.Contains("\"horaAlmuerzo\":\"12:30:00\"", put.Cuerpo);   // las comidas se devuelven tal cual
    }

    [Fact]
    public async Task Sin_permiso_no_se_guarda_y_se_explica_como_activarlo()
    {
        var (e, vm, a) = await Tarjeta(permiso: false);
        vm.Activo = true;
        await ((ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.False(vm.Activo);
        Assert.StartsWith("Sin permiso de notificaciones", vm.Error);
        Assert.Null(a.Programado);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "PUT");
    }

    [Fact]
    public async Task Apagar_cancela_los_avisos()
    {
        var (e, vm, a) = await Tarjeta(Guardado(activo: true));
        e.Servidor.Responder("PUT", "api/agua/recordatorios", HttpStatusCode.OK, Guardado(activo: false));
        vm.Activo = false;
        await ((ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.True(a.Cancelado);
        Assert.Equal("Recordatorios apagados.", vm.Confirmacion);
    }

    [Fact]
    public async Task La_hora_de_fin_debe_ser_despues_del_inicio()
    {
        var (e, vm, _) = await Tarjeta();
        vm.Activo = true;
        vm.HoraFin = new TimeSpan(7, 0, 0);
        await ((ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.Equal("La hora de fin debe ser después de la de inicio.", vm.Error);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "PUT");
    }
}

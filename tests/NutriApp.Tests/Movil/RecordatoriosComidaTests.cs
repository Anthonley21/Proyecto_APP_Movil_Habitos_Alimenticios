using NutriApp.Mobile.Core.Comidas;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-21 · Recordatorios de comidas: cuándo suena el próximo, cómo se guarda y la tarjeta de Perfil.</summary>
public class RecordatoriosComidaTests
{
    private sealed class AvisosFalsos(bool permiso = true) : IAvisosComida
    {
        public ConfiguracionAvisosComida Guardado { get; set; } = new(false, RecordatorioComida.Predeterminados);
        public IReadOnlyList<HorarioComida>? Programados { get; private set; }
        public bool Cancelados { get; private set; }

        public bool Disponible => true;
        public Task<bool> PedirPermisoAsync() => Task.FromResult(permiso);
        public ConfiguracionAvisosComida Leer() => Guardado;
        public void Programar(IReadOnlyList<HorarioComida> horarios) { Programados = horarios; Guardado = new(true, horarios); }
        public void Cancelar() { Cancelados = true; Guardado = Guardado with { Activo = false }; }
    }

    private static readonly DateTime Dia = new(2026, 12, 14);

    [Theory]
    [InlineData(6, 0, "desayuno", 0)]      // de madrugada: el desayuno de hoy
    [InlineData(10, 0, "almuerzo", 0)]
    [InlineData(17, 0, "cena", 0)]
    [InlineData(21, 0, "desayuno", 1)]     // de noche: el desayuno de mañana
    public void El_proximo_aviso_es_la_siguiente_comida_marcada(int hora, int minuto, string comida, int diasDespues)
    {
        var r = RecordatorioComida.ProximoAviso(Dia.AddHours(hora).AddMinutes(minuto), RecordatorioComida.Predeterminados);

        Assert.NotNull(r);
        Assert.Equal(comida, r.Value.Comida);
        Assert.Equal(Dia.AddDays(diasDespues).Date, r.Value.Cuando.Date);
    }

    [Fact]
    public void Salta_las_comidas_desmarcadas_y_sin_ninguna_no_hay_aviso()
    {
        var sinMerienda = RecordatorioComida.Predeterminados.Select(h => h.Comida == "merienda" ? h with { Activa = false } : h).ToList();
        Assert.Equal("cena", RecordatorioComida.ProximoAviso(Dia.AddHours(14), sinMerienda)!.Value.Comida);

        var ninguna = RecordatorioComida.Predeterminados.Select(h => h with { Activa = false }).ToList();
        Assert.Null(RecordatorioComida.ProximoAviso(Dia.AddHours(14), ninguna));
    }

    [Fact]
    public void Se_guarda_y_se_lee_igual()
    {
        var horarios = new List<HorarioComida>
        {
            new("desayuno", new TimeOnly(6, 45), true), new("almuerzo", new TimeOnly(13, 0), true),
            new("merienda", new TimeOnly(16, 30), false), new("cena", new TimeOnly(20, 15), true),
        };

        var leidos = RecordatorioComida.Decodificar(RecordatorioComida.Codificar(horarios));

        Assert.Equal(horarios, leidos);
        Assert.Equal(RecordatorioComida.Predeterminados, RecordatorioComida.Decodificar(null));
        Assert.Equal(RecordatorioComida.Predeterminados, RecordatorioComida.Decodificar("basura;cena=9999:1"));
    }

    [Fact]
    public async Task Guardar_programa_las_comidas_marcadas_con_su_hora()
    {
        var avisos = new AvisosFalsos();
        var vm = new RecordatoriosComidaViewModel(avisos);
        await vm.AlAparecerAsync();
        vm.Activo = true;
        vm.Filas.Single(f => f.Comida == "merienda").Activa = false;
        vm.Filas.Single(f => f.Comida == "almuerzo").Hora = new TimeSpan(13, 0, 0);

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.Equal("", vm.Error);
        Assert.NotNull(avisos.Programados);
        Assert.Equal(new TimeOnly(13, 0), avisos.Programados!.Single(h => h.Comida == "almuerzo").Hora);
        Assert.False(avisos.Programados!.Single(h => h.Comida == "merienda").Activa);
        Assert.Equal("Listo: te avisaremos desayuno a las 07:30, almuerzo a las 13:00, cena a las 19:00.", vm.Confirmacion);
    }

    [Fact]
    public async Task Al_volver_muestra_lo_guardado_en_el_celular()
    {
        var avisos = new AvisosFalsos
        {
            Guardado = new(true, RecordatorioComida.Predeterminados.Select(h => h.Comida == "cena" ? h with { Hora = new TimeOnly(20, 30) } : h).ToList()),
        };
        var vm = new RecordatoriosComidaViewModel(avisos);

        await vm.AlAparecerAsync();

        Assert.True(vm.Activo);
        Assert.Equal(new TimeSpan(20, 30, 0), vm.Filas.Single(f => f.Comida == "cena").Hora);
        Assert.Equal("Cena", vm.Filas.Single(f => f.Comida == "cena").Nombre);
    }

    [Fact]
    public async Task Sin_ninguna_comida_marcada_pide_marcar_una()
    {
        var avisos = new AvisosFalsos();
        var vm = new RecordatoriosComidaViewModel(avisos) { Activo = true };
        foreach (var f in vm.Filas)
            f.Activa = false;

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.Equal("Marca al menos una comida.", vm.Error);
        Assert.Null(avisos.Programados);
    }

    [Fact]
    public async Task Sin_permiso_de_notificaciones_se_apaga_y_lo_explica()
    {
        var vm = new RecordatoriosComidaViewModel(new AvisosFalsos(permiso: false)) { Activo = true };

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.False(vm.Activo);
        Assert.StartsWith("Sin permiso de notificaciones", vm.Error);
    }

    [Fact]
    public async Task Apagar_cancela_los_avisos()
    {
        var avisos = new AvisosFalsos();
        var vm = new RecordatoriosComidaViewModel(avisos) { Activo = false };

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)vm.GuardarComando).EjecutarAsync();

        Assert.True(avisos.Cancelados);
        Assert.Equal("Recordatorios de comidas apagados.", vm.Confirmacion);
    }

    [Fact]
    public void Los_avisos_no_muestran_cantidades_de_agua()
    {
        foreach (var c in RecordatorioComida.Comidas)
        {
            Assert.DoesNotContain(" ml", RecordatorioComida.Texto(c));
            Assert.Contains(c, RecordatorioComida.Titulo(c));
        }
    }
}

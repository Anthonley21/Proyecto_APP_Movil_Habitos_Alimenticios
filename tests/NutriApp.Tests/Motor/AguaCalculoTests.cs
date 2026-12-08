using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-12 - 08.1 · Cantidad de agua por persona: meta del médico o base EFSA ajustada por actividad, tomas antes de
/// comer para el objetivo "bajar" y aviso de poca agua.
/// </summary>
public class AguaCalculoTests
{
    [Theory]
    // Hasta actividad moderada (factor ≤ 1,6) queda la base EFSA
    [InlineData("F", 1.2, 1600)]
    [InlineData("F", 1.375, 1600)]
    [InlineData("F", 1.55, 1600)]
    // activo: 1600 × 1,725/1,6 = 1725 → 1750 (redondeo a 50; 0,5 sube)
    [InlineData("F", 1.725, 1750)]
    // muy activo: 1600 × 1,1875 = 1900
    [InlineData("F", 1.9, 1900)]
    [InlineData("M", 1.2, 2000)]
    [InlineData("M", 1.55, 2000)]
    // 2000 × 1,078125 = 2156,25 → 2150
    [InlineData("M", 1.725, 2150)]
    // 2000 × 1,1875 = 2375 → 2400
    [InlineData("M", 1.9, 2400)]
    public void Meta_general_ajustada_por_actividad(string sexo, double factor, int esperada)
    {
        var m = Hidratacion.Meta(sexo, factor, null, "nivel");
        Assert.Equal(esperada, m.Ml);
        Assert.Equal(sexo == "M" ? 2000 : 1600, m.BaseMl);
        Assert.Equal(esperada > m.BaseMl ? OrigenMetaAgua.Actividad : OrigenMetaAgua.General, m.Origen);
    }

    [Fact]
    public void La_meta_del_medico_manda_aunque_sea_muy_activo()
    {
        var m = Hidratacion.Meta("M", 1.9, 1200);
        Assert.Equal(1200, m.Ml);
        Assert.Equal(OrigenMetaAgua.Medico, m.Origen);
        Assert.Contains("1200", m.Explicacion);
        Assert.Contains("médico", m.Explicacion);
    }

    [Fact]
    public void La_explicacion_dice_de_donde_sale_la_meta()
    {
        var general = Hidratacion.Meta("F", 1.2, null, "sedentario");
        Assert.Contains("1600", general.Explicacion);
        Assert.Contains("mujeres", general.Explicacion);
        Assert.DoesNotContain("actividad", general.Explicacion);

        var activa = Hidratacion.Meta("F", 1.725, null, "activo");
        Assert.Contains("«activo»", activa.Explicacion);
        Assert.Contains("1750", activa.Explicacion);
    }

    [Fact]
    public void Tomas_antes_de_comer_solo_con_objetivo_bajar()
    {
        Assert.Empty(Hidratacion.TomasAntesDeComer("mantener", 50, 1600));
        Assert.Empty(Hidratacion.TomasAntesDeComer("subir", 50, 1600));

        var tomas = Hidratacion.TomasAntesDeComer("bajar", 30, 1600);
        Assert.Equal("desayuno,almuerzo,cena", string.Join(",", tomas.Select(t => t.Comida)));
        Assert.All(tomas, t => Assert.Equal(500, t.Ml));
        // 30 minutos antes de 07:00, 12:30 y 19:00
        Assert.Equal("06:30,12:00,18:30", string.Join(",", tomas.Select(t => t.Hora.ToString("HH:mm"))));
    }

    [Fact]
    public void El_texto_de_las_tomas_cambia_desde_los_40()
    {
        var joven = Hidratacion.TomasAntesDeComer("bajar", 39, 1600);
        var mayor = Hidratacion.TomasAntesDeComer("bajar", 40, 1600);
        Assert.Contains("ir cumpliendo tu meta", joven[0].Texto);
        Assert.Contains("sentirte lleno", mayor[0].Texto);
        Assert.Contains("antes de la cena", mayor[2].Texto);
        Assert.Contains("antes del desayuno", joven[0].Texto);
    }

    [Theory]
    [InlineData(1600, 500)]   // 1600 / 3 = 533 → se queda en 500
    [InlineData(1000, 300)]   // meta del médico pequeña: 333 → 300 (múltiplo de 50 hacia abajo)
    [InlineData(500, 150)]
    public void Las_tomas_no_pasan_de_la_meta(int meta, int porToma)
    {
        var tomas = Hidratacion.TomasAntesDeComer("bajar", 50, meta);
        Assert.All(tomas, t => Assert.Equal(porToma, t.Ml));
        Assert.True(tomas.Sum(t => t.Ml) <= meta);
    }

    [Fact]
    public void Las_tomas_usan_las_horas_de_la_persona()
    {
        var horas = new Dictionary<string, TimeOnly>
        {
            ["desayuno"] = new(6, 0), ["almuerzo"] = new(13, 0), ["cena"] = new(20, 15),
        };
        var tomas = Hidratacion.TomasAntesDeComer("bajar", 25, 2000, horas);
        Assert.Equal("05:30,12:30,19:45", string.Join(",", tomas.Select(t => t.Hora.ToString("HH:mm"))));
    }

    [Theory]
    // Hoy, 08:00 a 20:00, meta 1600: a las 14:00 debería llevar 800; aviso si lleva menos de la mitad (400)
    [InlineData(14, 0, 300, true)]
    [InlineData(14, 0, 400, false)]
    [InlineData(9, 0, 0, false)]      // a las 9 se esperan ~150 ml: aún es temprano para avisar
    [InlineData(21, 0, 700, true)]    // pasada la hora final se espera la meta completa
    public void Aviso_de_poca_agua_hoy(int hora, int minuto, int consumido, bool hayAviso)
    {
        var aviso = Hidratacion.AvisoPocaAgua(consumido, 1600, esHoy: true, new TimeOnly(hora, minuto));
        Assert.Equal(hayAviso, aviso is not null);
        if (aviso is not null)
        {
            Assert.Equal("agua_baja", aviso.Codigo);
            Assert.Contains($"{consumido} ml", aviso.Texto);
        }
    }

    [Theory]
    [InlineData(700, true)]
    [InlineData(800, false)]
    public void Aviso_de_poca_agua_en_un_dia_pasado(int consumido, bool hayAviso)
    {
        var aviso = Hidratacion.AvisoPocaAgua(consumido, 1600, esHoy: false, new TimeOnly(10, 0));
        Assert.Equal(hayAviso, aviso is not null);
        if (aviso is not null) Assert.Contains("de una meta de 1600 ml", aviso.Texto);
    }

    [Fact]
    public void Con_hipotension_y_sin_meta_del_medico_se_pide_registrarla()
    {
        var hipotension = new CondicionPerfil("hipotension", "Hipotensión", null);
        var hipoglucemia = new CondicionPerfil("hipoglucemia", "Hipoglucemia", null);

        var avisos = CondicionesSinRegla.AvisosAgua([hipotension, hipoglucemia], tieneMetaMedico: false);
        Assert.Equal("hipotension_agua", Assert.Single(avisos).Codigo);
        Assert.Empty(CondicionesSinRegla.AvisosAgua([hipotension], tieneMetaMedico: true));
        Assert.Empty(CondicionesSinRegla.AvisosAgua([hipoglucemia], tieneMetaMedico: false));
    }

    [Fact]
    public void Los_parametros_nuevos_salen_de_parametros_motor()
    {
        var p = ParametrosHidratacion.Predeterminados;
        Assert.Equal(1.6, p.PalReferencia);
        Assert.Equal(50, p.RedondeoMl);
        Assert.Equal((500, 30, 40), (p.MlPorToma, p.MinutosAntes, p.EdadTexto));
        Assert.Equal("bajar", p.ObjetivoAntesDeComer);
        Assert.Equal(new TimeOnly(12, 30), p.HorasComida["almuerzo"]);
    }
}

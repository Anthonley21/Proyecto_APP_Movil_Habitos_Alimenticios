using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-22 · Los vasos dibujados de la pestaña Agua.</summary>
public class VasosAguaTests
{
    [Fact]
    public void Se_dibujan_los_vasos_de_la_meta_y_se_llenan_los_tomados()
    {
        var vasos = VasoAgua.Armar(3, 8);

        Assert.Equal(8, vasos.Count);
        Assert.Equal(new[] { true, true, true, false, false, false, false, false }, vasos.Select(v => v.Lleno));
        Assert.All(vasos, v => Assert.False(v.Extra));
        Assert.Equal(Enumerable.Range(1, 8), vasos.Select(v => v.Numero));
    }

    [Fact]
    public void Al_pasar_la_meta_se_agregan_vasos_extra_hasta_6()
    {
        var dos = VasoAgua.Armar(10, 8);
        Assert.Equal(10, dos.Count);
        Assert.Equal(2, dos.Count(v => v.Extra));
        Assert.All(dos, v => Assert.True(v.Lleno));

        var muchos = VasoAgua.Armar(30, 8);
        Assert.Equal(8 + VasoAgua.MaxExtra, muchos.Count);
    }

    [Fact]
    public void Sin_meta_ni_vasos_no_se_dibuja_nada()
    {
        Assert.Empty(VasoAgua.Armar(0, 0));
        Assert.Empty(VasoAgua.Armar(-2, -1));
    }

    [Theory]
    [InlineData(0, 8, "Toma tu primer vaso y regístralo con una foto.")]
    [InlineData(3, 8, "Te faltan 5 vasos.")]
    [InlineData(7, 8, "Te falta 1 vaso.")]
    [InlineData(8, 8, "¡Cumpliste tu meta de hoy! 💧")]
    [InlineData(9, 8, "¡Meta cumplida! Llevas 1 vaso más.")]
    [InlineData(11, 8, "¡Meta cumplida! Llevas 3 vasos más.")]
    public void El_mensaje_dice_cuanto_falta_o_que_ya_cumplio(int llenos, int meta, string esperado)
    {
        Assert.Equal(esperado, VasoAgua.Estado(llenos, meta));
        Assert.DoesNotContain(" ml", esperado);
    }
}

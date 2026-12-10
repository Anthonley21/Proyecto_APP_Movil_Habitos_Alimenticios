using NutriApp.Api.Controllers;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-18 · Issue #19 (E2E-06/07): la opción decía 337 kcal, «Llevas hoy» 338 y la lista 241 + 98 = 339. Al elegir una
/// combinación, sus partes se registran en kcal enteras que suman exactamente lo que mostraba la tarjeta.
/// </summary>
public class KcalEnterasTests
{
    [Fact]
    public void El_caso_del_issue_19_suma_337()
    {
        var r = RecomendacionesController.KcalEnteras([240.6, 97.7], 337.4);
        Assert.Equal(337, r.Sum());
        Assert.Equal([240, 97], r);
    }

    [Theory]
    [InlineData(new[] { 100.5, 100.5, 100.5 }, 301.5)]
    [InlineData(new[] { 352.5 }, 352.5)]
    [InlineData(new[] { 0.4, 0.4 }, 0.8)]
    [InlineData(new[] { 120.0, 0.0 }, 120.0)]
    public void Las_partes_enteras_suman_el_total_redondeado(double[] partes, double total)
    {
        var r = RecomendacionesController.KcalEnteras(partes, total);
        Assert.Equal(Math.Round(total, MidpointRounding.AwayFromZero), r.Sum());
        Assert.All(r, k => Assert.Equal(Math.Floor(k), k));
    }
}

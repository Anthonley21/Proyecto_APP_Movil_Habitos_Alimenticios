using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>ACT-07.2 · Meta de agua, ventana de la foto y comparación de hashes perceptuales.</summary>
public class HidratacionTests
{
    [Theory]
    [InlineData("F", null, 1600)]    // EFSA 2,0 L × 80 % de bebida
    [InlineData("M", null, 2000)]    // EFSA 2,5 L × 80 %
    [InlineData("F", 1200, 1200)]    // la del médico manda (p. ej. restricción de líquidos)
    [InlineData("M", 3000, 3000)]
    public void Meta_diaria(string sexo, int? medico, int esperada) =>
        Assert.Equal(esperada, Hidratacion.MetaDiariaMl(sexo, medico));

    [Theory]
    [InlineData(0, true)]
    [InlineData(15, true)]      // justo en el límite
    [InlineData(16, false)]     // foto vieja
    [InlineData(-1, true)]      // reloj del teléfono 1 minuto adelantado
    [InlineData(-5, false)]     // fecha futura
    public void La_foto_debe_ser_reciente(int minutosDesdeLaToma, bool aceptada)
    {
        var recibida = new DateTime(2026, 12, 2, 15, 0, 0, DateTimeKind.Utc);
        Assert.Equal(aceptada, Hidratacion.FotoReciente(recibida.AddMinutes(-minutosDesdeLaToma), recibida));
    }

    [Fact]
    public void Distancia_de_hamming_entre_hashes()
    {
        Assert.Equal(0, Hidratacion.DistanciaHamming(0x0F0F, 0x0F0F));
        Assert.Equal(4, Hidratacion.DistanciaHamming(0x0F0F, 0x0F00));
        Assert.Equal(64, Hidratacion.DistanciaHamming(0, -1));
    }

    [Theory]
    [InlineData(0b111111L, true)]     // 6 bits distintos: la misma imagen recomprimida
    [InlineData(0b1111111L, false)]   // 7 bits: otra imagen
    public void Misma_imagen_hasta_6_bits_distintos(long diferencia, bool misma)
    {
        long original = 0x1234_5678_9ABC_DEF0;
        Assert.Equal(misma, Hidratacion.MismaImagen(original, original ^ diferencia));
    }

    [Fact]
    public void Los_parametros_salen_de_parametros_motor()
    {
        var p = ParametrosHidratacion.Predeterminados;
        Assert.Equal(15, p.FotoMinutosMax);
        Assert.Equal(6, p.DistanciaHammingMax);
        Assert.Equal(30, p.DiasAComparar);
        Assert.Equal((1, 2000), (p.CantidadMinMl, p.CantidadMaxMl));
        Assert.Equal((500, 5000), (p.MetaPersonalizadaMinMl, p.MetaPersonalizadaMaxMl));
    }
}

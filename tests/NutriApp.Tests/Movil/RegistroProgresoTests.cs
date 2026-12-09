using System.Net;
using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-16 · Pestañas Registrar (comidas y agua) y Progreso, con un servidor falso.</summary>
public class RegistroProgresoTests
{
    private static readonly DateOnly Dia = new(2026, 12, 9);
    private static readonly DateTime Mediodia = new(2026, 12, 9, 12, 30, 0);

    private static ImagenRespuesta Icono(string i) => new("icono", i, null, null, null);

    private static BusquedaRespuesta Busqueda() => new(2, 1, 20,
    [
        new("alimento", 5, "Arroz blanco, cocido", "CER", "Cereales", "1 taza", 160, "g", 208, true, [], Icono("cereales")),
        new("alimento", 9, "Leche entera", "LAC", "Lácteos", "1 vaso", 240, "ml", 146, true,
            [new AdvertenciaRespuesta("alergeno", "Contiene lácteos, que marcaste en tu perfil.")], Icono("lacteos")),
    ]);

    private static RegistroRespuesta Registro(int id, string comida, int tipo, string nombre, double kcal) =>
        new(id, Dia, tipo, comida, "alimento", 5, nombre, "1 taza", 160, "g", kcal, 4, 45, 0.5, null, Mediodia, []);

    private static AguaDiaRespuesta Agua(int consumido, params RegistroAguaRespuesta[] registros) =>
        new(Dia, new MetaAguaRespuesta(2000, "general", 2000, 1, "Meta general para mujeres (EFSA)."), consumido,
            consumido / 20.0, 2000 - consumido, registros,
            [new TomaAguaRespuesta("almuerzo", new TimeOnly(12, 0), 500, "Toma 500 ml de agua antes del almuerzo.")],
            consumido < 500 ? [new AvisoSaludRespuesta("agua_baja", "Vas con poca agua para esta hora.")] : []);

    private static async Task<(Entorno E, RegistrarViewModel Vm)> Registrar()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/registros", HttpStatusCode.OK,
            new RegistrosDiaRespuesta(Dia, 208, [Registro(1, "almuerzo", 2, "Arroz blanco, cocido", 208)]));
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.OK, Agua(250,
            new RegistroAguaRespuesta(3, Mediodia.ToUniversalTime(), 250, "manual", "confirmado")));
        e.Servidor.Responder("GET", "api/alimentos", HttpStatusCode.OK, Busqueda());
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());
        var vm = new RegistrarViewModel(e.Api, () => Mediodia);
        await vm.AlAparecerAsync();
        return (e, vm);
    }

    // ------------------------------------------------------------------ Registrar · comida

    [Theory]
    [InlineData(7, "desayuno")]
    [InlineData(12, "almuerzo")]
    [InlineData(16, "merienda")]
    [InlineData(20, "cena")]
    public void La_comida_se_elige_segun_la_hora(int hora, string comida)
    {
        Assert.Equal(comida, RegistrarViewModel.ComidaSegunHora(new DateTime(2026, 12, 9, hora, 0, 0)));
    }

    [Fact]
    public async Task Al_abrir_muestra_lo_registrado_hoy_y_el_agua()
    {
        var (_, vm) = await Registrar();

        Assert.Equal("", vm.MensajeError);
        Assert.False(vm.SinPerfil);
        Assert.Equal("almuerzo", vm.ComidaElegida);
        Assert.Equal("Hoy llevas " + TextosMenu.Kcal(208), vm.KcalHoy);
        Assert.Equal("Almuerzo · Arroz blanco, cocido", vm.RegistrosHoy.Single().Titulo);
        Assert.Equal("250 ml", vm.AguaConsumida);
        Assert.Equal("de 2.000 ml", vm.AguaMeta);
        Assert.Equal(0.125, vm.ProgresoAgua, 3);
        Assert.True(vm.HayAvisosAgua);
        Assert.True(vm.HayTomas);
        Assert.Equal("250 ml", vm.AguaHoy.Single().Valor);
    }

    [Fact]
    public async Task Buscar_pide_solo_lo_apto_para_la_comida_y_marca_advertencias()
    {
        var (e, vm) = await Registrar();
        vm.TextoBusqueda = "ar";            // escribir no espera aquí: se llama directo
        await vm.BuscarAsync();

        Assert.Contains("buscar=ar", e.Servidor.Consultas[^1]);
        Assert.Contains("comida=almuerzo", e.Servidor.Consultas[^1]);
        Assert.Equal(2, vm.Resultados.Count);
        Assert.Equal("1 taza (160 g) · " + TextosMenu.Kcal(208), vm.Resultados[0].Detalle);
        Assert.Equal("1 vaso (240 ml) · " + TextosMenu.Kcal(146), vm.Resultados[1].Detalle);
        Assert.False(vm.Resultados[0].HayAdvertencia);
        Assert.StartsWith("Contiene lácteos", vm.Resultados[1].Advertencia);
        Assert.Equal("grupo_cereales.png", vm.Resultados[0].Icono);
    }

    [Fact]
    public async Task Cambiar_de_comida_vuelve_a_buscar()
    {
        var (e, vm) = await Registrar();
        vm.TextoBusqueda = "arroz";
        await vm.BuscarAsync();
        vm.ElegirComidaComando.Execute(vm.Comidas.Single(c => c.Clave == "cena"));
        await Task.Delay(50);

        Assert.Equal("cena", vm.ComidaElegida);
        Assert.Contains("comida=cena", e.Servidor.Consultas[^1]);
    }

    [Fact]
    public async Task Una_letra_no_busca()
    {
        var (e, vm) = await Registrar();
        var antes = e.Servidor.Peticiones.Count;
        vm.TextoBusqueda = "a";
        await vm.BuscarAsync();
        Assert.Equal(antes, e.Servidor.Peticiones.Count);
        Assert.Empty(vm.Resultados);
    }

    [Fact]
    public async Task Elegir_porciones_cambia_las_kcal_y_registrar_envia_porciones()
    {
        var (e, vm) = await Registrar();
        vm.TextoBusqueda = "arroz";
        await vm.BuscarAsync();
        vm.SeleccionarComando.Execute(vm.Resultados[0]);
        Assert.True(vm.HaySeleccionado);
        Assert.Equal("Se sumarán " + TextosMenu.Kcal(208), vm.KcalASumar);

        vm.ElegirPorcionComando.Execute(vm.Porciones.Single(p => p.Texto == "1½"));
        Assert.Equal("Se sumarán " + TextosMenu.Kcal(312), vm.KcalASumar);

        e.Servidor.Responder("POST", "api/registros", HttpStatusCode.Created, Registro(2, "almuerzo", 2, "Arroz blanco, cocido", 312));
        await ((ComandoAsync)vm.RegistrarComando).EjecutarAsync();

        using var json = JsonDocument.Parse(e.Servidor.Peticiones.Single(p => p.Metodo == "POST").Cuerpo!);
        Assert.Equal("almuerzo", json.RootElement.GetProperty("comida").GetString());
        Assert.Equal("alimento", json.RootElement.GetProperty("tipo").GetString());
        Assert.Equal(5, json.RootElement.GetProperty("id").GetInt32());
        Assert.Equal(1.5, json.RootElement.GetProperty("porciones").GetDouble());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("gramos").ValueKind);

        Assert.Equal("Listo: Arroz blanco, cocido quedó registrado en tu almuerzo (+ " + TextosMenu.Kcal(312) + ").", vm.Confirmacion);
        Assert.False(vm.HaySeleccionado);
        Assert.Equal("", vm.TextoBusqueda);
    }

    [Fact]
    public async Task Borrar_un_registro_lo_quita()
    {
        var (e, vm) = await Registrar();
        e.Servidor.Responder("DELETE", "api/registros/1", HttpStatusCode.NoContent);
        e.Servidor.Responder("GET", "api/registros", HttpStatusCode.OK, new RegistrosDiaRespuesta(Dia, 0, []));

        await ((ComandoAsync)vm.RegistrosHoy[0].BorrarComando).EjecutarAsync();

        Assert.Empty(vm.RegistrosHoy);
        Assert.False(vm.HayRegistrosHoy);
        Assert.Contains(e.Servidor.Peticiones, p => p.Metodo == "DELETE" && p.Ruta == "api/registros/1");
    }

    [Fact]
    public async Task Sin_perfil_lo_avisa()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/registros", HttpStatusCode.NotFound, ServidorFalso.Problema(404, "Sin perfil"));
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.NotFound, ServidorFalso.Problema(404, "Sin perfil"));
        var vm = new RegistrarViewModel(e.Api, () => Mediodia);
        await vm.AlAparecerAsync();
        Assert.True(vm.SinPerfil);
        Assert.Equal("", vm.MensajeError);
    }

    // ------------------------------------------------------------------ Registrar · agua

    [Fact]
    public async Task Sumar_un_vaso_de_agua()
    {
        var (e, vm) = await Registrar();
        e.Servidor.Responder("POST", "api/agua", HttpStatusCode.Created,
            new RegistroAguaRespuesta(4, Mediodia.ToUniversalTime(), 250, "manual", "confirmado"));
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.OK, Agua(500));

        await ((ComandoAsync)vm.SumarAguaComando).EjecutarAsync("250");

        using var json = JsonDocument.Parse(e.Servidor.Peticiones.Single(p => p.Metodo == "POST").Cuerpo!);
        Assert.Equal(250, json.RootElement.GetProperty("cantidadMl").GetInt32());
        Assert.Equal("Listo: + 250 ml de agua.", vm.Confirmacion);
        Assert.Equal("500 ml", vm.AguaConsumida);
        Assert.False(vm.HayAvisosAgua);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("2500")]
    [InlineData("mucho")]
    public async Task Otra_cantidad_de_agua_invalida_no_se_envia(string texto)
    {
        var (e, vm) = await Registrar();
        vm.AguaPersonalizada = texto;
        await ((ComandoAsync)vm.SumarAguaPersonalizadaComando).EjecutarAsync();
        Assert.Equal("Escribe una cantidad entre 1 y 2000 ml.", vm.ErrorAgua);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task La_foto_queda_como_proximamente()
    {
        var (_, vm) = await Registrar();
        Assert.Contains("próximamente", vm.TextoFoto);
    }

    // ------------------------------------------------------------------ Registrar · peso

    [Fact]
    public async Task Peso_muestra_el_actual_y_cambia_de_modo()
    {
        var (_, vm) = await Registrar();
        Assert.True(vm.EsComida);
        vm.VerPesoComando.Execute(null);
        Assert.True(vm.EsPeso);
        Assert.False(vm.EsComida);
        Assert.False(vm.EsAgua);
        Assert.Equal("70,5 kg", vm.PesoActual);     // el del perfil
    }

    [Fact]
    public async Task Registrar_peso_acepta_coma_y_lo_envia()
    {
        var (e, vm) = await Registrar();
        e.Servidor.Responder("POST", "api/peso", HttpStatusCode.Created,
            new RegistroPesoRespuesta(new PesoRespuesta(Dia, 69.2m), 69.2m, 1, "Pésate 2 veces por semana para ajustar tu meta.", null));
        vm.PesoTexto = "69,2";

        await ((ComandoAsync)vm.RegistrarPesoComando).EjecutarAsync();

        using var json = JsonDocument.Parse(e.Servidor.Peticiones.Single(p => p.Metodo == "POST").Cuerpo!);
        Assert.Equal(69.2m, json.RootElement.GetProperty("pesoKg").GetDecimal());
        Assert.Equal("", vm.ErrorPeso);
        Assert.Equal("69,2 kg", vm.PesoActual);
        Assert.Equal("Listo: tu peso de hoy (69,2 kg) quedó guardado.", vm.Confirmacion);
        Assert.StartsWith("Pésate", vm.MensajePeso);
        Assert.Equal("", vm.PesoTexto);
    }

    [Theory]
    [InlineData("")]
    [InlineData("10")]
    [InlineData("setenta")]
    public async Task Peso_invalido_no_se_envia(string texto)
    {
        var (e, vm) = await Registrar();
        vm.PesoTexto = texto;
        await ((ComandoAsync)vm.RegistrarPesoComando).EjecutarAsync();
        Assert.StartsWith("Escribe tu peso", vm.ErrorPeso);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    // ------------------------------------------------------------------ Progreso

    private static ProgresoDiaRespuesta Dia1(double kcal, string estado) =>
        new(Dia, 1410, kcal, Math.Round(kcal / 1410 * 100, 1), 1410 - kcal, estado,
            new MacrosRespuesta(70, 176, 47), new MacrosRespuesta(40, 200, 20), 1200, false, 2000, 30, 35,
            [
                new(1, "desayuno", 352.5, 300, 85, 1, "por_debajo"),
                new(2, "almuerzo", 493.5, 600, 121.6, 2, "por_encima"),
                new(3, "merienda", 141, 0, 0, 0, "sin_registros"),
                new(4, "cena", 423, 0, 0, 0, "sin_registros"),
            ], []);

    private static ProgresoPeriodoRespuesta Semana() => new(Dia.AddDays(-6), Dia, 1410, 2, 1, 50, 1150,
        Enumerable.Range(0, 7).Select(i => new DiaProgresoRespuesta(Dia.AddDays(i - 6), i == 6 ? 900 : i == 5 ? 1400 : 0,
            i == 6 ? 63.8 : i == 5 ? 99.3 : 0, i == 6 ? "por_debajo" : i == 5 ? "dentro" : "sin_registros")).ToList(),
        [new PesoRespuesta(Dia.AddDays(-3), 70.0m), new PesoRespuesta(Dia, 69.4m)]);

    private static async Task<(Entorno E, ProgresoViewModel Vm)> Progreso(double kcal = 900, string estado = "por_debajo")
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/progreso/dia", HttpStatusCode.OK, Dia1(kcal, estado));
        e.Servidor.Responder("GET", "api/progreso", HttpStatusCode.OK, Semana());
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.OK, Agua(750));
        var vm = new ProgresoViewModel(e.Api);
        await vm.AlAparecerAsync();
        return (e, vm);
    }

    [Fact]
    public async Task Progreso_muestra_el_dia_las_comidas_el_agua_la_semana_y_el_peso()
    {
        var (_, vm) = await Progreso();

        Assert.Equal("", vm.MensajeError);
        Assert.True(vm.HayDatos);
        Assert.Equal("900", vm.KcalConsumidas);
        Assert.Equal("de " + TextosMenu.Kcal(1410), vm.KcalObjetivo);
        Assert.Equal("64 %", vm.Porcentaje);
        Assert.Equal("Te faltan " + TextosMenu.Kcal(510) + " para tu meta.", vm.Estado);
        Assert.Equal(new[] { "Proteína", "Carbohidratos", "Grasa" }, vm.Macros.Select(m => m.Titulo));
        Assert.Equal("40 de 70 g", vm.Macros[0].Valor);
        Assert.True(vm.Macros[1].Pasado);                         // 200 g de 176: se pasó
        Assert.True(vm.Comidas[1].Pasado);                        // almuerzo por encima
        Assert.Equal(1, vm.Comidas[1].Progreso);
        Assert.Contains("falta el dato", vm.Sodio);
        Assert.Equal("750 de 2.000 ml", vm.Agua);
        Assert.Equal(7, vm.Semana.Count);
        Assert.Equal("—", vm.Semana[0].Valor);
        Assert.Equal("1 de 2 días dentro de tu meta (50 %)", vm.Cumplimiento);
        Assert.Equal("Promedio: " + TextosMenu.Kcal(1150) + " al día", vm.Promedio);
        Assert.Equal("69,4 kg", vm.PesoActual);
        Assert.Equal(2, vm.Pesos.Count);
    }

    [Theory]
    [InlineData("sin_registros", 0, "Aún no registras comidas hoy.")]
    [InlineData("dentro", 50, "¡Vas dentro de tu meta de hoy!")]
    [InlineData("por_encima", -200, "Pasaste tu meta por 200 kcal.")]
    public void Textos_del_estado(string estado, double restantes, string texto)
    {
        Assert.Equal(texto, ProgresoViewModel.TextoEstado(estado, restantes));
    }

    [Fact]
    public async Task Progreso_sin_perfil()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/progreso/dia", HttpStatusCode.NotFound, ServidorFalso.Problema(404, "Sin perfil"));
        var vm = new ProgresoViewModel(e.Api);
        await vm.AlAparecerAsync();
        Assert.True(vm.SinPerfil);
        Assert.False(vm.HayDatos);
    }
}

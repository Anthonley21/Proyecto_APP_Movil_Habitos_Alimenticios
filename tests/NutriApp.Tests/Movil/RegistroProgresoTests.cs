using System.Net;
using System.Text.Json;
using NutriApp.Mobile.Core.Agua;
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
        Assert.Equal("1 vaso", vm.AguaConsumida);          // ACT-18: en vasos, sin ml
        Assert.Equal("de 8 vasos", vm.AguaMeta);
        Assert.Equal(0.125, vm.ProgresoAgua, 3);
        // ACT-22: 8 vasos dibujados, el primero lleno
        Assert.Equal(8, vm.Vasos.Count);
        Assert.Equal(1, vm.Vasos.Count(v => v.Lleno));
        Assert.True(vm.Vasos[0].Lleno);
        Assert.Equal("Te faltan 7 vasos.", vm.EstadoVasos);
        Assert.Equal("1 de 8 vasos de agua. Te faltan 7 vasos.", vm.DescripcionVasos);
        Assert.False(vm.MetaAguaCumplida);
        Assert.True(vm.HayAvisosAgua);
        Assert.True(vm.HayTomas);
        Assert.Equal("✓ registrada", vm.AguaHoy.Single().Valor);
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

    // ACT-18: el agua se registra solo con foto; un modelo ya entrenado reconoce el envase y se suma un vaso estándar

    private sealed class CamaraFalsa(bool cancela = false) : ICamaraAgua
    {
        public bool PuedeTomarFoto => true;
        public Task<Stream?> TomarFotoAsync() => Task.FromResult<Stream?>(cancela ? null : new MemoryStream([1, 2, 3]));
        public Task<Stream?> ElegirFotoAsync() => TomarFotoAsync();
    }

    private sealed class ReconocedorFalso(params EtiquetaImagen[] etiquetas) : IReconocedorEnvase
    {
        public int Llamadas { get; private set; }
        public bool Disponible => true;
        public Task<IReadOnlyList<EtiquetaImagen>> EtiquetarAsync(Stream foto, CancellationToken ct = default)
        {
            Llamadas++;
            return Task.FromResult<IReadOnlyList<EtiquetaImagen>>(etiquetas);
        }
    }

    private sealed class HuellaFalsa(DateTimeOffset? tomada) : IHuellaFoto
    {
        public Task<HuellaFoto> CalcularAsync(byte[] archivo) =>
            Task.FromResult(new HuellaFoto(HuellaFoto.Sha256Hex(archivo), 0x1234, tomada, "Google", "Pixel", 1080, 1920, archivo.Length));
    }

    private static async Task<(Entorno E, RegistrarViewModel Vm)> RegistrarConFoto(IReconocedorEnvase rec, ICamaraAgua? camara = null,
        IHuellaFoto? huellas = null)
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/registros", HttpStatusCode.OK, new RegistrosDiaRespuesta(Dia, 0, []));
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.OK, Agua(0));
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());
        var vm = new RegistrarViewModel(e.Api, () => Mediodia, rec, camara ?? new CamaraFalsa(), huellas);
        await vm.AlAparecerAsync();
        return (e, vm);
    }

    [Fact]
    public async Task Una_foto_con_un_vaso_registra_un_vaso_estandar_sin_decir_cuanta_agua()
    {
        var (e, vm) = await RegistrarConFoto(new ReconocedorFalso(new("Tableware", 0.95), new("Cup", 0.88)));
        e.Servidor.Responder("POST", "api/agua", HttpStatusCode.Created,
            new RegistroAguaRespuesta(4, Mediodia.ToUniversalTime(), 250, "foto", "confirmado"));
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.OK, Agua(250,
            new RegistroAguaRespuesta(4, Mediodia.ToUniversalTime(), 250, "foto", "confirmado")));

        await ((ComandoAsync)vm.TomarFotoAguaComando).EjecutarAsync();

        using var json = JsonDocument.Parse(e.Servidor.Peticiones.Single(p => p.Metodo == "POST").Cuerpo!);
        Assert.Equal(VerificacionAgua.MlPorVaso, json.RootElement.GetProperty("cantidadMl").GetInt32());
        Assert.True(json.RootElement.GetProperty("verificadoConFoto").GetBoolean());
        Assert.Equal("Listo: verificamos que tomaste agua (se reconoció un vaso o taza).", vm.Confirmacion);
        Assert.DoesNotContain("ml", vm.Confirmacion);
        Assert.Equal("1 vaso", vm.AguaConsumida);
        Assert.Equal("✓ verificada con foto", vm.AguaHoy.Single().Valor);
        Assert.Equal("", vm.ErrorAgua);
        Assert.False(vm.Verificando);
    }

    [Fact]
    public async Task Una_foto_sin_envase_no_registra_nada()
    {
        var (e, vm) = await RegistrarConFoto(new ReconocedorFalso(new("Table", 0.9), new("Cup", 0.3)));
        await ((ComandoAsync)vm.TomarFotoAguaComando).EjecutarAsync();
        Assert.Equal("No pudimos reconocer un vaso, taza o botella en la foto. Toma otra con el envase solo, más cerca y bien iluminado.", vm.ErrorAgua);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    // ACT-19 · La misma foto no cuenta dos veces; una foto vieja de la galería tampoco

    [Fact]
    public async Task Una_foto_de_la_galeria_que_no_es_de_hoy_no_cuenta()
    {
        var rec = new ReconocedorFalso(new EtiquetaImagen("Cup", 0.9));
        var (e, vm) = await RegistrarConFoto(rec, huellas: new HuellaFalsa(new DateTimeOffset(Mediodia.AddDays(-1))));
        await ((ComandoAsync)vm.ElegirFotoAguaComando).EjecutarAsync();
        Assert.Equal("Esa foto no es de hoy. Elige una foto que hayas tomado hoy o toma una nueva.", vm.ErrorAgua);
        Assert.Equal(0, rec.Llamadas);   // ni siquiera se analiza
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Se_envia_la_huella_de_la_foto_y_no_la_imagen()
    {
        var (e, vm) = await RegistrarConFoto(new ReconocedorFalso(new EtiquetaImagen("Cup", 0.876)),
            huellas: new HuellaFalsa(new DateTimeOffset(Mediodia.AddMinutes(-1))));
        e.Servidor.Responder("POST", "api/agua", HttpStatusCode.Created,
            new RegistroAguaRespuesta(4, Mediodia.ToUniversalTime(), 250, "foto", "confirmado"));
        await ((ComandoAsync)vm.ElegirFotoAguaComando).EjecutarAsync();

        var post = Assert.Single(e.Servidor.Peticiones, p => p.Metodo == "POST");
        Assert.Contains($"\"sha256\":\"{HuellaFoto.Sha256Hex([1, 2, 3])}\"", post.Cuerpo);
        Assert.Contains("\"confianza\":0.88", post.Cuerpo);
        Assert.Contains("\"hashPerceptual\":4660", post.Cuerpo);
        Assert.StartsWith("Listo: verificamos que tomaste agua", vm.Confirmacion);
    }

    [Fact]
    public async Task Si_la_API_dice_que_la_foto_es_repetida_se_explica()
    {
        var (e, vm) = await RegistrarConFoto(new ReconocedorFalso(new EtiquetaImagen("Cup", 0.9)));
        e.Servidor.Responder("POST", "api/agua", HttpStatusCode.Conflict, new
        {
            title = "Foto repetida", status = 409,
            detail = "Ya usaste esta foto para registrar agua. Toma una foto nueva de tu vaso con agua.",
        });
        await ((ComandoAsync)vm.ElegirFotoAguaComando).EjecutarAsync();
        Assert.Equal("Ya usaste esta foto para registrar agua. Toma una foto nueva de tu vaso con agua.", vm.ErrorAgua);
        Assert.Equal("", vm.Confirmacion);
    }

    [Fact]
    public void El_dhash_marca_si_cada_pixel_es_mas_claro_que_el_de_su_derecha()
    {
        // cada fila baja de brillo hacia la derecha → los 64 bits en 1
        var bajando = Enumerable.Range(0, 72).Select(i => 255 - (i % 9) * 20).ToArray();
        Assert.Equal(-1L, HuellaFoto.DHash(bajando));
        var subiendo = Enumerable.Range(0, 72).Select(i => (i % 9) * 20).ToArray();
        Assert.Equal(0L, HuellaFoto.DHash(subiendo));
    }

    [Theory]
    [InlineData("2026:12:10 12:41:05", true)]
    [InlineData("", false)]
    [InlineData("0000:00:00 00:00:00", false)]
    public void La_fecha_del_EXIF_se_lee_con_la_zona_del_telefono(string valor, bool hay)
    {
        var f = HuellaFoto.LeerFechaExif(valor, TimeSpan.FromHours(-5));
        Assert.Equal(hay, f is not null);
        if (hay) Assert.Equal(new DateTimeOffset(2026, 12, 10, 12, 41, 5, TimeSpan.FromHours(-5)), f);
    }

    [Fact]
    public async Task Un_vaso_con_cafe_no_cuenta_como_agua()
    {
        var (e, vm) = await RegistrarConFoto(new ReconocedorFalso(new("Cup", 0.92), new("Coffee", 0.81)));
        await ((ComandoAsync)vm.TomarFotoAguaComando).EjecutarAsync();
        Assert.StartsWith("Parece que en la foto hay café, no agua", vm.ErrorAgua);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Si_cancela_la_camara_no_pasa_nada()
    {
        var rec = new ReconocedorFalso(new EtiquetaImagen("Cup", 0.9));
        var (e, vm) = await RegistrarConFoto(rec, new CamaraFalsa(cancela: true));
        await ((ComandoAsync)vm.TomarFotoAguaComando).EjecutarAsync();
        Assert.Equal(0, rec.Llamadas);
        Assert.Equal("", vm.ErrorAgua);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Sin_reconocedor_lo_avisa_y_no_registra()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/registros", HttpStatusCode.OK, new RegistrosDiaRespuesta(Dia, 0, []));
        e.Servidor.Responder("GET", "api/agua", HttpStatusCode.OK, Agua(0));
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());
        var vm = new RegistrarViewModel(e.Api, () => Mediodia);
        await vm.AlAparecerAsync();
        await ((ComandoAsync)vm.ElegirFotoAguaComando).EjecutarAsync();
        Assert.StartsWith("En este dispositivo no se puede verificar", vm.ErrorAgua);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
    }

    [Theory]
    [InlineData("Cup", 0.9, true, "un vaso o taza")]
    [InlineData("bottle", 0.7, true, "una botella")]
    [InlineData("Mug", 0.5, true, "una taza")]
    [InlineData("Juice", 0.8, false, null)]
    [InlineData("Water bottle", 0.45, true, "una botella de agua")]
    [InlineData("Cup", 0.34, false, null)]
    [InlineData("Table", 0.99, false, null)]
    public void Se_acepta_solo_un_envase_con_confianza_suficiente(string etiqueta, double confianza, bool ok, string? envase)
    {
        var r = VerificacionAgua.Evaluar([new EtiquetaImagen(etiqueta, confianza)]);
        Assert.Equal(ok, r.Reconocido);
        Assert.Equal(envase, r.Envase);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(250, 1)]
    [InlineData(500, 2)]
    [InlineData(330, 1)]
    [InlineData(750, 3)]
    public void Los_ml_se_cuentan_en_vasos_de_250(int ml, int vasos) => Assert.Equal(vasos, VerificacionAgua.Vasos(ml));

    [Theory]
    [InlineData("Toma 500 ml de agua unos 30 minutos antes del almuerzo.", "Toma 2 vasos de agua unos 30 minutos antes del almuerzo.")]
    [InlineData("Llevas 0 ml de agua; deberías llevar unos 1000 ml.", "Llevas 0 vasos de agua; deberías llevar unos 4 vasos.")]
    [InlineData("Sin cantidades.", "Sin cantidades.")]
    public void Los_textos_del_agua_no_muestran_ml(string api, string app) => Assert.Equal(app, VerificacionAgua.SinMl(api));

    [Fact]
    public void Los_recortes_se_juntan_con_la_confianza_mas_alta()
    {
        var r = VerificacionAgua.Combinar([
            [new EtiquetaImagen("Display device", 0.43), new EtiquetaImagen("Bottle", 0.2)],
            [new EtiquetaImagen("Water bottle", 0.81), new EtiquetaImagen("bottle", 0.55)]]);
        Assert.Equal("Water bottle", r[0].Texto);
        Assert.Equal(0.55, r.Single(e => e.Texto == "Bottle").Confianza);
        Assert.True(VerificacionAgua.Evaluar(r).Reconocido);
    }

    [Theory]
    [InlineData(1600, 7)]
    [InlineData(2000, 8)]
    public void La_meta_se_muestra_en_vasos(int ml, int vasos) => Assert.Equal(vasos, VerificacionAgua.MetaVasos(ml));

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
        Assert.Equal("3 de 8 vasos", vm.Agua);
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

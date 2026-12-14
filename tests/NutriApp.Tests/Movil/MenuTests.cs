using System.Net;
using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-15 · Pantallas Hoy (menú del día) y alternativas de una comida, con un servidor falso.</summary>
public class MenuTests
{
    private const string RutaMenu = "api/recomendaciones/menu";
    private const string RutaElegir = "api/recomendaciones/elegir";
    private static readonly DateOnly Dia = new(2026, 12, 9);

    private static ImagenRespuesta Icono(string i) => new("icono", i, null, null, null);

    private static OpcionMenuRespuesta Opcion(int pos, string tipo, int id, string nombre, double kcal, int? haceDias = null,
        ImagenRespuesta? imagen = null, IReadOnlyList<ComponenteRespuesta>? partes = null) =>
        new(pos, tipo, id, nombre, "1 plato", 331, kcal, Math.Round(kcal / 493.5 * 100, 1), 25, 60, 16, "CAR", "Carnes",
            0.97, imagen?.Url, partes,
            new ExplicacionRespuesta($"Encaja en tu almuerzo: aporta {kcal} kcal.", ["Aporta mucho.", "No contiene lácteos."]),
            imagen ?? Icono("carnes"), haceDias);

    public static MenuRespuesta Ejemplo(ElegidaRespuesta? elegidaAlmuerzo = null, double registradas = 0)
    {
        MenuComidaRespuesta C(int id, string nombre, double meta, IReadOnlyList<OpcionMenuRespuesta> alt,
            ElegidaRespuesta? e = null, double reg = 0, string? aviso = null) =>
            new(id, nombre, meta, new MacrosRespuesta(20, 50, 12), true, aviso, reg, e, alt);

        var foto = new ImagenRespuesta("foto", "carnes", "https://recetaskwa.com/seco.jpg", "Recetas Kwa", "https://recetaskwa.com/seco");
        var combinacion = Opcion(1, "combinacion", 30_004, "Avena + Banano", 350, imagen: Icono("cereales"),
            partes: [new(3, "Avena", "CER", "1/2 taza", 40, 150, Icono("cereales")), new(4, "Banano", "FRU", "1 unidad", 100, 89, Icono("frutas"))]);
        return new MenuRespuesta(Dia, 1410,
            new RestriccionesRespuesta(false, false, ["lácteos"]),
            "NutriApp da sugerencias generales y no sustituye…",
            [
                C(1, "desayuno", 352.5, [combinacion, Opcion(2, "alimento", 7, "Huevo", 340), Opcion(3, "plato", 8, "Bolón", 360)]),
                C(2, "almuerzo", 493.5,
                [
                    Opcion(1, "plato", 10, "Seco de carne", 485, imagen: foto),
                    Opcion(2, "plato", 11, "Encebollado", 470),
                    Opcion(3, "plato", 12, "Menestra con pollo", 500, haceDias: 2),
                ], elegidaAlmuerzo, registradas, aviso: "Para almuerzo se repite algo que elegiste en los últimos 7 días."),
                C(3, "merienda", 141, [Opcion(1, "alimento", 20, "Manzana", 140), Opcion(2, "alimento", 21, "Pera", 135), Opcion(3, "alimento", 22, "Mango", 150)]),
                C(4, "cena", 423, [Opcion(1, "plato", 30, "Sopa de quinua", 420), Opcion(2, "plato", 31, "Tortilla", 410), Opcion(3, "plato", 32, "Pescado", 430)]),
            ],
            [new AvisoSaludRespuesta("hipoglucemia", "No pases más de 4 horas sin comer.")]);
    }

    // ------------------------------------------------------------------ Hoy

    [Fact]
    public async Task Hoy_muestra_el_dia_lo_consumido_y_las_4_comidas()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK, Ejemplo(registradas: 485));
        var vm = new MenuDiaViewModel(e.Api, e.Navegacion, () => Dia);

        await vm.AlAparecerAsync();

        Assert.Equal("", vm.MensajeError);
        Assert.True(vm.HayMenu);
        Assert.Equal("Miércoles 9 de diciembre", vm.Fecha);
        Assert.Equal("485", vm.Consumido);
        Assert.Equal("de " + TextosMenu.Kcal(1410), vm.Meta);
        Assert.Equal(485 / 1410.0, vm.Progreso, 3);
        Assert.Equal("Tu menú: Sin lácteos", vm.Restricciones);
        Assert.True(vm.HayAvisosSalud);
        Assert.Equal(new[] { "Desayuno", "Almuerzo", "Merienda", "Cena" }, vm.Comidas.Select(c => c.Titulo));

        var almuerzo = vm.Comidas[1];
        Assert.Equal("Seco de carne", almuerzo.Plato);      // sin elegir: la primera sugerencia
        Assert.False(almuerzo.Elegida);
        Assert.Equal("3 opciones", almuerzo.Estado);
        Assert.Equal("Ver las 3 opciones ›", almuerzo.Pie);
        Assert.Equal("Sugerencia", almuerzo.Insignia);        // ACT-19.1: no parece que ya esté elegida
        Assert.Equal("Te faltan " + TextosMenu.Kcal(925) + ".", vm.Restante);
        Assert.Equal("Combinación de 2 · 331 g", vm.Comidas[0].Detalle);
        Assert.True(almuerzo.TieneFoto);
        Assert.Equal("grupo_cereales.png", vm.Comidas[0].Icono);
        Assert.Equal("token-valido", e.Servidor.Peticiones.Single().Token);
    }

    [Fact]
    public async Task Hoy_marca_lo_elegido()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK,
            Ejemplo(new ElegidaRespuesta(99, "plato", 11, "Encebollado", 470), 470));
        var vm = new MenuDiaViewModel(e.Api, e.Navegacion, () => Dia);

        await vm.CargarAsync();

        var almuerzo = vm.Comidas[1];
        Assert.True(almuerzo.Elegida);
        Assert.Equal("Encebollado", almuerzo.Plato);
        Assert.Equal("Elegida", almuerzo.Estado);
        Assert.Equal("Cambiar mi elección ›", almuerzo.Pie);
        Assert.Equal("✓ Elegida", almuerzo.Insignia);
        Assert.Contains("Ver opciones", almuerzo.Descripcion);
    }

    [Fact]
    public async Task Sin_perfil_lleva_una_sola_vez_al_formulario()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.NotFound,
            ServidorFalso.Problema(404, "Perfil no encontrado", "Primero completa tu perfil."));
        var vm = new MenuDiaViewModel(e.Api, e.Navegacion, () => Dia);

        await vm.AlAparecerAsync();
        Assert.True(vm.SinPerfil);
        Assert.False(vm.HayMenu);
        Assert.Equal(Rutas.Perfil, e.Navegacion.Ultima);

        await vm.AlAparecerAsync();   // volvió atrás sin guardar: ve el botón, no lo vuelve a llevar
        Assert.Single(e.Navegacion.Visitas);
    }

    [Fact]
    public async Task Tocar_una_comida_abre_sus_alternativas()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK, Ejemplo());
        var vm = new MenuDiaViewModel(e.Api, e.Navegacion, () => Dia);
        await vm.CargarAsync();

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)vm.AbrirComidaComando).EjecutarAsync(vm.Comidas[3]);

        Assert.Equal(Rutas.Comida, e.Navegacion.Ultima);
        Assert.Equal("cena", e.Navegacion.Visitas[^1].Parametros![Rutas.ParamComida]);
    }

    [Fact]
    public async Task Sin_conexion_muestra_el_mensaje()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.SinRed = true;
        var vm = new MenuDiaViewModel(e.Api, e.Navegacion, () => Dia);

        await vm.CargarAsync();

        Assert.Equal(ClienteNutriApp.MensajeSinConexion, vm.MensajeError);
        Assert.False(vm.HayMenu);
        Assert.False(vm.Cargando);
    }

    // ------------------------------------------------------------------ alternativas de una comida

    private static async Task<(Entorno E, ComidaMenuViewModel Vm)> Almuerzo(MenuRespuesta? menu = null)
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK, menu ?? Ejemplo());
        var vm = new ComidaMenuViewModel(e.Api, e.Navegacion);
        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamComida] = "almuerzo" });
        await vm.AlAparecerAsync();
        return (e, vm);
    }

    [Fact]
    public async Task Las_tarjetas_traen_porcion_kcal_ajuste_y_rotacion()
    {
        var (_, vm) = await Almuerzo();

        Assert.Equal("Almuerzo", vm.Titulo);
        Assert.Equal("Meta " + TextosMenu.Kcal(493.5), vm.Meta);
        Assert.True(vm.HayAviso);
        Assert.Equal(3, vm.Opciones.Count);

        var seco = vm.Opciones[0];
        Assert.Equal("Seco de carne", seco.Nombre);
        Assert.Equal("1 plato (331 g)", seco.Porcion);
        Assert.Equal(TextosMenu.Kcal(485), seco.Kcal);
        Assert.Equal("Cubre el 98 % de tu almuerzo", seco.Ajuste);
        Assert.True(seco.TieneFoto);
        Assert.Equal("Foto: Recetas Kwa", seco.CreditoFoto);
        Assert.False(seco.HayRotacion);

        var menestra = vm.Opciones[2];
        Assert.True(menestra.HayRotacion);
        Assert.Equal("La elegiste hace 2 días", menestra.Rotacion);
        Assert.Equal("grupo_carnes.png", menestra.Icono);
    }

    [Fact]
    public async Task Las_combinaciones_muestran_sus_dos_partes()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK, Ejemplo());
        var vm = new ComidaMenuViewModel(e.Api, e.Navegacion);
        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamComida] = "desayuno" });
        await vm.CargarAsync();

        var avena = vm.Opciones[0];
        Assert.True(avena.EsCombinacion);
        Assert.Equal("• Avena: 1/2 taza (40 g)\n• Banano: 1 unidad (100 g)", avena.Partes);
        Assert.Equal("Combinación de 2 · 331 g", avena.Porcion);
    }

    [Fact]
    public async Task Por_que_muestra_y_oculta_la_explicacion()
    {
        var (_, vm) = await Almuerzo();
        var seco = vm.Opciones[0];
        Assert.False(seco.MostrarPorque);
        Assert.Equal("¿Por qué?", seco.TextoPorque);

        seco.PorqueComando.Execute(null);
        Assert.True(seco.MostrarPorque);
        Assert.Equal("Ocultar", seco.TextoPorque);
        Assert.StartsWith("Encaja en tu almuerzo", seco.Resumen);
        Assert.Equal(2, seco.Puntos.Count);

        seco.PorqueComando.Execute(null);
        Assert.False(seco.MostrarPorque);
    }

    [Fact]
    public async Task Elegir_la_registra_y_queda_marcada()
    {
        var (e, vm) = await Almuerzo();
        e.Servidor.Responder("POST", RutaElegir, cuerpo =>
        {
            // después de elegir, el menú ya trae la elegida
            e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK, Ejemplo(new ElegidaRespuesta(5, "plato", 11, "Encebollado", 470), 470));
            return (HttpStatusCode.Created, new ElegirRespuesta(5, Dia, "almuerzo", new ExplicacionRespuesta("Encaja", [])));
        });
        var encebollado = vm.Opciones[1];
        encebollado.PorqueComando.Execute(null);

        await ((NutriApp.Mobile.Core.Mvvm.ComandoAsync)encebollado.ElegirComando).EjecutarAsync();

        var post = e.Servidor.Peticiones.Single(p => p.Metodo == "POST");
        using var json = JsonDocument.Parse(post.Cuerpo!);
        Assert.Equal("almuerzo", json.RootElement.GetProperty("comida").GetString());
        Assert.Equal("plato", json.RootElement.GetProperty("tipo").GetString());
        Assert.Equal(11, json.RootElement.GetProperty("id").GetInt32());

        Assert.Equal("", vm.MensajeError);
        Assert.Equal("Listo: Encebollado quedó registrado en tu almuerzo.", vm.Confirmacion);
        // ACT-19.1: la confirmación también sale dentro de la tarjeta (el aviso de arriba puede quedar fuera de la vista)
        Assert.Equal("✓ Es tu almuerzo de hoy: ya quedó registrada.", vm.Opciones.Single(o => o.EsElegida).MensajeElegida);
        Assert.Equal("", vm.Opciones[0].MensajeElegida);
        Assert.Equal("Ya registraste " + TextosMenu.Kcal(470) + " en tu almuerzo.", vm.Registrado);
        var marcada = vm.Opciones.Single(o => o.EsElegida);
        Assert.Equal("Encebollado", marcada.Nombre);
        Assert.Equal("Elegida", marcada.TextoElegir);
        Assert.False(marcada.ElegirComando.CanExecute(null));
        Assert.True(marcada.MostrarPorque);                   // lo abierto sigue abierto
        Assert.True(vm.Opciones[0].ElegirComando.CanExecute(null));

        // ACT-20: vuelve a Hoy con el mensaje de lo que quedó registrado
        var (ruta, parametros) = e.Navegacion.Visitas[^1];
        Assert.Equal(Rutas.Atras, ruta);
        Assert.Equal("Listo: Encebollado quedó registrado en tu almuerzo.", parametros![Rutas.ParamElegida]);
    }

    [Fact]
    public async Task Hoy_muestra_lo_elegido_al_volver_y_lo_quita_en_la_siguiente_visita()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", RutaMenu, HttpStatusCode.OK, Ejemplo());
        var vm = new MenuDiaViewModel(e.Api, e.Navegacion, () => Dia);

        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamElegida] = "Listo: Encebollado quedó registrado en tu almuerzo." });
        await vm.AlAparecerAsync();
        Assert.True(vm.HayConfirmacion);
        Assert.Equal("Listo: Encebollado quedó registrado en tu almuerzo.", vm.Confirmacion);

        await vm.AlAparecerAsync();   // otra visita a Hoy (por ejemplo, desde otra pestaña)
        Assert.False(vm.HayConfirmacion);
    }

    [Fact]
    public async Task Si_la_opcion_ya_no_esta_muestra_el_mensaje_de_la_api()
    {
        var (e, vm) = await Almuerzo();
        e.Servidor.Responder("POST", RutaElegir, HttpStatusCode.Conflict,
            ServidorFalso.Problema(409, "Esa opción no está en tu menú", "No está entre tus alternativas de almuerzo."));

        await vm.ElegirAsync(vm.Opciones[0]);

        Assert.Equal("No está entre tus alternativas de almuerzo.", vm.MensajeError);
        Assert.False(vm.HayConfirmacion);
        Assert.DoesNotContain(vm.Opciones, o => o.EsElegida);
        Assert.DoesNotContain(e.Navegacion.Visitas, v => v.Ruta == Rutas.Atras);   // con error se queda en las opciones
    }

    // ------------------------------------------------------------------ textos

    [Fact]
    public void Textos_del_menu()
    {
        Assert.Equal("1 taza (240 g)", TextosMenu.Porcion("1 taza", 240));
        Assert.Equal("150 g", TextosMenu.Porcion("150 g", 150));
        Assert.Equal("1½ unidad (60 g)", TextosMenu.Porcion("1½ × 1 unidad", 60));
        Assert.Equal("2 vasos (480 g)", TextosMenu.Porcion("2 × 1 vaso", 480));
        Assert.Equal("2 unidades", TextosMenu.Cantidad("2 × 1 unidad"));
        Assert.Equal("1½ funda pequeña", TextosMenu.Cantidad("1½ × 1 funda pequeña"));
        Assert.Equal("La elegiste ayer", TextosMenu.HaceDias(1));
        Assert.Equal("Tu menú: Sin gluten, lácteos ni huevo · cuida tu diabetes · cuida tu presión",
            TextosMenu.Restricciones(new RestriccionesRespuesta(true, true, ["gluten", "lácteos", "huevo"])));
        Assert.Equal("", TextosMenu.Restricciones(new RestriccionesRespuesta(false, false, [])));
        Assert.Equal("grupo_otros.png", TextosMenu.Icono(null));
    }
}

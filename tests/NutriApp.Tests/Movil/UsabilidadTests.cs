using System.Net;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-19.1 · Mejoras de usabilidad: textos más claros y menos pasos.</summary>
public class UsabilidadTests
{
    // ---------------------------------------------------------------- Perfil

    [Fact]
    public void Cada_objetivo_explica_que_pasa_con_la_energia()
    {
        var vm = new PerfilViewModel(new Entorno().Api, new NavegacionFalsa());
        Assert.Equal(["Bajar de peso", "Mantener mi peso", "Subir de peso"], vm.Objetivos.Select(o => o.Titulo));
        Assert.All(vm.Objetivos, o => Assert.True(o.TieneDescripcion));
        Assert.Contains("500 kcal menos", vm.Objetivos[0].Descripcion);
    }

    [Fact]
    public void La_tarjeta_de_salud_se_marca_tocandola_entera()
    {
        var vm = new PerfilViewModel(new Entorno().Api, new NavegacionFalsa());
        vm.AlternarDiabetesComando.Execute(null);
        vm.AlternarHipertensionComando.Execute(null);
        Assert.True(vm.TieneDiabetes);
        Assert.True(vm.TieneHipertension);
        vm.AlternarDiabetesComando.Execute(null);
        Assert.False(vm.TieneDiabetes);
    }

    // ---------------------------------------------------------------- Hoy

    [Theory]
    [InlineData(0, "Elige qué comer en cada comida.")]
    [InlineData(1410, "¡Llegaste a tu meta de hoy!")]
    [InlineData(1600, "¡Llegaste a tu meta de hoy!")]
    public void Hoy_dice_cuanto_falta(double registradas, string texto)
    {
        var vm = new MenuDiaViewModel(new Entorno().Api, new NavegacionFalsa());
        vm.Mostrar(new MenuRespuesta(new DateOnly(2026, 12, 9), 1410, new RestriccionesRespuesta(false, false, []), "",
            [new MenuComidaRespuesta(2, "almuerzo", 1410, new MacrosRespuesta(1, 1, 1), true, null, registradas, null, [])], []));
        Assert.Equal(texto, vm.Restante);
    }

    // ---------------------------------------------------------------- Comida

    [Fact]
    public void La_pantalla_de_una_comida_dice_que_hacer()
    {
        var vm = new ComidaMenuViewModel(new Entorno().Api, new NavegacionFalsa());
        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamComida] = "cena" });
        Assert.Equal("Elige tu cena", vm.Encabezado);
        Assert.StartsWith("Toca «Elegir» en lo que vas a comer y se registra en tu cena.", vm.Instruccion);
    }

    // ---------------------------------------------------------------- Registrar y Progreso

    [Fact]
    public void Registrar_se_abre_en_peso_desde_progreso()
    {
        var vm = new RegistrarViewModel(new Entorno().Api);
        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamModo] = "peso" });
        Assert.True(vm.EsPeso);
        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamModo] = "otra" });
        Assert.True(vm.EsPeso);   // un modo desconocido no cambia nada
    }

    [Fact]
    public async Task Progreso_lleva_a_anotar_el_peso()
    {
        var e = new Entorno();
        var vm = new ProgresoViewModel(e.Api, e.Navegacion);
        await ((ComandoAsync)vm.AnotarPesoComando).EjecutarAsync();
        var (ruta, p) = Assert.Single(e.Navegacion.Visitas);
        Assert.Equal(Rutas.RegistrarPeso, ruta);
        Assert.Equal("peso", p![Rutas.ParamModo]);
    }

    [Fact]
    public void Mientras_se_elige_la_porcion_no_se_ven_los_resultados()
    {
        var vm = new RegistrarViewModel(new Entorno().Api);
        Assert.True(vm.MostrarResultados);
        vm.SeleccionarComando.Execute(new ResultadoItem(new ResultadoBusquedaRespuesta(
            "alimento", 5, "Arroz blanco, cocido", "CER", "Cereales", "1 taza", 160, "g", 208, true, [],
            new ImagenRespuesta("icono", "cereales", null, null, null))));
        Assert.False(vm.MostrarResultados);
        vm.CancelarComando.Execute(null);
        Assert.True(vm.MostrarResultados);
    }

    // ---------------------------------------------------------------- Eliminar la cuenta

    [Fact]
    public async Task Eliminar_la_cuenta_pide_la_contrasena_y_vuelve_a_la_bienvenida()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("POST", "api/cuenta/eliminar", HttpStatusCode.NoContent);
        var vm = new MiPerfilViewModel(e.Api, e.Navegacion, e.Sesion);

        Assert.False(vm.EliminarCuentaComando.CanExecute(null));   // sin contraseña no se puede
        vm.PedirEliminarComando.Execute(null);
        Assert.True(vm.ConfirmandoEliminar);
        Assert.Equal("No, conservar mi cuenta", vm.TextoPedirEliminar);
        vm.ContrasenaEliminar = "ClaveSegura2026";
        Assert.True(vm.EliminarCuentaComando.CanExecute(null));

        await vm.EliminarCuentaAsync();

        Assert.Contains("\"contrasena\":\"ClaveSegura2026\"", e.Servidor.Peticiones.Single(p => p.Metodo == "POST").Cuerpo);
        Assert.False(e.Sesion.EstaActiva);
        Assert.Null(e.Sesion.Correo);
        Assert.Equal(Rutas.Bienvenida, e.Navegacion.Ultima);
    }

    [Fact]
    public async Task Con_la_contrasena_incorrecta_no_se_elimina_ni_se_cierra_la_sesion()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("POST", "api/cuenta/eliminar", HttpStatusCode.Unauthorized,
            ServidorFalso.Problema(401, "Contraseña incorrecta"));
        var vm = new MiPerfilViewModel(e.Api, e.Navegacion, e.Sesion);
        vm.PedirEliminarComando.Execute(null);
        vm.ContrasenaEliminar = "otra";

        await vm.EliminarCuentaAsync();

        Assert.Equal("La contraseña no es correcta.", vm.ErrorEliminar);
        Assert.True(e.Sesion.EstaActiva);   // el 401 aquí no es «sesión vencida»
        Assert.Empty(e.Navegacion.Visitas);
        Assert.Equal("", vm.ContrasenaEliminar);
    }
}

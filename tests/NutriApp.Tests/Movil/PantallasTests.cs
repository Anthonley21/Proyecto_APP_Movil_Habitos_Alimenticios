using System.Net;
using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-13 · ViewModels de bienvenida, registro, inicio de sesión y perfil (lo que hace cada pantalla).</summary>
public class PantallasTests
{
    // ---------------------------------------------------------------- Registro

    [Fact]
    public void Registro_el_boton_se_activa_solo_con_todo_bien()
    {
        var vm = new RegistroViewModel(new Entorno().Api, new NavegacionFalsa());
        Assert.False(vm.CrearCuentaComando.CanExecute(null));

        vm.Correo = "ana@ejemplo.com";
        vm.Contrasena = "ClaveSegura2026";
        Assert.All(vm.Reglas, r => Assert.True(r.Cumple, r.Texto));
        Assert.False(vm.PuedeCrear);
        Assert.Equal("Para continuar, acepta el uso de tus datos de salud.", vm.QueFalta);

        vm.AceptaDatos = true;   // consentimiento LOPDP: empieza sin marcar
        Assert.True(vm.PuedeCrear);
        Assert.True(vm.CrearCuentaComando.CanExecute(null));
        Assert.Equal("", vm.QueFalta);
    }

    [Fact]
    public void Registro_marca_cada_regla_mientras_se_escribe()
    {
        var vm = new RegistroViewModel(new Entorno().Api, new NavegacionFalsa());
        vm.Contrasena = "clave";
        Assert.Equal("○○✓○✓", string.Concat(vm.Reglas.Select(r => r.Icono)));
        Assert.True(vm.OcultarContrasena);
        vm.AlternarContrasenaComando.Execute(null);
        Assert.False(vm.OcultarContrasena);
        Assert.Equal("Ocultar", vm.TextoMostrar);
    }

    [Fact]
    public async Task Registro_correcto_inicia_sesion_y_va_al_inicio()
    {
        // ACT-19.1: ya no hay que volver a escribir correo y contraseña después de crear la cuenta
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/registro", HttpStatusCode.Created, new { mensaje = "Cuenta creada. Ahora inicia sesión." });
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.OK, new TokenEmitido("abc", Entorno.Hoy.AddMinutes(30)));
        var vm = new RegistroViewModel(e.Api, e.Navegacion) { Correo = " ana@ejemplo.com ", Contrasena = "ClaveSegura2026", AceptaDatos = true };

        await vm.CrearCuentaAsync();

        Assert.Equal(Rutas.Inicio, Assert.Single(e.Navegacion.Visitas).Ruta);
        Assert.True(e.Sesion.EstaActiva);
        Assert.Equal("ana@ejemplo.com", e.Sesion.Correo);
        Assert.Equal("", vm.Contrasena);
        using var login = JsonDocument.Parse(e.Servidor.Peticiones[1].Cuerpo!);
        Assert.Equal("ana@ejemplo.com", login.RootElement.GetProperty("correo").GetString());
    }

    [Fact]
    public async Task Registro_correcto_sin_poder_iniciar_sesion_va_al_login_con_aviso_y_correo()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/registro", HttpStatusCode.Created, new { mensaje = "Cuenta creada. Ahora inicia sesión." });
        // sin respuesta para api/auth/login (404): el inicio automático falla
        var vm = new RegistroViewModel(e.Api, e.Navegacion) { Correo = " ana@ejemplo.com ", Contrasena = "ClaveSegura2026", AceptaDatos = true };

        await vm.CrearCuentaAsync();

        var (ruta, p) = Assert.Single(e.Navegacion.Visitas);
        Assert.Equal("../" + Rutas.Login, ruta);
        Assert.True(p![Rutas.ParamCuentaCreada] is true);
        Assert.Equal("ana@ejemplo.com", p[Rutas.ParamCorreo]);
        Assert.Equal("", vm.Contrasena);
        var enviado = JsonDocument.Parse(e.Servidor.Peticiones[0].Cuerpo!).RootElement;
        Assert.True(enviado.GetProperty("aceptaTratamientoDatos").GetBoolean());
    }

    [Fact]
    public async Task Registro_rechazado_muestra_el_error_junto_a_la_contrasena()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/registro", HttpStatusCode.BadRequest, ServidorFalso.Problema(400, "Validación", null,
            new() { ["Contrasena"] = ["Passwords must use at least 4 different characters."] }));
        var vm = new RegistroViewModel(e.Api, e.Navegacion) { Correo = "ana@ejemplo.com", Contrasena = "ClaveSegura2026", AceptaDatos = true };

        await vm.CrearCuentaAsync();

        Assert.Empty(e.Navegacion.Visitas);
        Assert.Equal("Passwords must use at least 4 different characters.", vm.ErrorContrasena);
        Assert.Equal(ClienteNutriApp.MensajeRevisaDatos, vm.MensajeError);
        Assert.False(vm.Cargando);
    }

    [Fact]
    public async Task Registro_con_correo_ya_usado_no_lo_revela()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/registro", HttpStatusCode.BadRequest,
            ServidorFalso.Problema(400, "No se pudo completar el registro", "Revisa los datos o intenta con otro correo."));
        var vm = new RegistroViewModel(e.Api, e.Navegacion) { Correo = "ana@ejemplo.com", Contrasena = "ClaveSegura2026", AceptaDatos = true };

        await vm.CrearCuentaAsync();

        Assert.Equal("Revisa los datos o intenta con otro correo.", vm.MensajeError);
    }

    // ---------------------------------------------------------------- Login

    [Fact]
    public void Login_muestra_el_aviso_de_cuenta_creada_y_el_correo()
    {
        var e = new Entorno();
        var vm = new LoginViewModel(e.Api, e.Navegacion, e.Sesion);
        vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamCuentaCreada] = true, [Rutas.ParamCorreo] = "ana@ejemplo.com" });

        Assert.Equal("Cuenta creada. Ahora inicia sesión.", vm.Aviso);
        Assert.Equal("ana@ejemplo.com", vm.Correo);
        Assert.False(vm.PuedeIngresar);   // falta la contraseña
    }

    [Fact]
    public async Task Login_correcto_va_al_inicio()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.OK, new TokenEmitido("abc", Entorno.Hoy.AddMinutes(30)));
        var vm = new LoginViewModel(e.Api, e.Navegacion, e.Sesion) { Correo = "ana@ejemplo.com", Contrasena = "ClaveSegura2026" };

        await vm.IngresarAsync();

        Assert.Equal(Rutas.Inicio, e.Navegacion.Ultima);
        Assert.True(e.Sesion.EstaActiva);
        Assert.Equal("", vm.Contrasena);
    }

    [Fact]
    public async Task Login_incorrecto_se_queda_con_el_mensaje()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.Unauthorized, ServidorFalso.Problema(401,
            "Credenciales inválidas", "Correo o contraseña incorrectos. Tras 5 intentos fallidos la cuenta se bloquea 15 minutos."));
        var vm = new LoginViewModel(e.Api, e.Navegacion, e.Sesion) { Correo = "ana@ejemplo.com", Contrasena = "mala" };

        await vm.IngresarAsync();

        Assert.Empty(e.Navegacion.Visitas);
        Assert.Contains("se bloquea 15 minutos", vm.MensajeError);
    }

    [Fact]
    public void Bienvenida_lleva_a_registro_y_a_login()
    {
        var nav = new NavegacionFalsa();
        var vm = new BienvenidaViewModel(nav);
        vm.CrearCuentaComando.Execute(null);
        vm.IniciarSesionComando.Execute(null);
        Assert.Equal(Rutas.Registro + "|" + Rutas.Login, string.Join("|", nav.Visitas.Select(v => v.Ruta)));
    }

    // ---------------------------------------------------------------- Perfil (3 pasos)

    private static async Task<(Entorno, PerfilViewModel)> FormularioAsync(bool editar = false)
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/condiciones", HttpStatusCode.OK, Entorno.CatalogoCondiciones());
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());
        var vm = new PerfilViewModel(e.Api, e.Navegacion);
        if (editar)
            vm.AplicarParametros(new Dictionary<string, object> { [Rutas.ParamModo] = Rutas.ModoEditar });
        await vm.AlAparecerAsync();
        return (e, vm);
    }

    private static void LlenarTodo(PerfilViewModel vm)
    {
        vm.ElegirSexoComando.Execute(vm.Sexos.Single(s => s.Clave == "F"));
        vm.EdadTexto = "30";
        vm.EstaturaTexto = "160";
        vm.PesoTexto = "70,5";
        vm.ElegirNivelComando.Execute(vm.NivelesActividad.Single(n => n.Clave == "ligero"));
        vm.ElegirObjetivoComando.Execute(vm.Objetivos.Single(o => o.Clave == "bajar"));
        vm.AlternarAlergenoComando.Execute(vm.Alergenos.Single(a => a.Titulo == "lácteos"));
    }

    [Fact]
    public async Task Perfil_no_avanza_del_paso_1_sin_datos_validos()
    {
        var (_, vm) = await FormularioAsync();
        Assert.Equal(2, vm.Condiciones.Count);

        await vm.ContinuarAsync();

        Assert.Equal(1, vm.Paso);
        Assert.Equal("Elige tu sexo.", vm.ErrorSexo);
        Assert.Equal("Escribe tu edad en años.", vm.ErrorEdad);
        vm.EdadTexto = "1";
        Assert.Equal("", vm.ErrorEdad);   // el error se borra al corregir
    }

    [Fact]
    public async Task Perfil_completo_se_crea_con_los_datos_de_los_3_pasos()
    {
        var (e, vm) = await FormularioAsync();
        e.Servidor.Responder("POST", "api/perfil", HttpStatusCode.Created, Entorno.PerfilAna());
        LlenarTodo(vm);
        var hipo = vm.Condiciones.Single(c => c.Clave == "hipoglucemia");
        hipo.Seleccionada = true;
        hipo.Indicacion = "  Comer cada 3 horas  ";

        await vm.ContinuarAsync();   // → paso 2
        Assert.Equal("Paso 2 de 3", vm.TextoPaso);
        await vm.ContinuarAsync();   // → paso 3
        Assert.Equal("Guardar mi perfil", vm.TextoBoton);
        await vm.ContinuarAsync();   // guarda

        Assert.Equal(Rutas.Atras, e.Navegacion.Ultima);
        var s = JsonSerializer.Deserialize<PerfilSolicitud>(e.Servidor.Peticiones.Single(p => p.Metodo == "POST").Cuerpo!, ClienteNutriApp.Json)!;
        Assert.Equal("F", s.Sexo);
        Assert.Equal(30, s.Edad);
        Assert.Equal(70.5m, s.PesoKg);
        Assert.Equal("ligero", s.NivelActividad);
        Assert.Equal("bajar", s.Objetivo);
        Assert.Equal(2, Assert.Single(s.AlergenoIds));
        var c = Assert.Single(s.Condiciones);
        Assert.Equal(1, c.CondicionId);
        Assert.Equal("Comer cada 3 horas", c.IndicacionMedica);
    }

    [Fact]
    public async Task Perfil_no_deja_hipertension_con_hipotension()
    {
        var (_, vm) = await FormularioAsync();
        LlenarTodo(vm);
        await vm.ContinuarAsync();
        await vm.ContinuarAsync();
        vm.TieneHipertension = true;
        vm.Condiciones.Single(c => c.Clave == "hipotension").Seleccionada = true;

        Assert.StartsWith("No puedes marcar hipertensión e hipotensión", vm.ErrorSalud);
        await vm.ContinuarAsync();
        Assert.Equal(3, vm.Paso);   // no guarda
        vm.TieneHipertension = false;
        Assert.Equal("", vm.ErrorSalud);
    }

    [Fact]
    public async Task Perfil_error_de_la_api_vuelve_al_paso_del_campo()
    {
        var (e, vm) = await FormularioAsync();
        e.Servidor.Responder("POST", "api/perfil", HttpStatusCode.BadRequest, ServidorFalso.Problema(400, "Validación", null,
            new() { ["Edad"] = ["NutriApp es para personas de 18 a 80 años."] }));
        LlenarTodo(vm);
        await vm.ContinuarAsync();
        await vm.ContinuarAsync();
        await vm.ContinuarAsync();

        Assert.Equal(1, vm.Paso);
        Assert.Equal("NutriApp es para personas de 18 a 80 años.", vm.ErrorEdad);
    }

    [Fact]
    public async Task Perfil_si_ya_existia_se_actualiza_con_PUT()
    {
        var (e, vm) = await FormularioAsync();
        e.Servidor.Responder("POST", "api/perfil", HttpStatusCode.Conflict, ServidorFalso.Problema(409, "Ya tienes un perfil"));
        e.Servidor.Responder("PUT", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());
        LlenarTodo(vm);
        for (var i = 0; i < 3; i++)
            await vm.ContinuarAsync();

        Assert.Contains(e.Servidor.Peticiones, p => p.Metodo == "PUT");
        Assert.Equal(Rutas.Atras, e.Navegacion.Ultima);
    }

    [Fact]
    public async Task Perfil_en_modo_editar_se_rellena_y_guarda_con_PUT()
    {
        var (e, vm) = await FormularioAsync(editar: true);
        e.Servidor.Responder("PUT", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());

        Assert.Equal("Editar perfil", vm.TituloPantalla);
        Assert.Equal("70,5", vm.PesoTexto);
        Assert.True(vm.Sexos.Single(s => s.Clave == "F").Seleccionada);
        Assert.True(vm.NivelesActividad.Single(n => n.Clave == "ligero").Seleccionada);
        Assert.True(vm.Alergenos.Single(a => a.Titulo == "lácteos").Seleccionada);
        Assert.Equal("Comer cada 3 horas", vm.Condiciones.Single(c => c.Id == 1).Indicacion);

        for (var i = 0; i < 3; i++)
            await vm.ContinuarAsync();

        Assert.Equal("Guardar cambios", vm.TextoBoton);
        Assert.DoesNotContain(e.Servidor.Peticiones, p => p.Metodo == "POST");
        Assert.Contains(e.Servidor.Peticiones, p => p.Metodo == "PUT");
    }

    [Fact]
    public async Task Perfil_atras_vuelve_un_paso_y_en_el_primero_sale()
    {
        var (e, vm) = await FormularioAsync();
        LlenarTodo(vm);
        await vm.ContinuarAsync();
        Assert.True(vm.ManejarAtras());
        Assert.Equal(1, vm.Paso);
        Assert.Equal("70,5", vm.PesoTexto);   // no se pierde lo escrito
        Assert.False(vm.ManejarAtras());
        await vm.AtrasAsync();
        Assert.Equal(Rutas.Atras, e.Navegacion.Ultima);
    }

    // ---------------------------------------------------------------- Mi perfil

    [Fact]
    public async Task MiPerfil_muestra_el_resumen_y_la_energia_diaria()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());
        e.Servidor.Responder("GET", "api/perfil/requerimiento", HttpStatusCode.OK,
            new { tmbKcal = 1389.0, gastoTotalKcal = 1909.9, ajusteObjetivoKcal = -500.0, kcalDia = 1409.9, seAplicoMinimo = false });
        var vm = new MiPerfilViewModel(e.Api, e.Navegacion, e.Sesion);

        await vm.AlAparecerAsync();

        Assert.True(vm.TienePerfil);
        Assert.Equal("A", vm.Inicial);
        Assert.Equal("Mujer", vm.Sexo);
        Assert.Equal("70,5", vm.Peso);
        Assert.Equal("Ligera", vm.Actividad);
        Assert.Equal("Bajar de peso", vm.Objetivo);
        Assert.Equal("lácteos", vm.Alergias);
        Assert.Equal("Sin diabetes ni hipertensión", vm.Salud);
        Assert.Equal("Comer cada 3 horas", Assert.Single(vm.Condiciones).Indicacion);
        Assert.Equal("1.410", vm.KcalDia.Replace(' ', '.').Replace(' ', '.'));
        Assert.Contains("por bajar de peso", vm.DetalleKcal);
    }

    [Fact]
    public async Task MiPerfil_sin_perfil_lleva_al_formulario_una_sola_vez()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.NotFound, ServidorFalso.Problema(404, "Aún no tienes perfil"));
        var vm = new MiPerfilViewModel(e.Api, e.Navegacion, e.Sesion);

        await vm.AlAparecerAsync();
        await vm.AlAparecerAsync();   // volvió atrás sin guardar

        Assert.Equal(Rutas.Perfil, Assert.Single(e.Navegacion.Visitas).Ruta);
        Assert.True(vm.SinPerfil);
    }

    [Fact]
    public async Task MiPerfil_cerrar_sesion_borra_el_token_y_vuelve_a_bienvenida()
    {
        var e = await new Entorno().ConSesionAsync();
        var vm = new MiPerfilViewModel(e.Api, e.Navegacion, e.Sesion);

        vm.CerrarSesionComando.Execute(null);

        Assert.False(e.Sesion.EstaActiva);
        Assert.Equal(Rutas.Bienvenida, e.Navegacion.Ultima);
    }
}

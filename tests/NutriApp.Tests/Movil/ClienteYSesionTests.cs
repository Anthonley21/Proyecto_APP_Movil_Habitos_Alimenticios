using System.Net;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.Validacion;

namespace NutriApp.Tests.Movil;

/// <summary>ACT-13 · Cliente HTTP, sesión y validaciones de la app (sin MAUI, con un servidor falso).</summary>
public class ClienteYSesionTests
{
    [Fact]
    public async Task Login_correcto_guarda_el_token_cifrado_y_el_correo()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.OK, new TokenEmitido("abc", Entorno.Hoy.AddMinutes(30)));

        var r = await e.Api.IniciarSesionAsync(new LoginSolicitud("  ana@ejemplo.com ", "ClaveSegura2026"));

        Assert.True(r.Exito);
        Assert.True(e.Sesion.EstaActiva);
        Assert.Equal("ana@ejemplo.com", e.Sesion.Correo);
        Assert.Equal("abc", e.Almacen.Datos["nutriapp_token"]);
        Assert.Contains("\"correo\":\"ana@ejemplo.com\"", e.Servidor.Peticiones[0].Cuerpo!);   // sin espacios, en camelCase
        Assert.DoesNotContain(e.Almacen.Datos.Values, v => v.Contains("ClaveSegura2026"));   // la contraseña no se guarda
    }

    [Fact]
    public async Task Login_rechazado_muestra_el_mensaje_de_la_api_y_no_abre_sesion()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.Unauthorized, ServidorFalso.Problema(401,
            "Credenciales inválidas", "Correo o contraseña incorrectos. Tras 5 intentos fallidos la cuenta se bloquea 15 minutos."));

        var r = await e.Api.IniciarSesionAsync(new LoginSolicitud("ana@ejemplo.com", "mala"));

        Assert.False(r.Exito);
        Assert.Equal(401, r.Estado);
        Assert.StartsWith("Correo o contraseña incorrectos", r.Mensaje);
        Assert.False(e.Sesion.EstaActiva);
        Assert.Equal(0, e.SesionesExpiradas);   // un login fallido no es una sesión vencida
    }

    [Fact]
    public async Task Peticion_protegida_lleva_el_token_Bearer()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.OK, Entorno.PerfilAna());

        var r = await e.Api.ObtenerPerfilAsync();

        Assert.True(r.Exito);
        Assert.Equal("token-valido", e.Servidor.Peticiones[0].Token);
        Assert.Equal("ligero", r.Datos!.NivelActividad);
        Assert.Equal(70.5m, r.Datos.PesoKg);
    }

    [Fact]
    public async Task Respuesta_401_cierra_la_sesion_y_avisa()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("GET", "api/perfil", HttpStatusCode.Unauthorized);

        var r = await e.Api.ObtenerPerfilAsync();

        Assert.Equal(401, r.Estado);
        Assert.Equal(ClienteNutriApp.MensajeSesionTerminada, r.Mensaje);
        Assert.Equal(1, e.SesionesExpiradas);
        Assert.False(e.Sesion.EstaActiva);
        Assert.Equal("ana@ejemplo.com", e.Sesion.Correo);   // se conserva para volver a entrar
    }

    [Fact]
    public async Task Token_vencido_no_se_envia()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Reloj.Ahora = Entorno.Hoy.AddMinutes(29.5);   // queda menos que el margen de 1 minuto

        var r = await e.Api.ObtenerPerfilAsync();

        Assert.Equal(401, r.Estado);
        Assert.Empty(e.Servidor.Peticiones);
        Assert.Equal(1, e.SesionesExpiradas);
    }

    [Fact]
    public async Task Sin_red_da_un_mensaje_claro_sin_excepciones()
    {
        var e = new Entorno();
        e.Servidor.SinRed = true;

        var r = await e.Api.RegistrarAsync(new RegistroSolicitud("a@b.ec", "ClaveSegura2026", true));

        Assert.True(r.SinConexion);
        Assert.Equal(ClienteNutriApp.MensajeSinConexion, r.Mensaje);
    }

    [Fact]
    public async Task Demasiados_intentos_429()
    {
        var e = new Entorno();
        e.Servidor.Responder("POST", "api/auth/login", HttpStatusCode.TooManyRequests);

        var r = await e.Api.IniciarSesionAsync(new LoginSolicitud("a@b.ec", "x"));

        Assert.Equal(ClienteNutriApp.MensajeDemasiadosIntentos, r.Mensaje);
    }

    [Fact]
    public async Task Errores_por_campo_quedan_en_minusculas_sin_prefijos()
    {
        var e = await new Entorno().ConSesionAsync();
        e.Servidor.Responder("POST", "api/perfil", HttpStatusCode.BadRequest, ServidorFalso.Problema(400, "Validación", null,
            new() { ["Edad"] = ["NutriApp es para personas de 18 a 80 años."], ["$.pesoKg"] = ["El JSON no es válido."],
                    ["Condiciones[0].IndicacionMedica"] = ["Muy larga."] }));

        var r = await e.Api.CrearPerfilAsync(new PerfilSolicitud("F", 15, 160, 70, "ligero", "bajar", false, false, [], []));

        Assert.Equal(ClienteNutriApp.MensajeRevisaDatos, r.Mensaje);
        Assert.Equal("NutriApp es para personas de 18 a 80 años.", r.ErrorDe("edad"));
        Assert.Equal("El JSON no es válido.", r.ErrorDe("pesokg"));
        Assert.Equal("Muy larga.", r.ErrorDe("indicacionmedica"));
    }

    [Fact]
    public async Task Sesion_guardada_vigente_se_recupera_y_vencida_se_borra()
    {
        var e = await new Entorno().ConSesionAsync();
        var otra = new SesionUsuario(e.Almacen, e.Reloj);
        await otra.CargarAsync();
        Assert.True(otra.EstaActiva);

        e.Reloj.Ahora = Entorno.Hoy.AddHours(1);
        var vencida = new SesionUsuario(e.Almacen, e.Reloj);
        await vencida.CargarAsync();
        Assert.False(vencida.EstaActiva);
        Assert.False(e.Almacen.Datos.ContainsKey("nutriapp_token"));
        Assert.Equal("ana@ejemplo.com", vencida.Correo);
    }

    [Theory]
    [InlineData("ClaveSegura2026", true)]
    [InlineData("Corta1A", false)]          // menos de 10
    [InlineData("claveseguro2026", false)]  // sin mayúscula
    [InlineData("CLAVESEGURA2026", false)]  // sin minúscula
    [InlineData("ClaveSegura", false)]      // sin número
    [InlineData("Aa1Aa1Aa1Aa1", false)]     // solo 3 caracteres distintos
    public void Reglas_de_la_contrasena_iguales_a_Identity(string c, bool valida) =>
        Assert.Equal(valida, Validaciones.ContrasenaValida(c));

    [Theory]
    [InlineData("70,5", 70.5)]
    [InlineData("70.5", 70.5)]
    [InlineData(" 160 ", 160.0)]
    public void Numeros_con_coma_o_punto(string texto, double esperado)
    {
        Assert.True(Validaciones.LeerDecimal(texto, out var v));
        Assert.Equal((decimal)esperado, v);
    }

    [Theory]
    [InlineData("17", "NutriApp es para personas de 18 a 80 años.")]
    [InlineData("81", "NutriApp es para personas de 18 a 80 años.")]
    [InlineData("treinta", "Escribe tu edad en años.")]
    [InlineData("30", "")]
    public void Edad_en_el_rango_de_la_api(string texto, string error) =>
        Assert.Equal(error, Validaciones.ErrorEdad(texto));

    [Fact]
    public void Estatura_y_peso_fuera_de_rango()
    {
        Assert.Equal("La estatura debe estar entre 100 y 250 cm.", Validaciones.ErrorEstatura("90"));
        Assert.Equal("El peso debe estar entre 25 y 300 kg.", Validaciones.ErrorPeso("301"));
        Assert.Equal("", Validaciones.ErrorPeso("70,5"));
        Assert.Equal("70,5", Validaciones.Mostrar(70.5m));
        Assert.Equal("160", Validaciones.Mostrar(160.0m));
    }

    [Theory]
    [InlineData("ana@ejemplo.com", true)]
    [InlineData("ana@ejemplo", false)]
    [InlineData("ana ejemplo.com", false)]
    [InlineData("", false)]
    public void Correo(string c, bool valido) => Assert.Equal(valido, Validaciones.CorreoValido(c));
}

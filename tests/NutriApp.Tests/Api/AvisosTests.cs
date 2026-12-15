using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NutriApp.Api.Controllers;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Tests.Api;

/// <summary>ACT-23 · Avisos: administración con clave, a quién se le muestran y qué pasa al responder.</summary>
public class AvisosTests(FabricaApi api) : IClassFixture<FabricaApi>
{
    private HttpClient Admin()
    {
        var c = api.CreateClient();
        c.DefaultRequestHeaders.Add(AdminAvisosController.Cabecera, FabricaApi.ClaveAdmin);
        return c;
    }

    private static object NuevoAviso(string titulo, object[]? botones = null, bool activo = true, int dias = 0,
        DateTimeOffset? desde = null, DateTimeOffset? hasta = null, bool unaSolaVez = false) => new
    {
        titulo,
        mensaje = "Primera línea\nSegunda línea",
        botones = botones ?? [new { texto = "Entendido", accion = "cerrar", valor = (string?)null, estilo = "principal" }],
        desde, hasta, diasMinimosUso = dias, unaSolaVez, activo,
    };

    private async Task<int> Crear(object aviso)
    {
        var r = await Admin().PostAsJsonAsync("/api/admin/avisos", aviso);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<List<JsonElement>> Pendientes(HttpClient c) =>
        (await c.GetFromJsonAsync<List<JsonElement>>("/api/avisos"))!;

    private static bool Tiene(List<JsonElement> lista, int id) => lista.Any(a => a.GetProperty("id").GetInt32() == id);

    [Fact]
    public async Task La_administracion_pide_la_clave()
    {
        var sinClave = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await sinClave.GetAsync("/api/admin/avisos")).StatusCode);

        var mala = api.CreateClient();
        mala.DefaultRequestHeaders.Add(AdminAvisosController.Cabecera, "otra-clave");
        Assert.Equal(HttpStatusCode.Unauthorized, (await mala.PostAsJsonAsync("/api/admin/avisos", NuevoAviso("x"))).StatusCode);
    }

    [Fact]
    public async Task La_persona_ve_el_aviso_con_sus_botones_y_al_responder_ya_no_le_sale()
    {
        var id = await Crear(NuevoAviso("Encuesta", [
            new { texto = "Responder encuesta", accion = "enlace", valor = "https://forms.gle/abc", estilo = "principal" },
            new { texto = "Ver mi progreso", accion = "pestana", valor = "progreso", estilo = "secundario" },
            new { texto = "Ahora no", accion = "cerrar", valor = (string?)null, estilo = "secundario" },
        ]));
        var (c, _, _) = await api.ClienteAutenticado();

        var aviso = (await Pendientes(c)).Single(a => a.GetProperty("id").GetInt32() == id);
        Assert.Equal("Encuesta", aviso.GetProperty("titulo").GetString());
        Assert.Equal("Primera línea\nSegunda línea", aviso.GetProperty("mensaje").GetString());
        var botones = aviso.GetProperty("botones");
        Assert.Equal(3, botones.GetArrayLength());
        Assert.Equal("https://forms.gle/abc", botones[0].GetProperty("valor").GetString());
        Assert.Equal("pestana", botones[1].GetProperty("accion").GetString());
        Assert.Equal("secundario", botones[2].GetProperty("estilo").GetString());

        var r = await c.PostAsJsonAsync($"/api/avisos/{id}/respuesta", new { boton = 0 });
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.False(Tiene(await Pendientes(c), id));

        var lista = await Admin().GetFromJsonAsync<List<JsonElement>>("/api/admin/avisos");
        var admin = lista!.Single(a => a.GetProperty("id").GetInt32() == id);
        Assert.Equal(1, admin.GetProperty("respuestas").GetInt32());
        Assert.Equal(1, admin.GetProperty("respuestasPorBoton")[0].GetInt32());
        Assert.Equal("activo", admin.GetProperty("estado").GetString());
    }

    [Fact]
    public async Task Hasta_que_toque_un_boton_sigue_saliendo_y_una_sola_vez_no()
    {
        var hasta = await Crear(NuevoAviso("Hasta tocar"));
        var unaVez = await Crear(NuevoAviso("Una vez", unaSolaVez: true));
        var (c, _, _) = await api.ClienteAutenticado();

        // La app lo muestra: el de una sola vez avisa que se vio; el otro no
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync($"/api/avisos/{unaVez}/visto", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync($"/api/avisos/{hasta}/visto", null)).StatusCode);

        var otraVez = await Pendientes(c);
        Assert.True(Tiene(otraVez, hasta));     // sigue saliendo hasta que toque un botón
        Assert.False(Tiene(otraVez, unaVez));   // ya no

        var lista = await Admin().GetFromJsonAsync<List<JsonElement>>("/api/admin/avisos");
        var admin = lista!.Single(a => a.GetProperty("id").GetInt32() == unaVez);
        Assert.Equal(1, admin.GetProperty("vistos").GetInt32());
        Assert.Equal(0, admin.GetProperty("respuestas").GetInt32());
        Assert.True(admin.GetProperty("unaSolaVez").GetBoolean());
    }

    [Fact]
    public async Task Apagados_o_fuera_de_fecha_no_salen()
    {
        var apagado = await Crear(NuevoAviso("Apagado", activo: false));
        var futuro = await Crear(NuevoAviso("Futuro", desde: DateTimeOffset.UtcNow.AddDays(3)));
        var vencido = await Crear(NuevoAviso("Vencido", desde: DateTimeOffset.UtcNow.AddDays(-5), hasta: DateTimeOffset.UtcNow.AddDays(-1)));
        var (c, _, _) = await api.ClienteAutenticado();

        var lista = await Pendientes(c);

        Assert.False(Tiene(lista, apagado));
        Assert.False(Tiene(lista, futuro));
        Assert.False(Tiene(lista, vencido));
        var estados = (await Admin().GetFromJsonAsync<List<JsonElement>>("/api/admin/avisos"))!
            .ToDictionary(a => a.GetProperty("id").GetInt32(), a => a.GetProperty("estado").GetString());
        Assert.Equal("apagado", estados[apagado]);
        Assert.Equal("programado", estados[futuro]);
        Assert.Equal("terminado", estados[vencido]);
    }

    [Fact]
    public async Task Con_dias_minimos_solo_sale_a_quien_ya_uso_la_app_esos_dias()
    {
        var id = await Crear(NuevoAviso("Día 2", dias: 2));
        var (c, _, correo) = await api.ClienteAutenticado();
        Assert.False(Tiene(await Pendientes(c), id));   // sin perfil ni registros: 0 días

        var hoy = DateOnly.FromDateTime(DateTime.Now);
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NutriAppDbContext>();
            var usuario = await db.Users.SingleAsync(u => u.Email == correo);
            var perfil = new PerfilUsuario
            {
                UsuarioId = usuario.Id, Sexo = "F", Edad = 30, EdadRegistradaEn = hoy, EstaturaCm = 160m, PesoKg = 70m,
                FactorActividad = 1.375m, Objetivo = "bajar", ActualizadoEn = DateTime.UtcNow,
            };
            db.PerfilesUsuario.Add(perfil);
            db.SaveChanges();
            db.RegistrosComida.Add(new RegistroComida { PerfilId = perfil.Id, Fecha = hoy.AddDays(-1), TipoComidaId = 1, Gramos = 100, Kcal = 300, CreadoEn = DateTime.UtcNow });
            db.SaveChanges();
        }
        Assert.False(Tiene(await Pendientes(c), id));   // 1 día de uso

        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NutriAppDbContext>();
            var usuario = await db.Users.SingleAsync(u => u.Email == correo);
            var perfilId = await db.PerfilesUsuario.Where(p => p.UsuarioId == usuario.Id).Select(p => p.Id).SingleAsync();
            db.HistorialesPeso.Add(new HistorialPeso { PerfilId = perfilId, Fecha = hoy, PesoKg = 69.5m });
            db.SaveChanges();
        }
        Assert.True(Tiene(await Pendientes(c), id));    // 2 días distintos: comida ayer y peso hoy
    }

    [Theory]
    [InlineData("enlace", "http://inseguro.com")]     // solo https
    [InlineData("enlace", "no-es-un-enlace")]
    [InlineData("pestana", "configuracion")]           // no existe esa pestaña
    [InlineData("borrar", null)]                       // acción desconocida
    public async Task Rechaza_botones_invalidos(string accion, string? valor)
    {
        var r = await Admin().PostAsJsonAsync("/api/admin/avisos",
            NuevoAviso("Malo", [new { texto = "Botón", accion, valor, estilo = "principal" }]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Hasta_3_botones_y_sin_botones_solo_si_es_una_sola_vez()   // ACT-23.1: antes pedía al menos 1
    {
        var b = new { texto = "B", accion = "cerrar", valor = (string?)null, estilo = "principal" };
        Assert.Equal(HttpStatusCode.BadRequest, (await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoAviso("Sin botones", []))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoAviso("Cuatro", [b, b, b, b]))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoAviso("Sin botones, una vez", [], unaSolaVez: true))).StatusCode);
    }

    // ---------------------------------------------------------------- ACT-23.1 · avisos de bloqueo

    private static object NuevoBloqueo(string tipo, object[]? botones = null, bool activo = true) => new
    {
        tipo,
        titulo = tipo == "fin" ? "NutriApp terminó" : "Estamos en mantenimiento",
        mensaje = "Volvemos pronto.",
        botones = botones ?? [],
        diasMinimosUso = 0, unaSolaVez = false, activo,
    };

    private async Task BorrarBloqueos()
    {
        var lista = await Admin().GetFromJsonAsync<List<JsonElement>>("/api/admin/avisos");
        foreach (var a in lista!.Where(a => a.GetProperty("tipo").GetString() != "normal"))
            await Admin().DeleteAsync($"/api/admin/avisos/{a.GetProperty("id").GetInt32()}");
    }

    [Fact]
    public async Task El_aviso_de_mantenimiento_sale_sin_sesion_y_no_en_los_avisos_normales()
    {
        await BorrarBloqueos();
        try
        {
            var id = await Crear(NuevoBloqueo("mantenimiento",
                [new { texto = "Más información", accion = "enlace", valor = "https://espe.edu.ec", estilo = "principal" }]));

            var estado = await api.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/estado");   // sin token
            var aviso = Assert.Single(estado!);
            Assert.Equal(id, aviso.GetProperty("id").GetInt32());
            Assert.Equal("mantenimiento", aviso.GetProperty("tipo").GetString());
            Assert.Equal("enlace", aviso.GetProperty("botones")[0].GetProperty("accion").GetString());

            var (c, _, _) = await api.ClienteAutenticado();
            Assert.False(Tiene(await Pendientes(c), id));
        }
        finally
        {
            await BorrarBloqueos();
        }
    }

    [Fact]
    public async Task Sin_avisos_de_bloqueo_el_estado_viene_vacio()
    {
        await BorrarBloqueos();
        await Crear(NuevoBloqueo("fin", activo: false));   // apagado: no cuenta
        try
        {
            Assert.Empty((await api.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/estado"))!);
        }
        finally
        {
            await BorrarBloqueos();
        }
    }

    [Theory]
    [InlineData("cerrar", null)]
    [InlineData("pestana", "hoy")]
    public async Task Un_aviso_de_bloqueo_no_se_puede_cerrar(string accion, string? valor)
    {
        var r = await Admin().PostAsJsonAsync("/api/admin/avisos",
            NuevoBloqueo("fin", [new { texto = "Salir", accion, valor, estilo = "principal" }]));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Rechaza_un_tipo_desconocido()
    {
        var r = await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoBloqueo("urgente"));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Como_maximo_2_avisos_de_bloqueo_activos()
    {
        await BorrarBloqueos();
        try
        {
            await Crear(NuevoBloqueo("mantenimiento"));
            var segundo = await Crear(NuevoBloqueo("fin"));

            Assert.Equal(HttpStatusCode.BadRequest, (await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoBloqueo("fin"))).StatusCode);
            // Apagado sí se puede guardar, y al apagar uno ya cabe otro
            Assert.Equal(HttpStatusCode.Created, (await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoBloqueo("fin", activo: false))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Admin().PutAsJsonAsync($"/api/admin/avisos/{segundo}", NuevoBloqueo("fin", activo: false))).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await Admin().PostAsJsonAsync("/api/admin/avisos", NuevoBloqueo("fin"))).StatusCode);
        }
        finally
        {
            await BorrarBloqueos();
        }
    }

    [Fact]
    public async Task Editar_y_borrar()
    {
        var id = await Crear(NuevoAviso("Original"));

        var r = await Admin().PutAsJsonAsync($"/api/admin/avisos/{id}", NuevoAviso("Cambiado", activo: false));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var editado = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Cambiado", editado.GetProperty("titulo").GetString());
        Assert.False(editado.GetProperty("activo").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await Admin().DeleteAsync($"/api/admin/avisos/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Admin().DeleteAsync($"/api/admin/avisos/{id}")).StatusCode);
    }

    [Fact]
    public async Task Responder_con_un_boton_que_no_existe_es_400()
    {
        var id = await Crear(NuevoAviso("Un botón"));
        var (c, _, _) = await api.ClienteAutenticado();

        var r = await c.PostAsJsonAsync($"/api/avisos/{id}/respuesta", new { boton = 2 });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ---------------------------------------------------------------- ACT-23.1 · correos específicos

    private static object AvisoParaCorreos(string titulo, params string[] correos) => new
    {
        titulo,
        mensaje = "Solo para probar",
        botones = new[] { new { texto = "Ok", accion = "cerrar", valor = (string?)null, estilo = "principal" } },
        diasMinimosUso = 0, unaSolaVez = false, activo = true,
        correos,
    };

    [Fact]
    public async Task Con_correos_especificos_solo_le_sale_a_esas_cuentas()
    {
        var (yo, _, miCorreo) = await api.ClienteAutenticado();
        var (otro, _, _) = await api.ClienteAutenticado();
        // En mayúsculas y con espacios: se compara sin importar eso
        var id = await Crear(AvisoParaCorreos("Prueba para mí", "  " + miCorreo.ToUpperInvariant() + " "));

        Assert.True(Tiene(await Pendientes(yo), id));
        Assert.False(Tiene(await Pendientes(otro), id));
    }

    [Fact]
    public async Task Sin_correos_el_aviso_es_para_todos()
    {
        var id = await Crear(AvisoParaCorreos("Para todos"));
        var (c, _, _) = await api.ClienteAutenticado();

        Assert.True(Tiene(await Pendientes(c), id));
    }

    [Fact]
    public async Task La_administracion_muestra_los_correos_y_marca_los_que_no_tienen_cuenta()
    {
        var (_, _, miCorreo) = await api.ClienteAutenticado();
        var id = await Crear(AvisoParaCorreos("Revisar", miCorreo, "nadie-registrado@ejemplo.com", miCorreo));

        var lista = await Admin().GetFromJsonAsync<List<JsonElement>>("/api/admin/avisos");
        var a = lista!.Single(x => x.GetProperty("id").GetInt32() == id);
        var correos = a.GetProperty("correos").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.Equal(new List<string?> { miCorreo.ToLowerInvariant(), "nadie-registrado@ejemplo.com" }, correos);   // sin repetidos
        Assert.Equal(new List<string?> { "nadie-registrado@ejemplo.com" },
            a.GetProperty("correosSinCuenta").EnumerateArray().Select(x => x.GetString()).ToList());

        var participantes = await Admin().GetFromJsonAsync<List<string>>("/api/admin/avisos/participantes");
        Assert.Contains(miCorreo.ToLowerInvariant(), participantes!);
    }

    [Theory]
    [InlineData("no-es-correo")]
    [InlineData("falta@dominio")]
    [InlineData("dos@@arrobas.com")]
    public async Task Rechaza_correos_invalidos(string correo)
    {
        var r = await Admin().PostAsJsonAsync("/api/admin/avisos", AvisoParaCorreos("Malo", correo));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Acepta_hasta_20_correos()
    {
        var veinte = Enumerable.Range(1, 20).Select(i => $"persona{i}@ejemplo.com").ToArray();
        var veintiuno = Enumerable.Range(1, 21).Select(i => $"persona{i}@ejemplo.com").ToArray();

        Assert.Equal(HttpStatusCode.Created, (await Admin().PostAsJsonAsync("/api/admin/avisos", AvisoParaCorreos("20", veinte))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Admin().PostAsJsonAsync("/api/admin/avisos", AvisoParaCorreos("21", veintiuno))).StatusCode);
    }

    [Fact]
    public async Task Al_editar_se_puede_quitar_la_lista_de_correos()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var id = await Crear(AvisoParaCorreos("Primero a mí", "solo-yo@ejemplo.com"));
        Assert.False(Tiene(await Pendientes(c), id));

        var r = await Admin().PutAsJsonAsync($"/api/admin/avisos/{id}", AvisoParaCorreos("Ahora a todos"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        Assert.True(Tiene(await Pendientes(c), id));
    }

    [Fact]
    public async Task Los_avisos_de_la_persona_piden_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/avisos")).StatusCode);
    }
}

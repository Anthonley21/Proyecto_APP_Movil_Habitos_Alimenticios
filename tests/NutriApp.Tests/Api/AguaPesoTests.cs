using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Tests.Api;

/// <summary>ACT-12 - 08.1 · /api/agua: meta, registro manual, tomas antes de comer, meta del médico y recordatorios.</summary>
public class AguaTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static object Perfil(string objetivo = "bajar", string nivel = "ligero", int edad = 30, params object[] condiciones) => new
    {
        sexo = "F",
        edad,
        estaturaCm = 160m,
        pesoKg = 70m,
        nivelActividad = nivel,
        objetivo,
        tieneDiabetes = false,
        tieneHipertension = false,
        alergenoIds = new[] { 2 },
        condiciones,
    };

    private async Task<HttpClient> Cliente(object perfil)
    {
        var (c, _, _) = await api.ClienteAutenticado();
        (await c.PostAsJsonAsync("/api/perfil", perfil)).EnsureSuccessStatusCode();
        return c;
    }

    private static List<string> Codigos(JsonElement dia) => dia.Lista("avisos").Select(a => a.Txt("codigo")).ToList();

    [Fact]
    public async Task Sin_perfil_da_404()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/agua")).StatusCode);
    }

    [Fact]
    public async Task Meta_general_y_tres_tomas_antes_de_comer_para_bajar()
    {
        var c = await Cliente(Perfil());
        var dia = await (await c.GetAsync("/api/agua")).Json();

        var meta = dia.GetProperty("meta");
        Assert.Equal(1600, meta.GetProperty("ml").GetInt32());
        Assert.Equal("general", meta.Txt("origen"));
        Assert.Equal(0, dia.GetProperty("consumidoMl").GetInt32());
        Assert.Equal(1600, dia.GetProperty("restanteMl").GetInt32());

        var tomas = dia.Lista("tomasAntesDeComer");
        Assert.Equal("desayuno,almuerzo,cena", string.Join(",", tomas.Select(t => t.Txt("comida"))));
        Assert.All(tomas, t => Assert.Equal(500, t.GetProperty("ml").GetInt32()));
        Assert.Equal("06:30:00", tomas[0].Txt("hora"));
        Assert.Contains("ir cumpliendo tu meta", tomas[0].Txt("texto"));   // 30 años
    }

    [Fact]
    public async Task Muy_activo_sube_la_meta_y_mantener_no_tiene_tomas()
    {
        var c = await Cliente(Perfil("mantener", "muy_activo", 45));
        var dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal(1900, dia.GetProperty("meta").GetProperty("ml").GetInt32());
        Assert.Equal("general_actividad", dia.GetProperty("meta").Txt("origen"));
        Assert.Empty(dia.Lista("tomasAntesDeComer"));
    }

    [Fact]
    public async Task Desde_los_40_el_texto_habla_de_la_saciedad()
    {
        var c = await Cliente(Perfil(edad: 52));
        var dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Contains("sentirte lleno", dia.Lista("tomasAntesDeComer")[0].Txt("texto"));
    }

    [Fact]
    public async Task Registrar_suma_al_dia_y_borrar_resta()
    {
        var c = await Cliente(Perfil());
        var r = await c.PostAsJsonAsync("/api/agua", new { cantidadMl = 250 });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var registro = await r.Json();
        Assert.Equal("manual", registro.Txt("origen"));
        Assert.Equal("confirmado", registro.Txt("estado"));
        (await c.PostAsJsonAsync("/api/agua", new { cantidadMl = 500 })).EnsureSuccessStatusCode();

        var dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal(750, dia.GetProperty("consumidoMl").GetInt32());
        Assert.Equal(850, dia.GetProperty("restanteMl").GetInt32());
        Assert.Equal(46.9, dia.GetProperty("porcentaje").GetDouble());
        Assert.Equal(2, dia.Lista("registros").Count);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/agua/{registro.GetProperty("id").GetInt32()}")).StatusCode);
        dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal(500, dia.GetProperty("consumidoMl").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2001)]
    public async Task Cantidad_fuera_de_rango_da_400(int ml)
    {
        var c = await Cliente(Perfil());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/agua", new { cantidadMl = ml })).StatusCode);
    }

    [Fact]
    public async Task Hora_futura_da_400()
    {
        var c = await Cliente(Perfil());
        var r = await c.PostAsJsonAsync("/api/agua", new { cantidadMl = 250, fechaHora = DateTimeOffset.Now.AddHours(2) });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task No_se_borra_el_agua_de_otra_persona()
    {
        var c1 = await Cliente(Perfil());
        var id = (await (await c1.PostAsJsonAsync("/api/agua", new { cantidadMl = 250 })).Json()).GetProperty("id").GetInt32();
        var c2 = await Cliente(Perfil());
        Assert.Equal(HttpStatusCode.NotFound, (await c2.DeleteAsync($"/api/agua/{id}")).StatusCode);
    }

    [Fact]
    public async Task La_meta_del_medico_manda_y_se_puede_quitar()
    {
        var c = await Cliente(Perfil());
        var m = await (await c.PutAsJsonAsync("/api/agua/meta", new { metaMl = 1200 })).Json();
        Assert.Equal(1200, m.GetProperty("ml").GetInt32());
        Assert.Equal("medico", m.Txt("origen"));

        var dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal(1200, dia.GetProperty("meta").GetProperty("ml").GetInt32());
        // 1200 / 3 = 400 por toma: las tres juntas no pasan de la meta
        Assert.All(dia.Lista("tomasAntesDeComer"), t => Assert.Equal(400, t.GetProperty("ml").GetInt32()));

        var misDatos = await c.GetFromJsonAsync<JsonElement>("/api/cuenta/mis-datos");
        Assert.Equal(1200, misDatos.GetProperty("metaAguaMl").GetInt32());

        (await c.PutAsJsonAsync("/api/agua/meta", new { metaMl = (int?)null })).EnsureSuccessStatusCode();
        dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal("general", dia.GetProperty("meta").Txt("origen"));
    }

    [Theory]
    [InlineData(400)]
    [InlineData(6000)]
    public async Task Meta_del_medico_fuera_de_rango_da_400(int ml)
    {
        var c = await Cliente(Perfil());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/agua/meta", new { metaMl = ml })).StatusCode);
    }

    [Fact]
    public async Task Con_hipotension_y_sin_meta_del_medico_se_pide_registrarla()
    {
        var c = await Cliente(Perfil(condiciones: new object[] { new { condicionId = 2, indicacionMedica = (string?)null } }));
        Assert.Contains("hipotension_agua", Codigos(await (await c.GetAsync("/api/agua")).Json()));

        (await c.PutAsJsonAsync("/api/agua/meta", new { metaMl = 2500 })).EnsureSuccessStatusCode();
        Assert.DoesNotContain("hipotension_agua", Codigos(await (await c.GetAsync("/api/agua")).Json()));
    }

    [Fact]
    public async Task Las_tomas_siguen_las_horas_de_tus_comidas()
    {
        var c = await Cliente(Perfil());
        var inicial = await (await c.GetAsync("/api/agua/recordatorios")).Json();
        Assert.False(inicial.GetProperty("guardado").GetBoolean());
        Assert.Equal("12:30:00", inicial.Txt("horaAlmuerzo"));

        var r = await c.PutAsJsonAsync("/api/agua/recordatorios", new
        {
            activo = true, horaInicio = "07:00:00", horaFin = "21:00:00", intervaloMin = 90,
            horaDesayuno = "06:00:00", horaAlmuerzo = "13:00:00", horaCena = "20:00:00",
        });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True((await r.Json()).GetProperty("guardado").GetBoolean());

        var tomas = (await (await c.GetAsync("/api/agua")).Json()).Lista("tomasAntesDeComer");
        Assert.Equal("05:30:00,12:30:00,19:30:00", string.Join(",", tomas.Select(t => t.Txt("hora"))));

        var misDatos = await c.GetFromJsonAsync<JsonElement>("/api/cuenta/mis-datos");
        Assert.Equal("06:00:00", misDatos.GetProperty("recordatorioAgua").Txt("horaDesayuno"));
    }

    [Fact]
    public async Task Comidas_desordenadas_o_fin_antes_del_inicio_da_400()
    {
        var c = await Cliente(Perfil());
        var desordenadas = await c.PutAsJsonAsync("/api/agua/recordatorios", new
        {
            horaInicio = "08:00:00", horaFin = "20:00:00", horaDesayuno = "13:00:00", horaAlmuerzo = "12:00:00", horaCena = "19:00:00",
        });
        Assert.Equal(HttpStatusCode.BadRequest, desordenadas.StatusCode);
        var alReves = await c.PutAsJsonAsync("/api/agua/recordatorios", new
        {
            horaInicio = "20:00:00", horaFin = "08:00:00", horaDesayuno = "07:00:00", horaAlmuerzo = "12:00:00", horaCena = "19:00:00",
        });
        Assert.Equal(HttpStatusCode.BadRequest, alReves.StatusCode);
    }
}

/// <summary>ACT-12 - 08.1 · /api/peso: registro del peso real, predicción y calibración de la meta.</summary>
public class PesoTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static DateOnly Hoy => FabricaApi.Hoy;

    private async Task<(HttpClient Cliente, string Correo)> ClienteConPerfil()
    {
        var (c, _, correo) = await api.ClienteAutenticado();
        (await c.PostAsJsonAsync("/api/perfil", FabricaApi.PerfilDelPlan(Hoy))).EnsureSuccessStatusCode();
        return (c, correo);
    }

    private static Task<HttpResponseMessage> Pesar(HttpClient c, decimal kg, DateOnly? fecha = null) =>
        c.PostAsJsonAsync("/api/peso", new { pesoKg = kg, fecha = fecha is null ? null : Act12.Fecha(fecha.Value) });

    /// <summary>
    /// Deja a la persona en el día 14 de la prueba: primer peso hace 14 días (70 kg), luego 69,0 (día 7) y 68,95
    /// (día 10), y las 4 comidas registradas (1450 kcal) del día 7 al 13. Se escribe directo en la base porque el
    /// perfil se creó hoy.
    /// </summary>
    private async Task PrepararDia14(string correo, bool registrarComidas = true)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NutriAppDbContext>();
        var usuarioId = (await db.Users.SingleAsync(u => u.Email == correo)).Id;
        var perfilId = (await db.PerfilesUsuario.SingleAsync(x => x.UsuarioId == usuarioId)).Id;
        db.HistorialesPeso.RemoveRange(db.HistorialesPeso.Where(h => h.PerfilId == perfilId));
        db.HistorialesPeso.AddRange(
            new HistorialPeso { PerfilId = perfilId, Fecha = Hoy.AddDays(-14), PesoKg = 70m },
            new HistorialPeso { PerfilId = perfilId, Fecha = Hoy.AddDays(-7), PesoKg = 69.0m },
            new HistorialPeso { PerfilId = perfilId, Fecha = Hoy.AddDays(-4), PesoKg = 68.95m });
        if (registrarComidas)
            for (int d = -7; d <= -1; d++)
                for (int comida = 1; comida <= 4; comida++)
                    db.RegistrosComida.Add(new RegistroComida
                    {
                        PerfilId = perfilId, Fecha = Hoy.AddDays(d), TipoComidaId = comida, AlimentoId = 1,
                        Gramos = 100, Kcal = 362.5m, ProteinaG = 10, CarbohidratosG = 40, GrasaG = 10,
                        CreadoEn = DateTime.UtcNow,
                    });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Sin_perfil_da_404()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        Assert.Equal(HttpStatusCode.NotFound, (await Pesar(c, 70)).StatusCode);
    }

    [Fact]
    public async Task El_peso_de_hoy_reemplaza_el_del_perfil_y_cambia_la_meta()
    {
        var (c, _) = await ClienteConPerfil();
        // Al crear el perfil ya quedó el peso de hoy: se reemplaza (200, no 201)
        var r = await Pesar(c, 68.44m);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await r.Json();
        Assert.Equal(68.4m, json.GetProperty("pesoActualKg").GetDecimal());
        Assert.Equal(1m, json.GetProperty("factorCalibracion").GetDecimal());

        Assert.Equal(68.4m, (await c.GetFromJsonAsync<JsonElement>("/api/perfil")).GetProperty("pesoKg").GetDecimal());
        Assert.True((await c.GetFromJsonAsync<JsonElement>("/api/perfil/requerimiento")).GetProperty("kcalDia").GetDouble() < 1410);
    }

    [Fact]
    public async Task Un_peso_de_dias_pasados_no_cambia_el_peso_actual()
    {
        var (c, _) = await ClienteConPerfil();
        var r = await Pesar(c, 72m, Hoy.AddDays(-10));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(70m, (await r.Json()).GetProperty("pesoActualKg").GetDecimal());

        var lista = await c.GetFromJsonAsync<JsonElement>("/api/peso");
        Assert.Equal(Act12.Fecha(Hoy.AddDays(-10)), lista.Txt("inicio"));
        Assert.Equal($"{Act12.Fecha(Hoy.AddDays(-10))},{Act12.Fecha(Hoy)}",
            string.Join(",", lista.Lista("pesos").Select(p => p.Txt("fecha"))));
        // Primer ajuste: día 14 desde el primer peso
        Assert.Equal(Act12.Fecha(Hoy.AddDays(4)), lista.Txt("siguienteAjuste"));
    }

    [Theory]
    [InlineData(20)]
    [InlineData(301)]
    public async Task Peso_fuera_de_rango_da_400(decimal kg)
    {
        var (c, _) = await ClienteConPerfil();
        Assert.Equal(HttpStatusCode.BadRequest, (await Pesar(c, kg)).StatusCode);
    }

    [Fact]
    public async Task Peso_de_un_dia_futuro_da_400()
    {
        var (c, _) = await ClienteConPerfil();
        Assert.Equal(HttpStatusCode.BadRequest, (await Pesar(c, 70, Hoy.AddDays(1))).StatusCode);
    }

    [Fact]
    public async Task No_se_borra_el_unico_peso_y_al_borrar_el_ultimo_vuelve_el_anterior()
    {
        var (c, _) = await ClienteConPerfil();
        Assert.Equal(HttpStatusCode.Conflict, (await c.DeleteAsync($"/api/peso/{Act12.Fecha(Hoy)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync($"/api/peso/{Act12.Fecha(Hoy.AddDays(-3))}")).StatusCode);

        (await Pesar(c, 71m, Hoy.AddDays(-3))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/peso/{Act12.Fecha(Hoy)}")).StatusCode);
        Assert.Equal(71m, (await c.GetFromJsonAsync<JsonElement>("/api/perfil")).GetProperty("pesoKg").GetDecimal());
    }

    [Fact]
    public async Task En_el_dia_14_se_ajusta_la_meta_y_queda_explicado()
    {
        var (c, correo) = await ClienteConPerfil();
        await PrepararDia14(correo);

        // Se esperaba ~−0,4 kg en la semana y bajó ~−0,1: el factor baja 5 % (de 1 a 0,95)
        var r = await (await Pesar(c, 68.9m)).Json();
        var cal = r.GetProperty("calibracion");
        Assert.Equal("ajustado", cal.Txt("motivo"));
        Assert.Equal(0.95m, cal.GetProperty("factor").GetDecimal());
        Assert.Equal(1m, cal.GetProperty("adherencia").GetDecimal());
        Assert.StartsWith("Tu meta pasó de", cal.Txt("explicacion"));
        Assert.Equal(0.95m, r.GetProperty("factorCalibracion").GetDecimal());
        Assert.Equal(Act12.Fecha(Hoy.AddDays(7)), r.Txt("siguienteAjuste"));

        var req = await c.GetFromJsonAsync<JsonElement>("/api/perfil/requerimiento");
        Assert.Equal(0.95, req.GetProperty("factorCalibracion").GetDouble());
        Assert.Equal(1300, req.GetProperty("kcalDia").GetDouble());   // 1395 sin calibrar

        // Volver a pesarse el mismo día no repite el ajuste
        var otra = await (await Pesar(c, 68.9m)).Json();
        Assert.Equal(JsonValueKind.Null, otra.GetProperty("calibracion").ValueKind);

        var misDatos = await c.GetFromJsonAsync<JsonElement>("/api/cuenta/mis-datos");
        Assert.Single(misDatos.Lista("calibraciones"));
        Assert.Equal(0.95m, misDatos.GetProperty("factorCalibracion").GetDecimal());
    }

    [Fact]
    public async Task Sin_registrar_comidas_no_se_toca_la_meta()
    {
        var (c, correo) = await ClienteConPerfil();
        await PrepararDia14(correo, registrarComidas: false);
        var cal = (await (await Pesar(c, 68.9m)).Json()).GetProperty("calibracion");
        Assert.Equal("poca_adherencia", cal.Txt("motivo"));
        Assert.Equal(1m, cal.GetProperty("factor").GetDecimal());
        Assert.Contains("Registra tus comidas", cal.Txt("explicacion"));
    }

    [Fact]
    public async Task Con_pocos_pesos_se_pide_pesarse_y_no_se_guarda_nada()
    {
        var (c, _) = await ClienteConPerfil();
        // Solo el primer peso (hace 14 días) y el de hoy
        (await Pesar(c, 70.5m, Hoy.AddDays(-14))).EnsureSuccessStatusCode();
        var r = await (await Pesar(c, 70m)).Json();
        Assert.Equal(JsonValueKind.Null, r.GetProperty("calibracion").ValueKind);
        Assert.Contains("Pésate 2 veces por semana", r.Txt("mensaje"));
        Assert.Equal(Act12.Fecha(Hoy), r.Txt("siguienteAjuste"));   // se reintenta con el siguiente peso
        Assert.Empty((await c.GetFromJsonAsync<JsonElement>("/api/peso")).Lista("calibraciones"));
    }

    [Fact]
    public async Task La_prediccion_tiene_un_punto_por_dia_y_el_error_de_las_evaluaciones()
    {
        var (c, correo) = await ClienteConPerfil();
        await PrepararDia14(correo);
        (await Pesar(c, 68.9m)).EnsureSuccessStatusCode();

        var p = await c.GetFromJsonAsync<JsonElement>("/api/peso/prediccion");
        var serie = p.Lista("serie");
        Assert.Equal(15, serie.Count);                       // del día 0 al 14
        Assert.Equal(70, serie[0].GetProperty("predichoSinCalibrarKg").GetDouble());
        Assert.Equal(69.0, serie[7].GetProperty("pesoRealKg").GetDouble());
        Assert.Equal(JsonValueKind.Null, serie[8].GetProperty("pesoRealKg").ValueKind);
        Assert.Equal(0.95, serie[14].GetProperty("factor").GetDouble());

        var error = p.GetProperty("error");
        Assert.Equal(1, error.GetProperty("evaluaciones").GetInt32());
        Assert.True(error.GetProperty("errorMedioSinCalibrarKg").GetDouble() > 0.2);
        Assert.Single(p.Lista("calibraciones"));
    }

    [Fact]
    public async Task Sin_token_no_se_ve_nada()
    {
        var c = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/peso/prediccion")).StatusCode);
    }
}

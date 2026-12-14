using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NutriApp.Api.Controllers;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Tests.Api;

/// <summary>ACT-21 · «Mantener mi sesión iniciada» (token largo y renovable) y la exportación del estudio.</summary>
public class SesionRecordadaYEstudioTests(FabricaApi api) : IClassFixture<FabricaApi>
{
    private async Task<JsonElement> Entrar(HttpClient c, bool recordar)
    {
        var correo = FabricaApi.CorreoNuevo();
        (await api.Registrar(c, correo)).EnsureSuccessStatusCode();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { correo, contrasena = FabricaApi.ContrasenaValida, recordar });
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Con_recordar_el_token_dura_60_dias()
    {
        var t = await Entrar(api.CreateClient(), recordar: true);

        Assert.True(t.GetProperty("recordar").GetBoolean());
        var expira = t.GetProperty("expiraEn").GetDateTimeOffset();
        Assert.InRange(expira, DateTimeOffset.UtcNow.AddDays(59), DateTimeOffset.UtcNow.AddDays(61));
    }

    [Fact]
    public async Task Sin_recordar_sigue_durando_30_minutos()
    {
        var t = await Entrar(api.CreateClient(), recordar: false);

        Assert.False(t.GetProperty("recordar").GetBoolean());
        var expira = t.GetProperty("expiraEn").GetDateTimeOffset();
        Assert.InRange(expira, DateTimeOffset.UtcNow.AddMinutes(29), DateTimeOffset.UtcNow.AddMinutes(31));
    }

    [Fact]
    public async Task Una_sesion_recordada_se_renueva()
    {
        var c = api.CreateClient();
        var t = await Entrar(c, recordar: true);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", t.GetProperty("token").GetString());

        var r = await c.PostAsync("/api/cuenta/renovar", null);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var nuevo = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(nuevo.GetProperty("recordar").GetBoolean());
        Assert.NotEqual(t.GetProperty("token").GetString(), nuevo.GetProperty("token").GetString());
    }

    [Fact]
    public async Task Una_sesion_de_30_minutos_no_se_renueva()
    {
        var c = api.CreateClient();
        var t = await Entrar(c, recordar: false);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", t.GetProperty("token").GetString());

        var r = await c.PostAsync("/api/cuenta/renovar", null);

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Renovar_sin_token_es_401()
    {
        var r = await api.CreateClient().PostAsync("/api/cuenta/renovar", null);
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    // ------------------------------------------------------------------ estudio

    [Theory]
    [InlineData(null)]
    [InlineData("clave-equivocada")]
    public async Task El_estudio_pide_la_clave(string? clave)
    {
        var c = api.CreateClient();
        if (clave is not null)
            c.DefaultRequestHeaders.Add(EstudioController.Cabecera, clave);

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/estudio/dias.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/estudio/resumen.csv")).StatusCode);
    }

    [Fact]
    public async Task El_estudio_exporta_cada_dia_y_el_resumen_por_participante()
    {
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        int perfilId;
        double meta;
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NutriAppDbContext>();
            var perfil = new PerfilUsuario
            {
                UsuarioId = "estudio-" + Guid.NewGuid().ToString("N"), Sexo = "F", Edad = 30, EdadRegistradaEn = hoy,
                EstaturaCm = 160m, PesoKg = 70m, FactorActividad = 1.375m, Objetivo = "bajar", ActualizadoEn = DateTime.UtcNow,
            };
            db.PerfilesUsuario.Add(perfil);
            db.SaveChanges();
            perfilId = perfil.Id;
            meta = CalculadoraRequerimiento.Calcular(perfil, hoy).KcalDia;

            // Ayer: justo la meta (dentro de ±10 %), 2 vasos y su peso. Hoy: la mitad (por debajo).
            db.RegistrosComida.AddRange(
                new RegistroComida { PerfilId = perfilId, Fecha = hoy.AddDays(-1), TipoComidaId = 2, Gramos = 300, Kcal = (decimal)meta, CreadoEn = DateTime.UtcNow },
                new RegistroComida { PerfilId = perfilId, Fecha = hoy, TipoComidaId = 1, Gramos = 100, Kcal = (decimal)(meta / 2), CreadoEn = DateTime.UtcNow });
            db.RegistrosAgua.AddRange(
                new RegistroAgua { PerfilId = perfilId, Fecha = hoy.AddDays(-1), CantidadMl = 250, Estado = EstadoRegistroAgua.Confirmado, FechaHoraConsumo = DateTime.UtcNow, CreadoEn = DateTime.UtcNow },
                new RegistroAgua { PerfilId = perfilId, Fecha = hoy.AddDays(-1), CantidadMl = 250, Estado = EstadoRegistroAgua.Confirmado, FechaHoraConsumo = DateTime.UtcNow, CreadoEn = DateTime.UtcNow },
                new RegistroAgua { PerfilId = perfilId, Fecha = hoy.AddDays(-1), CantidadMl = 250, Estado = EstadoRegistroAgua.Rechazado, FechaHoraConsumo = DateTime.UtcNow, CreadoEn = DateTime.UtcNow });
            db.HistorialesPeso.Add(new HistorialPeso { PerfilId = perfilId, Fecha = hoy.AddDays(-1), PesoKg = 70m });
            db.SaveChanges();
        }
        var c = api.CreateClient();
        c.DefaultRequestHeaders.Add(EstudioController.Cabecera, FabricaApi.ClaveEstudio);
        var codigo = "P" + perfilId;

        var dias = await c.GetAsync("/api/estudio/dias.csv");
        Assert.Equal(HttpStatusCode.OK, dias.StatusCode);
        Assert.Equal("text/csv", dias.Content.Headers.ContentType?.MediaType);
        var filas = (await dias.Content.ReadAsStringAsync()).TrimStart('﻿').Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.TrimEnd('\r')).ToList();
        Assert.StartsWith("participante,correo,fecha,", filas[0]);
        var suyas = filas.Where(f => f.StartsWith(codigo + ",")).ToList();
        Assert.Equal(14, suyas.Count);                                       // los últimos 14 días, con o sin registros
        var ayer = suyas.Single(f => f.Contains("," + hoy.AddDays(-1).ToString("yyyy-MM-dd") + ","));
        Assert.Contains(",dentro,1,1,2,70", ayer);                          // dentro de la meta, 1 comida, 2 vasos, 70 kg
        Assert.Contains(",por_debajo,0,", suyas.Single(f => f.Contains("," + hoy.ToString("yyyy-MM-dd") + ",")));
        Assert.DoesNotContain("@", string.Join('\n', suyas));                // sin correo si no se pide

        var resumen = await c.GetAsync("/api/estudio/resumen.csv");
        Assert.Equal(HttpStatusCode.OK, resumen.StatusCode);
        var fila = (await resumen.Content.ReadAsStringAsync()).Split('\n').Single(f => f.StartsWith(codigo + ",")).TrimEnd('\r');
        var col = fila.Split(',');
        Assert.Equal("2", col[8]);     // dias_con_uso
        Assert.Equal("2", col[11]);    // dias_con_registros_comida
        Assert.Equal("1", col[12]);    // dias_dentro_meta
        Assert.Equal("50", col[13]);   // porcentaje_cumplimiento
        Assert.Equal("2", col[15]);    // vasos_agua_total (el rechazado no cuenta)
    }

    [Fact]
    public async Task El_estudio_rechaza_periodos_de_mas_de_92_dias()
    {
        var c = api.CreateClient();
        c.DefaultRequestHeaders.Add(EstudioController.Cabecera, FabricaApi.ClaveEstudio);
        var hoy = DateOnly.FromDateTime(DateTime.Now);

        var r = await c.GetAsync($"/api/estudio/dias.csv?desde={hoy.AddDays(-100):yyyy-MM-dd}&hasta={hoy:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}

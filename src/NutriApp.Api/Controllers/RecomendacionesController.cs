using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// Motor de recomendación. ACT-10: candidatos que cumplen todas las reglas del perfil.
/// ACT-11: alternativas ordenadas por similitud coseno. ACT-12: explicación de cada alternativa, menú del día
/// y botón «Elegir». Igual que el perfil, el usuario sale SIEMPRE del token.
/// </summary>
[ApiController]
[Route("api/recomendaciones")]
[Authorize]
[Produces("application/json")]
public sealed class RecomendacionesController(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj)
    : ControladorConPerfil(db, proveedor, reloj)
{
    /// <summary>
    /// ACT-10 · Alimentos y platos que cumplen TODAS las reglas del perfil para cada comida: tipo de comida, alérgenos,
    /// diabetes, hipertensión y energía (±10 %, o ±15 % si faltan opciones). Ordenados por cercanía a la meta.
    /// </summary>
    /// <param name="comida">Opcional: desayuno, almuerzo, merienda o cena. Sin valor: las 4.</param>
    /// <param name="limite">Cuántos candidatos devolver por comida (1 a 100). El total va en totalCandidatos.</param>
    [HttpGet("candidatos")]
    [ProducesResponseType<CandidatosRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Candidatos(
        [FromQuery] string? comida = null,
        [FromQuery, Range(1, 100, ErrorMessage = "El límite debe estar entre 1 y 100.")] int limite = 10,
        CancellationToken ct = default)
    {
        var (ctx, error) = await Preparar(comida, ct);
        if (error is not null) return error;

        var comidas = ctx!.Comidas
            .Select(c => FiltroReglas.FiltrarComida(ctx.Datos.Catalogo, ctx.Datos.Filtro, c))
            .Select(c => Mapear(c, limite, ctx.Datos.Catalogo))
            .ToList();
        return Ok(new CandidatosRespuesta(ctx.Requerimiento.KcalDia, ctx.Datos.Restricciones, comidas));
    }

    /// <summary>
    /// ACT-11 · De 3 a 5 alternativas por comida: los candidatos de ACT-10 ordenados por similitud coseno entre su
    /// [proteína, carbohidratos, grasa] y el de la meta de la comida, sin repetir grupo de alimentos.
    /// ACT-12: cada alternativa trae su explicación.
    /// </summary>
    /// <param name="comida">Opcional: desayuno, almuerzo, merienda o cena. Sin valor: las 4.</param>
    [HttpGet("alternativas")]
    [ProducesResponseType<AlternativasRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Alternativas([FromQuery] string? comida = null, CancellationToken ct = default)
    {
        var (ctx, error) = await Preparar(comida, ct, rotarDesde: Hoy);
        if (error is not null) return error;

        var comidas = ctx!.Comidas.Select(c => Mapear(Ordenar(ctx, c), ctx.Datos)).ToList();
        return Ok(new AlternativasRespuesta(ctx.Requerimiento.KcalDia, ctx.Datos.Restricciones, comidas));
    }

    /// <summary>
    /// ACT-12 · Menú del día: las 4 comidas con sus alternativas listas para mostrar en tarjetas (cantidad, kcal,
    /// macronutrientes) y la explicación de cada una (botón «¿Por qué?»). También dice lo que ya registraste en cada
    /// comida ese día y cuál alternativa elegiste.
    /// </summary>
    /// <param name="fecha">Opcional (sin valor: hoy). Cambia lo registrado y lo elegido, y la rotación (ACT-15): lo elegido
    /// en los 7 días anteriores a esa fecha baja de puesto.</param>
    [HttpGet("menu")]
    [ProducesResponseType<MenuRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Menu([FromQuery] DateOnly? fecha = null, CancellationToken ct = default)
    {
        if (ValidarFecha(fecha, nameof(fecha), out var dia) is { } errorFecha) return errorFecha;
        var (ctx, error) = await Preparar(null, ct, rotarDesde: dia);
        if (error is not null) return error;
        var perfilId = ctx!.Datos.Perfil.Id;

        // Lo registrado y lo elegido ese día (consultas simples; se agrupa en C#)
        var registrados = await Db.RegistrosComida.AsNoTracking()
            .Where(r => r.PerfilId == perfilId && r.Fecha == dia)
            .Select(r => new RegistroBreve(r.Id, r.TipoComidaId, r.AlimentoId, r.RecomendacionId, r.Kcal))
            .ToListAsync(ct);
        var elegidas = await Db.Recomendaciones.AsNoTracking()
            .Where(r => r.PerfilId == perfilId && r.Fecha == dia && r.Elegida)
            .ToListAsync(ct);

        var comidas = ctx.Comidas.Select(c =>
        {
            var alt = Ordenar(ctx, c);
            var elegida = elegidas.Where(e => e.TipoComidaId == c.TipoComidaId).MaxBy(e => e.Id);
            return new MenuComidaRespuesta(
                c.TipoComidaId, c.Nombre, c.Kcal,
                new MacrosRespuesta(c.Macros.ProteinaG, c.Macros.CarbohidratosG, c.Macros.GrasaG),
                alt.Suficiente, alt.Aviso,
                Math.Round((double)registrados.Where(r => r.TipoComidaId == c.TipoComidaId).Sum(r => r.Kcal), 1),
                elegida is null ? null : Elegida(elegida, registrados, ctx.Datos.Catalogo),
                alt.Alternativas.Select(a => Tarjeta(a, alt, ctx.Datos)).ToList());
        }).ToList();

        // ACT-09.2: avisos de las condiciones sin regla (el menú en sí no cambia)
        var avisosSalud = CondicionesSinRegla.AvisosMenu(await CargarCondiciones(perfilId, ct));

        return Ok(new MenuRespuesta(dia, ctx.Requerimiento.KcalDia, ctx.Datos.Restricciones,
            Plantillas.Predeterminadas.AvisoGeneral, comidas, Mapear(avisosSalud)));
    }

    /// <summary>
    /// ACT-12 · Botón «Elegir»: guarda la alternativa como elegida (con su explicación) y la registra como comida
    /// consumida. Una combinación queda como 2 registros (uno por parte). Si ya habías elegido otra para esa comida
    /// ese día, se reemplaza (se borra la anterior y sus registros).
    /// La alternativa se vuelve a calcular en el servidor: solo se acepta si de verdad está en tu menú.
    /// </summary>
    [HttpPost("elegir")]
    [ProducesResponseType<ElegirRespuesta>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Elegir(ElegirSolicitud s, CancellationToken ct = default)
    {
        if (ValidarFecha(s.Fecha, nameof(s.Fecha), out var dia) is { } errorFecha) return errorFecha;
        var tipo = LeerTipo(s.Tipo);
        if (tipo is null)
        {
            ModelState.AddModelError(nameof(s.Tipo), "El tipo debe ser alimento, plato o combinacion.");
            return ValidationProblem(ModelState);
        }
        var (ctx, error) = await Preparar(s.Comida, ct, rotarDesde: dia);
        if (error is not null) return error;
        if (ctx!.Comidas.Count != 1)
        {
            ModelState.AddModelError(nameof(s.Comida), "Indica una sola comida: desayuno, almuerzo, merienda o cena.");
            return ValidationProblem(ModelState);
        }

        var comida = ctx.Comidas[0];
        var alt = Ordenar(ctx, comida);
        var a = alt.Alternativas.FirstOrDefault(x => x.Candidato.Tipo == tipo && x.Candidato.Id == s.Id);
        if (a is null)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Esa opción no está en tu menú",
                detail: $"No está entre tus alternativas de {comida.Nombre}. Si cambiaste tu perfil, vuelve a pedir el menú.");

        var explicacion = Explicador.Explicar(a, alt, ctx.Datos.Filtro, ctx.Datos.Catalogo);
        var perfilId = ctx.Datos.Perfil.Id;
        var c = a.Candidato;

        // Reemplazar la elegida anterior de esa comida y ese día (y sus registros)
        var anteriores = await Db.Recomendaciones
            .Where(r => r.PerfilId == perfilId && r.Fecha == dia && r.TipoComidaId == comida.TipoComidaId && r.Elegida)
            .ToListAsync(ct);
        if (anteriores.Count > 0)
        {
            var ids = anteriores.Select(r => r.Id).ToList();
            var suyos = await Db.RegistrosComida.Where(r => r.RecomendacionId != null && ids.Contains(r.RecomendacionId.Value))
                .ToListAsync(ct);
            Db.RegistrosComida.RemoveRange(suyos);
            Db.Recomendaciones.RemoveRange(anteriores);
        }

        var ahora = Reloj.GetUtcNow().UtcDateTime;
        var rec = new Recomendacion
        {
            PerfilId = perfilId, Fecha = dia, TipoComidaId = comida.TipoComidaId,
            // Recomendaciones guarda un alimento O un plato: de una combinación se guarda la base
            // (las dos partes quedan en los registros y en la explicación)
            AlimentoId = c.Tipo == TipoCandidato.Plato ? null : c.Componentes?[0].Id ?? c.Id,
            PlatoId = c.Tipo == TipoCandidato.Plato ? c.Id : null,
            Posicion = a.Posicion, Similitud = Math.Round((decimal)a.Similitud, 4),
            Gramos = Math.Round((decimal)c.Gramos, 1), Kcal = Math.Round((decimal)c.Kcal, 1),
            Explicacion = explicacion.ComoTexto(), Elegida = true, CreadoEn = ahora,
        };
        Db.Recomendaciones.Add(rec);

        var registros = new List<RegistroComida>();
        if (c.Componentes is { Count: > 0 } partes)
        {
            // ACT-18 (issue #19): los gramos de cada parte van redondeados, así que su energía sumada puede diferir en
            // 1-2 kcal de la de la opción. Se reparten proporcionalmente para que los registros sumen lo mismo que la
            // tarjeta que la persona eligió.
            var consumos = partes.Select(parte => (parte,
                n: CalculoConsumo.DeAlimento(ctx.Datos.Catalogo.Alimento(parte.Id)!, parte.Gramos))).ToList();
            var kcalPartes = KcalEnteras(consumos.Select(x => x.n.Kcal).ToList(), c.Kcal);
            for (int i = 0; i < consumos.Count; i++)
                registros.Add(NuevoRegistro(perfilId, dia, comida.TipoComidaId, rec, alimentoId: consumos[i].parte.Id,
                    platoId: null, consumos[i].parte.Gramos, consumos[i].n with { Kcal = kcalPartes[i] }, ahora));
        }
        else
        {
            var n = new Nutrientes(c.Kcal, c.ProteinaG, c.CarbohidratosG, c.GrasaG, c.AzucaresG, c.SodioMg);
            registros.Add(c.Tipo == TipoCandidato.Plato
                ? NuevoRegistro(perfilId, dia, comida.TipoComidaId, rec, null, c.Id, c.Gramos, n, ahora)
                : NuevoRegistro(perfilId, dia, comida.TipoComidaId, rec, c.Id, null, c.Gramos, n, ahora));
        }
        Db.RegistrosComida.AddRange(registros);
        await Db.SaveChangesAsync(ct);

        var respuesta = new ElegirRespuesta(rec.Id, dia, comida.Nombre, Mapear(explicacion),
            registros.Select(r => RegistrosController.Mapear(r, ctx.Datos.Catalogo, ctx.Datos.Filtro)).ToList());
        return Created($"/api/registros?fecha={dia:yyyy-MM-dd}", respuesta);
    }

    // ------------------------------------------------------------------ preparación común

    private sealed record Contexto(Requerimiento Requerimiento, IReadOnlyList<RequerimientoComida> Comidas, DatosPerfil Datos,
        EleccionesRecientes Recientes);

    /// <summary>
    /// Valida la comida, lee el perfil y sus alérgenos, calcula el requerimiento y trae el catálogo.
    /// ACT-15: con <paramref name="rotarDesde"/>, también lo elegido en los 7 días anteriores a esa fecha (rotación).
    /// </summary>
    private async Task<(Contexto? Ctx, IActionResult? Error)> Preparar(string? comida, CancellationToken ct,
        DateOnly? rotarDesde = null)
    {
        (int Id, string Nombre)? unaComida = null;
        if (!string.IsNullOrWhiteSpace(comida))
        {
            unaComida = LeerComida(comida);
            if (unaComida is null)
            {
                ModelState.AddModelError(nameof(comida), "La comida debe ser desayuno, almuerzo, merienda o cena.");
                return (null, ValidationProblem(ModelState));
            }
        }

        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return (null, error);
        var (requerimiento, errorEdad) = CalcularRequerimiento(datos!.Perfil);
        if (errorEdad is not null) return (null, errorEdad);

        var comidas = requerimiento!.Comidas
            .Where(c => unaComida is null || c.TipoComidaId == unaComida.Value.Id)
            .ToList();
        var recientes = rotarDesde is DateOnly dia
            ? await CargarRecientes(datos.Perfil.Id, dia, datos.Catalogo, ct)
            : EleccionesRecientes.Ninguna;
        return (new Contexto(requerimiento, comidas, datos, recientes), null);
    }

    /// <summary>
    /// ACT-15 · Lo elegido en los días [dia − 7, dia − 1], con la misma clave que usa el menú
    /// (una combinación se reconoce por sus 2 registros, igual que en <see cref="Elegida"/>).
    /// </summary>
    private async Task<EleccionesRecientes> CargarRecientes(int perfilId, DateOnly dia, CatalogoMotor catalogo,
        CancellationToken ct)
    {
        var dias = ParametrosFiltro.Predeterminados.RotacionDias;
        var desde = dia.AddDays(-dias);
        var elegidas = await Db.Recomendaciones.AsNoTracking()
            .Where(r => r.PerfilId == perfilId && r.Elegida && r.Fecha >= desde && r.Fecha < dia)
            .ToListAsync(ct);
        if (elegidas.Count == 0)
            return EleccionesRecientes.Ninguna;

        var ids = elegidas.Select(r => r.Id).ToList();
        var registros = await Db.RegistrosComida.AsNoTracking()
            .Where(r => r.RecomendacionId != null && ids.Contains(r.RecomendacionId.Value))
            .Select(r => new RegistroBreve(r.Id, r.TipoComidaId, r.AlimentoId, r.RecomendacionId, r.Kcal))
            .ToListAsync(ct);

        var claves = elegidas.Select(r =>
        {
            var e = Elegida(r, registros, catalogo);
            return (new ClaveOpcion(LeerTipo(e.Tipo)!.Value, e.Id), r.Fecha);
        });
        return EleccionesRecientes.Desde(claves, dia, dias);
    }

    private static AlternativasComida Ordenar(Contexto ctx, RequerimientoComida c) =>
        RankingCoseno.Ordenar(FiltroReglas.FiltrarComida(ctx.Datos.Catalogo, ctx.Datos.Filtro, c), c,
            ctx.Datos.Filtro, ctx.Datos.Catalogo, recientes: ctx.Recientes);

    /// <summary>ACT-18 (issue #19): reparte el total redondeado (337) entre las partes en kcal enteras, en proporción a
    /// su energía y con el método del mayor resto, para que la lista (241 + 96) sume lo mismo que la tarjeta.</summary>
    public static List<double> KcalEnteras(IReadOnlyList<double> partes, double total)
    {
        var objetivo = Math.Round(total, MidpointRounding.AwayFromZero);
        var suma = partes.Sum();
        var exactas = partes.Select(k => suma > 0 ? k / suma * objetivo : objetivo / partes.Count).ToList();
        var r = exactas.Select(Math.Floor).ToList();
        var falta = (int)(objetivo - r.Sum());
        foreach (var i in Enumerable.Range(0, r.Count).OrderByDescending(i => exactas[i] - r[i]).Take(Math.Max(0, falta)))
            r[i] += 1;
        return r;
    }

    private static RegistroComida NuevoRegistro(int perfilId, DateOnly dia, int tipoComidaId, Recomendacion rec,
        int? alimentoId, int? platoId, double gramos, Nutrientes n, DateTime ahora) => new()
    {
        PerfilId = perfilId, Fecha = dia, TipoComidaId = tipoComidaId,
        AlimentoId = alimentoId, PlatoId = platoId, Recomendacion = rec,
        Gramos = Math.Round((decimal)gramos, 1), Kcal = Math.Round((decimal)n.Kcal, 1),
        ProteinaG = Math.Round((decimal)n.ProteinaG, 1), CarbohidratosG = Math.Round((decimal)n.CarbohidratosG, 1),
        GrasaG = Math.Round((decimal)n.GrasaG, 1), CreadoEn = ahora,
    };

    // ------------------------------------------------------------------ mapeos

    private sealed record RegistroBreve(int Id, int TipoComidaId, int? AlimentoId, int? RecomendacionId, decimal Kcal);

    /// <summary>
    /// La elegida con el mismo tipo e id que en el menú (para marcar la tarjeta). Una combinación se reconoce porque
    /// dejó 2 registros: su id es base × 10 000 + acompañamiento, igual que en el motor (ACT-11).
    /// </summary>
    private static ElegidaRespuesta Elegida(Recomendacion r, IEnumerable<RegistroBreve> registros, CatalogoMotor cat)
    {
        string Nombre(int id) => cat.Alimento(id)?.Nombre ?? $"Alimento {id}";
        if (r.PlatoId is int pid)
            return new ElegidaRespuesta(r.Id, "plato", pid, cat.Plato(pid)?.Nombre ?? $"Plato {pid}", (double)r.Kcal);
        var partes = registros.Where(x => x.RecomendacionId == r.Id && x.AlimentoId is not null)
            .OrderBy(x => x.Id).Select(x => x.AlimentoId!.Value).ToList();
        if (partes.Count == 2)
            return new ElegidaRespuesta(r.Id, "combinacion", partes[0] * 10_000 + partes[1],
                $"{Nombre(partes[0])} + {Nombre(partes[1])}", (double)r.Kcal);
        return new ElegidaRespuesta(r.Id, "alimento", r.AlimentoId ?? 0, Nombre(r.AlimentoId ?? 0), (double)r.Kcal);
    }

    private static OpcionMenuRespuesta Tarjeta(Alternativa a, AlternativasComida comida, DatosPerfil d)
    {
        var c = a.Candidato;
        var imagen = Imagenes.De(c, d.Catalogo);
        return new OpcionMenuRespuesta(
            a.Posicion, TipoTexto(c.Tipo), c.Id, c.Nombre, c.Cantidad, c.Gramos, c.Kcal,
            Math.Round(c.Kcal / comida.MetaKcal * 100, 1), c.ProteinaG, c.CarbohidratosG, c.GrasaG,
            a.Grupo, a.NombreGrupo, a.Similitud,
            // ACT-12 - 12.1: solo una foto válida. ACT-16: ImagenUrl sigue siendo solo la de los platos (así lo documenta el
            // contrato); la foto de un alimento va en Imagen.
            c.Tipo == TipoCandidato.Plato ? imagen.Url : null,
            Componentes(c, d.Catalogo),
            Mapear(Explicador.Explicar(a, comida, d.Filtro, d.Catalogo)),
            Mapear(imagen),
            a.ElegidaHaceDias);
    }

    private static AlternativasComidaRespuesta Mapear(AlternativasComida c, DatosPerfil d) => new(
        c.TipoComidaId, c.Comida, c.MetaKcal,
        new MacrosRespuesta(c.MetaMacros.ProteinaG, c.MetaMacros.CarbohidratosG, c.MetaMacros.GrasaG),
        Math.Round(c.ToleranciaAplicada * 100, 0), c.TotalCandidatos, c.Suficiente, c.Aviso,
        c.Alternativas.Select(a => new AlternativaRespuesta(
            a.Posicion, a.Similitud, a.Puntaje, a.Grupo, a.NombreGrupo, a.GrupoRepetido, a.PocoParecida,
            TipoTexto(a.Candidato.Tipo),
            a.Candidato.Id, a.Candidato.Nombre, a.Candidato.Cantidad, a.Candidato.Gramos, a.Candidato.Kcal,
            Math.Round(a.Candidato.Kcal / c.MetaKcal * 100, 1),
            a.Candidato.ProteinaG, a.Candidato.CarbohidratosG, a.Candidato.GrasaG,
            a.Candidato.AzucaresG, a.Candidato.SodioMg, a.Candidato.IndiceGlucemico, a.Candidato.Reglas,
            Componentes(a.Candidato, d.Catalogo),
            Mapear(Explicador.Explicar(a, c, d.Filtro, d.Catalogo)),
            Mapear(Imagenes.De(a.Candidato, d.Catalogo)),
            a.ElegidaHaceDias)).ToList());

    private static CandidatosComidaRespuesta Mapear(CandidatosComida c, int limite, CatalogoMotor catalogo) => new(
        c.TipoComidaId, c.Comida, c.MetaKcal, Math.Round(c.ToleranciaAplicada * 100, 0), c.MinKcal, c.MaxKcal,
        c.Candidatos.Count, c.Suficiente, c.Aviso,
        c.Descartes.Where(d => d.Value > 0).ToDictionary(d => d.Key, d => d.Value),
        c.Candidatos.Take(limite).Select(x => new CandidatoRespuesta(
            TipoTexto(x.Tipo),
            x.Id, x.Nombre, x.Cantidad, x.Gramos, x.Kcal,
            Math.Round(x.Kcal / c.MetaKcal * 100, 1),
            x.ProteinaG, x.CarbohidratosG, x.GrasaG, x.AzucaresG, x.SodioMg, x.IndiceGlucemico,
            x.Reglas, Componentes(x, catalogo))).ToList());
}

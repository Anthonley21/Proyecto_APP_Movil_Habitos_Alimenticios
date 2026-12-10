using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-12 · Lo que comparten los controladores que trabajan con el perfil de la persona: leer el perfil y sus
/// alérgenos, calcular el requerimiento, traer el catálogo y validar fechas y comidas.
/// El usuario sale SIEMPRE del token (nunca de la URL ni del cuerpo).
/// </summary>
public abstract class ControladorConPerfil(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj)
    : ControllerBase
{
    protected NutriAppDbContext Db { get; } = db;
    protected IProveedorCatalogo Proveedor { get; } = proveedor;
    protected TimeProvider Reloj { get; } = reloj;

    protected DateOnly Hoy => DateOnly.FromDateTime(Reloj.GetLocalNow().DateTime);

    /// <summary>Días hacia atrás que se pueden registrar o consultar.</summary>
    protected const int DiasHaciaAtras = 365;

    /// <summary>desayuno → 1, almuerzo → 2, merienda → 3, cena → 4 (parametros_motor.json).</summary>
    protected static readonly IReadOnlyDictionary<string, int> IdsComida =
        ParametrosMotor.Predeterminados.Comidas.ToDictionary(c => c.Nombre, c => c.TipoComidaId);

    protected static string NombreComida(int tipoComidaId) =>
        IdsComida.FirstOrDefault(x => x.Value == tipoComidaId).Key ?? $"comida {tipoComidaId}";

    /// <summary>El perfil y todo lo que el motor necesita de él.</summary>
    protected sealed record DatosPerfil(
        PerfilUsuario Perfil, PerfilFiltro Filtro, CatalogoMotor Catalogo, RestriccionesRespuesta Restricciones);

    /// <summary>Perfil del usuario del token, o 404 si aún no lo creó.</summary>
    protected async Task<(DatosPerfil? Datos, IActionResult? Error)> CargarPerfil(CancellationToken ct)
    {
        var id = User.IdUsuario();
        var perfil = await Db.PerfilesUsuario.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == id, ct);
        if (perfil is null)
            return (null, Problem(statusCode: StatusCodes.Status404NotFound, title: "Aún no tienes perfil",
                detail: "Créalo con POST /api/perfil."));

        // Alérgenos del perfil (consulta simple: se ordena en C#, no en PostgreSQL)
        var alergenoIds = await Db.PerfilesAlergenos.AsNoTracking()
            .Where(x => x.PerfilId == perfil.Id).Select(x => x.AlergenoId).ToListAsync(ct);

        var catalogo = await Proveedor.ObtenerAsync(ct);
        var filtro = new PerfilFiltro(perfil.TieneDiabetes, perfil.TieneHipertension, alergenoIds.ToHashSet());
        var restricciones = new RestriccionesRespuesta(perfil.TieneDiabetes, perfil.TieneHipertension,
            alergenoIds.Order().Select(a => catalogo.NombresAlergenos.GetValueOrDefault(a, $"alérgeno {a}")).ToList());
        return (new DatosPerfil(perfil, filtro, catalogo, restricciones), null);
    }

    /// <summary>ACT-09.2 · Condiciones sin regla del perfil (hipoglucemia, hipotensión) con la indicación del médico.</summary>
    protected async Task<List<CondicionPerfil>> CargarCondiciones(int perfilId, CancellationToken ct)
    {
        var filas = await Db.PerfilesCondiciones.AsNoTracking()
            .Where(x => x.PerfilId == perfilId)
            .Join(Db.CondicionesSalud.AsNoTracking(), pc => pc.CondicionId, c => c.Id,
                (pc, c) => new { c.Clave, c.Nombre, pc.IndicacionMedica })
            .ToListAsync(ct);
        return filas.Select(f => new CondicionPerfil(f.Clave, f.Nombre, f.IndicacionMedica)).ToList();
    }

    protected static List<AvisoSaludRespuesta> Mapear(IEnumerable<AvisoSalud> a) =>
        a.Select(x => new AvisoSaludRespuesta(x.Codigo, x.Texto)).ToList();

    /// <summary>Requerimiento de hoy (ACT-08), o 409 si la edad actual quedó fuera de 18 a 80 años (ACT-09.1).</summary>
    protected (Requerimiento? Req, IActionResult? Error) CalcularRequerimiento(PerfilUsuario perfil)
    {
        try
        {
            return (CalculadoraRequerimiento.Calcular(perfil, Hoy), null);
        }
        catch (ArgumentOutOfRangeException)
        {
            return (null, Problem(statusCode: StatusCodes.Status409Conflict, title: "Confirma tu edad",
                detail: "Tu edad actual está fuera del rango de NutriApp (18 a 80 años). Actualízala con PUT /api/perfil."));
        }
    }

    /// <summary>Sin fecha = hoy. No se aceptan días futuros ni de hace más de un año.</summary>
    protected IActionResult? ValidarFecha(DateOnly? fecha, string campo, out DateOnly dia)
    {
        dia = fecha ?? Hoy;
        if (dia > Hoy)
            ModelState.AddModelError(campo, "La fecha no puede ser futura.");
        else if (dia < Hoy.AddDays(-DiasHaciaAtras))
            ModelState.AddModelError(campo, $"La fecha no puede ser de hace más de {DiasHaciaAtras} días.");
        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }

    /// <summary>"Desayuno" → (1, "desayuno"); null si no es una de las 4 comidas.</summary>
    protected static (int Id, string Nombre)? LeerComida(string? comida)
    {
        var n = comida?.Trim().ToLowerInvariant() ?? "";
        return IdsComida.TryGetValue(n, out var id) ? (id, n) : null;
    }

    /// <summary>"alimento" | "plato" | "combinacion" → TipoCandidato.</summary>
    protected static TipoCandidato? LeerTipo(string? tipo) => tipo?.Trim().ToLowerInvariant() switch
    {
        "alimento" => TipoCandidato.Alimento,
        "plato" => TipoCandidato.Plato,
        "combinacion" or "combinación" => TipoCandidato.Combinacion,
        _ => null,
    };

    protected static string TipoTexto(TipoCandidato t) => t switch
    {
        TipoCandidato.Plato => "plato",
        TipoCandidato.Combinacion => "combinacion",
        _ => "alimento",
    };

    protected static List<AdvertenciaRespuesta> Mapear(IEnumerable<Advertencia> a) =>
        a.Select(x => new AdvertenciaRespuesta(x.Codigo, x.Texto)).ToList();

    protected static ExplicacionRespuesta Mapear(Explicacion e) => new(e.Resumen, e.Puntos);

    /// <summary>Partes de una combinación. ACT-16: cada una con su foto si la tiene (por eso necesita el catálogo).</summary>
    protected static List<ComponenteRespuesta>? Componentes(Candidato c, CatalogoMotor catalogo) =>
        c.Componentes?.Select(x => new ComponenteRespuesta(x.Id, x.Nombre, x.Grupo, x.Cantidad, x.Gramos, x.Kcal,
            Mapear(Imagenes.DeAlimento(catalogo.Alimento(x.Id), x.Grupo)))).ToList();

    /// <summary>ACT-12 - 12.1</summary>
    protected static ImagenRespuesta Mapear(ImagenCatalogo i) => new(i.Tipo, i.Icono, i.Url, i.Fuente, i.FuenteUrl);
}

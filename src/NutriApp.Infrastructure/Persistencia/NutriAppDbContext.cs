using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NutriApp.Domain.Entidades;

namespace NutriApp.Infrastructure.Persistencia;

/// <summary>
/// Base de datos de NutriApp: las tablas de ASP.NET Core Identity (AspNetUsers, …) más las 15 tablas
/// propias del modelo de ACT-03. Los nombres de tablas y columnas son los del modelo (PascalCase).
/// </summary>
public class NutriAppDbContext(DbContextOptions<NutriAppDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<GrupoAlimento> GruposAlimento => Set<GrupoAlimento>();
    public DbSet<Alimento> Alimentos => Set<Alimento>();
    public DbSet<Porcion> Porciones => Set<Porcion>();
    public DbSet<Alergeno> Alergenos => Set<Alergeno>();
    public DbSet<AlimentoAlergeno> AlimentosAlergenos => Set<AlimentoAlergeno>();   // ACT-07.3: en plural, como la tabla
    public DbSet<TipoComida> TiposComida => Set<TipoComida>();
    public DbSet<AlimentoTipoComida> AlimentosTiposComida => Set<AlimentoTipoComida>();   // ACT-07.3: en plural, como la tabla
    public DbSet<Plato> Platos => Set<Plato>();
    public DbSet<PlatoIngrediente> PlatoIngredientes => Set<PlatoIngrediente>();
    public DbSet<PlatoTipoComida> PlatosTiposComida => Set<PlatoTipoComida>();   // ACT-07.3: en plural, como la tabla
    public DbSet<PerfilUsuario> PerfilesUsuario => Set<PerfilUsuario>();
    public DbSet<PerfilAlergeno> PerfilesAlergenos => Set<PerfilAlergeno>();   // ACT-07.3: en plural, como la tabla
    public DbSet<HistorialPeso> HistorialesPeso => Set<HistorialPeso>();   // ACT-07.3: en plural, como la tabla
    public DbSet<Recomendacion> Recomendaciones => Set<Recomendacion>();
    public DbSet<RegistroComida> RegistrosComida => Set<RegistroComida>();

    // ACT-07.2 · Registro de agua con foto
    public DbSet<TipoRecipiente> TiposRecipiente => Set<TipoRecipiente>();
    public DbSet<RegistroAgua> RegistrosAgua => Set<RegistroAgua>();
    public DbSet<FotoAgua> FotosAgua => Set<FotoAgua>();
    public DbSet<RecordatorioAgua> RecordatoriosAgua => Set<RecordatorioAgua>();

    // ACT-09.2 · Condiciones de salud sin regla
    public DbSet<CondicionSalud> CondicionesSalud => Set<CondicionSalud>();
    public DbSet<PerfilCondicion> PerfilesCondiciones => Set<PerfilCondicion>();

    // ACT-07.3 · Normalización: catálogos y tablas varios a varios nuevas
    public DbSet<Fuente> FuentesDatos => Set<Fuente>();
    public DbSet<CategoriaPlato> CategoriasPlato => Set<CategoriaPlato>();
    public DbSet<PlatoCategoria> PlatosCategorias => Set<PlatoCategoria>();
    public DbSet<Origen> Origenes => Set<Origen>();
    public DbSet<PlatoOrigen> PlatosOrigenes => Set<PlatoOrigen>();

    // ACT-12 - 08.1 · Calibración del gasto con el peso real
    public DbSet<CalibracionEnergia> CalibracionesEnergia => Set<CalibracionEnergia>();

    // ACT-23 · Avisos y comunicados (ventana en la app)
    public DbSet<Aviso> Avisos => Set<Aviso>();
    public DbSet<AvisoRespuesta> AvisosRespuestas => Set<AvisoRespuesta>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);   // tablas de Identity
        ConfiguracionModelo.Aplicar(modelBuilder);
    }
}

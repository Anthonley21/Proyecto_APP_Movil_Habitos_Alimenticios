using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Infrastructure.Motor;

/// <summary>
/// ACT-10 · Lee el catálogo de la base UNA sola vez y lo guarda en memoria (es pequeño y casi no cambia).
/// Las consultas son lecturas simples de tablas completas: todo el trabajo se hace en C#, así que no hay
/// LINQ que PostgreSQL tenga que traducir (lección de ACT-09).
/// Si se vuelve a ejecutar cargar-datos, hay que reiniciar la API para que lea el catálogo nuevo.
/// </summary>
public sealed class ProveedorCatalogoBd(IServiceScopeFactory fabrica) : IProveedorCatalogo
{
    private readonly SemaphoreSlim _cerrojo = new(1, 1);
    private CatalogoMotor? _catalogo;

    public async Task<CatalogoMotor> ObtenerAsync(CancellationToken ct = default)
    {
        if (_catalogo is not null) return _catalogo;
        await _cerrojo.WaitAsync(ct);
        try
        {
            if (_catalogo is not null) return _catalogo;   // otro hilo ya lo cargó mientras esperábamos

            using var alcance = fabrica.CreateScope();
            var db = alcance.ServiceProvider.GetRequiredService<NutriAppDbContext>();

            var alimentos = await db.Alimentos.AsNoTracking().ToListAsync(ct);
            var porciones = await db.Porciones.AsNoTracking().ToListAsync(ct);
            var alimentoAlergenos = await db.AlimentosAlergenos.AsNoTracking().ToListAsync(ct);
            var alimentoComidas = await db.AlimentosTiposComida.AsNoTracking().ToListAsync(ct);
            var platos = await db.Platos.AsNoTracking().ToListAsync(ct);
            var ingredientes = await db.PlatoIngredientes.AsNoTracking().ToListAsync(ct);
            var platoComidas = await db.PlatosTiposComida.AsNoTracking().ToListAsync(ct);
            var alergenos = await db.Alergenos.AsNoTracking().ToListAsync(ct);
            var grupos = await db.GruposAlimento.AsNoTracking().ToListAsync(ct);   // ACT-11: nombres de los grupos
            // ACT-07.3: orígenes y tipos de plato (tablas normalizadas)
            var platoOrigenes = await db.PlatosOrigenes.AsNoTracking().ToListAsync(ct);
            var origenes = await db.Origenes.AsNoTracking().ToListAsync(ct);
            var platoCategorias = await db.PlatosCategorias.AsNoTracking().ToListAsync(ct);
            var categorias = await db.CategoriasPlato.AsNoTracking().ToListAsync(ct);

            _catalogo = CatalogoMotor.Construir(alimentos, porciones, alimentoAlergenos, alimentoComidas,
                platos, ingredientes, platoComidas, alergenos, grupos: grupos,
                platoOrigenes: platoOrigenes, origenes: origenes, platoCategorias: platoCategorias, categorias: categorias);
            return _catalogo;
        }
        finally
        {
            _cerrojo.Release();
        }
    }
}

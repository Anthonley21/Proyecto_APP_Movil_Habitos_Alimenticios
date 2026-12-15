// Generado al inicio desde el modelo de ACT-03 (generar_modelo.py · TABLAS). Desde ACT-07.2 se edita a mano:
// ACT-07.2 agua, ACT-09.2 condiciones, ACT-07.3 normalización (tablas en plural, 1FN, 3FN y catálogos).
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NutriApp.Domain.Entidades;

namespace NutriApp.Infrastructure.Persistencia;

internal static class ConfiguracionModelo
{
    public static void Aplicar(ModelBuilder mb)
    {
        mb.Entity<GrupoAlimento>(e =>
        {
            e.ToTable("GruposAlimento");
            e.HasKey(x => x.Codigo);
            e.Property(x => x.Codigo).HasMaxLength(3);
            e.Property(x => x.Nombre).HasMaxLength(100);
        });

        mb.Entity<Alimento>(e =>
        {
            e.ToTable("Alimentos", t =>
            {
                t.HasCheckConstraint("CK_Alimentos_UnidadBase", @"""UnidadBase"" IN ('100 g','100 ml')");
                t.HasCheckConstraint("CK_Alimentos_KcalPor100g", @"""KcalPor100g"" >= 0");
                t.HasCheckConstraint("CK_Alimentos_ProteinaG", @"""ProteinaG"" >= 0");
                t.HasCheckConstraint("CK_Alimentos_CarbohidratosG", @"""CarbohidratosG"" >= 0");
                t.HasCheckConstraint("CK_Alimentos_GrasaG", @"""GrasaG"" >= 0");
                // ACT-07.3: listas cerradas (antes texto libre)
                t.HasCheckConstraint("CK_Alimentos_CalidadAzucar", @"""CalidadAzucar"" IN ('alta','media','estimada','sin dato')");
                t.HasCheckConstraint("CK_Alimentos_CalidadIG", @"""CalidadIG"" IN ('alta','media','baja','no aplica','sin dato')");
                // ACT-16 · Foto del alimento: solo https, y si hay foto tiene que haber crédito (licencia libre)
                t.HasCheckConstraint("CK_Alimentos_ImagenUrl", @"""ImagenUrl"" IS NULL OR ""ImagenUrl"" LIKE 'https://%'");
                t.HasCheckConstraint("CK_Alimentos_ImagenCredito", @"(""ImagenUrl"" IS NULL) = (""ImagenCredito"" IS NULL)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Codigo).HasMaxLength(10);
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.Nombre).HasMaxLength(200);
            e.Property(x => x.NombreIngles).HasMaxLength(200);
            e.Property(x => x.GrupoCodigo).HasMaxLength(3);
            e.Property(x => x.UnidadBase).HasMaxLength(10);
            e.Property(x => x.KcalPor100g).HasColumnType("numeric(7,2)");
            e.Property(x => x.ProteinaG).HasColumnType("numeric(7,2)");
            e.Property(x => x.CarbohidratosG).HasColumnType("numeric(7,2)");
            e.Property(x => x.GrasaG).HasColumnType("numeric(7,2)");
            e.Property(x => x.FibraG).HasColumnType("numeric(7,2)");
            e.Property(x => x.AzucaresG).HasColumnType("numeric(7,2)");
            e.Property(x => x.SodioMg).HasColumnType("numeric(8,2)");
            e.Property(x => x.GrasaSaturadaG).HasColumnType("numeric(7,2)");
            e.Property(x => x.ColesterolMg).HasColumnType("numeric(7,2)");
            e.Property(x => x.CalcioMg).HasColumnType("numeric(8,2)");
            e.Property(x => x.HierroMg).HasColumnType("numeric(7,2)");
            e.Property(x => x.PotasioMg).HasColumnType("numeric(8,2)");
            e.Property(x => x.ZincMg).HasColumnType("numeric(7,2)");
            e.Property(x => x.VitaminaCMg).HasColumnType("numeric(7,2)");
            e.Property(x => x.VitaminaAUg).HasColumnType("numeric(8,2)");
            e.Property(x => x.FolatosUg).HasColumnType("numeric(8,2)");
            e.Property(x => x.VitaminaB12Ug).HasColumnType("numeric(7,2)");
            e.Property(x => x.CalidadAzucar).HasMaxLength(20);
            e.Property(x => x.CalidadIG).HasMaxLength(20);
            e.Property(x => x.NotaLimpieza).HasColumnType("text");
            e.Property(x => x.ImagenUrl).HasColumnType("text");             // ACT-16
            e.Property(x => x.ImagenCredito).HasMaxLength(300);
            e.Property(x => x.ImagenFuenteUrl).HasColumnType("text");
            e.HasIndex(x => x.GrupoCodigo);
            e.HasOne(x => x.Grupo).WithMany().HasForeignKey(x => x.GrupoCodigo).OnDelete(DeleteBehavior.Restrict);
            // ACT-07.3: la fuente es un catálogo (antes el mismo texto en 997 filas). Nula solo mientras se migra una
            // base existente: datos/bd/migracion/3_normalizacion_datos.sql la llena.
            e.HasOne<Fuente>().WithMany().HasForeignKey(x => x.FuenteId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- ACT-07.3 · Catálogos nuevos ----------

        mb.Entity<Fuente>(e =>
        {
            e.ToTable("FuentesDatos");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(60);
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        mb.Entity<CategoriaPlato>(e =>
        {
            e.ToTable("CategoriasPlato");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(40);
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        mb.Entity<Origen>(e =>
        {
            e.ToTable("Origenes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(60);
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        mb.Entity<Porcion>(e =>
        {
            e.ToTable("Porciones", t =>
            {
                t.HasCheckConstraint("CK_Porciones_Gramos", @"""Gramos"" > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Descripcion).HasMaxLength(60);
            e.Property(x => x.Gramos).HasColumnType("numeric(7,1)");
            e.Property(x => x.Fuente).HasMaxLength(120);
            e.HasIndex(x => x.AlimentoId);
            e.HasOne(x => x.Alimento).WithMany().HasForeignKey(x => x.AlimentoId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Alergeno>(e =>
        {
            e.ToTable("Alergenos");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(40);
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        mb.Entity<AlimentoAlergeno>(e =>
        {
            e.ToTable("AlimentosAlergenos");   // ACT-07.3: antes "AlimentoAlergeno"
            e.HasKey(x => new { x.AlimentoId, x.AlergenoId });
            e.HasOne(x => x.Alimento).WithMany().HasForeignKey(x => x.AlimentoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Alergeno).WithMany().HasForeignKey(x => x.AlergenoId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<TipoComida>(e =>
        {
            e.ToTable("TiposComida", t =>
            {
                t.HasCheckConstraint("CK_TiposComida_PorcentajeEnergia", @"""PorcentajeEnergia"" BETWEEN 0 AND 100");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(20);
            e.HasIndex(x => x.Nombre).IsUnique();
            e.Property(x => x.PorcentajeEnergia).HasColumnType("numeric(4,1)");
        });

        mb.Entity<AlimentoTipoComida>(e =>
        {
            e.ToTable("AlimentosTiposComida");   // ACT-07.3: antes "AlimentoTipoComida"
            e.HasKey(x => new { x.AlimentoId, x.TipoComidaId });
            e.HasOne(x => x.Alimento).WithMany().HasForeignKey(x => x.AlimentoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TipoComida).WithMany().HasForeignKey(x => x.TipoComidaId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<Plato>(e =>
        {
            e.ToTable("Platos", t =>
            {
                // ACT-07.3: listas cerradas (antes texto libre) y tiempo en minutos
                t.HasCheckConstraint("CK_Platos_Clasificacion",
                    @"""Clasificacion"" IN ('preparable en Ecuador','preparable con sustituto','excluida (ingredientes no disponibles)')");
                t.HasCheckConstraint("CK_Platos_CalidadNutricional", @"""CalidadNutricional"" IN ('confiable','aceptable','baja')");
                t.HasCheckConstraint("CK_Platos_Dificultad", @"""Dificultad"" IS NULL OR ""Dificultad"" IN ('Fácil','Media','Difícil')");
                t.HasCheckConstraint("CK_Platos_TiempoMin", @"""TiempoMin"" IS NULL OR ""TiempoMin"" > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(200);
            e.Property(x => x.Subtipo).HasMaxLength(60);
            e.Property(x => x.NotaOrigen).HasMaxLength(150);
            e.Property(x => x.Clasificacion).HasMaxLength(60);
            e.Property(x => x.KcalPorcion).HasColumnType("numeric(7,1)");
            e.Property(x => x.ProteinaGPorcion).HasColumnType("numeric(7,1)");
            e.Property(x => x.CarbohidratosGPorcion).HasColumnType("numeric(7,1)");
            e.Property(x => x.GrasaGPorcion).HasColumnType("numeric(7,1)");
            e.Property(x => x.FibraGPorcion).HasColumnType("numeric(7,1)");
            e.Property(x => x.AzucaresGPorcion).HasColumnType("numeric(7,1)");
            e.Property(x => x.SodioMgPorcion).HasColumnType("numeric(8,1)");
            e.Property(x => x.CargaGlucemicaPorcion).HasColumnType("numeric(6,1)");
            e.Property(x => x.CalidadNutricional).HasMaxLength(20);
            e.Property(x => x.CoberturaIngredientes).HasColumnType("numeric(4,2)");
            e.Property(x => x.Dificultad).HasMaxLength(20);
            e.Property(x => x.Url).HasColumnType("text");
            e.Property(x => x.ImagenUrl).HasColumnType("text");
        });

        // ACT-07.3 · Tipos y orígenes de cada plato (antes "Desayuno/Plato Principal - Huevos" e "Italia/Ecuador (…)")
        mb.Entity<PlatoCategoria>(e =>
        {
            e.ToTable("PlatosCategorias", t =>
            {
                t.HasCheckConstraint("CK_PlatosCategorias_Orden", @"""Orden"" >= 1");
            });
            e.HasKey(x => new { x.PlatoId, x.CategoriaId });
            e.HasOne(x => x.Plato).WithMany().HasForeignKey(x => x.PlatoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<PlatoOrigen>(e =>
        {
            e.ToTable("PlatosOrigenes", t =>
            {
                t.HasCheckConstraint("CK_PlatosOrigenes_Orden", @"""Orden"" >= 1");
            });
            e.HasKey(x => new { x.PlatoId, x.OrigenId });
            e.HasIndex(x => x.OrigenId);
            e.HasOne(x => x.Plato).WithMany().HasForeignKey(x => x.PlatoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Origen).WithMany().HasForeignKey(x => x.OrigenId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<PlatoIngrediente>(e =>
        {
            e.ToTable("PlatoIngredientes", t =>
            {
                // ACT-07.3: lista cerrada (antes texto libre)
                t.HasCheckConstraint("CK_PlatoIngredientes_Estado", @"""Estado"" IN ('ok','condimento','sin cantidad','agua'," +
                    @"'cantidad asumida (1 cucharada)','adorno (sin cantidad)','disponible sin dato nutricional','sin equivalente'," +
                    @"'unidad sin peso conocido','convertido de cocido a seco')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Texto).HasColumnType("text");
            e.Property(x => x.Gramos).HasColumnType("numeric(8,1)");
            e.Property(x => x.Estado).HasMaxLength(40);
            e.HasIndex(x => x.PlatoId);
            e.HasIndex(x => x.AlimentoId);
            e.HasOne(x => x.Plato).WithMany().HasForeignKey(x => x.PlatoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Alimento).WithMany().HasForeignKey(x => x.AlimentoId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<PlatoTipoComida>(e =>
        {
            e.ToTable("PlatosTiposComida");   // ACT-07.3: antes "PlatoTipoComida"
            e.HasKey(x => new { x.PlatoId, x.TipoComidaId });
            e.HasOne(x => x.Plato).WithMany().HasForeignKey(x => x.PlatoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TipoComida).WithMany().HasForeignKey(x => x.TipoComidaId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<PerfilUsuario>(e =>
        {
            e.ToTable("PerfilesUsuario", t =>
            {
                t.HasCheckConstraint("CK_PerfilesUsuario_Sexo", @"""Sexo"" IN ('F','M')");
                t.HasCheckConstraint("CK_PerfilesUsuario_Edad", @"""Edad"" BETWEEN 18 AND 80");   // ACT-09.1
                t.HasCheckConstraint("CK_PerfilesUsuario_EstaturaCm", @"""EstaturaCm"" BETWEEN 100 AND 250");
                t.HasCheckConstraint("CK_PerfilesUsuario_PesoKg", @"""PesoKg"" BETWEEN 25 AND 300");
                t.HasCheckConstraint("CK_PerfilesUsuario_FactorActividad", @"""FactorActividad"" BETWEEN 1.2 AND 1.9");
                t.HasCheckConstraint("CK_PerfilesUsuario_Objetivo", @"""Objetivo"" IN ('bajar','mantener','subir')");
                t.HasCheckConstraint("CK_PerfilesUsuario_MetaAguaMl", @"""MetaAguaMl"" IS NULL OR ""MetaAguaMl"" BETWEEN 500 AND 5000");   // ACT-07.2
                // ACT-12 - 08.1: el rango real (0,85 a 1,15) está en parametros_motor.json; la base solo pone el tope
                t.HasCheckConstraint("CK_PerfilesUsuario_FactorCalibracion", @"""FactorCalibracion"" BETWEEN 0.5 AND 1.5");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.UsuarioId).HasColumnType("text");
            e.HasIndex(x => x.UsuarioId).IsUnique();
            e.Property(x => x.Sexo).HasMaxLength(1).HasColumnType("char(1)");
            e.Property(x => x.Edad);                                               // ACT-09.1: edad en años (integer), no fecha
            e.Property(x => x.EdadRegistradaEn).HasColumnType("date");
            e.Property(x => x.EstaturaCm).HasColumnType("numeric(5,1)");
            e.Property(x => x.PesoKg).HasColumnType("numeric(5,1)");
            e.Property(x => x.FactorActividad).HasColumnType("numeric(4,3)");   // ACT-09: 1,375 y 1,725 necesitan 3 decimales
            e.Property(x => x.Objetivo).HasMaxLength(10);
            e.Property(x => x.ActualizadoEn).HasColumnType("timestamptz");
            e.Property(x => x.MetaAguaMl);                                          // ACT-07.2: meta del médico (opcional)
            e.Property(x => x.FactorCalibracion).HasColumnType("numeric(4,3)").HasDefaultValue(1m);   // ACT-12 - 08.1
            e.HasOne<IdentityUser>().WithOne().HasForeignKey<PerfilUsuario>(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<PerfilAlergeno>(e =>
        {
            e.ToTable("PerfilesAlergenos");   // ACT-07.3: antes "PerfilAlergeno"
            e.HasKey(x => new { x.PerfilId, x.AlergenoId });
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Alergeno).WithMany().HasForeignKey(x => x.AlergenoId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<HistorialPeso>(e =>
        {
            e.ToTable("HistorialesPeso", t =>   // ACT-07.3: antes "HistorialPeso"
            {
                t.HasCheckConstraint("CK_HistorialPeso_PesoKg", @"""PesoKg"" BETWEEN 25 AND 300");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Fecha).HasColumnType("date");
            e.Property(x => x.PesoKg).HasColumnType("numeric(5,1)");
            e.HasIndex(x => new { x.PerfilId, x.Fecha }).IsUnique();
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Recomendacion>(e =>
        {
            e.ToTable("Recomendaciones", t =>
            {
                t.HasCheckConstraint("CK_Recomendaciones_Posicion", @"""Posicion"" BETWEEN 1 AND 5");
                t.HasCheckConstraint("CK_Recomendaciones_AlimentoOPlato", @"(""AlimentoId"" IS NULL) <> (""PlatoId"" IS NULL)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Fecha).HasColumnType("date");
            e.Property(x => x.Similitud).HasColumnType("numeric(5,4)");
            e.Property(x => x.Gramos).HasColumnType("numeric(7,1)");
            e.Property(x => x.Kcal).HasColumnType("numeric(7,1)");
            e.Property(x => x.Explicacion).HasColumnType("text");
            e.Property(x => x.CreadoEn).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.PerfilId, x.Fecha });
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TipoComida).WithMany().HasForeignKey(x => x.TipoComidaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Alimento).WithMany().HasForeignKey(x => x.AlimentoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Plato).WithMany().HasForeignKey(x => x.PlatoId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<RegistroComida>(e =>
        {
            e.ToTable("RegistrosComida", t =>
            {
                t.HasCheckConstraint("CK_RegistrosComida_Gramos", @"""Gramos"" > 0");
                t.HasCheckConstraint("CK_RegistrosComida_AlimentoOPlato", @"(""AlimentoId"" IS NULL) <> (""PlatoId"" IS NULL)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Fecha).HasColumnType("date");
            e.Property(x => x.Gramos).HasColumnType("numeric(7,1)");
            e.Property(x => x.Kcal).HasColumnType("numeric(7,1)");
            e.Property(x => x.ProteinaG).HasColumnType("numeric(7,1)");
            e.Property(x => x.CarbohidratosG).HasColumnType("numeric(7,1)");
            e.Property(x => x.GrasaG).HasColumnType("numeric(7,1)");
            e.Property(x => x.CreadoEn).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.PerfilId, x.Fecha });
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TipoComida).WithMany().HasForeignKey(x => x.TipoComidaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Alimento).WithMany().HasForeignKey(x => x.AlimentoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Plato).WithMany().HasForeignKey(x => x.PlatoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Recomendacion).WithMany().HasForeignKey(x => x.RecomendacionId).OnDelete(DeleteBehavior.SetNull);
        });

        // ------------------------------------------------------------------ ACT-07.2 · Registro de agua con foto

        mb.Entity<TipoRecipiente>(e =>
        {
            e.ToTable("TiposRecipiente", t =>
            {
                t.HasCheckConstraint("CK_TiposRecipiente_VolumenTipicoMl", @"""VolumenTipicoMl"" BETWEEN 50 AND 2000");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nombre).HasMaxLength(40);
            e.HasIndex(x => x.Nombre).IsUnique();
            e.HasData(
                new TipoRecipiente { Id = 1, Nombre = "Vaso", VolumenTipicoMl = 250 },
                new TipoRecipiente { Id = 2, Nombre = "Taza", VolumenTipicoMl = 240 },
                new TipoRecipiente { Id = 3, Nombre = "Botella pequeña", VolumenTipicoMl = 500 },
                new TipoRecipiente { Id = 4, Nombre = "Tomatodo", VolumenTipicoMl = 750 });
        });

        mb.Entity<RegistroAgua>(e =>
        {
            e.ToTable("RegistrosAgua", t =>
            {
                t.HasCheckConstraint("CK_RegistrosAgua_CantidadMl", @"""CantidadMl"" IS NULL OR ""CantidadMl"" BETWEEN 1 AND 2000");
                t.HasCheckConstraint("CK_RegistrosAgua_Origen", @"""Origen"" IN ('foto','manual')");
                t.HasCheckConstraint("CK_RegistrosAgua_Estado", @"""Estado"" IN ('por_confirmar','confirmado','rechazado')");
                // Lo confirmado siempre tiene cantidad
                t.HasCheckConstraint("CK_RegistrosAgua_ConfirmadoConCantidad", @"""Estado"" <> 'confirmado' OR ""CantidadMl"" IS NOT NULL");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.FechaHoraConsumo).HasColumnType("timestamptz");
            e.Property(x => x.Fecha).HasColumnType("date");
            e.Property(x => x.Origen).HasMaxLength(10);
            e.Property(x => x.Estado).HasMaxLength(15);
            e.Property(x => x.CreadoEn).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.PerfilId, x.Fecha });
            // Clave alterna (Id, PerfilId): la usa la FK compuesta de FotosAgua para que el perfil de la foto
            // sea SIEMPRE el del registro
            e.HasAlternateKey(x => new { x.Id, x.PerfilId }).HasName("AK_RegistrosAgua_Id_PerfilId");
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<FotoAgua>(e =>
        {
            e.ToTable("FotosAgua", t =>
            {
                t.HasCheckConstraint("CK_FotosAgua_HashSha256", @"octet_length(""HashSha256"") = 32");
                t.HasCheckConstraint("CK_FotosAgua_VolumenEstimadoMl", @"""VolumenEstimadoMl"" IS NULL OR ""VolumenEstimadoMl"" BETWEEN 0 AND 2000");
                t.HasCheckConstraint("CK_FotosAgua_NivelLlenadoPct", @"""NivelLlenadoPct"" IS NULL OR ""NivelLlenadoPct"" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_FotosAgua_Confianza", @"""Confianza"" IS NULL OR ""Confianza"" BETWEEN 0 AND 1");
                t.HasCheckConstraint("CK_FotosAgua_Dimensiones", @"""AnchoPx"" > 0 AND ""AltoPx"" > 0 AND ""TamanoBytes"" > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.HashSha256).HasColumnType("bytea");
            e.Property(x => x.FechaTomaExif).HasColumnType("timestamptz");
            e.Property(x => x.MarcaDispositivo).HasMaxLength(100);
            e.Property(x => x.ModeloDispositivo).HasMaxLength(100);
            e.Property(x => x.RecibidaEn).HasColumnType("timestamptz");
            e.Property(x => x.Confianza).HasColumnType("numeric(3,2)");
            e.Property(x => x.ModeloAnalisis).HasMaxLength(100);
            e.Property(x => x.AnalizadaEn).HasColumnType("timestamptz");
            e.Property(x => x.ClaveArchivo).HasMaxLength(300);

            // Una foto por registro
            e.HasIndex(x => x.RegistroAguaId).IsUnique();
            // La misma persona no sube dos veces el mismo archivo ni dos fotos tomadas en el mismo instante
            e.HasIndex(x => new { x.PerfilId, x.HashSha256 }).IsUnique().HasDatabaseName("UX_FotosAgua_Perfil_Hash");
            e.HasIndex(x => new { x.PerfilId, x.FechaTomaExif }).IsUnique().HasDatabaseName("UX_FotosAgua_Perfil_FechaExif");

            // FK compuesta → el PerfilId de la foto tiene que ser el del registro; borrar el registro borra la foto
            e.HasOne(x => x.Registro).WithOne(r => r.Foto)
                .HasForeignKey<FotoAgua>(x => new { x.RegistroAguaId, x.PerfilId })
                .HasPrincipalKey<RegistroAgua>(r => new { r.Id, r.PerfilId })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TipoRecipiente).WithMany().HasForeignKey(x => x.TipoRecipienteId).OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<RecordatorioAgua>(e =>
        {
            e.ToTable("RecordatoriosAgua", t =>
            {
                t.HasCheckConstraint("CK_RecordatoriosAgua_IntervaloMin", @"""IntervaloMin"" BETWEEN 30 AND 240");
                t.HasCheckConstraint("CK_RecordatoriosAgua_Horas", @"""HoraFin"" > ""HoraInicio""");
                // ACT-12 - 08.1: las comidas en orden
                t.HasCheckConstraint("CK_RecordatoriosAgua_HorasComida",
                    @"""HoraDesayuno"" < ""HoraAlmuerzo"" AND ""HoraAlmuerzo"" < ""HoraCena""");
            });
            e.HasKey(x => x.PerfilId);
            e.Property(x => x.HoraInicio).HasColumnType("time");
            e.Property(x => x.HoraFin).HasColumnType("time");
            // ACT-12 - 08.1: horas de las comidas (las tomas de agua antes de comer). El valor por defecto en la base
            // deja con horas válidas a las filas que ya existían.
            e.Property(x => x.HoraDesayuno).HasColumnType("time").HasDefaultValue(new TimeOnly(7, 0));
            e.Property(x => x.HoraAlmuerzo).HasColumnType("time").HasDefaultValue(new TimeOnly(12, 30));
            e.Property(x => x.HoraCena).HasColumnType("time").HasDefaultValue(new TimeOnly(19, 0));
            e.Property(x => x.ActualizadoEn).HasColumnType("timestamptz");
            e.HasOne(x => x.Perfil).WithOne().HasForeignKey<RecordatorioAgua>(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- ACT-09.2 · Condiciones de salud sin regla ----------

        mb.Entity<CondicionSalud>(e =>
        {
            e.ToTable("CondicionesSalud", t =>
            {
                t.HasCheckConstraint("CK_CondicionesSalud_Clave", @"""Clave"" ~ '^[a-z_]+$'");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Clave).HasMaxLength(30);
            e.Property(x => x.Nombre).HasMaxLength(60);
            e.Property(x => x.Descripcion).HasMaxLength(200);
            e.HasIndex(x => x.Clave).IsUnique();
            e.HasIndex(x => x.Nombre).IsUnique();
            e.HasData(
                new CondicionSalud
                {
                    Id = 1, Clave = "hipoglucemia", Nombre = "Hipoglucemia",
                    Descripcion = "Azúcar en la sangre por debajo de lo normal. Se registra; el menú no cambia.",
                },
                new CondicionSalud
                {
                    Id = 2, Clave = "hipotension", Nombre = "Hipotensión",
                    Descripcion = "Presión arterial baja. Se registra; el menú no cambia.",
                });
        });

        mb.Entity<PerfilCondicion>(e =>
        {
            e.ToTable("PerfilesCondiciones", t =>
            {
                // Sin indicación = NULL (no un texto vacío o solo con espacios)
                t.HasCheckConstraint("CK_PerfilesCondiciones_IndicacionMedica",
                    @"""IndicacionMedica"" IS NULL OR length(btrim(""IndicacionMedica"")) > 0");
            });
            e.HasKey(x => new { x.PerfilId, x.CondicionId });
            e.Property(x => x.IndicacionMedica).HasMaxLength(300);
            e.Property(x => x.RegistradaEn).HasColumnType("date");
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Condicion).WithMany().HasForeignKey(x => x.CondicionId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- ACT-12 - 08.1 · Calibración del gasto con el peso real ----------

        mb.Entity<CalibracionEnergia>(e =>
        {
            e.ToTable("CalibracionesEnergia", t =>
            {
                t.HasCheckConstraint("CK_CalibracionesEnergia_Motivo",
                    @"""Motivo"" IN ('ajustado','sin_cambio','en_limite','poca_adherencia','bajada_rapida')");
                t.HasCheckConstraint("CK_CalibracionesEnergia_Factor",
                    @"""Factor"" BETWEEN 0.5 AND 1.5 AND ""FactorAnterior"" BETWEEN 0.5 AND 1.5");
                t.HasCheckConstraint("CK_CalibracionesEnergia_Adherencia", @"""Adherencia"" BETWEEN 0 AND 1");
                t.HasCheckConstraint("CK_CalibracionesEnergia_Ventana", @"""Desde"" < ""Fecha""");
                t.HasCheckConstraint("CK_CalibracionesEnergia_PesosUsados", @"""PesosUsados"" >= 2");
                // Solo "ajustado" y "bajada_rapida" cambian el factor
                t.HasCheckConstraint("CK_CalibracionesEnergia_CambioFactor",
                    @"""Motivo"" IN ('ajustado','bajada_rapida') OR ""Factor"" = ""FactorAnterior""");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Fecha).HasColumnType("date");
            e.Property(x => x.Desde).HasColumnType("date");
            e.Property(x => x.Adherencia).HasColumnType("numeric(4,3)");
            e.Property(x => x.KcalConsumidasPromedio).HasColumnType("numeric(6,1)");
            e.Property(x => x.GastoEstimadoKcal).HasColumnType("numeric(6,1)");
            e.Property(x => x.GastoRealKcal).HasColumnType("numeric(6,1)");
            e.Property(x => x.CambioRealKg).HasColumnType("numeric(5,2)");
            e.Property(x => x.CambioPredichoKg).HasColumnType("numeric(5,2)");
            e.Property(x => x.CambioPredichoSinCalibrarKg).HasColumnType("numeric(5,2)");
            e.Property(x => x.FactorAnterior).HasColumnType("numeric(4,3)");
            e.Property(x => x.Factor).HasColumnType("numeric(4,3)");
            e.Property(x => x.Motivo).HasMaxLength(20);
            e.Property(x => x.Explicacion).HasMaxLength(400);
            e.Property(x => x.CreadoEn).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.PerfilId, x.Fecha }).IsUnique();   // una evaluación por día
            e.HasOne(x => x.Perfil).WithMany().HasForeignKey(x => x.PerfilId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- ACT-23 · Avisos y comunicados ----------

        mb.Entity<Aviso>(e =>
        {
            e.ToTable("Avisos", t =>
            {
                t.HasCheckConstraint("CK_Avisos_DiasMinimosUso", @"""DiasMinimosUso"" BETWEEN 0 AND 365");
                t.HasCheckConstraint("CK_Avisos_Fechas", @"""Desde"" IS NULL OR ""Hasta"" IS NULL OR ""Desde"" < ""Hasta""");
                t.HasCheckConstraint("CK_Avisos_Tipo", @"""Tipo"" IN ('normal', 'mantenimiento', 'fin')");   // ACT-23.1
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasMaxLength(15).HasDefaultValue(TiposAviso.Normal);   // ACT-23.1
            e.Property(x => x.Titulo).HasMaxLength(80);
            e.Property(x => x.Mensaje).HasMaxLength(1000);
            e.Property(x => x.BotonesJson).HasMaxLength(2000);
            e.Property(x => x.Correos).HasMaxLength(2600);   // ACT-23.1: hasta 20 correos de hasta 128 caracteres
            e.Property(x => x.Desde).HasColumnType("timestamptz");
            e.Property(x => x.Hasta).HasColumnType("timestamptz");
            e.Property(x => x.CreadoEn).HasColumnType("timestamptz");
            e.Property(x => x.ActualizadoEn).HasColumnType("timestamptz");
        });

        mb.Entity<AvisoRespuesta>(e =>
        {
            e.ToTable("AvisosRespuestas", t =>
            {
                t.HasCheckConstraint("CK_AvisosRespuestas_Boton", @"""Boton"" IS NULL OR ""Boton"" BETWEEN 0 AND 2");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Accion).HasMaxLength(10);
            e.Property(x => x.RespondidoEn).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.AvisoId, x.UsuarioId }).IsUnique();   // una respuesta por persona y aviso
            e.HasOne(x => x.Aviso).WithMany(a => a.Respuestas).HasForeignKey(x => x.AvisoId).OnDelete(DeleteBehavior.Cascade);
            // Si la persona elimina su cuenta, sus respuestas se borran con ella (LOPDP)
            e.HasOne<Microsoft.AspNetCore.Identity.IdentityUser>().WithMany().HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

-- ACT-07.3 · Prueba de la normalización en PostgreSQL REAL.
-- Ejecutar en una RAMA de Neon (o en la base principal al final), DESPUÉS de `dotnet ef database update` y de
-- datos/bd/migracion/3_normalizacion_datos.sql. No cambia ningún dato: cada intento se deshace solo.
-- Resultado esperado: la última consulta muestra 14 filas, todas con resultado = 'OK'.

CREATE TEMP TABLE resultado (n int, prueba text, esperado text, obtenido text);

-- Ejecuta un SQL y anota si la base lo aceptó o lo rechazó. Siempre lo deshace (el bloque con EXCEPTION es un
-- punto de guardado): así la prueba no deja cambios aunque algo se acepte por error.
CREATE OR REPLACE FUNCTION pg_temp.probar(n int, prueba text, esperado text, sql text) RETURNS void AS $$
BEGIN
  BEGIN
    EXECUTE sql;
    RAISE EXCEPTION '__aceptado__';
  EXCEPTION WHEN OTHERS THEN
    IF SQLERRM = '__aceptado__' THEN
      INSERT INTO resultado VALUES (n, prueba, esperado, 'aceptado');
    ELSE
      INSERT INTO resultado VALUES (n, prueba, esperado, 'rechazado: ' || SQLSTATE || ' ' || left(SQLERRM, 80));
    END IF;
  END;
END $$ LANGUAGE plpgsql;

-- Ayuda para las comprobaciones: 'aceptado' si la condición se cumple
CREATE OR REPLACE FUNCTION pg_temp.comprobar(n int, prueba text, cumple boolean, detalle text) RETURNS void AS $$
  INSERT INTO resultado VALUES (n, prueba, 'aceptado', CASE WHEN cumple THEN 'aceptado' ELSE detalle END);
$$ LANGUAGE sql;

DO $$
BEGIN
  -- 1 a 6: estructura y datos
  PERFORM pg_temp.comprobar(1, 'Ya no existen las tablas en singular',
    to_regclass('"AlimentoAlergeno"') IS NULL AND to_regclass('"AlimentoTipoComida"') IS NULL
    AND to_regclass('"PlatoTipoComida"') IS NULL AND to_regclass('"PerfilAlergeno"') IS NULL
    AND to_regclass('"HistorialPeso"') IS NULL, 'queda alguna tabla en singular');

  PERFORM pg_temp.comprobar(2, 'Existen las tablas en plural y las nuevas',
    (SELECT COUNT(*) FROM unnest(ARRAY['AlimentosAlergenos','AlimentosTiposComida','PlatosTiposComida','PerfilesAlergenos',
       'HistorialesPeso','FuentesDatos','CategoriasPlato','PlatosCategorias','Origenes','PlatosOrigenes']) t
     WHERE to_regclass('"' || t || '"') IS NOT NULL) = 10, 'falta alguna tabla');

  PERFORM pg_temp.comprobar(3, 'Sin columnas derivadas ni con varios valores',
    NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public'
      AND ((table_name = 'Alimentos' AND column_name IN ('CarbDisponibleG','CategoriaIG','CargaGlucemica100g','Fuente'))
        OR (table_name = 'Platos' AND column_name IN ('Categoria','PaisOrigen','EsEcuatoriana','IngredientesSinEquivalente','Tiempo')))),
    'queda alguna columna vieja');

  PERFORM pg_temp.comprobar(4, 'Todos los alimentos tienen fuente',
    NOT EXISTS (SELECT 1 FROM "Alimentos" WHERE "FuenteId" IS NULL), 'hay alimentos sin FuenteId: falta 3_normalizacion_datos.sql');

  PERFORM pg_temp.comprobar(5, 'Todos los platos tienen tipo y tiempo en minutos',
    NOT EXISTS (SELECT 1 FROM "Platos" p WHERE "TiempoMin" IS NULL
                OR NOT EXISTS (SELECT 1 FROM "PlatosCategorias" c WHERE c."PlatoId" = p."Id")),
    'hay platos sin tipo o sin tiempo: falta 3_normalizacion_datos.sql');

  PERFORM pg_temp.comprobar(6, '98 platos ecuatorianos (Ecuador entre sus orígenes)',
    (SELECT COUNT(DISTINCT po."PlatoId") FROM "PlatosOrigenes" po JOIN "Origenes" o ON o."Id" = po."OrigenId"
     WHERE o."Nombre" = 'Ecuador') = 98, 'no son 98');

  -- 7 a 14: restricciones (todas deben rechazar)
  PERFORM pg_temp.probar(7, 'El mismo origen dos veces en un plato', 'rechazado',
    'INSERT INTO "PlatosOrigenes" ("PlatoId","OrigenId","Orden") SELECT "PlatoId","OrigenId",9 FROM "PlatosOrigenes" LIMIT 1');
  PERFORM pg_temp.probar(8, 'Borrar un origen en uso', 'rechazado',
    'DELETE FROM "Origenes" WHERE "Nombre" = ''Ecuador''');
  PERFORM pg_temp.probar(9, 'Plato con tipo que no existe', 'rechazado',
    'INSERT INTO "PlatosCategorias" ("PlatoId","CategoriaId","Orden") VALUES (1, 9999, 2)');
  PERFORM pg_temp.probar(10, 'Dificultad fuera de la lista', 'rechazado',
    'UPDATE "Platos" SET "Dificultad" = ''Muy difícil'' WHERE "Id" = 1');
  PERFORM pg_temp.probar(11, 'Tiempo de 0 minutos', 'rechazado',
    'UPDATE "Platos" SET "TiempoMin" = 0 WHERE "Id" = 1');
  PERFORM pg_temp.probar(12, 'Estado de ingrediente fuera de la lista', 'rechazado',
    'UPDATE "PlatoIngredientes" SET "Estado" = ''raro'' WHERE "Id" = 1');
  PERFORM pg_temp.probar(13, 'Calidad de azúcar fuera de la lista', 'rechazado',
    'UPDATE "Alimentos" SET "CalidadAzucar" = ''excelente'' WHERE "Id" = 1');
  PERFORM pg_temp.probar(14, 'Alimento con una fuente que no existe', 'rechazado',
    'UPDATE "Alimentos" SET "FuenteId" = 9999 WHERE "Id" = 1');
END $$;

SELECT n, prueba, esperado, obtenido,
       CASE WHEN obtenido LIKE esperado || '%' THEN 'OK' ELSE 'FALLA' END AS resultado
FROM resultado ORDER BY n;

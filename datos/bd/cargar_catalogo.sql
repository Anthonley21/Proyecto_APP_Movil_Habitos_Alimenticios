-- ACT-07 · Carga repetible del catálogo con psql (alternativa al comando 'cargar-datos' de la API).
-- Hace lo mismo que CargadorCatalogo.cs: vacía el catálogo y lo vuelve a llenar en UNA transacción.
-- ACT-07.3: tablas en plural y catálogos nuevos (FuentesDatos, CategoriasPlato, Origenes, PlatosCategorias, PlatosOrigenes).
-- ATENCIÓN: TRUNCATE ... CASCADE borra también recomendaciones/registros de usuarios si existieran.
--   Para una base que YA tiene usuarios (Neon), NO uses este archivo: sigue datos/bd/migracion/LEEME.md.
-- Uso (desde esta carpeta, después de 'dotnet ef database update'):
--   psql "postgresql://USUARIO:CLAVE@HOST/nutriapp?sslmode=require" -v ON_ERROR_STOP=1 -f cargar_catalogo.sql

BEGIN;
TRUNCATE "GruposAlimento", "TiposComida", "Alergenos", "FuentesDatos", "CategoriasPlato", "Origenes", "Alimentos", "Porciones", "AlimentosAlergenos", "AlimentosTiposComida", "Platos", "PlatoIngredientes", "PlatosTiposComida", "PlatosCategorias", "PlatosOrigenes" RESTART IDENTITY CASCADE;

\copy "GruposAlimento" ("Codigo", "Nombre") FROM 'GruposAlimento.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "TiposComida" ("Id", "Nombre", "PorcentajeEnergia", "Orden") FROM 'TiposComida.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "Alergenos" ("Id", "Nombre") FROM 'Alergenos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "FuentesDatos" ("Id", "Nombre") FROM 'FuentesDatos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "CategoriasPlato" ("Id", "Nombre") FROM 'CategoriasPlato.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "Origenes" ("Id", "Nombre") FROM 'Origenes.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "Alimentos" ("Id", "Codigo", "Nombre", "NombreIngles", "GrupoCodigo", "UnidadBase", "KcalPor100g", "ProteinaG", "CarbohidratosG", "GrasaG", "FibraG", "AzucaresG", "SodioMg", "GrasaSaturadaG", "ColesterolMg", "CalcioMg", "HierroMg", "PotasioMg", "ZincMg", "VitaminaCMg", "VitaminaAUg", "FolatosUg", "VitaminaB12Ug", "IndiceGlucemico", "CalidadAzucar", "CalidadIG", "EsProductoDeMarca", "AptoMotor", "Revisar", "FuenteId", "NotaLimpieza", "ImagenUrl", "ImagenCredito", "ImagenFuenteUrl") FROM 'Alimentos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "Porciones" ("Id", "AlimentoId", "Descripcion", "Gramos", "EsPredeterminada", "Fuente") FROM 'Porciones.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "AlimentosAlergenos" ("AlimentoId", "AlergenoId") FROM 'AlimentosAlergenos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "AlimentosTiposComida" ("AlimentoId", "TipoComidaId") FROM 'AlimentosTiposComida.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "Platos" ("Id", "Nombre", "Subtipo", "NotaOrigen", "Clasificacion", "Raciones", "PorcionG", "KcalPorcion", "ProteinaGPorcion", "CarbohidratosGPorcion", "GrasaGPorcion", "FibraGPorcion", "AzucaresGPorcion", "SodioMgPorcion", "IndiceGlucemico", "CargaGlucemicaPorcion", "CalidadNutricional", "CoberturaIngredientes", "Revisar", "TiempoMin", "Dificultad", "Url", "ImagenUrl") FROM 'Platos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "PlatoIngredientes" ("Id", "PlatoId", "Orden", "Texto", "AlimentoId", "Gramos", "Estado") FROM 'PlatoIngredientes.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "PlatosTiposComida" ("PlatoId", "TipoComidaId") FROM 'PlatosTiposComida.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "PlatosCategorias" ("PlatoId", "CategoriaId", "Orden") FROM 'PlatosCategorias.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy "PlatosOrigenes" ("PlatoId", "OrigenId", "Orden") FROM 'PlatosOrigenes.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')

SELECT setval(pg_get_serial_sequence('"Porciones"', 'Id'), COALESCE((SELECT MAX("Id") FROM "Porciones"), 0) + 1, false);
COMMIT;

-- Conteos esperados (CSV de ACT-06, normalizados en ACT-07.3)
SELECT tabla, filas, esperado, CASE WHEN filas = esperado THEN 'OK' ELSE 'DIFERENTE' END AS estado FROM (
SELECT 'GruposAlimento' AS tabla, (SELECT COUNT(*) FROM "GruposAlimento") AS filas, 11 AS esperado
  UNION ALL SELECT 'TiposComida' AS tabla, (SELECT COUNT(*) FROM "TiposComida") AS filas, 4 AS esperado
  UNION ALL SELECT 'Alergenos' AS tabla, (SELECT COUNT(*) FROM "Alergenos") AS filas, 9 AS esperado
  UNION ALL SELECT 'FuentesDatos' AS tabla, (SELECT COUNT(*) FROM "FuentesDatos") AS filas, 9 AS esperado
  UNION ALL SELECT 'CategoriasPlato' AS tabla, (SELECT COUNT(*) FROM "CategoriasPlato") AS filas, 19 AS esperado
  UNION ALL SELECT 'Origenes' AS tabla, (SELECT COUNT(*) FROM "Origenes") AS filas, 44 AS esperado
  UNION ALL SELECT 'Alimentos' AS tabla, (SELECT COUNT(*) FROM "Alimentos") AS filas, 997 AS esperado
  UNION ALL SELECT 'Porciones' AS tabla, (SELECT COUNT(*) FROM "Porciones") AS filas, 997 AS esperado
  UNION ALL SELECT 'AlimentosAlergenos' AS tabla, (SELECT COUNT(*) FROM "AlimentosAlergenos") AS filas, 330 AS esperado
  UNION ALL SELECT 'AlimentosTiposComida' AS tabla, (SELECT COUNT(*) FROM "AlimentosTiposComida") AS filas, 1599 AS esperado
  UNION ALL SELECT 'Platos' AS tabla, (SELECT COUNT(*) FROM "Platos") AS filas, 471 AS esperado
  UNION ALL SELECT 'PlatoIngredientes' AS tabla, (SELECT COUNT(*) FROM "PlatoIngredientes") AS filas, 4925 AS esperado
  UNION ALL SELECT 'PlatosTiposComida' AS tabla, (SELECT COUNT(*) FROM "PlatosTiposComida") AS filas, 733 AS esperado
  UNION ALL SELECT 'PlatosCategorias' AS tabla, (SELECT COUNT(*) FROM "PlatosCategorias") AS filas, 478 AS esperado
  UNION ALL SELECT 'PlatosOrigenes' AS tabla, (SELECT COUNT(*) FROM "PlatosOrigenes") AS filas, 341 AS esperado
) c;

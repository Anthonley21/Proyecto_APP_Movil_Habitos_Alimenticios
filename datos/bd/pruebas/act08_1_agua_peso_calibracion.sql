-- ACT-12 - 08.1 · Prueba de las restricciones nuevas (agua, peso y calibración) en PostgreSQL REAL.
-- Ejecutar SOLO en una RAMA de Neon (no en la base principal), después de `dotnet ef database update` en esa rama.
-- Crea un usuario de prueba, intenta datos válidos e inválidos, y al final borra todo lo que creó.
-- Resultado esperado: la última consulta muestra 14 filas, todas con resultado = 'OK'.

-- Por si una ejecución anterior quedó a medias
DELETE FROM "AspNetUsers" WHERE "Id" = 'prueba-calibracion-1';

CREATE TEMP TABLE resultado (n int, prueba text, esperado text, obtenido text);

-- Datos base: 1 usuario de prueba con su perfil (sin indicar FactorCalibracion: debe quedar en 1)
INSERT INTO "AspNetUsers" ("Id", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
VALUES ('prueba-calibracion-1', false, false, false, false, 0);

INSERT INTO "PerfilesUsuario" ("UsuarioId", "Sexo", "Edad", "EdadRegistradaEn", "EstaturaCm", "PesoKg", "FactorActividad",
                               "Objetivo", "TieneDiabetes", "TieneHipertension", "ActualizadoEn")
VALUES ('prueba-calibracion-1', 'F', 30, CURRENT_DATE, 160, 70, 1.375, 'bajar', false, false, now());

-- Función de ayuda: ejecuta un SQL y anota si pasó o lo rechazó la base
CREATE OR REPLACE FUNCTION pg_temp.probar(n int, prueba text, esperado text, sql text) RETURNS void AS $$
BEGIN
  BEGIN
    EXECUTE sql;
    INSERT INTO resultado VALUES (n, prueba, esperado, 'aceptado');
  EXCEPTION WHEN OTHERS THEN
    INSERT INTO resultado VALUES (n, prueba, esperado, 'rechazado: ' || SQLSTATE || ' ' || left(SQLERRM, 80));
  END;
END $$ LANGUAGE plpgsql;

CREATE TEMP TABLE ids AS
SELECT (SELECT "Id" FROM "PerfilesUsuario" WHERE "UsuarioId" = 'prueba-calibracion-1') AS perfil1;

-- Una calibración válida (para reutilizar en varias pruebas): columnas y valores
CREATE OR REPLACE FUNCTION pg_temp.calibracion(p int, fecha text, desde text, pesos int, adherencia text,
    anterior text, factor text, motivo text) RETURNS text AS $$
  SELECT format(
    'INSERT INTO "CalibracionesEnergia" ("PerfilId","Fecha","Desde","PesosUsados","Adherencia","KcalConsumidasPromedio",
       "GastoEstimadoKcal","GastoRealKcal","CambioRealKg","CambioPredichoKg","CambioPredichoSinCalibrarKg",
       "FactorAnterior","Factor","Motivo","Explicacion","CreadoEn")
     VALUES (%s, DATE %L, DATE %L, %s, %s, 1450, 1895, 1559.3, -0.10, -0.40, -0.40, %s, %s, %L, ''Prueba'', now())',
    p, fecha, desde, pesos, adherencia, anterior, factor, motivo);
$$ LANGUAGE sql;

-- 1. Perfil sin indicar el factor: queda en 1 (perfiles que ya existían también)
INSERT INTO resultado
SELECT 1, 'Perfil nuevo: FactorCalibracion = 1', 'aceptado',
       CASE WHEN "FactorCalibracion" = 1 THEN 'aceptado' ELSE 'quedó en ' || "FactorCalibracion" END
FROM "PerfilesUsuario" WHERE "UsuarioId" = 'prueba-calibracion-1';

DO $$
DECLARE p1 int := (SELECT perfil1 FROM ids);
BEGIN
  PERFORM pg_temp.probar(2, 'Factor 0,95', 'aceptado', format(
    'UPDATE "PerfilesUsuario" SET "FactorCalibracion" = 0.95 WHERE "Id" = %s', p1));
  PERFORM pg_temp.probar(3, 'Factor 1,6 (fuera de 0,5 a 1,5)', 'rechazado', format(
    'UPDATE "PerfilesUsuario" SET "FactorCalibracion" = 1.6 WHERE "Id" = %s', p1));

  -- Recordatorio sin horas de comida: deben quedar 07:00, 12:30 y 19:00
  PERFORM pg_temp.probar(5, 'Comidas desordenadas (almuerzo antes del desayuno)', 'rechazado', format(
    'INSERT INTO "RecordatoriosAgua" ("PerfilId","Activo","HoraInicio","HoraFin","IntervaloMin","ActualizadoEn",
       "HoraDesayuno","HoraAlmuerzo","HoraCena")
     VALUES (%s, true, ''08:00'', ''20:00'', 120, now(), ''12:00'', ''11:00'', ''19:00'')', p1));
  EXECUTE format(
    'INSERT INTO "RecordatoriosAgua" ("PerfilId","Activo","HoraInicio","HoraFin","IntervaloMin","ActualizadoEn")
     VALUES (%s, true, ''08:00'', ''20:00'', 120, now())', p1);

  PERFORM pg_temp.probar(6, 'Calibración ajustada 1 → 0,95', 'aceptado',
    pg_temp.calibracion(p1, '2026-11-15', '2026-11-08', 3, '1', '1', '0.95', 'ajustado'));
  PERFORM pg_temp.probar(7, 'Segunda evaluación el mismo día', 'rechazado',
    pg_temp.calibracion(p1, '2026-11-15', '2026-11-08', 3, '1', '0.95', '0.95', 'sin_cambio'));
  PERFORM pg_temp.probar(8, 'Motivo inventado', 'rechazado',
    pg_temp.calibracion(p1, '2026-11-22', '2026-11-08', 4, '1', '0.95', '0.95', 'porque_si'));
  PERFORM pg_temp.probar(9, '"sin_cambio" que cambia el factor', 'rechazado',
    pg_temp.calibracion(p1, '2026-11-22', '2026-11-08', 4, '1', '0.95', '0.90', 'sin_cambio'));
  PERFORM pg_temp.probar(10, 'Poca adherencia (sin gasto real ni kcal)', 'aceptado', format(
    'INSERT INTO "CalibracionesEnergia" ("PerfilId","Fecha","Desde","PesosUsados","Adherencia","GastoEstimadoKcal",
       "CambioRealKg","CambioPredichoKg","CambioPredichoSinCalibrarKg","FactorAnterior","Factor","Motivo","Explicacion","CreadoEn")
     VALUES (%s, DATE ''2026-11-22'', DATE ''2026-11-08'', 4, 0.5, 1895, -0.2, -0.6, -0.8, 0.95, 0.95, ''poca_adherencia'', ''Prueba'', now())', p1));
  PERFORM pg_temp.probar(11, 'Ventana al revés (Desde = Fecha)', 'rechazado',
    pg_temp.calibracion(p1, '2026-11-29', '2026-11-29', 3, '1', '0.95', '0.95', 'sin_cambio'));
  PERFORM pg_temp.probar(12, 'Adherencia 1,2', 'rechazado',
    pg_temp.calibracion(p1, '2026-11-29', '2026-11-15', 3, '1.2', '0.95', '0.95', 'sin_cambio'));
  PERFORM pg_temp.probar(13, 'Solo 1 peso', 'rechazado',
    pg_temp.calibracion(p1, '2026-11-29', '2026-11-15', 1, '1', '0.95', '0.95', 'sin_cambio'));
END $$;

INSERT INTO resultado
SELECT 4, 'Recordatorio sin horas de comida: 07:00, 12:30, 19:00', 'aceptado',
       CASE WHEN ("HoraDesayuno", "HoraAlmuerzo", "HoraCena") = (TIME '07:00', TIME '12:30', TIME '19:00')
            THEN 'aceptado' ELSE 'quedó en ' || "HoraDesayuno" || ' ' || "HoraAlmuerzo" || ' ' || "HoraCena" END
FROM "RecordatoriosAgua" WHERE "PerfilId" = (SELECT perfil1 FROM ids);

-- 14. Borrar la cuenta borra el perfil y sus calibraciones (cascada)
DELETE FROM "AspNetUsers" WHERE "Id" = 'prueba-calibracion-1';
INSERT INTO resultado
SELECT 14, 'Borrar la cuenta borra sus calibraciones', 'aceptado',
       CASE WHEN count(*) = 0 THEN 'aceptado' ELSE 'quedaron ' || count(*) END
FROM "CalibracionesEnergia" WHERE "PerfilId" = (SELECT perfil1 FROM ids);

SELECT n, prueba, esperado, obtenido,
       CASE WHEN obtenido LIKE esperado || '%' THEN 'OK' ELSE 'FALLA' END AS resultado
FROM resultado ORDER BY n;

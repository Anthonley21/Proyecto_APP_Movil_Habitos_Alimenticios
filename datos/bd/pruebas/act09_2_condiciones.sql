-- ACT-09.2 · Prueba de las restricciones de las condiciones de salud sin regla en PostgreSQL REAL.
-- Ejecutar SOLO en una RAMA de Neon (no en la base principal), después de `dotnet ef database update` en esa rama.
-- Crea un usuario de prueba, intenta datos válidos e inválidos, y al final borra todo lo que creó.
-- Resultado esperado: la última consulta muestra 9 filas, todas con resultado = 'OK'.

-- Por si una ejecución anterior quedó a medias
DELETE FROM "AspNetUsers" WHERE "Id" = 'prueba-condicion-1';

CREATE TEMP TABLE resultado (n int, prueba text, esperado text, obtenido text);

-- Datos base: 1 usuario de prueba con su perfil
INSERT INTO "AspNetUsers" ("Id", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
VALUES ('prueba-condicion-1', false, false, false, false, 0);

INSERT INTO "PerfilesUsuario" ("UsuarioId", "Sexo", "Edad", "EdadRegistradaEn", "EstaturaCm", "PesoKg", "FactorActividad",
                               "Objetivo", "TieneDiabetes", "TieneHipertension", "ActualizadoEn")
VALUES ('prueba-condicion-1', 'F', 30, CURRENT_DATE, 160, 70, 1.375, 'bajar', false, false, now());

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
SELECT (SELECT "Id" FROM "PerfilesUsuario" WHERE "UsuarioId" = 'prueba-condicion-1') AS perfil1;

DO $$
DECLARE p1 int := (SELECT perfil1 FROM ids);
BEGIN
  PERFORM pg_temp.probar(2, 'Hipoglucemia con indicación del médico', 'aceptado', format(
    'INSERT INTO "PerfilesCondiciones" ("PerfilId","CondicionId","IndicacionMedica","RegistradaEn")
     VALUES (%s,1,''Comer cada 3 horas'',CURRENT_DATE)', p1));
  PERFORM pg_temp.probar(3, 'Hipotensión sin indicación (NULL)', 'aceptado', format(
    'INSERT INTO "PerfilesCondiciones" ("PerfilId","CondicionId","IndicacionMedica","RegistradaEn")
     VALUES (%s,2,NULL,CURRENT_DATE)', p1));
  PERFORM pg_temp.probar(4, 'La misma condición dos veces', 'rechazado', format(
    'INSERT INTO "PerfilesCondiciones" ("PerfilId","CondicionId","IndicacionMedica","RegistradaEn")
     VALUES (%s,1,NULL,CURRENT_DATE)', p1));
  PERFORM pg_temp.probar(5, 'Condición que no existe', 'rechazado', format(
    'INSERT INTO "PerfilesCondiciones" ("PerfilId","CondicionId","IndicacionMedica","RegistradaEn")
     VALUES (%s,99,NULL,CURRENT_DATE)', p1));
  PERFORM pg_temp.probar(6, 'Indicación solo con espacios', 'rechazado', format(
    'UPDATE "PerfilesCondiciones" SET "IndicacionMedica" = ''   '' WHERE "PerfilId" = %s AND "CondicionId" = 2', p1));
  PERFORM pg_temp.probar(7, 'Indicación de 301 caracteres', 'rechazado', format(
    'UPDATE "PerfilesCondiciones" SET "IndicacionMedica" = repeat(''x'', 301) WHERE "PerfilId" = %s AND "CondicionId" = 2', p1));
  PERFORM pg_temp.probar(8, 'Borrar del catálogo una condición en uso', 'rechazado',
    'DELETE FROM "CondicionesSalud" WHERE "Id" = 1');
END $$;

-- 1. Las 2 condiciones cargadas por la migración
INSERT INTO resultado
SELECT 1, 'Catálogo: hipoglucemia e hipotensión', 'aceptado',
       CASE WHEN (SELECT string_agg("Clave", ',' ORDER BY "Id") FROM "CondicionesSalud") = 'hipoglucemia,hipotension'
            THEN 'aceptado' ELSE 'catálogo distinto' END;

-- 9. Borrar la cuenta borra sus condiciones (cascada usuario → perfil → condiciones)
DELETE FROM "AspNetUsers" WHERE "Id" = 'prueba-condicion-1';
INSERT INTO resultado
SELECT 9, 'Borrar la cuenta borra sus condiciones', 'aceptado',
       CASE WHEN NOT EXISTS (SELECT 1 FROM "PerfilesCondiciones" WHERE "PerfilId" = (SELECT perfil1 FROM ids))
            THEN 'aceptado' ELSE 'quedaron condiciones' END;

SELECT n, prueba, esperado, obtenido,
       CASE WHEN obtenido LIKE esperado || '%' THEN 'OK' ELSE 'FALLA' END AS resultado
FROM resultado ORDER BY n;

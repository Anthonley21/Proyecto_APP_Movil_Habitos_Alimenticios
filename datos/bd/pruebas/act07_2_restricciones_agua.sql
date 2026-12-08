-- ACT-07.2 · Prueba de las restricciones del registro de agua en PostgreSQL REAL.
-- Ejecutar SOLO en una RAMA de Neon (no en la base principal), después de `dotnet ef database update` en esa rama.
-- Crea un usuario de prueba, intenta datos válidos e inválidos, y al final borra todo lo que creó.
-- Resultado esperado: la última consulta muestra 12 filas, todas con resultado = 'OK'.

-- Por si una ejecución anterior quedó a medias
DELETE FROM "AspNetUsers" WHERE "Id" IN ('prueba-agua-1', 'prueba-agua-2');

CREATE TEMP TABLE resultado (n int, prueba text, esperado text, obtenido text);

-- Datos base: 2 usuarios de prueba con su perfil
INSERT INTO "AspNetUsers" ("Id", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
VALUES ('prueba-agua-1', false, false, false, false, 0), ('prueba-agua-2', false, false, false, false, 0);

INSERT INTO "PerfilesUsuario" ("UsuarioId", "Sexo", "Edad", "EdadRegistradaEn", "EstaturaCm", "PesoKg", "FactorActividad",
                               "Objetivo", "TieneDiabetes", "TieneHipertension", "ActualizadoEn")
VALUES ('prueba-agua-1', 'F', 30, CURRENT_DATE, 160, 70, 1.375, 'bajar', false, false, now()),
       ('prueba-agua-2', 'M', 25, CURRENT_DATE, 175, 70, 1.55, 'mantener', false, false, now());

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

-- Atajos a los ids de prueba
CREATE TEMP TABLE ids AS
SELECT (SELECT "Id" FROM "PerfilesUsuario" WHERE "UsuarioId" = 'prueba-agua-1') AS perfil1,
       (SELECT "Id" FROM "PerfilesUsuario" WHERE "UsuarioId" = 'prueba-agua-2') AS perfil2;

DO $$
DECLARE p1 int := (SELECT perfil1 FROM ids); p2 int := (SELECT perfil2 FROM ids);
        r1 int; r2 int; r3 int; r4 int;
        h text := 'decode(repeat(''ab'', 32), ''hex'')';           -- un hash de 32 bytes
        h2 text := 'decode(repeat(''cd'', 32), ''hex'')';
BEGIN
  -- Registros de agua válidos
  INSERT INTO "RegistrosAgua" ("PerfilId", "FechaHoraConsumo", "Fecha", "CantidadMl", "Origen", "Estado", "CreadoEn")
  VALUES (p1, now(), CURRENT_DATE, 250, 'foto', 'confirmado', now()) RETURNING "Id" INTO r1;
  INSERT INTO "RegistrosAgua" ("PerfilId", "FechaHoraConsumo", "Fecha", "CantidadMl", "Origen", "Estado", "CreadoEn")
  VALUES (p1, now(), CURRENT_DATE, NULL, 'foto', 'por_confirmar', now()) RETURNING "Id" INTO r2;
  INSERT INTO "RegistrosAgua" ("PerfilId", "FechaHoraConsumo", "Fecha", "CantidadMl", "Origen", "Estado", "CreadoEn")
  VALUES (p1, now(), CURRENT_DATE, NULL, 'foto', 'por_confirmar', now()) RETURNING "Id" INTO r3;
  INSERT INTO "RegistrosAgua" ("PerfilId", "FechaHoraConsumo", "Fecha", "CantidadMl", "Origen", "Estado", "CreadoEn")
  VALUES (p2, now(), CURRENT_DATE, NULL, 'foto', 'por_confirmar', now()) RETURNING "Id" INTO r4;

  PERFORM pg_temp.probar(1, 'Foto válida', 'aceptado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,%s,123,''2026-12-02 10:00:00-05'',3000,4000,2500000,now())', r1, p1, h));
  PERFORM pg_temp.probar(2, 'Mismo archivo (hash) de la misma persona', 'rechazado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,%s,123,''2026-12-02 11:00:00-05'',3000,4000,2500000,now())', r2, p1, h));
  PERFORM pg_temp.probar(3, 'Misma fecha EXIF de la misma persona', 'rechazado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,%s,456,''2026-12-02 10:00:00-05'',3000,4000,2500000,now())', r2, p1, h2));
  PERFORM pg_temp.probar(4, 'Mismo hash, OTRA persona', 'aceptado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,%s,123,''2026-12-02 10:00:00-05'',3000,4000,2500000,now())', r4, p2, h));
  PERFORM pg_temp.probar(5, 'Foto con perfil distinto al de su registro', 'rechazado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,%s,789,''2026-12-02 12:00:00-05'',3000,4000,2500000,now())', r3, p2, h2));
  PERFORM pg_temp.probar(6, 'Segunda foto para el mismo registro', 'rechazado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,%s,789,''2026-12-02 13:00:00-05'',3000,4000,2500000,now())', r1, p1, h2));
  PERFORM pg_temp.probar(7, 'Hash que no tiene 32 bytes', 'rechazado', format(
    'INSERT INTO "FotosAgua" ("RegistroAguaId","PerfilId","HashSha256","HashPerceptual","FechaTomaExif","AnchoPx","AltoPx","TamanoBytes","RecibidaEn")
     VALUES (%s,%s,decode(''abcd'',''hex''),789,''2026-12-02 14:00:00-05'',3000,4000,2500000,now())', r3, p1));
  PERFORM pg_temp.probar(8, 'Cantidad de 2500 ml', 'rechazado', format(
    'INSERT INTO "RegistrosAgua" ("PerfilId","FechaHoraConsumo","Fecha","CantidadMl","Origen","Estado","CreadoEn")
     VALUES (%s,now(),CURRENT_DATE,2500,''manual'',''confirmado'',now())', p1));
  PERFORM pg_temp.probar(9, 'Confirmado sin cantidad', 'rechazado', format(
    'INSERT INTO "RegistrosAgua" ("PerfilId","FechaHoraConsumo","Fecha","CantidadMl","Origen","Estado","CreadoEn")
     VALUES (%s,now(),CURRENT_DATE,NULL,''manual'',''confirmado'',now())', p1));
  PERFORM pg_temp.probar(10, 'Estado que no existe', 'rechazado', format(
    'INSERT INTO "RegistrosAgua" ("PerfilId","FechaHoraConsumo","Fecha","CantidadMl","Origen","Estado","CreadoEn")
     VALUES (%s,now(),CURRENT_DATE,250,''manual'',''aprobado'',now())', p1));
  PERFORM pg_temp.probar(11, 'Recordatorio con hora fin antes de inicio', 'rechazado', format(
    'INSERT INTO "RecordatoriosAgua" ("PerfilId","Activo","HoraInicio","HoraFin","IntervaloMin","ActualizadoEn")
     VALUES (%s,true,''20:00'',''08:00'',120,now())', p1));
END $$;

-- 12. Los 4 recipientes cargados por la migración
INSERT INTO resultado
SELECT 12, '4 recipientes cargados', 'aceptado',
       CASE WHEN (SELECT COUNT(*) FROM "TiposRecipiente") = 4 THEN 'aceptado' ELSE 'faltan recipientes' END;

-- Limpieza: borrar los usuarios de prueba borra en cascada perfiles, registros y fotos
DELETE FROM "AspNetUsers" WHERE "Id" IN ('prueba-agua-1', 'prueba-agua-2');

SELECT n, prueba, esperado, obtenido,
       CASE WHEN obtenido LIKE esperado || '%' THEN 'OK' ELSE 'FALLA' END AS resultado
FROM resultado ORDER BY n;

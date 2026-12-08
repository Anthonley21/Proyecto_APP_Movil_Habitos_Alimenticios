# Paso único en la base de Neon (al final)

La base de Neon ya tiene el catálogo de ACT-06 y datos de usuarios. Para no perderlos, los cambios se aplican en
este orden, **una sola vez**:

| # | Qué | Cómo | Por qué en este orden |
|---|---|---|---|
| 0 | Respaldo | Neon → Branches → crear `respaldo-antes-de-cambios` desde la rama principal | Si algo falla, se restaura desde ahí |
| 1 | `1_act06_2_corregir_ceros.sql` | SQL Editor de Neon, base `nutriapp` | Usa columnas que la normalización quita (`CarbDisponibleG`, `CategoriaIG`, `CargaGlucemica100g`): va **antes** de las migraciones |
| 2 | Migraciones | `dotnet ef database update --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api` | Aplica en orden `RegistroAgua` (ACT-07.2), `CondicionesSalud` (ACT-09.2) y `Normalizacion` (ACT-07.3) |
| 3 | `3_normalizacion_datos.sql` | SQL Editor de Neon, base `nutriapp` | Llena las tablas y columnas nuevas de la normalización. La última consulta debe decir **OK** en todo |
| 4 | Prueba | `datos/bd/pruebas/act07_3_normalizacion.sql` (y, si quieres, las de 07.2 y 09.2) | Debe dar 14 OK. No cambia datos |
| 5 | API | `secrets.json` con la cadena de la base principal, reiniciar la API, probar en Swagger | La API lee el catálogo una vez al arrancar |

Los pasos 1 y 3 no borran nada: solo actualizan el catálogo por Id. Los perfiles, registros, recomendaciones y
pesos de los usuarios se conservan; las tablas que cambian de nombre conservan sus filas.

Para una base **nueva y vacía** no hace falta nada de esto: `dotnet ef database update` y después
`dotnet run --project src/NutriApp.Api -- cargar-datos "$PWD\datos\bd"` (o `datos/bd/cargar_catalogo.sql`) con los CSV ya
normalizados.

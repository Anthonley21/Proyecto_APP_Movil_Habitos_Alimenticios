# Paso único en la base de Neon (al final)

La base de Neon ya tiene el catálogo de ACT-06 y datos de usuarios. Para no perderlos, los cambios se aplican en
este orden, **una sola vez**:

| # | Qué | Cómo | Por qué en este orden |
|---|---|---|---|
| 0 | Respaldo | Neon → Branches → crear `respaldo-antes-de-cambios` desde la rama principal | Si algo falla, se restaura desde ahí |
| 1 | `1_act06_2_corregir_ceros.sql` | SQL Editor de Neon, base `nutriapp` | Usa columnas que la normalización quita (`CarbDisponibleG`, `CategoriaIG`, `CargaGlucemica100g`): va **antes** de las migraciones |
| 2 | Migraciones | `dotnet ef database update --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api` | Aplica `CorreccionesRevision`: una sola migración con los cambios de ACT-07.2 (agua), ACT-09.2 (condiciones), ACT-07.3 (normalización) y ACT-12 - 08.1 (peso y calibración) |
| 3 | `3_normalizacion_datos.sql` | SQL Editor de Neon, base `nutriapp` | Llena las tablas y columnas nuevas de la normalización. La última consulta debe decir **OK** en todo |
| 4 | Prueba | `datos/bd/pruebas/act07_3_normalizacion.sql` (14 OK), `act08_1_agua_peso_calibracion.sql` (14 OK) y, si quieres, las de 07.2 (12 OK) y 09.2 (9 OK) | No cambian datos (cada una borra lo que crea) |
| 5 | API | `secrets.json` con la cadena de la base principal, reiniciar la API, probar en Swagger | La API lee el catálogo una vez al arrancar |

Los pasos 1 y 3 no borran nada: solo actualizan el catálogo por Id. Los perfiles, registros, recomendaciones y
pesos de los usuarios se conservan; las tablas que cambian de nombre conservan sus filas. La migración de ACT-12 - 08.1
no necesita script de datos: los perfiles que ya existían quedan con `FactorCalibracion` = 1 (sin ajuste) y sus
recordatorios de agua con las horas de comida 07:00, 12:30 y 19:00.

Para una base **nueva y vacía** no hace falta nada de esto: `dotnet ef database update` y después
`dotnet run --project src/NutriApp.Api -- cargar-datos "$PWD\datos\bd"` (o `datos/bd/cargar_catalogo.sql`) con los CSV ya
normalizados.

## ACT-16 · Campo de foto de los alimentos (después de lo anterior)

| # | Qué | Cómo |
|---|---|---|
| 1 | Respaldo | Neon → Branches → crear `respaldo-imagenes` desde la rama principal |
| 2 | Migración `ImagenesAlimentos` | `dotnet ef database update --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api`. Agrega 3 columnas vacías a `Alimentos` (`ImagenUrl`, `ImagenCredito`, `ImagenFuenteUrl`) y 2 reglas CHECK |
| 3 | API | Reiniciar la API: lee el catálogo una vez al arrancar |

No borra ni cambia datos: las columnas quedan vacías y la app sigue mostrando el ícono del grupo. Las fotos se cargan en una
entrega posterior.

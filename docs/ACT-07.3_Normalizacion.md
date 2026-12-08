# ACT-07.3 · Normalización de la base de datos

**Origen:** revisión de las actividades anteriores. Se pidió revisar que la base esté normalizada (había tablas en
singular, como `PlatoTipoComida`) y corregirla. Se hace al final, junto con los demás cambios de la base, para tocar
Neon una sola vez.

**Resultado:** las tablas quedan en plural y la base en 3FN. Se conservan, a propósito y documentadas, algunas copias
de datos que forman parte del historial. **El motor recomienda exactamente lo mismo:** se comparó el catálogo antes
y después, alimento por alimento y plato por plato. Solo cambian 5 textos de origen que se unificaron.

## 1. Tablas en plural

Convención: las tablas van en plural y las clases de C# en singular (`Plato` → `Platos`).

| Antes | Ahora |
|---|---|
| AlimentoAlergeno | AlimentosAlergenos |
| AlimentoTipoComida | AlimentosTiposComida |
| PlatoTipoComida | PlatosTiposComida |
| PerfilAlergeno | PerfilesAlergenos |
| HistorialPeso | HistorialesPeso |

También cambian a plural las propiedades del `DbContext` (`db.PerfilesAlergenos`, `db.HistorialesPeso`, …) y los CSV
de `datos/bd`, porque cada CSV se llama igual que su tabla. La migración **renombra** las tablas: no se pierden filas.

## 2. Primera forma normal (un valor por campo)

| Antes (en `Platos`) | Problema | Ahora |
|---|---|---|
| `Categoria` = "Desayuno/Plato Principal - Huevos" | Dos datos en uno (tipo y subtipo) y a veces varios tipos | Tabla `CategoriasPlato` (19 tipos) + `PlatosCategorias` (plato ↔ tipo, con orden) + columna `Subtipo` ("Huevos") |
| `PaisOrigen` = "Italia/Ecuador (adaptación)" | Varios países y una nota en un campo | Tabla `Origenes` (44) + `PlatosOrigenes` (plato ↔ origen, con orden) + columna `NotaOrigen` ("adaptación") |
| `Tiempo` = "02:30" | Texto que en realidad es un número | `TiempoMin` = 150 |

"Desconocido" ya no es un origen: es un plato sin filas en `PlatosOrigenes`. Al unificar se juntaron nombres
repetidos con distinta forma: "Oriente Medio" y "Medio Oriente"; "Países de la ex-URSS" y "Ex-Unión Soviética";
"Asiático" pasa a "Asia". En los tipos, "Preparación Básica" pasa a "Preparación Base".

`Subtipo` ("Arroz y Pollo") se deja como **una etiqueta descriptiva**: no se consulta por partes y no se repite como
dato de otra tabla.

## 3. Tercera forma normal (sin datos que dependen de otros datos)

| Columna quitada | Depende de | Cómo se obtiene ahora |
|---|---|---|
| `Alimentos.CarbDisponibleG` | carbohidratos y fibra | `Glucemia.CarbDisponible`: máx(carbohidratos − fibra, 0) |
| `Alimentos.CategoriaIG` | IG y carbohidratos disponibles | `Glucemia.CategoriaIG`: < 5 g "no aplica"; sin IG "sin dato"; ≤ 55 bajo; 56–69 medio; ≥ 70 alto |
| `Alimentos.CargaGlucemica100g` | IG y carbohidratos disponibles | `Glucemia.CargaGlucemica`: IG × carbohidratos disponibles / 100 |
| `Platos.EsEcuatoriana` | los orígenes | El plato es ecuatoriano si "Ecuador" está entre sus orígenes |
| `Platos.IngredientesSinEquivalente` | `PlatoIngredientes` | Los ingredientes del plato sin alimento equivalente |

Se comprobó que la fórmula de la categoría de IG reproduce los 997 valores que tenía el CSV (345 no aplica, 341 sin
dato, 194 bajo, 73 medio, 44 alto). También se comprobó que los 98 platos ecuatorianos siguen siendo los mismos: las
11 filas que parecían inconsistentes eran adaptaciones con "Ecuador" entre sus orígenes.

La carga glucémica antigua tenía 345 valores estimados en alimentos sin IG, la mayoría con un IG supuesto de 50. Ahora sin IG no
hay carga (null). Nada del motor la usaba.

## 4. Catálogos

| Antes | Ahora |
|---|---|
| `Alimentos.Fuente`: el mismo texto repetido en 997 filas | Tabla `FuentesDatos` (9) + `Alimentos.FuenteId` |
| `CalidadAzucar`, `CalidadIG` (Alimentos); `Clasificacion`, `CalidadNutricional`, `Dificultad` (Platos); `Estado` (PlatoIngredientes) | Restricciones CHECK con la lista cerrada de valores |

`FuenteId` es nula en la base porque, en una base que ya existe, la migración agrega la columna vacía y
`3_normalizacion_datos.sql` la llena. La prueba SQL comprueba que no quede ningún alimento sin fuente.

## 5. Lo que se queda como está (a propósito)

- **Copias de kcal y macronutrientes en `RegistrosComida` y `Recomendaciones`.** Son historial: lo que la persona
  comió o se le recomendó ese día no debe cambiar si mañana se corrige el catálogo.
- **Nutrientes por porción de `Platos`** (kcal, macros, IG, carga glucémica). Se calcularon desde los ingredientes,
  pero no se pueden recalcular exactos: hay ingredientes sin cantidad (`CoberturaIngredientes`). Son valores
  calculados que se guardan.
- **`Porciones.Fuente`.** Cada fila cita una medida distinta ("USDA … (1.0 cup)"): no es un catálogo.
- **`PerfilesUsuario.Edad` + `EdadRegistradaEn`** (ACT-09.1).

## Totales del modelo

| | Antes (ACT-09.2) | Ahora |
|---|---|---|
| Tablas propias | 21 | **26** |
| Claves foráneas | 29 | **34** |
| Restricciones CHECK | 33 | **42** |

## Datos y Neon

- `datos/herramientas/normalizar_catalogo.py` transformó los CSV, una sola vez, y generó el SQL. Si se vuelve a
  ejecutar, no hace nada.
- `datos/bd/migracion/`: el paso único en Neon, en orden. Ver `LEEME.md` en esa carpeta.
  1. `1_act06_2_corregir_ceros.sql`: el SQL de la ACT-06.2. Va antes porque usa columnas que esta actividad quita.
  2. `dotnet ef database update`.
  3. `3_normalizacion_datos.sql`: llena las tablas y columnas nuevas por Id. No borra nada y se puede repetir.
- `datos/bd/cargar_catalogo.sql` y `CargadorCatalogo.cs` cargan las 15 tablas del catálogo, para bases nuevas.
- Herramientas antiguas: `generar_entidades.py` (ACT-07) ya no se usa y no corre sin `--forzar`.
  `corregir_alimentos_en_cero.py` (ACT-06.2) avisa que el CSV ya está normalizado.

**Probado en PostgreSQL 16 local**, con una copia de la base tal como está en Neon (catálogo de ACT-06 y datos de
usuario):
1. el SQL de la ACT-06.2;
2. la migración, escrita a mano igual a la que debe generar EF;
3. `3_normalizacion_datos.sql`, dos veces;
4. `pruebas/act07_3_normalizacion.sql`: **14 OK**.

Los datos finales coinciden 100 % con los CSV normalizados y las filas de usuario se conservaron. También se probó una
carga desde cero con `cargar_catalogo.sql`: las 15 tablas dieron OK y la prueba, 14 OK.

## Pruebas

- `Motor/NormalizacionCatalogoTests.cs` (16): fórmulas glucémicas, la categoría reproduce el CSV anterior, 98 platos
  ecuatorianos, origen y tiempo se muestran igual, integridad de las tablas varios a varios, CSV en plural, sin
  columnas viejas y valores dentro de las listas cerradas.
- `NormalizacionModeloTests.cs` (6): nombres de tablas, sin columnas viejas, cascadas, catálogo de fuentes, CHECK y
  un CSV por tabla, en orden de carga.
- `ModeloDatosTests`: totales 26 / 34 / 42.
- `MenuRegistrosProgresoTests`: el detalle del plato trae `tiempoMin`, `origenes` y `categorias`.

Total esperado de `dotnet test`: **452** (430 con ACT-06.2, 07.2 y 09.2, más 22).

## API

No cambia nada de lo que ya existía. `paisOrigen` y `tiempo` se arman desde las tablas nuevas y salen igual
("Italia/Ecuador (adaptación)", "02:30"). `GET /api/platos/{id}` agrega `tiempoMin`, `origenes`, `categorias` y
`subtipo`.

## Archivos

Nuevos:
- entidades `Fuente`, `CategoriaPlato`, `PlatoCategoria`, `Origen` y `PlatoOrigen`; `Motor/Glucemia.cs`;
- CSV `FuentesDatos`, `CategoriasPlato`, `PlatosCategorias`, `Origenes` y `PlatosOrigenes`;
- `datos/bd/migracion/` y `datos/bd/pruebas/act07_3_normalizacion.sql`;
- la herramienta `normalizar_catalogo.py` y las 2 pruebas.

Renombrados: `AlimentoAlergeno.csv` → `AlimentosAlergenos.csv`, `AlimentoTipoComida.csv` →
`AlimentosTiposComida.csv`, `PlatoTipoComida.csv` → `PlatosTiposComida.csv`.

Modificados:

| Archivo | Actividad de origen |
|---|---|
| `Alimento.cs`, `Plato.cs`, 5 entidades con el nombre de su tabla en el comentario | ACT-07 |
| `ConfiguracionModelo.cs`, `NutriAppDbContext.cs`, `CargadorCatalogo.cs`, `cargar_catalogo.sql`, `Alimentos.csv`, `Platos.csv` | ACT-07 / ACT-06 |
| `ProveedorCatalogoBd.cs`, `CatalogoMotor.cs` | ACT-10 / 11 / 12 |
| `Program.cs`, `PerfilController.cs`, `CuentaController.cs`, `ControladorConPerfil.cs`, `ProgresoController.cs` | ACT-09 / 12 (solo el nombre del `DbSet`) |
| `AlimentosController.cs`, `ContratosAct12.cs` | ACT-12 (detalle del plato) |
| `CatalogoCsv.cs`, `CombinacionesYGruposTests.cs`, `RankingCosenoTests.cs`, `PerfilTests.cs`, `MenuRegistrosProgresoTests.cs`, `ModeloDatosTests.cs` | pruebas |
| `generar_entidades.py`, `corregir_alimentos_en_cero.py` | ACT-07 / ACT-06.2 (avisos) |

## Pendiente fuera del repositorio

El diagrama entidad-relación y el diccionario de datos de **ACT-03** deben reflejar estos cambios: tablas en plural,
las 5 tablas nuevas y las columnas quitadas.

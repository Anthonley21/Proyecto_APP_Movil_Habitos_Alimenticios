# ACT-09.2 · Condiciones de salud sin regla (hipoglucemia e hipotensión)

**Origen:** revisión de las actividades anteriores. Se preguntó qué pasa con una persona con **hipoglucemia**
(le falta azúcar) o **hipotensión** (presión baja). Las reglas de NutriApp son para diabetes e hipertensión. Para
estas dos condiciones no hay una regla de alimentación general y segura: sus causas son distintas y el manejo lo
indica el médico.

**Decisión:** la app **registra** la condición y **lo que indicó el médico**, y lo muestra en avisos. **No inventa
reglas de alimentación**: el filtro, el ranking y el requerimiento no cambian.

## Criterio de aceptación

| Criterio | Cómo se comprueba |
|---|---|
| Se puede marcar hipoglucemia o hipotensión en el perfil, con la indicación del médico (opcional, hasta 300 caracteres) | `CondicionesTests` (API) |
| Hipotensión + hipertensión a la vez → 400 con mensaje claro | `CondicionesTests`, `CondicionesSinReglaTests` |
| El menú muestra los avisos y la indicación del médico, **con las mismas alternativas** que sin la condición | `CondicionesTests.El_menu_muestra_los_avisos_pero_las_alternativas_no_cambian` |
| Con hipoglucemia, el progreso del día recuerda las comidas que aún no se registran | `CondicionesTests`, `CondicionesSinReglaTests` |
| Es un dato de salud sensible (LOPDP): sale en "mis datos" y se borra con la cuenta | `CondicionesTests` (mis datos); `CondicionesModeloTests` y la prueba SQL (cascada) |
| Restricciones en PostgreSQL real | `datos/bd/pruebas/act09_2_condiciones.sql`: **9 OK** |

## Base de datos

**`CondicionesSalud`** (catálogo; se carga con la migración):

| Id | Clave | Nombre |
|---|---|---|
| 1 | hipoglucemia | Hipoglucemia |
| 2 | hipotension | Hipotensión |

Columnas: Id (fijo), Clave (única, solo `a-z` y `_`), Nombre (único), Descripcion.

**`PerfilesCondiciones`** (varios a varios, perfil ↔ condición):

| Columna | Tipo | Regla |
|---|---|---|
| PerfilId | int | PK y FK → PerfilesUsuario, **borrado en cascada** |
| CondicionId | int | PK y FK → CondicionesSalud, **restrict** (no se borra una condición en uso) |
| IndicacionMedica | varchar(300), nula | CHECK: NULL o con texto (no vacía ni solo espacios) |
| RegistradaEn | date | Día en que se marcó; no cambia si solo se edita la indicación |

Diabetes e hipertensión **no** pasan a este catálogo: siguen siendo `TieneDiabetes` y `TieneHipertension` del perfil,
porque activan reglas del motor. Las tablas nuevas ya van en plural, como propone la normalización pendiente.

Totales del modelo: tablas 19 → **21**, claves foráneas 27 → **29**, CHECK 31 → **33**.

## API

- `GET /api/condiciones`: catálogo, con `adaptaMenu = false`.
- `POST/PUT /api/perfil`: campo nuevo `condiciones`, una lista de `{ condicionId, indicacionMedica }`. Sin valor o
  vacío = ninguna; PUT deja exactamente las que se envían, igual que con los alérgenos. La indicación se guarda sin
  espacios sobrantes, y vacía queda en `null`.
- `GET /api/perfil` y `mis-datos`: `condiciones` con id, clave, nombre, indicación y fecha de registro.
- `GET /api/recomendaciones/menu`: `avisosSalud`. Un aviso por condición (`hipoglucemia`, `hipotension`) y, si hay
  indicación, otro con «Tu médico indicó: «…»» (`…_indicacion`).
- `GET /api/progreso/dia`: `avisosSalud`. Con hipoglucemia, `hipoglucemia_comidas` lista las comidas sin registros.

Los textos están en `parametros_motor.json`, sección `condiciones_sin_regla`. Una condición que se agregue al
catálogo más adelante sin textos propios usa `texto_generico`.

## Pruebas

- `Motor/CondicionesSinReglaTests.cs`: 13 pruebas de dominio.
- `CondicionesModeloTests.cs`: 5 pruebas del modelo de EF Core.
- `Api/CondicionesTests.cs`: 9 pruebas de la API.
- `ProteccionTests`: `GET /api/condiciones` sin token da 401 (2 casos más).
- `ModeloDatosTests`: totales actualizados.

Total esperado de `dotnet test`: **423** (394 de la ACT-07.2 + 29). Con la ACT-06.2: 430.

InMemory no aplica las cascadas. Que las condiciones se borren con la cuenta se prueba en el modelo y en la prueba
SQL.

## Archivos

Nuevos: `CondicionSalud.cs`, `PerfilCondicion.cs`, `Motor/CondicionesSinRegla.cs`, `CondicionesController.cs`, las
3 pruebas, `datos/bd/pruebas/act09_2_condiciones.sql` y este documento.

Modificados:

| Archivo | Actividad de origen | Cambio |
|---|---|---|
| `parametros_motor.json` | ACT-05 | sección `condiciones_sin_regla` |
| `ConfiguracionModelo.cs`, `NutriAppDbContext.cs` | ACT-07 | 2 tablas |
| `Contratos.cs`, `PerfilController.cs` | ACT-09 | campo `condiciones`, validación y guardado |
| `ContratosAct12.cs`, `ControladorConPerfil.cs`, `RecomendacionesController.cs`, `ProgresoController.cs` | ACT-12 | `avisosSalud` en menú y progreso |
| `FabricaApi.cs`, `ProteccionTests.cs`, `ModeloDatosTests.cs` | pruebas | catálogo en InMemory, endpoint protegido, totales |

## Depende de

**ACT-07.2.** Esta actividad se construyó sobre ella: los totales del modelo y la migración la suponen. Hay que
aceptar primero el pull request de la ACT-07.2 y sacar la rama de la ACT-09.2 desde `main`.

## Pendiente para después

- Pantalla del perfil en .NET MAUI (ACT-13): casillas de las condiciones con el campo de la indicación, y los
  avisos en el menú y el progreso.
- Al aplicar en Neon: la API conectada a una base sin estas tablas falla al leer el perfil. Aplica la migración
  junto con las demás, en el mismo paso.

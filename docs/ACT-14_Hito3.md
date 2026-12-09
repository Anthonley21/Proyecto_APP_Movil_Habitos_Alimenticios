# ACT-14 · Hito 3: el motor completo desde la API, y la retrospectiva del Sprint 3

**Sprint 3 · Revisión.** Esta actividad demuestra el motor de recomendación de punta a punta, llamando a la API:

> perfil → requerimiento → filtro → ranking → explicación

Se usan los 20 perfiles variados de `PerfilesPrueba` (ACT-10), y cada menú se revisa con pruebas xUnit.

**Criterio del plan:** un menú de 4 comidas, con 3 o más alternativas cada una, y 0 violaciones de presupuesto y de alérgenos.

> **Qué es «presupuesto» aquí.** El presupuesto en dinero salió del proyecto, porque los datasets no traen precios. Por eso «presupuesto» se toma como el **presupuesto de energía de cada comida**: la meta en kcal de ACT-08, con la tolerancia de ACT-10 (±10 %, o ±15 % solo si con ±10 % quedan menos de 3).

## 1. Qué se prueba

| Archivo | Qué hace | Pruebas |
|---|---|---|
| `tests/NutriApp.Tests/Motor/VerificadorMenu.cs` | Revisa una alternativa contra el catálogo y devuelve cada regla que se rompe. | — |
| `tests/NutriApp.Tests/Motor/Hito3MotorTests.cs` | Corre el motor completo en el dominio con el catálogo real. Trae una prueba de control: el verificador sí encuentra un alérgeno, un exceso de energía y sodio alto. | 20 + 1 |
| `tests/NutriApp.Tests/Api/Hito3MotorCompletoTests.cs` | Recorre la API: registro → login → `POST /api/perfil` → `GET /api/perfil/requerimiento` → `GET /api/recomendaciones/menu`. | 20 + 20 |

**Sobre `VerificadorMenu`:**

- No reutiliza `FiltroReglas.ReglaQueFalla`, para que el motor no se califique a sí mismo.
- Mira los datos del catálogo directamente:
  - alérgenos, incluidos los de **cada parte** de una combinación y los productos de marca sin etiqueta confirmada;
  - energía;
  - tipo de comida;
  - diabetes: IG ≥ 70 y azúcares ≥ 15 g/100 g o ≥ 7,5 g/100 ml;
  - hipertensión: sodio ≥ 600 mg;
  - platos marcados como no confiables.

**Qué revisa la prueba de la API en cada perfil:**

1. Las kcal del día y las de cada comida que da la API son las mismas que calcula `CalculadoraRequerimiento`.
2. El menú trae desayuno, almuerzo, merienda y cena, en ese orden.
3. Cada comida tiene `suficiente = true` y de 3 a 5 alternativas.
4. Las posiciones van de 1 a n y no hay alternativas repetidas.
5. Cada alternativa tiene **0 violaciones** según `VerificadorMenu`.
6. Cada alternativa trae su explicación: el resumen («Encaja en tu …») y los puntos, sin marcadores `{…}` sin llenar.

**Total esperado:** 612 pruebas anteriores + 61 nuevas = **673 pruebas**.

## 2. Resultados con el catálogo real

Datos de la corrida en el dominio, con `CatalogoCsv.Real`. Es el mismo catálogo que usa `FabricaApiConCatalogo` en las pruebas de la API.

| Indicador | Resultado |
|---|---|
| Comidas con 3 o más alternativas | **80 / 80** (20 perfiles × 4 comidas) |
| Alternativas revisadas | 364: 225 platos, 72 alimentos y 67 combinaciones de desayuno |
| Violaciones de alérgenos | **0** |
| Violaciones del presupuesto de energía | **0**. El mayor desvío fue 10,0 % y ninguna comida necesitó ±15 %. |
| Violaciones de diabetes o hipertensión | **0** |
| Alternativas con explicación completa | 364 / 364 |
| Platos ecuatorianos entre las alternativas | 97 |
| Similitud coseno más baja | 0,862. Ninguna quedó bajo el mínimo de 0,85. |

**Descartes del filtro**, sumados en los 80 menús. Cada candidato se cuenta solo en la primera regla que no cumple.

| Regla | Descartes |
|---|---|
| tipo de comida | 65 620 |
| energía | 31 487 |
| calidad del dato | 7 680 |
| producto de marca sin etiqueta confirmada (con alérgenos) | 5 496 |
| alérgeno | 5 397 |
| diabetes: azúcares | 1 633 |
| hipertensión: sodio | 1 127 |
| diabetes: IG | 703 |

**Alternativas por perfil.** Las cuatro cifras son desayuno · almuerzo · merienda · cena.

| Perfil | kcal/día | Alternativas | Violaciones | 1.ª opción de almuerzo |
|---|---|---|---|---|
| 01 Plan: F 30, ligera, bajar, sin lácteos | 1410 | 4 · 5 · 5 · 5 | 0 | Sopa de Cangrejo |
| 02 M 23, moderada, mantener | 2581 | 5 · 4 · 5 · 5 | 0 | Paccheri alla sorrentina |
| 03 F 55, sedentaria, bajar, diabetes | 1200 | 5 · 5 · 5 · 5 | 0 | Paccheri alla sorrentina |
| 04 M 60, sedentario, mantener, hipertensión | 2001 | 5 · 5 · 5 · 5 | 0 | Tallarines chinos con verduras |
| 05 F 65, diabetes + hipertensión, sin gluten y lácteos | 1200 | 4 · 3 · 3 · 5 | 0 | Bala de Verde con Encocado de Camarón |
| 06 M 25, muy activo, subir | 3445 | 5 · 4 · 5 · 5 | 0 | Paccheri alla sorrentina |
| 07 F 80, sedentaria, sin pescado ni mariscos | 1200 | 5 · 4 · 5 · 5 | 0 | Paccheri alla sorrentina |
| 08 F 18, activa, mantener, sin maní | 2262 | 5 · 4 · 5 · 5 | 0 | Paccheri alla sorrentina |
| 09 M 45, ligera, bajar, diabetes, sin huevo | 2049 | 3 · 5 · 5 · 4 | 0 | Tallarín de Pollo |
| 10 F 40, moderada, mantener, sin gluten | 1932 | 5 · 5 · 5 · 5 | 0 | Sopa de Cangrejo |
| 11 M 35, activo, mantener, sin mariscos | 2971 | 4 · 5 · 5 · 4 | 0 | Tallarines chinos con verduras |
| 12 F 28, ligera, subir, sin frutos secos ni maní | 1964 | 5 · 5 · 5 · 5 | 0 | Tallarines chinos con verduras |
| 13 M 70, sedentario, bajar, diabetes + hipertensión | 1500 | 4 · 5 · 5 · 5 | 0 | Sopa de Cangrejo |
| 14 F 50, ligera, mantener, hipertensión, sin soya | 1745 | 5 · 4 · 5 · 5 | 0 | Receta de PIDE (pizza turca) |
| 15 M 19, moderada, subir, sin lácteos ni huevo | 2786 | 3 · 3 · 5 · 3 | 0 | Tallarín de Atún |
| 16 F 35, sedentaria, bajar, sin gluten, lácteos y huevo | 1414 | 3 · 3 · 5 · 5 | 0 | Sopa de Cangrejo |
| 17 M 52, moderada, bajar, hipertensión, sin pescado | 2495 | 5 · 4 · 5 · 5 | 0 | Paccheri alla sorrentina |
| 18 F 62, ligera, mantener, diabetes, sin ajonjolí | 1592 | 5 · 5 · 5 · 5 | 0 | Espaguetis en salsa de queso muy cremosos |
| 19 M 30, muy activo, mantener, sin gluten | 3479 | 5 · 3 · 5 · 4 | 0 | Tortilla de Verde |
| 20 F 45, moderada, bajar, diabetes, sin lácteos | 1628 | 3 · 4 · 3 · 5 | 0 | Espaguetis con atún para novatos |

**Observaciones para la revisión:**

- **Comidas que repiten grupo.** El desayuno del perfil 15 y la merienda del perfil 20 repiten grupo de alimentos. El diseño de ACT-11 lo permite cuando no hay grupos distintos suficientes, y lo marca con `grupoRepetido` y un aviso. Aquí la variedad cede, pero las reglas de salud y de alérgenos nunca ceden.
- **Perfiles con restricciones combinadas.** Los perfiles 05, 15, 16 y 20 quedan en el mínimo de 3 alternativas en algunas comidas. Esto conviene mostrarlo en el piloto: con más restricciones, el menú es menos variado.
- **Platos que se repiten en el almuerzo.** El primer lugar del almuerzo se repite entre perfiles (Paccheri, Sopa de Cangrejo). El ranking premia la proporción de macronutrientes y no la variedad entre días, así que la rotación diaria queda como mejora para un sprint siguiente.

## 3. Cómo demostrarlo en la revisión

1. Corre las pruebas del hito:

   ```
   dotnet test --filter "FullyQualifiedName~Hito3"
   ```

   Deben pasar 61. El Explorador de pruebas muestra un caso por perfil.
2. Levanta la API y abre Swagger. Haz este recorrido con un perfil, por ejemplo el 05 (diabetes + hipertensión, sin gluten ni lácteos):
   1. `POST /api/auth/registro`
   2. `POST /api/auth/login`
   3. `POST /api/perfil`
   4. `GET /api/perfil/requerimiento`
   5. `GET /api/recomendaciones/menu`
3. En la app (ACT-13), muestra el mismo perfil hasta la pantalla de resumen. Las pantallas del menú son de ACT-15.

## 4. Retrospectiva del Sprint 3 (ACT-10 a ACT-14)

Es un borrador para completar en equipo.

**Qué salió bien**

- El motor quedó completo y probado de punta a punta: filtro (ACT-10), ranking (ACT-11), explicaciones y endpoints (ACT-12), y app base (ACT-13).
- Los 20 perfiles se definieron en ACT-10 y se reutilizaron en el hito, así que no hubo que inventar casos al final.
- Las correcciones a actividades anteriores (ACT-12 - xx.x) se ensayaron primero en una rama `ensayo` de Neon y después se aplicaron en producción sin perder datos. La migración usó RenameTable y no borró tablas.
- Las pruebas pasaron de cientos a 673 y todas corren en cada PR.

**Qué costó**

- La calidad de los datos: alimentos con nutrientes en cero (06.2), normalización (07.3) y textos con codificación rota al copiar scripts.
- Lo operativo en Neon: elegir la rama y la base correcta (`nutriapp`, no `neondb`) y la cadena de conexión incompleta en user-secrets.
- El entorno de MAUI en Windows: rutas de más de 260 caracteres, el emulador que se caía (GPU) y la propiedad `Stretch`, que MAUI no tiene en `Path`.
- Se quitó el criterio de presupuesto en dinero porque no hay precios. Hubo que reinterpretar el criterio del hito.

**Qué mejorar en el Sprint 4**

- Clonar el repo en una ruta corta, por ejemplo `D:\NutriApp`, y dejar el emulador con `swiftshader_indirect` desde el inicio.
- Antes de cada `Run` en Neon, revisar la rama y la base en el selector.
- Después del ensayo, cambiar la clave de `neondb_owner` y borrar las ramas `ensayo` y `respaldo`.
- Publicar la API en Render al inicio de ACT-17. Así queda tiempo para el arranque en frío (30–60 s) y para el APK de ACT-19.
- Agregar la rotación entre días al ranking, para que el primer lugar no se repita.

**Acciones** (responsable · fecha):

- [ ] Cambiar la clave de Neon y actualizar user-secrets.
- [ ] Borrar las ramas `ensayo` y `respaldo`.
- [ ] Definir el piloto: fechas, muestra y exclusiones.
- [ ] ACT-15: pantallas del menú con las tarjetas de `OpcionMenuRespuesta`.

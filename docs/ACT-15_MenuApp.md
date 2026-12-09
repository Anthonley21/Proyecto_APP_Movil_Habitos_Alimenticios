# ACT-15 · Menú del día en la app y rotación del menú

**Sprint 4 · M5: App móvil.** La app ya muestra el menú del día que arma el motor. En cada alternativa se ve:

- la porción;
- las kcal y qué parte de la meta de la comida cubren;
- el botón **«¿Por qué?»**, con la explicación del motor (ACT-12);
- el botón **«Elegir»**, que la registra en la comida.

Además, el menú **rota**: lo elegido en los 7 días anteriores baja de puesto para variar.

**Criterio del plan:** «Menú del día visible en la app con la explicación de cada alternativa, que cambia según lo elegido en los días anteriores».

> **Costo.** El plan pedía mostrar el costo en la tarjeta. No se muestra porque el presupuesto en dinero salió del proyecto: los datasets no traen precios.

## 1. Rotación del menú (motor y API)

**Regla.** Lo que la persona eligió (botón «Elegir») en los días **[fecha − 7, fecha − 1]** baja de puesto. Lo elegido el mismo día no cuenta, para que la elegida de hoy no desaparezca de la lista.

**Cómo se arman las alternativas** (`RankingCoseno.Ordenar`, parámetro `recientes`):

1. Primero se arman las alternativas de ACT-11 (pasos a, b y c) **sin** lo elegido en esos días.
2. Si así no se llega al mínimo de 3, se completa con lo ya elegido. Va primero lo que se eligió hace más tiempo.
3. Lo repetido va **al final**, marcado con `elegidaHaceDias`. Su explicación dice «La elegiste hace N días…» y la comida trae un aviso.
4. Nunca se relaja una regla de salud ni de alérgenos: lo único que cede es la variedad.

**Clave de cada opción.** Es el tipo y el id. Una combinación usa el id base × 10 000 + acompañamiento, el mismo que ya usaba el menú para marcar la elegida.

**Parámetro.** `parametros_motor.json` → `comidas.ranking.rotacion.dias = 7`. El texto de la explicación está en `explicaciones.rotacion`.

**En la API:**

| Endpoint | Cambio |
|---|---|
| `GET /api/recomendaciones/menu?fecha=` | Rota según los 7 días anteriores a esa fecha. El menú de un día pasado no cambia por lo que elegiste después. |
| `GET /api/recomendaciones/alternativas` | Rota según hoy. |
| `POST /api/recomendaciones/elegir` | Calcula con la misma rotación, así que solo acepta lo que de verdad está en el menú de ese día. |
| `GET /api/recomendaciones/candidatos` | Sin cambio: es el filtro de ACT-10, sin ranking. |

Las tarjetas (`OpcionMenuRespuesta` y `AlternativaRespuesta`) traen el campo nuevo `elegidaHaceDias`, que es `null` si no se eligió en esos 7 días.

> Estos cambios tocan archivos de ACT-11 y ACT-12 (`RankingCoseno.cs`, `Explicador.cs`, `ParametrosFiltro.cs`, `parametros_motor.json` y `RecomendacionesController.cs`), porque la rotación es parte del ranking. Sin historial, el menú es **idéntico** al de antes: lo comprueba la prueba `Sin_elecciones_el_menu_es_el_mismo_de_ACT_11`, y las pruebas del Hito 3 siguen igual. No hay migración: se usa la tabla `Recomendaciones` que ya existía.

## 2. Pantallas de la app

**Pestaña Hoy** (`MenuDiaPage` y `MenuDiaViewModel`). Sigue la pantalla 9 del prototipo y muestra:

- la fecha y cuánto se lleva del día (barra con lo registrado frente a la meta);
- las restricciones que respeta el menú y los avisos de salud (ACT-09.2);
- 4 tarjetas, una por comida: la elegida o, si aún no hay, la primera sugerencia, con su foto o el ícono del grupo.

Al tocar una tarjeta se abre la comida. Si la persona aún no tiene perfil, la lleva una vez al formulario.

**Comida** (`ComidaMenuPage` y `ComidaMenuViewModel`, ruta `comida?comida=almuerzo`). Muestra de 3 a 5 tarjetas. Cada una trae:

- nombre, porción, kcal, % de la meta, grupo y macronutrientes;
- las dos partes, si es una combinación;
- «La elegiste hace N días», si rota;
- el crédito de la foto.

Los botones de cada tarjeta:

- **«¿Por qué?»** abre o cierra la explicación (resumen y puntos).
- **«Elegir»** la registra. La tarjeta queda marcada y sale el mensaje «Listo: … quedó registrado en tu almuerzo». Si la opción ya no está en el menú (por ejemplo, porque se editó el perfil), se muestra el mensaje de la API y se recarga.

**Navegación.** `//inicio` ahora es una barra de pestañas: **Hoy** y **Perfil**. ACT-16 agregará Registrar y Progreso.

**Íconos.** Se agregaron los 14 íconos de grupo que pidió ACT-12 - 12.1 (`Resources/Images/grupo_*.svg`) y los 2 de las pestañas. MAUI los convierte a PNG.

**Demostración.** El flujo del Hito 3 (perfil → requerimiento → filtro → ranking → explicación) ya se puede mostrar desde la app, sin Swagger: Perfil → Hoy → comida → «¿Por qué?» → «Elegir».

## 3. Pruebas

| Archivo | Qué prueba | Pruebas |
|---|---|---|
| `Motor/RotacionMenuTests.cs` | La ventana de 7 días; sin historial el menú es igual; lo de ayer sale; si no alcanza vuelve al final con aviso y explicación; se completa primero con lo más antiguo; una semana eligiendo siempre la primera no repite (perfiles 01, 05, 13 y 16, las 4 comidas, 0 violaciones). | 10 |
| `Movil/MenuTests.cs` | ViewModels de Hoy y de Comida con un servidor falso: textos, elegida, sin perfil, navegación, «¿Por qué?», «Elegir», 409 y sin conexión. | 11 |
| `Api/RotacionMenuApiTests.cs` | La rotación desde la API: ayer → hoy, hace 8 días no cuenta, `/alternativas`. | 3 |
| `Api/AppMovilMenuTests.cs` | Criterio de ACT-15 con los ViewModels de la app contra la API real: menú → «¿Por qué?» → «Elegir» → Hoy marcado; lo elegido ayer cambia el menú de hoy. | 2 |

**Total esperado:** 673 + 26 = **699 pruebas**.

# ACT-12 · Explicaciones y endpoints del menú, alimentos, registros y progreso

**Sprint 3 · M4: API REST.** El motor ya elegía de 3 a 5 alternativas por comida (ACT-10 y ACT-11). Ahora cada
alternativa trae **su explicación en palabras sencillas** (el botón «¿Por qué?» de ACT-15). Además, la API tiene
todo lo que las pantallas de ACT-15 y ACT-16 necesitan:

- el **menú del día**;
- el botón **«Elegir»**;
- el **buscador de alimentos y platos**;
- el **registro de comidas**;
- el **progreso** frente a la meta.

- **Entregable del plan:** "Endpoints documentados en Swagger que devuelven el menú del día con su explicación".
- **Resultado:** las 364 alternativas de los 20 perfiles de prueba tienen explicación completa. Cada una tiene de
  3 a 9 puntos, 5,5 en promedio. Todas mencionan solo las reglas que aplican a la persona.
- **Sin cambios en la base:** no hay migración. Las tablas `Recomendaciones` y `RegistrosComida` ya existían desde
  ACT-03. Se implementa copiando los archivos y ejecutando `dotnet build` y `dotnet test`.

---

## 1. Explicaciones con plantillas

### 1.1 La idea

Una recomendación que no se entiende no genera confianza. De Croon et al. (2025), uno de los estudios de la
revisión, probaron una interfaz de explicaciones en un comedor real. Encontraron que explicar **por qué** se
recomienda un plato según el perfil nutricional de la persona ayuda a entender la recomendación y a confiar en
ella.

NutriApp arma la explicación con **plantillas**: textos fijos con huecos que se llenan con los números que el
motor ya calculó. Por ejemplo:

```
"Aporta {kcal} kcal, el {porcentaje} % de la meta de tu {comida} ({meta_kcal} kcal)."
        ↓
"Aporta 484 kcal, el 98 % de la meta de tu almuerzo (494 kcal)."
```

**Por qué plantillas** y no un texto generado por IA:

1. **Exactas:** solo dicen lo que el motor de verdad revisó. No inventan beneficios ni datos.
2. **Repetibles:** la misma alternativa da siempre el mismo texto. Se puede probar con xUnit.
3. **Rápidas y sin costo:** no hay llamadas a servicios externos. Las 364 explicaciones de los 20 perfiles salen
   en menos de 1 segundo, junto con el filtro y el ranking.
4. **Editables:** los textos están en `parametros_motor.json`, no en el código (sección 1.4).

La explicación **no vuelve a decidir nada**. Usa los datos que ya dejaron el filtro (ACT-10) y el ranking (ACT-11).

### 1.2 Cómo se arma

Cada explicación tiene un **resumen** (una frase para la tarjeta) y una lista de **puntos** (el detalle del
«¿Por qué?»). Cada punto aparece solo si aplica:

| Punto | Cuándo aparece | Ejemplo |
|---|---|---|
| Energía | Siempre | Aporta 484 kcal, el 98 % de la meta de tu almuerzo (494 kcal). |
| Margen ampliado | Si el filtro tuvo que usar ±15 % | Para tener opciones suficientes se aceptó un margen de ±15 %… |
| Mezcla de nutrientes | Siempre (es la similitud coseno de ACT-11) | Tiene 20,8 g de proteína, 62,5 g de carbohidratos y 16,8 g de grasa; tu almuerzo pide 24,7, 61,7 y 16,5 g (similitud 0,998; 1 = idéntica). |
| Combinación | Si son 2 alimentos (desayuno) | Combina Huevo (2 × 1 unidad) con Naranja (2 × 1 unidad): juntos completan la comida. |
| Porción ajustada | Si no es la porción típica (½, 1½, 2) | Se ajustó la cantidad a ½ porción (250 g) desde la porción típica… |
| Alérgenos | Si la persona marcó alguno | No contiene gluten ni lácteos, que marcaste en tu perfil. *(en platos: "…se revisaron todos los ingredientes de la receta")* |
| Diabetes: IG | Con diabetes | Su índice glucémico es 47 (bajo), menor que 70, el límite para diabetes. |
| Diabetes: IG sin dato | Con diabetes, si no hay IG medido | No hay dato de su índice glucémico: se permite porque sus azúcares están bajo el límite, pero va después de las opciones con dato. |
| Diabetes: azúcares | Con diabetes | Tiene 2,9 g de azúcares por 100 g, menos que el límite de 15 g para diabetes. |
| Hipertensión | Con hipertensión | Tiene 145 mg de sodio por 100 g, menos que el límite de 600 mg para hipertensión. |
| Variedad | Siempre | Es la opción del grupo «Lácteos»: las alternativas de tu cena son de grupos distintos para que puedas variar. |
| Grupo repetido / poco parecida | Si el ranking tuvo que ceder (ACT-11) | Repite el grupo «Huevos» porque no había opciones suficientes de otros grupos… |
| Receta ecuatoriana | Si el plato es ecuatoriano | Es una receta ecuatoriana. |

El **resumen** traduce la similitud a palabras:

| Similitud | Texto |
|---|---|
| 0,98 o más | casi idéntica |
| 0,95 a 0,98 | muy parecida |
| 0,85 a 0,95 | parecida |
| menos de 0,85 | menos parecida |

### 1.3 Dos ejemplos reales

**Perfil del plan** (mujer, 30 años, bajar de peso, sin lácteos). Almuerzo, alternativa 1:

> **Sopa de Cangrejo**, 1 porción (325 g)
>
> Encaja en tu almuerzo: aporta 484 kcal de las 494 que necesitas y su mezcla de proteína, carbohidratos y grasa
> es casi idéntica a la que buscas.
> - Aporta 484 kcal, el 98 % de la meta de tu almuerzo (494 kcal).
> - Tiene 20,8 g de proteína, 62,5 g de carbohidratos y 16,8 g de grasa; tu almuerzo pide 24,7, 61,7 y 16,5 g
>   (similitud 0,998; 1 = idéntica).
> - No contiene lácteos, que marcaste en tu perfil: se revisaron todos los ingredientes de la receta.
> - Es la opción del grupo «Pescados y mariscos»: las alternativas de tu almuerzo son de grupos distintos para que
>   puedas variar.
> - Es una receta ecuatoriana.

**Perfil 13** (hombre, 70 años, diabetes e hipertensión). Cena, alternativa 1:

> **Paccheri alla sorrentina**, ½ porción (250 g)
>
> Encaja en tu cena: aporta 428 kcal de las 450 que necesitas y su mezcla de proteína, carbohidratos y grasa es
> casi idéntica a la que buscas.
> - Aporta 428 kcal, el 95 % de la meta de tu cena (450 kcal).
> - Tiene 20,4 g de proteína, 54,2 g de carbohidratos y 14,5 g de grasa; tu cena pide 22,5, 56,3 y 15 g
>   (similitud 1,000; 1 = idéntica).
> - Se ajustó la cantidad a ½ porción (250 g) desde la porción típica para acercarse a tu meta.
> - Su índice glucémico es 47 (bajo), menor que 70, el límite para diabetes.
> - Tiene 2,9 g de azúcares por 100 g, menos que el límite de 15 g para diabetes.
> - Tiene 145 mg de sodio por 100 g, menos que el límite de 600 mg para hipertensión.
> - Es la opción del grupo «Lácteos»: las alternativas de tu cena son de grupos distintos para que puedas variar.

El primer perfil no tiene diabetes ni hipertensión, así que su explicación no habla de índice glucémico ni de
sodio. El segundo no tiene alergias, así que no hay punto de alérgenos.

### 1.4 Cambiar los textos

Los textos están en `src/NutriApp.Domain/Motor/parametros_motor.json`, en la sección `"explicaciones"`. Las
palabras entre llaves (`{kcal}`, `{comida}`, `{grupo}`…) se reemplazan con los datos. Para cambiar una frase:

1. Edita el texto, sin borrar las llaves que necesites.
2. Ejecuta `dotnet build`: el JSON va incrustado en la DLL.

Si se borra una plantilla obligatoria, la API no arranca y avisa cuál falta. Hay una prueba que lo comprueba.

### 1.5 Advertencias

Al **buscar** o **registrar** un alimento, la API avisa si no cumple alguna regla del perfil. Son las mismas reglas
del filtro de ACT-10, pero aquí **no se descarta nada**: la persona puede registrar lo que de verdad comió.

| Código | Ejemplo de texto |
|---|---|
| `alergeno` | Contiene lácteos, que marcaste en tu perfil. |
| `alergeno_marca_sin_confirmar` | Producto de marca: confirma en la etiqueta que no diga «puede contener» lácteos. |
| `diabetes_indice_glucemico` | Índice glucémico alto (77): eleva rápido la glucosa. |
| `diabetes_azucares` | Tiene muchos azúcares: 22,3 g por 100 g. |
| `hipertension_sodio` | Tiene mucho sodio: 1 200 mg por 100 g. |
| `calidad_dato` | NutriApp no lo recomienda: sus datos nutricionales no son confiables o no es para adultos. |

Una prueba recorre los 997 alimentos y 471 platos con los 20 perfiles. Comprueba que **hay advertencia exactamente
cuando el filtro de ACT-10 lo descartaría**: las advertencias y el filtro nunca se contradicen.

---

## 2. Endpoints nuevos

Todos piden token. El usuario sale **siempre del token**, nunca de la URL ni del cuerpo. Las fechas son
opcionales: sin fecha se usa hoy. No se aceptan fechas futuras ni de hace más de un año.

| Método | Ruta | Qué hace | Pantalla |
|---|---|---|---|
| GET | `/api/recomendaciones/menu?fecha=` | Menú del día: 4 comidas con sus alternativas y su explicación, lo ya registrado y la elegida | ACT-15 |
| POST | `/api/recomendaciones/elegir` | Botón «Elegir»: guarda la elegida y la registra como comida | ACT-15 |
| GET | `/api/recomendaciones/alternativas` | (ACT-11) ahora con `explicacion` | — |
| GET | `/api/alimentos?buscar=&tipo=&grupo=&comida=&pagina=&tamano=` | Buscador de alimentos y platos | ACT-16 |
| GET | `/api/alimentos/grupos` | Grupos con cuántos alimentos y platos tiene cada uno | ACT-16 |
| GET | `/api/alimentos/{id}` | Detalle: nutrientes por 100 g y por porción, alérgenos, advertencias | ACT-16 |
| GET | `/api/platos/{id}` | Detalle: ingredientes, tiempo, dificultad, foto, advertencias | ACT-15/16 |
| GET | `/api/registros?fecha=` | Lo registrado en un día | ACT-16 |
| POST | `/api/registros` | Registrar un alimento o plato (en gramos **o** en porciones) | ACT-16 |
| PUT | `/api/registros/{id}` | Cambiar la cantidad | ACT-16 |
| DELETE | `/api/registros/{id}` | Borrar | ACT-16 |
| GET | `/api/progreso/dia?fecha=` | Consumido frente a la meta, por día y por comida | ACT-16 |
| GET | `/api/progreso?desde=&hasta=` | Serie de días (gráfico), % de cumplimiento y peso | ACT-16 |

`GET /api/cuenta/mis-datos` (derecho de acceso, LOPDP) ahora también devuelve los registros de comida y las
recomendaciones elegidas.

### 2.1 Menú del día

```json
{
  "fecha": "2026-11-30",
  "kcalDia": 1410,
  "restricciones": { "diabetes": false, "hipertension": false, "alergenos": ["lácteos"] },
  "avisoGeneral": "NutriApp da sugerencias generales y no sustituye la indicación de un médico o nutricionista.",
  "comidas": [
    {
      "comida": "almuerzo", "metaKcal": 493.5, "kcalRegistradas": 0, "elegida": null,
      "alternativas": [
        {
          "posicion": 1, "tipo": "plato", "id": 2, "nombre": "Sopa de Cangrejo",
          "cantidad": "1 porción (325 g)", "kcal": 483.9, "porcentajeMeta": 98.1,
          "proteinaG": 20.8, "carbohidratosG": 62.5, "grasaG": 16.8,
          "nombreGrupo": "Pescados y mariscos", "similitud": 0.9983, "imagenUrl": "https://…",
          "explicacion": { "resumen": "Encaja en tu almuerzo: …", "puntos": ["Aporta 484 kcal, …", "…"] }
        }
      ]
    }
  ]
}
```

- `kcalRegistradas` y `elegida` dependen de la fecha. Las alternativas dependen solo del perfil.
- Para un plato, `imagenUrl` es la foto de la receta (puede venir vacía). Para un alimento siempre es `null`.

### 2.2 Botón «Elegir»

```json
POST /api/recomendaciones/elegir
{ "comida": "almuerzo", "tipo": "plato", "id": 2 }
```

1. El servidor **vuelve a calcular** el menú. Solo acepta la opción si de verdad está entre tus alternativas: no
   se puede "elegir" algo que el motor no recomendó. Si no está, responde **409**, por ejemplo si cambiaste el
   perfil después de ver el menú.
2. Guarda una fila en `Recomendaciones` con `Elegida = true`, la posición, la similitud y el texto de la explicación.
3. Crea el registro de comida. Una **combinación** deja **2 registros**, uno por cada alimento, para que se puedan
   corregir por separado.
4. Si ya habías elegido otra opción para esa comida ese día, **la reemplaza**: borra la anterior y sus registros.
5. Si después borras el último registro de una elección, la elección también se borra y la comida vuelve a quedar
   sin elegir.

En el menú, `elegida` trae el mismo `tipo` e `id` que la tarjeta, así la app puede marcarla. En una combinación,
el id es base × 10 000 + acompañamiento, como en ACT-11.

### 2.3 Buscador de alimentos y platos

- Busca **sin tildes ni mayúsculas**: "platano" encuentra "Plátano, maduro, frito".
- Todas las palabras deben estar en el nombre: "leche entera" no trae "Leche descremada".
- Orden:
  1. los nombres que empiezan con lo buscado;
  2. los que tienen como primera palabra la buscada;
  3. los que la tienen en otra palabra;
  4. el resto.

  Dentro de cada nivel van primero los recomendables y los nombres más cortos.
- Filtros opcionales: `tipo` (alimento o plato), `grupo` (CER, FRU, HUE…) y `comida`. Resultados paginados, hasta
  50 por página.
- Busca en el catálogo en memoria del motor, sin consultar la base. Cada búsqueda tarda unos 4 ms.
- Si la persona tiene perfil, cada resultado trae sus **advertencias** (sección 1.5).

### 2.4 Registro de comidas

```json
POST /api/registros
{ "comida": "cena", "tipo": "alimento", "id": 1, "porciones": 1 }
```

- La cantidad va en **gramos** (1 a 3000) **o** en **porciones** (0,25 a 10 veces la porción típica), nunca las
  dos.
- Cada registro guarda una **copia** de la energía y los macronutrientes de ese momento. Si el catálogo cambia, el
  historial no cambia.
- La respuesta trae la cantidad en palabras ("½ × 1 taza", "1 porción (343 g)", "85 g") y las advertencias.
- Un registro de otra persona responde **404**: no se revela que existe.

### 2.5 Progreso

**Día** (`/api/progreso/dia`): meta y consumo de energía y macronutrientes, cuánto falta, y el estado de cada
comida.

| Estado | Significa |
|---|---|
| `sin_registros` | No registró nada |
| `por_debajo` | Menos del 90 % de la meta |
| `dentro` | Entre 90 % y 110 % (el mismo ±10 % del motor) |
| `por_encima` | Más del 110 % |

También trae:
- el **sodio** del día frente al límite de la OMS de 2000 mg (`sodioCompleto = false` si algún alimento no tiene el
  dato);
- los **azúcares** registrados.

**Periodo** (`/api/progreso`, por defecto la última semana, hasta 92 días): las kcal de cada día para el gráfico,
cuántos días quedaron **dentro de la meta** y el **% de cumplimiento**. El % se calcula como días dentro ÷ días
con registros. También devuelve los pesos registrados en ese periodo.

> El **% de cumplimiento de energía** es una de las métricas de la evaluación con usuarios del siguiente parcial
> (vacío 3). Este endpoint ya la calcula.

---

## 3. Decisiones y límites

1. **Sin migración.** Se usan las tablas de ACT-03 tal como están.
2. **`Recomendaciones` guarda solo las elegidas.** El menú se calcula al pedirlo, en menos de 1 segundo, y no se
   guarda. Guardarlo en cada GET llenaría la tabla con menús que nadie usó.
3. **Una combinación se guarda con su base.** `Recomendaciones` admite un alimento **o** un plato (CHECK de
   ACT-03), así que guarda la base. Las dos partes quedan en los registros y en el texto de la explicación.
4. **El menú es el mismo cada día** mientras el perfil no cambie, porque el motor es determinista. Una mejora
   posible para después: rotar las alternativas con las elegidas de los últimos días.
5. **La meta del progreso es la del perfil actual.** Si la persona cambia de peso u objetivo, los días anteriores
   se comparan con la meta nueva.
6. **Sodio y azúcares salen del catálogo**, no de la copia del registro, porque `RegistrosComida` no tiene esas
   columnas.
7. **Azúcares totales frente a azúcares libres.** Los registros suman azúcares **totales**, que incluyen los de
   la fruta y la leche. La OMS pone el límite a los azúcares **libres**. Por eso `azucaresLibresMaxG` se muestra
   solo como referencia y no se compara.

---

## 4. Cómo probar en Swagger

Inicia sesión, pulsa **Authorize** y luego:

1. `GET /api/recomendaciones/menu` muestra las 4 comidas, cada alternativa con su `explicacion`.
2. Copia `tipo` e `id` de una alternativa del almuerzo y envíalos en `POST /api/recomendaciones/elegir` con
   `"comida": "almuerzo"`. Debe responder **201** con el registro.
3. Vuelve a pedir `GET /api/recomendaciones/menu`: el almuerzo ya trae `elegida` y `kcalRegistradas`.
4. `GET /api/alimentos?buscar=platano` busca alimentos y platos.
5. `POST /api/registros` con `{ "comida": "cena", "tipo": "alimento", "id": 1, "porciones": 1 }` registra 1 taza de
   arroz (199 kcal).
6. `GET /api/progreso/dia` muestra lo consumido frente a la meta.
7. `GET /api/progreso` muestra la última semana.

También están en `src/NutriApp.Api/NutriApp.Api.http` (peticiones 6e a 6l).

---

## 5. Archivos

**Nuevos (14):**

| Archivo | Qué es |
|---|---|
| `src/NutriApp.Domain/Motor/Explicador.cs` | Plantillas y explicación de cada alternativa |
| `src/NutriApp.Domain/Motor/Advertencias.cs` | Avisos por perfil al buscar o registrar |
| `src/NutriApp.Domain/Motor/BuscadorCatalogo.cs` | Buscador sin tildes, con niveles y páginas |
| `src/NutriApp.Domain/Motor/Progreso.cs` | Consumo de una cantidad, estado frente a la meta, día y periodo |
| `src/NutriApp.Api/Contratos/ContratosAct12.cs` | Solicitudes y respuestas nuevas |
| `src/NutriApp.Api/Controllers/ControladorConPerfil.cs` | Base común: perfil, requerimiento, fechas y comidas |
| `src/NutriApp.Api/Controllers/AlimentosController.cs` | Buscador y detalle de alimentos y platos |
| `src/NutriApp.Api/Controllers/RegistrosController.cs` | Registro de comidas |
| `src/NutriApp.Api/Controllers/ProgresoController.cs` | Progreso del día y del periodo |
| `tests/NutriApp.Tests/Motor/ExplicacionesTests.cs` | 36 pruebas |
| `tests/NutriApp.Tests/Motor/AdvertenciasYBuscadorTests.cs` | 28 pruebas |
| `tests/NutriApp.Tests/Motor/ProgresoTests.cs` | 18 pruebas |
| `tests/NutriApp.Tests/Api/MenuRegistrosProgresoTests.cs` | 42 pruebas de la API |
| `docs/ACT-12_ExplicacionesYEndpoints.md` | Este documento |

**Modificados (9):**

| Archivo | Cambio |
|---|---|
| `src/NutriApp.Domain/Motor/parametros_motor.json` | Secciones `explicaciones` y `advertencias` |
| `src/NutriApp.Domain/Motor/CatalogoMotor.cs` | Búsqueda por Id; datos de los platos para mostrarlos (`DatosPlato`) |
| `src/NutriApp.Api/Controllers/RecomendacionesController.cs` | Menú, elegir y explicación en alternativas; usa la base común |
| `src/NutriApp.Api/Controllers/CuentaController.cs` | Mis datos incluye registros y elecciones |
| `src/NutriApp.Api/Contratos/ContratosMotor.cs` | `explicacion` en cada alternativa |
| `src/NutriApp.Api/Contratos/Contratos.cs` | Mis datos con registros y elecciones |
| `src/NutriApp.Api/NutriApp.Api.http` | Peticiones 6e a 6l |
| `tests/NutriApp.Tests/Motor/CatalogoCsv.cs` | Lee país, tiempo, dificultad, enlace y foto de los platos |
| `tests/NutriApp.Tests/Api/ProteccionTests.cs` | Los 14 endpoints de ACT-10 a ACT-12 responden 401 sin token o con token falso |

## 6. Pruebas

**152 pruebas nuevas.** El total pasa de 222 a **374**:

| Grupo | Pruebas |
|---|---|
| Explicaciones | 36: los 20 perfiles (cada punto aparece solo si aplica y no queda ningún `{hueco}` sin llenar), el ejemplo de la Sopa de Cangrejo, combinaciones, plantillas, listas en español y categoría del IG |
| Advertencias y buscador | 28: advertencias iguales al filtro en los 20 perfiles con todo el catálogo; leche sin lácteos; plátano con diabetes; búsqueda sin tildes, filtros y páginas |
| Progreso | 18: arroz y sancocho, cantidad en palabras, estados con ±10 %, día y periodo |
| API | 42: menú, elegir (combinación, reemplazo, borrar, 409), alimentos, registros (otra persona da 404), progreso y mis datos |
| Protección | 28: 14 endpoints × (sin token, token falso) |

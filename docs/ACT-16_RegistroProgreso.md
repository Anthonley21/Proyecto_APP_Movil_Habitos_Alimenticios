# ACT-16 · Registrar (comidas y agua) y Progreso en la app

**Sprint 4 · M5: App móvil.** La app suma dos pestañas, **Registrar** y **Progreso**. Con eso queda completo el recorrido del plan: perfil → menú → elegir → registro → progreso.

**Criterio del plan:** «Registro de comidas y gráfico de progreso conectados a la API».

> El plan pedía también «gasto frente al presupuesto». No se hace porque el presupuesto en dinero se quitó del proyecto: los datasets no traen precios.

No hay cambios en la API ni en la base: se usan los endpoints que ya existían (ACT-12 y ACT-12 - 08.1).

## 1. Pestaña Registrar (pantalla 11 del prototipo)

**Comida:**

1. Se elige la comida. Por defecto sale según la hora: desayuno hasta las 10, almuerzo hasta las 15, merienda hasta las 18 y después cena.
2. Se busca el alimento o plato. La búsqueda empieza sola desde 2 letras, tras una pausa de 0,4 s.
3. La búsqueda llama a `GET /api/alimentos?buscar=…&comida=…`, que devuelve solo lo apto para esa comida, con el ícono o la foto.
4. Si el resultado choca con el perfil (alérgeno, diabetes o hipertensión), se ve la advertencia, pero igual se puede registrar: la persona ya lo comió.
5. Se elige cuántas porciones se comieron (½, 1, 1½, 2 o 3) y se ve «Se sumarán X kcal».
6. **Registrar** envía `POST /api/registros` con las porciones.
7. Abajo aparece **«Lo que registraste hoy»** (`GET /api/registros`), con **Quitar** (`DELETE`). También aparece lo elegido con «Elegir» en el menú de ACT-15.

**Agua:**

- **Lo que llevas:** cuánto llevas frente a tu meta (`GET /api/agua`), con la explicación de la meta (EFSA, actividad o la que indicó el médico).
- **Avisos:** la poca agua para la hora y, con el objetivo «bajar», las tomas antes de cada comida.
- **Sumar:** botones de **taza 200 ml**, **vaso 250 ml** y **botella 500 ml**, más una cantidad libre de 1 a 2000 ml (`POST /api/agua`).
- **El agua de hoy:** la lista de lo registrado hoy, con **Quitar**.
- **Foto:** el botón **«Registrar con foto · próximamente»** queda deshabilitado. La foto se mantiene en el diseño (ACT-07.2, decisión del 7 de diciembre). La sección 4 explica cómo implementarla.

**Peso:**

- Muestra el peso actual, que es el del perfil o el último registrado.
- Se escribe el peso de hoy, con coma o punto, y se guarda con `POST /api/peso`.
- Hay un solo peso por día: si se guarda otro, reemplaza al de hoy.
- Si tocaba ajustar la meta y faltan pesos, se muestra el mensaje de la calibración (ACT-12 - 08.1).
- El historial está en Progreso.

## 2. Pestaña Progreso (pantalla 12 del prototipo)

**Hoy:**

- kcal consumidas frente a la meta, con el % y una barra que cambia de color si te pasas;
- el estado del día: «Te faltan…», «¡Vas dentro de tu meta!» o «Pasaste tu meta por…».

**Detalle del día:**

- **Nutrientes:** proteína, carbohidratos y grasa frente a la meta, más el sodio frente a los 2000 mg de la OMS y los azúcares.
- **Por comida:** las kcal de cada una de las 4 comidas frente a su meta.
- **Agua de hoy:** lo que llevas frente a tu meta.

**Últimos 7 días** (`GET /api/progreso`): una barra por día, cuántos días quedaron dentro de la meta (±10 %) y el promedio de kcal.

**Peso:** el peso actual y el historial de la semana. Se registra en **Registrar → Peso**.

**Navegación:** `//inicio` tiene ahora 4 pestañas: **Hoy · Registrar · Progreso · Perfil**. Los íconos nuevos son `tab_registrar.svg` y `tab_progreso.svg`.

**Arreglo en Android:** `MainActivity` ahora arranca con `Maui.MainTheme.NoActionBar` en lugar de `Maui.SplashTheme`. Con el tema de bienvenida, la barra de pestañas a veces se creaba antes del cambio al tema de Material, y la app se cerraba con el error *«This component requires that you specify a valid TextAppearance attribute»*.

## 3. Pruebas

| Archivo | Qué prueba | Pruebas |
|---|---|---|
| `Movil/RegistroProgresoTests.cs` | ViewModels con un servidor falso: comida según la hora, buscador (filtro por comida, advertencias, 1 letra no busca), porciones y kcal, registrar, quitar, sin perfil, agua (vaso, cantidad inválida, foto «próximamente»), peso (modo, enviar, inválido), progreso (día, macros, comidas, agua, semana, peso), textos del estado. | 27 |
| `Api/AppMovilRegistroProgresoTests.cs` | Criterio de ACT-16 contra la API real: buscar «arroz» → registrar 1½ porciones → agua 250 + 330 ml → progreso → peso 69,5 en Registrar y visto en Progreso → quitar; y lo elegido en el menú aparece en Registrar y en Progreso. | 2 |

**Total esperado:** 699 + 29 = **728 pruebas**.

## 4. Registro de agua con foto: cómo implementarlo

**Qué hay hoy:**

- **Investigación:** existe, pero no hay un modelo listo para usar que diga «cuántos ml tomaste». Mottaghi et al. (ICCV 2017) estiman, con una sola foto, el volumen del recipiente y qué fracción está llena. Para eso publicaron el dataset COQE: unas 5000 fotos de más de 10 000 recipientes, etiquetadas con volumen y contenido. También hay trabajos de robótica que segmentan el líquido y luego estiman el volumen con una red neuronal (Schenck y Fox, 2016; recipientes de laboratorio, 2024). Todos usan recipientes y condiciones controladas.
- **Apps comerciales:** algunas, como *Water AI*, ya estiman la bebida con una foto, pero piden que la persona revise y confirme la cantidad.
- **Lo que mejor funciona fuera del laboratorio:** las botellas y vasos «inteligentes» con sensores, que miden el nivel con un error de alrededor del 3 % en 24 h. Eso es hardware, no una foto.

**Propuesta para NutriApp (híbrida, encaja con la base que ya existe):**

1. La persona elige el **tipo de recipiente**: la tabla `TiposRecipiente` ya guarda la capacidad. Después toma **una foto antes de beber**.
2. Un **modelo de visión** responde solo dos cosas fáciles de ver: ¿es agua?, y ¿qué fracción del recipiente está llena (¼, ½, ¾, lleno)?
   - Para la primera versión, sirve un modelo multimodal por API, como Claude, GPT o Gemini con visión, y una respuesta en JSON.
   - Más adelante se puede entrenar un modelo propio con COQE más fotos propias.
3. Se calcula **ml estimados = capacidad × fracción**. El registro queda como `por_confirmar` y la persona confirma o corrige: se guardan por separado lo estimado y lo confirmado, como ya está en el diseño. Si la foto no es agua, el registro queda `rechazado`.
4. **Contra duplicados:** el hash exacto, el hash perceptual y la fecha EXIF (sin GPS), que ya están en `FotosAgua`.
5. **Privacidad (LOPDP):** la foto se borra tras el análisis. Si se usa un servicio externo, hay que pedir el consentimiento explícito para enviarla.

**Dónde va el trabajo:**

- **En la app:** `MediaPicker.CapturePhotoAsync` y la pantalla de confirmación.
- **En la API:** `POST /api/agua/foto` (recibe la foto, calcula los hashes, llama al modelo y crea el registro `por_confirmar`) y `PUT /api/agua/{id}/confirmar`.

**Cuándo:** después del Hito 4. Para el artículo, conviene presentarlo como trabajo futuro con esta arquitectura.

### Referencias

- **Mottaghi, Schenck, Fox y Farhadi.** *See the Glass Half Full: Reasoning about Liquid Containers, their Volume and Content.* ICCV 2017. https://arxiv.org/abs/1701.02718
- **Schenck y Fox.** *Visual Closed-Loop Control for Pouring Liquids.* 2016. https://arxiv.org/abs/1610.02610
- ***Vision-based robot manipulation of transparent liquid containers in a laboratory setting.*** 2024. https://arxiv.org/abs/2404.16529
- ***Monitoring fluid intake by commercially available smart water bottles.*** Scientific Reports 12:4402, 2022. https://pmc.ncbi.nlm.nih.gov/articles/PMC8924188

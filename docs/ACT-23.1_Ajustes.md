# ACT-23.1 · Ajustes a los avisos y a la pestaña Agua

Versión de la app: **0.23.1** (build 8).

## 1. La ventana del aviso, a la medida del mensaje

- La tarjeta ya no ocupa toda la pantalla: mide lo que mide su contenido. Un aviso corto es una tarjeta pequeña.
- Arriba lleva un encabezado pequeño, «📣 Aviso de NutriApp».
- Solo el mensaje se desplaza, y únicamente si es muy largo: hasta la mitad de la pantalla en vertical y el 38 % en horizontal.
- Con **2 botones** van lado a lado; si uno es principal, queda a la derecha. Con 1 o 3 botones van uno debajo del otro.
- El fondo oscuro es un poco más claro que antes.
- La vista previa de la página de administración se ve igual que la ventana de la app.

Archivos: `Vistas/AvisoPage.xaml(.cs)`.

## 2. Pestaña Agua rediseñada

- **Encabezado azul claro** con un anillo de progreso, que muestra «3 de 8» en el centro, y el resumen «Hoy llevas 3 vasos de 8 vasos» junto con el estado.
- **Vasos dibujados a mano** (`Vistas/DibujoAgua.cs`):
  - Antes eran `Path` dentro de un `FlexLayout`: quedaban corridos a la izquierda, el primero se recortaba y dejaban un hueco debajo.
  - Ahora se reparten centrados y cambian de tamaño para caber. Si no caben, van en 2 filas.
  - El agua tiene degradado, una ola arriba y un brillo.
  - El siguiente vaso por llenar tiene el borde punteado. Los vasos extra, después de la meta, tienen el borde verde.
- **Animación:** al sumar un vaso, el agua sube en el vaso nuevo y el anillo avanza a la vez.
- En la lista «Vasos de hoy», cada vaso lleva una gota dentro de un círculo.
- Nunca se muestra una cantidad en ml: se cuentan vasos.

Archivos: `Vistas/AguaPage.xaml(.cs)` (de ACT-18/22) y `Vistas/DibujoAgua.cs` (nuevo).

## 3. Avisos para correos específicos

«A quién va» tiene ahora 3 opciones:

1. A todos.
2. Solo a quienes llevan al menos N días de uso.
3. **Solo a correos específicos**, por ejemplo a tu propia cuenta para revisar el aviso antes de mandarlo a todos.

Con la tercera opción:

- Escribes un correo y presionas **Agregar** (o Enter). También puedes pegar varios separados por coma, espacio o salto de línea.
- El campo sugiere los correos de las cuentas registradas.
- Cada correo aparece como una etiqueta con **×** para quitarlo.
- Los correos que no tienen cuenta en NutriApp salen en amarillo, marcados «sin cuenta», porque a ellos no les llegará.
- En la lista de avisos, la columna «Público» muestra a qué correos va. Los que no tienen cuenta salen con ⚠️.
- Hasta 20 correos. Se guardan en minúsculas y sin repetidos.
- Para mandarlo luego a todos: editas el aviso, eliges «A todos» y guardas.

### Base de datos

Ver la sección «Migraciones» al final.

### API

- `POST/PUT /api/admin/avisos` aceptan `correos: ["a@b.com", …]`. Una lista vacía significa sin filtro.
- La lista de administración devuelve `correos` y `correosSinCuenta`.
- `GET /api/admin/avisos/participantes` devuelve los correos de las cuentas registradas. Pide la clave de administración.
- `GET /api/avisos`: un aviso con correos solo le sale a esas cuentas. La comparación no distingue mayúsculas y quita espacios.

## 4. Avisos sin botones

- Un aviso puede tener **de 0 a 3 botones** (antes, de 1 a 3).
- Si un aviso normal no tiene botones, se muestra **una sola vez**. La ventana trae una **✕** arriba a la derecha y también se cierra tocando fuera de la tarjeta.
- El servidor rechaza un aviso sin botones con «Cada vez que abre la app». La página de administración pone sola «Una sola vez» cuando quitas todos los botones.

## 5. Avisos de mantenimiento y de fin del servicio (bloquean la app)

En la página de administración, «**Tipo de aviso**» tiene 3 opciones:

1. **Normal**: la ventana de siempre.
2. **🛠️ Mantenimiento**: bloquea la app hasta que lo apagues.
3. **👋 Fin del servicio**: bloquea la app.

Los dos últimos funcionan así:

- **Salen apenas se abre la app, incluso antes de iniciar sesión.** Se muestran como una pantalla completa encima de todo.
- **No se pueden cerrar**: no tienen ✕ y el botón «atrás» no hace nada. Solo pueden tener botones que abren un enlace, por ejemplo «Más información».
- **Desaparecen solos** cuando apagas el aviso, lo borras o pasa su fecha «Hasta». La app vuelve a preguntar:
  - cada vez que vuelve al frente;
  - en mantenimiento, también cada minuto mientras la pantalla está visible;
  - y cuando la persona toca «**Volver a comprobar**» (solo en mantenimiento).
- Son para todos: se ignoran «A quién va» y «Cuántas veces».
- **Máximo 2 avisos de bloqueo activos a la vez.** El servidor rechaza un tercero.
- Mientras la app está bloqueada no salen los avisos normales.
- El botón «**Usar un texto de ejemplo**» llena el título y el mensaje según el tipo.
- Antes de guardar uno activo, la página pide confirmación.
- La vista previa muestra la pantalla completa.

**Sin internet:**
- Cuando el aviso llega, se **guarda en el celular**. Si después la persona abre la app sin internet, **le sigue saliendo**.
- Desaparece cuando la app vuelve a tener internet y el servidor dice que terminó, o cuando pasa su fecha «Hasta», aunque no haya internet.
- Un aviso de fin del servicio sin fecha «Hasta» queda guardado para siempre, hasta que la app vuelva a preguntar con internet.

**Límites:**
- Si la app **nunca** recibió el aviso (el servidor ya estaba apagado o la persona no tuvo internet desde que se publicó), no se bloquea. Un mantenimiento se anuncia mientras la API sigue encendida, antes de apagar nada.
- En el plan gratis de Render, la API puede tardar hasta un minuto en despertar. Por eso la pregunta va en paralelo, sin retrasar el arranque: la pantalla aparece apenas llega la respuesta.

**Servidor:**
- `GET /api/estado` es público, no pide sesión. Devuelve los avisos de bloqueo vigentes, como máximo 2.
- `GET /api/avisos` ya no devuelve los de bloqueo.
- Columna nueva `Avisos.Tipo` (`normal`, `mantenimiento` o `fin`; por defecto `normal`) con la restricción `CK_Avisos_Tipo`. El modelo pasa a tener 56 restricciones CHECK.

**App:**
- `EstadoServicio` y `BloqueoViewModel` (en Core).
- `BloqueoPage` y `PresentadorBloqueo` (en la app).
- `AppShell` pregunta al arrancar y `App` pregunta al volver al frente.

## Migraciones

Son dos:

1. `AvisosCorreos` (ya creada) agrega la columna `Correos`, que puede quedar vacía.
2. `AvisosTipo` agrega la columna `Tipo`; los avisos que ya existen quedan como `normal`.

```
dotnet ef migrations add AvisosTipo --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api --output-dir Persistencia/Migraciones
dotnet ef database update --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api
```

`database update` aplica las que falten. No tocan otros datos.

## Pruebas nuevas

`Api/AvisosTests.cs` (14 casos nuevos):
- Correos: solo para esas cuentas; sin correos es para todos; se muestran y se marcan los que no tienen cuenta; participantes; correos inválidos (3 casos); máximo 20; quitar la lista al editar.
- Sin botones, solo «una sola vez» (reemplaza a «Pide de 1 a 3 botones»).
- Bloqueo: sale sin sesión y no en los avisos normales; estado vacío; no se puede cerrar (2 casos); tipo desconocido; máximo 2 activos.

`Movil/BloqueoAppTests.cs` (10 casos):
- Se revisa sin sesión.
- Se desbloquea cuando el servidor ya no lo manda.
- Sin internet no cambia nada.
- Con bloqueo no salen avisos normales.
- Un aviso sin botones sí sale.
- La pantalla solo tiene botones de enlace.
- «Volver a comprobar».
- Sigue saliendo al abrir la app sin internet.
- Se borra lo guardado cuando el servidor dice que terminó.
- Lo guardado deja de salir al pasar su fecha «Hasta».

`ModeloDatosTests`: 56 restricciones CHECK.

<!-- detalle anterior de las pruebas de correos -->
## Pruebas de correos (8 casos en `Api/AvisosTests.cs`)

- Con correos, solo le sale a esas cuentas.
- Sin correos, es para todos.
- La administración muestra los correos y marca los que no tienen cuenta; el endpoint de participantes los lista.
- Rechaza correos inválidos (3 casos).
- Acepta hasta 20 correos y rechaza 21.
- Al editar se puede quitar la lista de correos.

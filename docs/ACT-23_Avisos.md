# ACT-23 · Avisos y comunicados

El equipo publica avisos desde una página web y la app los muestra en una ventana encima de todo. La app no sabe de
antemano qué avisos existen: dibuja lo que manda el servidor.

## Qué guarda cada aviso

| Campo | Qué es |
| --- | --- |
| Título y mensaje | El mensaje admite saltos de línea. |
| Botones (1 a 3) | Texto, acción (`cerrar`, `enlace` con una dirección `https://`, o `pestana`: `hoy`, `registrar`, `agua`, `progreso`, `miperfil`) y estilo (`principal` verde o `secundario` con borde). |
| Desde / hasta | Vacío = desde ya / sin fin. |
| Días mínimos de uso | 0 = a todos. Si no, solo a quienes registraron comida, agua verificada o peso en al menos ese número de días distintos. |
| Frecuencia | Una sola vez, o cada vez que abre la app hasta que toque un botón. |
| Activo | Apagado no se muestra a nadie y conserva sus respuestas. |

## Base de datos

Dos tablas nuevas; no cambia ninguna existente:

- `Avisos`: los avisos (los botones van en `BotonesJson`).
- `AvisosRespuestas`: qué hizo cada persona con cada aviso (lo vio o qué botón tocó). Con una fila aquí, el aviso
  ya no le vuelve a salir. Se borra sola si la persona elimina su cuenta.

**Crear y aplicar la migración** (desde la carpeta del proyecto, con la conexión a Neon en los secretos de usuario):

```powershell
dotnet ef migrations add Avisos --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api --output-dir Persistencia/Migraciones
dotnet ef database update --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api
```

## API

| Endpoint | Quién | Qué hace |
| --- | --- | --- |
| `GET /api/avisos` | App (token) | Avisos pendientes para la persona. |
| `POST /api/avisos/{id}/respuesta` | App (token) | Guarda el botón tocado (`{"boton": 0}`). |
| `POST /api/avisos/{id}/visto` | App (token) | Avisos de una sola vez: ya se mostró. |
| `GET/POST /api/admin/avisos`, `PUT/DELETE /api/admin/avisos/{id}` | Equipo | Administración. Cabecera `X-Clave-Admin`. |

**Configurar en Render** (Environment): variable `Admin__Clave` con una clave larga (24 caracteres o más). Sin ella,
la administración responde 404. La clave nunca va en el repositorio ni en el chat.

## Página de administración

`https://nutriapp-espe.onrender.com/admin/avisos.html` (o `/admin`). Pide la clave y la guarda solo mientras la
pestaña está abierta. Tiene la lista de avisos con su estado (activo, programado, terminado o apagado) y cuántas
personas tocaron cada botón, el formulario para crear o editar, y una vista previa de cómo se verá en el celular.

## En la app

- La ventana sale al abrir Hoy y al terminar la guía de la primera vez; nunca encima de la guía ni de otro aviso.
- Cada aviso sale una vez por sesión. Si la persona lo cierra con «atrás» sin tocar un botón, vuelve a salir la
  próxima vez que abra la app (salvo los de una sola vez).
- Al tocar un botón: se guarda la respuesta, se cierra la ventana y se hace la acción (abrir el enlace en el
  navegador o ir a la pestaña).

## Ejemplo: la encuesta del día 14

Título «¿Nos ayudas con una encuesta?», mensaje con el agradecimiento, botón 1 «Responder encuesta» (enlace al
formulario, principal) y botón 2 «Ahora no» (cerrar, secundario). Días mínimos de uso: 14. Frecuencia: hasta que
toque un botón.

## Pruebas nuevas

- `Api/AvisosTests`: clave de administración, botones y su validación, fechas, días de uso, una sola vez frente a hasta tocar un botón, editar y borrar.
- `Movil/AvisosAppTests`: cuándo se muestra la ventana (nunca encima de la guía), qué hace cada botón y que Hoy revise los avisos.

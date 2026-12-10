# ACT-16 · Campo de foto de los alimentos

Hasta ahora, solo los platos tenían foto (la de su receta, ACT-12 - 12.1); los alimentos mostraban el ícono de su grupo. Esta entrega **prepara la base de datos** para que los alimentos también puedan tener foto referencial. Las columnas quedan **vacías**: las fotos se cargan en una entrega posterior, y mientras tanto la app sigue mostrando el ícono del grupo.

## 1. Base de datos

La tabla `Alimentos` tiene 3 columnas nuevas, todas opcionales:

| Columna | Tipo | Qué guarda |
|---|---|---|
| `ImagenUrl` | text | Foto (https) |
| `ImagenCredito` | varchar(300) | Autor · licencia · sitio |
| `ImagenFuenteUrl` | text | Página de la foto, con su autor y licencia |

**Reglas CHECK nuevas:**

- `CK_Alimentos_ImagenUrl`: la dirección es nula o empieza con `https://`.
- `CK_Alimentos_ImagenCredito`: si hay foto, hay crédito, y si no hay foto, no hay crédito (las fotos con licencia libre exigen citar al autor).

**Modelo:** queda con 27 tablas, 209 campos, 35 claves foráneas y 52 reglas CHECK. Falta actualizar el diagrama y el diccionario de ACT-03.

**Migración:** `ImagenesAlimentos`. La generas tú con `dotnet ef migrations add` (ver la guía). No borra ni cambia datos.

**CSV:** `datos/bd/Alimentos.csv` tiene las 3 columnas al final, vacías, y `cargar_catalogo.sql` las incluye, para que una base nueva se cargue igual.

## 2. API y app

**En la API:**

- Si un alimento tiene foto válida (https y con crédito), sale en `imagen` en el buscador (`/api/alimentos`), el detalle de un alimento, las tarjetas del menú y de las alternativas, y las partes de una combinación (que usa la foto de su base). Si no, `imagen` trae el ícono del grupo, como ahora.
- `imagenUrl` sigue siendo **solo la foto de un plato**, como dice el contrato.

**En la app no hay cambios.** Ya muestra `imagen.url` cuando viene, con el ícono debajo, y el crédito en la tarjeta de la comida.

## 3. Pruebas

| Archivo | Qué prueba | Pruebas |
|---|---|---|
| `Motor/ImagenesAlimentosTests.cs` (nuevo) | Foto válida (https y con crédito) o ícono; un alimento o una combinación usa la foto de su base; si el catálogo trae fotos, son https, de fuentes libres y con crédito. | 7 |
| `Api/ImagenesApiTests.cs` (ACT-12 - 12.1, ajustada) | Los alimentos traen foto **o** ícono según la base; `imagenUrl` solo en platos. | igual |
| `ModeloDatosTests.cs` (ACT-03, ajustada) | El modelo tiene ahora 52 reglas CHECK (antes 50). | igual |

Las pruebas valen con las columnas vacías (ahora) y llenas (cuando se carguen las fotos).

**Total esperado:** 728 + 7 = **735**.

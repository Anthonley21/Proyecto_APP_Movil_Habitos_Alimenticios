# ACT-07.2 · Base de datos del registro de agua con foto

**Pedido de la revisión.** Registrar el agua que toma la persona con una **foto** que se analiza para estimar los
ml, usando la fecha de los metadatos de la foto (EXIF), sin aceptar la misma foto dos veces, y con recordatorios
para tomar agua. Esta actividad cubre **solo la base de datos**. El análisis de la foto, la API y las
notificaciones de la app van en actividades aparte.

**Decisiones:**
- **Una sola foto, antes de tomar.** Se asume que toma lo que se ve en el recipiente, y la persona confirma o
  corrige la cantidad.
- **Solo agua.** El análisis no distingue con fiabilidad una bebida de otra, así que las demás no cuentan.
- **La imagen no se guarda en PostgreSQL.** Va a un almacenamiento de archivos y se borra después del análisis.
  En la base quedan sus huellas (hashes) y metadatos. **No se guarda el GPS.** Así se cumple la minimización de
  datos de la LOPDP y no se llena Neon (0,5 GB en el plan gratuito).

## Tablas nuevas

| Tabla | Qué guarda | Relación |
|---|---|---|
| `TiposRecipiente` | Catálogo: Vaso 250 ml, Taza 240, Botella pequeña 500, Tomatodo 750 (los carga la migración) | — |
| `RegistrosAgua` | Cada vez que toma agua: cuándo, día, ml **confirmados**, origen (`foto`/`manual`), estado (`por_confirmar`/`confirmado`/`rechazado`) | N a 1 con el perfil |
| `FotosAgua` | Huellas de la foto (SHA-256 y hash perceptual), fecha EXIF, marca y modelo del teléfono, tamaño, y lo que **estimó** el análisis (recipiente, ml, % de llenado, si es agua, confianza, modelo usado) | 1 a 1 con el registro |
| `RecordatoriosAgua` | Recordatorios encendidos o no, hora de inicio y de fin, cada cuántos minutos | 1 a 1 con el perfil |

Además, `PerfilesUsuario.MetaAguaMl` (opcional) guarda la meta que indique el médico, por ejemplo si le
restringen los líquidos por un problema del corazón o del riñón. Si está vacía, se usa la meta general.

**Lo que se calcula y no se guarda:**
- **Meta general:** la EFSA recomienda 2,0 L/día de agua total para mujeres y 2,5 L para hombres. Como el
  20–30 % viene de los alimentos, de bebida quedan **1,6 L y 2,0 L**. Está en `parametros_motor.json`, sección
  `hidratacion`.
- **Total del día:** suma de los registros `confirmado`.

## Cómo se evita la misma foto varias veces

| Capa | Qué detecta | Dónde |
|---|---|---|
| SHA-256 del archivo | El mismo archivo subido otra vez | **Base:** `UNIQUE (PerfilId, HashSha256)` |
| Fecha de toma (EXIF) | Dos registros con la misma foto o con fotos tomadas en el mismo instante | **Base:** `UNIQUE (PerfilId, FechaTomaExif)` |
| Hash perceptual (64 bits) | La misma imagen reenviada, recortada o recomprimida (el archivo cambia, la imagen no) | **API** (actividad siguiente): 6 bits distintos o menos con las fotos de los últimos 30 días |
| Foto reciente | Fotos viejas de la galería | **API:** la fecha EXIF debe ser de los últimos 15 minutos |

Otra persona **sí** puede subir una foto con el mismo hash: las restricciones son por persona.

**Un dato repetido a propósito.** `FotosAgua.PerfilId` repite el perfil del registro, porque las restricciones
UNIQUE lo necesitan en la misma tabla. Para que nunca quede distinto del registro, la base usa una **FK compuesta**:
`(RegistroAguaId, PerfilId)` apunta a `RegistrosAgua (Id, PerfilId)`. Una foto con otro perfil es rechazada por
la propia base.

## Restricciones (CHECK)

13 nuevas, con lo que el modelo llega a 31:
- `RegistrosAgua`:
  - cantidad de 1 a 2000 ml o vacía;
  - origen y estado limitados a sus valores;
  - un registro `confirmado` siempre tiene cantidad.
- `FotosAgua`:
  - el hash tiene exactamente 32 bytes;
  - ml estimados de 0 a 2000;
  - % de llenado de 0 a 100;
  - confianza de 0 a 1;
  - dimensiones y tamaño mayores que 0.
- `RecordatoriosAgua`: intervalo de 30 a 240 minutos; hora de fin después de la de inicio.
- `TiposRecipiente`: volumen de 50 a 2000 ml.
- `PerfilesUsuario`: meta de agua de 500 a 5000 ml, o vacía.

**Borrado:** al borrar la cuenta se borran en cascada los registros de agua, sus fotos y los recordatorios.
**Mis datos** (LOPDP) los incluye, sin los hashes.

## Pruebas

- **`AguaModeloTests` (7):** revisan el modelo de EF Core, sin base de datos:
  - los índices únicos;
  - la FK compuesta;
  - el borrado en cascada;
  - que no haya columna para la imagen ni para el GPS;
  - los CHECK;
  - los 4 recipientes;
  - que los límites coincidan con `parametros_motor.json`.
- **`HidratacionTests` (13):** meta diaria, foto reciente y distancia de Hamming.
- **`ModeloDatosTests`:** pasa de 15 a 19 tablas, de 23 a 27 FK y de 18 a 31 CHECK.
- **`datos/bd/pruebas/act07_2_restricciones_agua.sql`:** prueba las restricciones en **PostgreSQL real**. La base
  en memoria de las pruebas de la API no aplica las restricciones UNIQUE ni las FK, por eso esta prueba aparte.
  - Se ejecuta en una **rama de Neon**.
  - Resultado esperado: **12 filas `OK`**.
  - Al final borra los usuarios de prueba.
  - Se probó con PostgreSQL 16 y las tablas equivalentes: 12 de 12 OK.

Total esperado de `dotnet test`: **394** (374 + 20). Si ya está la ACT-06.2, son **401**.

## Archivos

| Archivo | |
|---|---|
| `src/NutriApp.Domain/Entidades/TipoRecipiente.cs`, `RegistroAgua.cs`, `FotoAgua.cs`, `RecordatorioAgua.cs` | Nuevos |
| `src/NutriApp.Domain/Entidades/PerfilUsuario.cs` | `MetaAguaMl` |
| `src/NutriApp.Domain/Motor/Hidratacion.cs` | Nuevo: parámetros, meta, foto reciente, Hamming |
| `src/NutriApp.Domain/Motor/parametros_motor.json` | Sección `hidratacion` |
| `src/NutriApp.Infrastructure/Persistencia/ConfiguracionModelo.cs` | Las 4 tablas, CHECK, índices, FK compuesta y datos iniciales |
| `src/NutriApp.Infrastructure/Persistencia/NutriAppDbContext.cs` | 4 `DbSet` |
| `src/NutriApp.Api/Contratos/Contratos.cs`, `Controllers/CuentaController.cs` | Mis datos con el agua |
| `tests/NutriApp.Tests/AguaModeloTests.cs`, `Motor/HidratacionTests.cs` | Nuevos |
| `tests/NutriApp.Tests/ModeloDatosTests.cs` | Conteos |
| `datos/bd/pruebas/act07_2_restricciones_agua.sql` | Nuevo |
| **Migración `RegistroAgua`** | La generas tú con `dotnet ef migrations add` (ver la guía) |

## Importante: la API y Neon

Esta migración solo **agrega**: 4 tablas nuevas y 1 columna opcional. No borra ni cambia nada. Pero mientras no
se aplique en Neon, la API conectada a Neon **falla al leer los perfiles**: el modelo espera la columna
`MetaAguaMl` y en la base todavía no existe. Hay dos opciones:
- **Aplicarla en Neon al aceptar el pull request.** Es segura porque solo agrega.
- **Trabajar contra una rama de Neon** hasta el final, y aplicar todo junto.

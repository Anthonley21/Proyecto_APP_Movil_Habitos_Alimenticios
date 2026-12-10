# ACT-19 · APK para el Hito 4, recordatorios de agua y fotos sin repetir

**Objetivo:** entregar NutriApp como un archivo `.apk` que se instala en cualquier celular Android 6.0 o superior y funciona con la API publicada en Render, sin la PC.

## Qué se cambió

| Archivo | Cambio |
|---|---|
| `src/NutriApp.Mobile/NutriApp.Mobile.csproj` | Id de la app `ec.edu.espe.nutriapp`, versión **1.0.0 (4)**. En Release para Android: formato `.apk`, un solo APK para celulares (`arm64`) y emuladores (`x64`), y firma con la llave de NutriApp cuando existe. |
| `src/NutriApp.Mobile/NutriApp.Mobile.csproj` | `JsonSerializerIsReflectionEnabledByDefault = true`. En Release el recorte de código apaga la lectura de JSON por reflexión, y la app no podría leer ninguna respuesta de la API. |
| `Resources/AppIcon/appicon.svg`, `appiconfg.svg` | Ícono de la app: la hoja blanca de la pantalla de bienvenida sobre el verde de NutriApp (antes era el ícono morado de .NET). |
| `Resources/Splash/splash.svg` | Pantalla al abrir la app: la hoja en lugar del logo «.NET». |
| `Mobile.Core/Agua/RecordatorioAgua.cs` (nuevo) | `IAvisosAgua` y el cálculo del próximo aviso (de la hora de inicio a la de fin, cada X minutos; si ya pasó el último, mañana). |
| `Mobile.Core/ViewModels/RecordatoriosAguaViewModel.cs` (nuevo) | Tarjeta «Recordarme tomar agua»: lee y guarda la configuración con `GET`/`PUT api/agua/recordatorios` (la API existía desde ACT-12) y programa o cancela los avisos. Pide el permiso de notificaciones antes de guardar. |
| `Mobile.Core/Api/ClienteNutriApp.cs`, `ContratosRegistro.cs` | Llamadas y contratos de los recordatorios. |
| `Platforms/Android/AvisosAguaAndroid.cs` (nuevo) | Avisos con `AlarmManager`: una alarma para el próximo aviso; al sonar se muestra la notificación y se programa la siguiente. Funciona con la app cerrada, sin internet y tras reiniciar el celular. |
| `Platforms/Android/MainActivity.cs` | Al tocar el aviso se abre la pestaña Agua (con la cámara). |
| `Platforms/Android/AndroidManifest.xml` | Permisos `POST_NOTIFICATIONS` y `RECEIVE_BOOT_COMPLETED`. |
| `Platforms/Android/Resources/drawable/ic_aviso_agua.xml` (nuevo) | Gota para la barra de estado. |
| `Vistas/AguaPage.xaml(.cs)`, `MauiProgram.cs` | La tarjeta en la pestaña Agua y el registro de los servicios. |
| `tests/.../Movil/RecordatoriosAguaTests.cs` (nuevo) | 16 pruebas: horario de los avisos, textos, encender, apagar, sin permiso y horas inválidas. |
| `Mobile.Core/Agua/HuellaFoto.cs` (nuevo), `Platforms/Android/HuellaFotoAndroid.cs` (nuevo) | Huella de la foto en el teléfono: SHA-256, fecha de toma, marca y modelo del EXIF, tamaño y hash perceptual (dHash 9×8). La imagen no sale del teléfono. |
| `Mobile.Core/ViewModels/RegistrarViewModel.cs` | Una foto de la galería que no es de hoy se rechaza antes de analizarla; la huella va con el registro. |
| `Api/Contratos/ContratosAguaPeso.cs`, `Api/Controllers/AguaController.cs` | `POST api/agua` recibe la huella (`foto`), la guarda en `FotosAgua` (tabla de ACT-07.2, sin cambios en la base) y responde **409** si la foto ya se usó o **400** si no es de hoy. |
| `Dockerfile` | `TZ=America/Guayaquil`: en Render «hoy» es el día de Ecuador (antes era UTC y desde las 19:00 lo registrado caía en «mañana»). |
| `scripts/generar-apk.ps1` (nuevo) | Crea la llave la primera vez, compila en Release y deja `entregas\NutriApp-Hito4.apk`. |
| `.gitignore` | `*.apk`, `*.aab`, `*.keystore`, `*.jks` y `entregas/` no se suben. |
| `README.md` | Cómo generar el APK. |

La app ya apunta a Render (`ConfiguracionApi.Modo = Render`, `https://nutriapp-espe.onrender.com/`), con 90 segundos de espera porque el plan gratuito tarda en despertar.

## Recordatorios de agua

En la pestaña **Agua**, la tarjeta **«Recordarme tomar agua»**: interruptor, **desde** y **hasta** qué hora, y **cada cuánto** (30 min a 4 h; por defecto de 08:00 a 20:00 cada 2 horas, 7 avisos al día). Al tocar **Guardar recordatorios**:

1. La primera vez Android pide permiso para enviar notificaciones (Android 13 o más). Si se niega, no se guarda y se explica cómo activarlo en Ajustes.
2. La configuración se guarda en la cuenta (`PUT api/agua/recordatorios`), así que al reinstalar la app o entrar en otro celular se vuelve a programar sola.
3. El celular muestra «Es hora de un vaso de agua 💧 · Toma tu vaso y regístralo con una foto en NutriApp.» en ese horario. Al tocarlo se abre la pestaña Agua con la cámara.

Los avisos no son exactos al minuto: Android puede retrasarlos unos minutos para ahorrar batería (no se pide el permiso de alarmas exactas).

**Pruebas:** 735 + 22 + 5 + 2 + 17 (ACT-18) + 29 (ACT-19: 16 de recordatorios, 7 de la app y 6 de la API para fotos repetidas) = **810** con `dotnet test`.

## Fotos de agua sin repetir

Antes, la misma foto de la galería se podía elegir varias veces y cada vez sumaba un vaso. Ahora:

| Caso | Dónde se revisa | Respuesta |
|---|---|---|
| Foto de la galería que no es de hoy (fecha del EXIF) | Teléfono y API | «Esa foto no es de hoy. Elige una foto que hayas tomado hoy o toma una nueva.» |
| El mismo archivo otra vez (SHA-256) | API | 409 · «Ya usaste esta foto para registrar agua. Toma una foto nueva de tu vaso con agua.» |
| La misma foto guardada otra vez (misma fecha de toma del EXIF) | API | 409 |
| Imagen sin EXIF (captura de pantalla, descargada) casi igual a una anterior (hash perceptual, 4 bits o menos de 64) | API | 409 |

El hash perceptual solo se compara cuando la foto no trae fecha: dos fotos reales del mismo vaso en la misma mesa se parecen mucho y sí deben contar. La base de datos ya tenía la tabla `FotosAgua` con estos campos y los índices únicos (perfil + SHA-256, perfil + fecha de toma) desde ACT-07.2; no hay migración.

**Hay que volver a desplegar la API en Render** (Manual Deploy) después del merge.

## Generar el APK

Desde la raíz del repo, en PowerShell:

```powershell
.\scripts\generar-apk.ps1
```

- **La primera vez** pide una contraseña nueva y crea la llave en `D:\APP_Habitos\claves\nutriapp.keystore` (fuera del repo). Guarda la contraseña y una copia de la llave: para publicar una actualización de la app hay que firmarla con la misma llave.
- **Las siguientes veces** solo pide la contraseña.
- Si no hay JDK o no se quiere crear la llave: `.\scripts\generar-apk.ps1 -SinFirma` (se firma con la llave de depuración de .NET; se instala igual).

Si PowerShell no deja ejecutar scripts: `Set-ExecutionPolicy -Scope Process Bypass` y se vuelve a correr.

Resultado: `entregas\NutriApp-Hito4.apk`.

## Instalar

- **Emulador o celular por USB:** `adb install -r entregas\NutriApp-Hito4.apk`
- **Celular sin cable:** enviar el `.apk` (Drive, WhatsApp, correo), abrirlo en el celular y permitir «Instalar apps desconocidas» para esa aplicación.

El id cambió a `ec.edu.espe.nutriapp`, así que se instala aparte de la versión de depuración (`com.companyname.nutriapp.mobile`); esa se puede desinstalar.

## Prueba antes de entregar

Antes de abrir la app, entrar una vez a `https://nutriapp-espe.onrender.com/api/salud/bd` para despertar la API.

| # | Prueba | Esperado |
|---|---|---|
| 1 | Crear cuenta e iniciar sesión | Entra a Hoy |
| 2 | Completar el perfil | Muestra kcal del día |
| 3 | Hoy: ver el menú y cambiar una alternativa | 3 a 5 opciones por comida, kcal enteras que suman |
| 4 | Registrar una comida | Aparece en el progreso |
| 5 | Agua: foto de un vaso, taza o botella | «Listo: verificamos que tomaste agua», suma 1 vaso |
| 6 | Agua: foto sin envase | «No pudimos reconocer un vaso, taza o botella…», no suma |
| 7 | Registrar peso | Se ve en Progreso |
| 8 | Cerrar la app y volver a abrirla | Sigue la sesión |
| 9 | Agua: encender recordatorios cada 30 min, desde ahora | Pide permiso; a los ~30 min llega el aviso; al tocarlo abre Agua |
| 10 | Agua: elegir de la galería la misma foto dos veces | La segunda: «Ya usaste esta foto…», no suma |
| 11 | Agua: elegir de la galería una foto de otro día | «Esa foto no es de hoy…» |

## Limitaciones

- Solo Android (el reconocimiento del agua usa ML Kit, que es de Android).
- La primera petición después de 15 minutos sin uso tarda cerca de un minuto (plan gratuito de Render).
- El agua se reconoce mejor con el envase solo, cerca, de lado y con buena luz.

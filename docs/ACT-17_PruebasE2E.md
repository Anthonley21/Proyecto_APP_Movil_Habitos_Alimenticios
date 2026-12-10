# ACT-17 · Pruebas de extremo a extremo (E2E)

**Plan:** pruebas de extremo a extremo en emulador y celular físico con perfiles de bajar, mantener y subir de peso,
diabetes, alergia y presupuesto bajo. **Entregable:** casos de prueba ejecutados y errores registrados en GitHub Issues.

## 1. Qué se prueba

La app completa, como la usaría una persona: crear cuenta → perfil → menú de hoy → alternativas y «¿Por qué?» → elegir
→ registrar comida, agua y peso → progreso → cerrar e iniciar sesión, más el caso sin conexión.

Los casos están en la hoja **ACT-17 · Casos de prueba E2E** (Claude Sheets, descargable como .xlsx):

- **Perfiles:** los 6 perfiles, con los datos que se escriben en la app y la meta de energía que debe salir (calculada con
  el motor: Mifflin-St Jeor × actividad + ajuste del objetivo, con el mínimo de 1200 kcal en mujeres y 1500 en hombres).
- **Casos:** 27 casos (E2E-01 a E2E-27) con pasos, resultado esperado y una columna de resultado para el **emulador** y
  otra para el **celular**, más la columna Issue.

| Perfil | Datos | Meta kcal/día | Qué comprueba |
|---|---|---|---|
| P1 Bajar de peso | Mujer, 30 años, 160 cm, 70 kg, ligera | 1410 | Déficit de 500 kcal; flujo completo |
| P2 Mantener | Hombre, 23 años, 172 cm, 70 kg, moderada | 2581 | Meta = gasto calculado |
| P3 Subir de peso | Hombre, 25 años, 180 cm, 65 kg, muy activa | 3445 | Superávit de 300 kcal; porciones grandes |
| P4 Diabetes | Mujer, 62 años, 155 cm, 66 kg, ligera, mantener | 1592 | Sin IG alto ni mucho azúcar |
| P5 Alergias | Mujer, 35 años, 165 cm, 90 kg, sedentaria, bajar; gluten, lácteos y huevo | 1414 | Ningún alérgeno, tampoco en combinaciones |
| P6 Presupuesto bajo | Mujer, 80 años, 150 cm, 45 kg, sedentaria, mantener | 1200 | Se aplica el mínimo; menú dentro del presupuesto |

**«Presupuesto bajo»** es el presupuesto de **energía** (meta en kcal ± 10 %, o ± 15 % si faltan opciones). El
presupuesto en dinero se quitó del proyecto porque los datasets no traen precios.

Las pruebas automáticas (735) ya cubren el motor y la API con 20 perfiles (ACT-14). Las E2E comprueban lo que ellas no
ven: pantallas, navegación, textos, teclado, red real y el celular.

## 2. La API en Render

Para que la app (y el APK del Hito 4) funcione en cualquier celular con internet, sin la PC encendida, la API se publica
en **Render** (plan gratuito) con el `Dockerfile` de la raíz del repo. La base sigue siendo la de Neon.

1. https://render.com → entrar con GitHub → **New → Web Service** → elegir el repo
   `Anthonley21/Proyecto_APP_Movil_Habitos_Alimenticios`.
2. **Name:** `nutriapp-api` · **Branch:** `main` · **Language:** Docker · **Instance type:** Free.
3. **Environment Variables** (los valores se pegan solo en Render, nunca en GitHub ni en el chat):

| Variable | Valor |
|---|---|
| `ConnectionStrings__NutriApp` | La misma cadena de Neon de tus user-secrets (`dotnet user-secrets list --project src/NutriApp.Api`), la de `-pooler` |
| `Jwt__Clave` | Una clave nueva y larga, por ejemplo la que da en PowerShell `[Convert]::ToBase64String((1..48 \| % { Get-Random -Max 256 }) -as [byte[]])` |

4. **Advanced → Health Check Path:** `/api/salud/bd`.
5. **Deploy.** La primera vez tarda unos minutos. Al terminar, abre `https://<tu-servicio>.onrender.com/api/salud/bd`:
   debe mostrar los conteos del catálogo (997 alimentos, 471 platos…).
6. En la app: `ConfiguracionApi.Modo = Conexion.Render` y `UrlRender` con esa dirección (termina en `/`).

**Plan gratuito:** el servicio se duerme tras 15 minutos sin uso y tarda cerca de un minuto en despertar. Por eso, en
modo Render la app espera hasta 90 s. Antes de una demostración, abre `/api/salud/bd` en el navegador para despertarlo.

**Qué hace el `Dockerfile`:** compila solo la API, el dominio y la infraestructura (la app MAUI y las pruebas quedan
fuera por `.dockerignore`), corre como usuario sin privilegios, en `Production` (sin Swagger, con HSTS y redirección a
HTTPS) y con `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, para que la API vea el HTTPS y la IP reales detrás de Render:
sin eso la redirección a HTTPS entraría en bucle y el límite de intentos de inicio de sesión sería uno solo para todos.

## 3. Cómo se conecta cada dispositivo

`src/NutriApp.Mobile/Servicios/ConfiguracionApi.cs` → `Modo`:

| Modo | Cuándo | Qué hacer |
|---|---|---|
| `Emulador` (por defecto) | Emulador de Android | Nada: llega a la PC por `10.0.2.2` |
| `CableUsb` (recomendado para el celular) | Celular conectado por USB con depuración USB | En la PC, con la API corriendo: `adb reverse tcp:5222 tcp:5222` (repetirlo si se desconecta el cable) |
| `Wifi` | Celular en la misma red que la PC | IP de la PC en `IpPcWifi` y en `network_security_config.xml`; API con `--launch-profile red`; permitir el puerto 5222 en el firewall de Windows |
| `Render` (para el APK) | Cualquier celular con internet | `UrlRender` con la dirección de Render (sección 2) |

Después de cambiar `Modo`, hay que volver a instalar la app en el dispositivo.

## 4. Registrar un error

1. En la hoja, marca el caso como **Falló** en la columna del dispositivo.
2. GitHub → Issues → New issue → **Error en prueba E2E (ACT-17)**. El formulario pide caso, perfil, dispositivo, pasos,
   esperado, obtenido y gravedad, y le pone las etiquetas `bug` y `e2e`.
3. Copia el número del issue (`#23`) en la columna **Issue** de la hoja.
4. Al corregirlo (ACT-18), el commit dice `Corrige #23` y el caso se vuelve a probar.

Etiquetas, una sola vez (o desde GitHub → Issues → Labels):

```
gh label create e2e --color 1D76DB --description "Pruebas de extremo a extremo (ACT-17)"
```

## 5. Archivos

| Archivo | Cambio |
|---|---|
| `Dockerfile`, `.dockerignore` | Imagen de la API para Render |
| `.github/ISSUE_TEMPLATE/error_e2e.yml` | Formulario de issue para errores E2E |
| `src/NutriApp.Mobile/Servicios/ConfiguracionApi.cs` | Modos `Emulador`, `CableUsb`, `Wifi` y `Render` |
| `src/NutriApp.Mobile/Platforms/Android/Resources/xml/network_security_config.xml` | Permite HTTP a la IP de la PC en modo Wi-Fi |
| `src/NutriApp.Api/Properties/launchSettings.json` | Perfil `red` (escucha en `0.0.0.0:5222`) |

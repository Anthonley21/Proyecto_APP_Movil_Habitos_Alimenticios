# ACT-13 · App móvil: base MVVM, login, registro y perfil

La app .NET MAUI ya tiene su base y las primeras pantallas del prototipo:

- bienvenida;
- crear cuenta;
- iniciar sesión;
- perfil en 3 pasos (crear o editar);
- resumen del perfil con la energía diaria.

Usa navegación con Shell, MVVM y un cliente HTTP que pone el token en cada petición.

**Criterio del plan:** un usuario nuevo se registra, inicia sesión y guarda su perfil desde el emulador. Lo comprueba
la prueba `Criterio_ACT13_registro_login_y_perfil_desde_la_app`. Esa prueba usa los mismos ViewModels y el mismo
cliente de la app contra la API completa en memoria.

## Cómo está armada

| Proyecto | Qué tiene | Por qué separado |
|---|---|---|
| `src/NutriApp.Mobile.Core` (nuevo, `net10.0`) | Contratos de la API, `ClienteNutriApp` (HTTP + token + errores), `SesionUsuario`, validaciones y los 5 ViewModels | No depende de MAUI: se prueba con xUnit en `NutriApp.Tests` sin emulador |
| `src/NutriApp.Mobile` | Pantallas XAML, `AppShell`, estilos del prototipo, `SecureStorage`, navegación con Shell y la configuración de Android | Solo la parte visual y lo propio de cada plataforma |

Flujo de pantallas (rutas de Shell):

```
//bienvenida ─ Crear cuenta ─► registro ─ (cuenta creada) ─► login ─ (token) ─► //inicio (perfil)
             └ Ya tengo cuenta ─► login                                         │
                                                         sin perfil ─► perfil (3 pasos) ◄─ Editar perfil
```

- **Sesión.** El token JWT (dura 30 minutos) se guarda cifrado con `SecureStorage` (Android Keystore). Nunca se guarda
  la contraseña. Al abrir la app, si el token sigue vigente, entra directo a `//inicio`. Si la API responde 401 o el
  token vence, vuelve a «Iniciar sesión» con el aviso «Tu sesión terminó».
- **Errores.** El cliente no lanza excepciones. Convierte las respuestas ProblemDetails de la API en mensajes junto a
  cada campo y en un mensaje general (sin conexión, 429, 500).
- **Validación.** Se usan las mismas reglas que la API, antes de enviar:
  - contraseña de Identity: 10 caracteres, mayúscula, minúscula, número y 4 caracteres distintos;
  - edad de 18 a 80 años, estatura de 100 a 250 cm y peso de 25 a 300 kg;
  - hipertensión e hipotensión no se pueden marcar juntas.

  Si la API rechaza algo, el formulario vuelve al paso del campo con su mensaje.
- **Listas fijas.** Los niveles de actividad, los objetivos y los 9 alérgenos están en `Catalogos.cs`; son los mismos de
  `parametros_motor.json` y de la tabla `Alergenos`. Las condiciones (hipoglucemia, hipotensión) se piden a
  `GET /api/condiciones`.

## Normas del prototipo aplicadas

| Pantalla | Norma |
|---|---|
| Crear cuenta | Reglas de la contraseña marcadas mientras se escribe, con ✓ además del color; botón activo solo con todo bien (Nielsen 5). Botón Mostrar y se puede pegar la contraseña (WCAG 3.3.8). Consentimiento LOPDP sin marcar por defecto. |
| Iniciar sesión | Error con texto e ícono (WCAG 3.3.1). Mismo mensaje para correo inexistente y contraseña incorrecta (OWASP API2). Aviso «Cuenta creada» (Nielsen 1). |
| Perfil | «Paso n de 3» con barra de avance. Se pide la edad, no la fecha de nacimiento (LOPDP). Rangos visibles antes de escribir y teclado numérico. Atrás vuelve un paso sin perder lo escrito (Nielsen 3). Opciones de 48 px o más (WCAG 2.5.8). |
| Todas | Colores del prototipo (texto 15:1, botón 6,4:1) y etiquetas visibles en cada campo (WCAG 3.3.2). |

## Desarrollo local

- La API corre en la PC: `dotnet run --project src/NutriApp.Api`, en `http://localhost:5222`.
- El emulador de Android llega a la PC por `http://10.0.2.2:5222`. Esto se configura en `Servicios/ConfiguracionApi.cs`.
  Para un teléfono real, cambia ahí la IP.
- Android solo permite HTTP sin cifrar hacia `10.0.2.2` y `localhost` (`Platforms/Android/Resources/xml/network_security_config.xml`).
  En iOS y Mac se permite la red local (`NSAllowsLocalNetworking`).

## Pruebas

`dotnet test` pasa de 563 a 612 pruebas (49 nuevas):

- `Movil/ClienteYSesionTests.cs` y `Movil/PantallasTests.cs` (46): cliente, sesión, validaciones y los 5 ViewModels,
  con un servidor falso;
- `Api/AppMovilFlujoTests.cs` (3): el flujo completo contra la API en memoria, una contraseña débil y un token falso.

## Pendiente (siguientes actividades)

- Pantallas Hoy, detalle, registrar comida, progreso, agua, peso y «Mis datos».
- Barra de navegación inferior con las 4 pestañas del prototipo.
- Dibujos de los 14 íconos de grupo de la ACT-12 - 12.1.

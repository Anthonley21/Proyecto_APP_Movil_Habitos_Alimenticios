# ACT-18 · Corrección de errores, agua con foto, README y arquitectura

**Plan:** corregir los errores de las pruebas E2E (ACT-17), README y diagrama de arquitectura.

## 1. Errores de ACT-17 (GitHub Issues)

| Issue | Caso | Qué pasaba | Corrección |
|---|---|---|---|
| #19 | E2E-06/07 | La meta del desayuno decía 352 kcal y la explicación 353. La opción marcaba 337 kcal, «Llevas hoy» 338 y la lista 241 + 98 = 339. | **Un solo redondeo** en la app (`TextosMenu.Entero`, 352,5 → 353, igual que las explicaciones del motor). Al elegir una combinación, sus partes se registran en **kcal enteras que suman lo mismo que la tarjeta** (`KcalEnteras`, método del mayor resto): 240 + 97 = 337. |
| #20 | E2E-10 | En Peso no se podía escribir la coma de «69,5»: el teclado numérico de Android solo aceptaba punto. | Los campos numéricos aceptan coma y punto en Android (`DigitsKeyListener` con «0123456789.,»). La app ya leía los dos. |
| #21 | E2E-21 | «Judías verdes con tomate» salía como 1½ porciones = 966 g. | **Tope de 700 g o ml por comida** al ajustar la porción (`parametros_motor.json`, `maximo_gramos_por_comida`). Si ni la porción más pequeña cabe, esa opción queda fuera si no llega a la energía. Los 20 perfiles siguen con 3 a 5 opciones por comida. El grupo «Carnes y embutidos» es correcto: el motor agrupa un plato por el grupo que más proteína le aporta, y esa receta lleva jamón. |

Además, el aviso verde de una pestaña de Registrar (por ejemplo, «+ 300 ml de agua») ya no se queda al pasar a otra.

## 2. Agua: solo con foto

Se quitaron los botones de cantidad (taza, vaso, botella y «otra cantidad»). El agua tiene ahora **su propia pestaña, en el centro de la barra de abajo (📷 Agua)**: Hoy · Registrar · **Agua** · Progreso · Perfil. Al tocarla se abre la cámara de una vez; en la pantalla también están «Tomar foto» y «Elegir una foto de la galería» (si el dispositivo no tiene cámara, se avisa). Registrar queda con Comida y Peso.

1. **El reconocimiento corre en el celular** con **Google ML Kit Image Labeling** y un modelo ya entrenado (paquete `Xamarin.Google.MLKit.ImageLabeling.Custom`). El modelo es `Resources/Raw/modelo_envases.tflite`: el MobileNetV2 de los ejemplos oficiales de ML Kit (github.com/googlesamples/mlkit, licencia Apache 2.0), con 631 clases, entre ellas *Water bottle, Bottle, cup, Tumbler, Mug, Teacup*. No hubo que entrenar nada, no necesita internet ni clave, y la foto no se sube ni se guarda. Se cambió del modelo base de ML Kit porque ese no tiene la clase «Bottle» y no reconocía botellas.
1. **Se rechaza si se ve otra bebida**: si el modelo detecta jugo, leche, cerveza, cóctel o vino, la foto no cuenta aunque se vea el envase.
2. **Se acepta la foto** si entre las etiquetas aparece un envase de bebida (`Water bottle`, `Bottle`, `cup`, `Mug`, `Tumbler`, `Teacup`…) con confianza de 0,35 o más. La foto se analiza entera y en recortes (dos centrales y una cuadrícula de 3×3), después de quitar las bandas negras que deja la cámara; por cada etiqueta queda la confianza más alta. Probado con la foto de una botella: entera da «Whiteboard 24 %», el recorte central da «Water bottle 97 %» (`VerificacionAgua.Evaluar`).
3. **Se suma la cantidad estándar de un vaso, 250 ml**, y el registro queda con origen «foto». **No se mide** cuánta agua hay en el envase.
4. **A la persona solo se le dice** «Listo: verificamos que tomaste agua (se reconoció un vaso o taza)». El agua se muestra en **vasos** («3 vasos de 7»), nunca en ml.

**Por qué 250 ml:**
- Las Guías Alimentarias del Ecuador (MSP–FAO) recomiendan **8 vasos de agua segura** al día.
- La EFSA considera adecuados **2,0 L al día** para mujeres, y 2.000 ml ÷ 8 = **250 ml por vaso**.
- 250 ml es también la «taza métrica» (NIST).

**Por qué no se mide el volumen:** estimar por foto cuánto se bebe da errores grandes (alrededor de 28 % de error medio incluso con redes entrenadas para eso). Verificar que hay un envase es una tarea que un modelo ya entrenado sí hace bien.

**Limitaciones:**
- El modelo reconoce el envase y algunas bebidas (jugo, leche, cerveza); no distingue agua de otro líquido transparente, ni mide cuánta hay.
- El modelo solo está en Android. En Windows la app avisa y no registra.
- Cada foto cuenta como un vaso: la misma foto dos veces cuenta dos. Se puede quitar un registro con «Quitar».

**API:** `POST /api/agua` acepta `verificadoConFoto: true`, que guarda el registro con origen `foto` y confirmado. No hay cambios en la base: el origen «foto» ya existía (ACT-07.2).

## 3. README y arquitectura

`README.md` (raíz) tiene el diagrama de arquitectura (Mermaid, GitHub lo dibuja), la tabla de proyectos, cómo correr todo, los modos de conexión de la app y la publicación en Render.

## 4. Archivos

| Archivo | Cambio |
|---|---|
| `src/NutriApp.Domain/Motor/parametros_motor.json`, `ParametrosFiltro.cs`, `FiltroReglas.cs` | Tope de gramos por comida (#21) |
| `src/NutriApp.Api/Controllers/RecomendacionesController.cs` | kcal enteras de las partes de una combinación (#19) |
| `src/NutriApp.Api/Controllers/AguaController.cs`, `Contratos/ContratosAguaPeso.cs` | `verificadoConFoto` |
| `src/NutriApp.Mobile.Core/Agua/VerificacionAgua.cs` | Interfaces del reconocedor y la cámara, regla de envase, vasos |
| `src/NutriApp.Mobile.Core/ViewModels/RegistrarViewModel.cs`, `ProgresoViewModel.cs`, `TextosMenu.cs`, `MenuDiaViewModel.cs`, `MiPerfilViewModel.cs` | Agua con foto, vasos, un solo redondeo |
| `src/NutriApp.Mobile.Core/Api/ClienteNutriApp.cs`, `ContratosRegistro.cs` | `RegistrarAguaVerificadaAsync` |
| `src/NutriApp.Mobile/Platforms/Android/ReconocedorEnvaseMlKit.cs` | ML Kit |
| `src/NutriApp.Mobile/Servicios/CamaraAgua.cs` | Cámara y galería (MediaPicker); reconocedor «no disponible» fuera de Android |
| `src/NutriApp.Mobile/MauiProgram.cs` | Registro de servicios; coma y punto en campos numéricos (#20) |
| `src/NutriApp.Mobile/NutriApp.Mobile.csproj` | Paquete de ML Kit Custom (solo Android); `.tflite` sin comprimir |
| `src/NutriApp.Mobile/Resources/Raw/modelo_envases.tflite` | Modelo ya entrenado (3,7 MB) |
| `src/NutriApp.Mobile/Platforms/Android/AndroidManifest.xml` | Permiso de cámara |
| `src/NutriApp.Mobile/Vistas/AguaPage.xaml(.cs)`, `AppShell.xaml`, `Resources/Images/tab_agua.svg` | Pestaña del centro «Agua» con la cámara |
| `src/NutriApp.Mobile/Vistas/RegistrarPage.xaml` | Registrar queda con Comida y Peso |
| `src/NutriApp.Mobile/Servicios/ConfiguracionApi.cs` | Modo Render con `https://nutriapp-espe.onrender.com/` (para el APK) |
| `README.md`, `docs/ACT-18_Correcciones.md` | Documentación |

## 5. Pruebas

| Archivo | Qué prueba | Pruebas |
|---|---|---|
| `Motor/PorcionMaximaTests.cs` (nuevo) | Ninguna opción de plato o alimento pasa de 700 g en los 20 perfiles; el caso del issue #21 | 22 |
| `Api/KcalEnterasTests.cs` (nuevo) | Las partes suman el total redondeado (caso del issue #19: 240 + 97 = 337) | 5 |
| `Api/AguaFotoApiTests.cs` (nuevo) | `verificadoConFoto` → origen «foto», confirmado, suma 250 ml | 2 |
| `Movil/RegistroProgresoTests.cs` | Foto con vaso → 1 vaso, sin ml; foto sin envase o cancelada → nada; sin reconocedor → aviso; reglas de envase y vasos (se quitan las 6 de cantidad manual y «próximamente») | +17 |
| `Api/AppMovilRegistroProgresoTests.cs` | El agua con dos fotos verificadas contra la API real → 2 vasos | igual |

**Total esperado:** 735 + 22 + 5 + 2 + 17 = **781**.

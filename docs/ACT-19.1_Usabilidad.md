# ACT-19.1 · Mejoras de usabilidad de la app

Revisión de todas las pantallas para quitar texto que no aporta, aclarar lo que hay que hacer en cada una y quitar pasos o interacciones que estorbaban. No cambia la base de datos. Solo cambia un texto de la API (la explicación de la mezcla de nutrientes), así que conviene volver a desplegar Render junto con ACT-19.

## 1. Inicio (bienvenida, crear cuenta, iniciar sesión, perfil)

| Pantalla | Antes | Ahora | Por qué |
|---|---|---|---|
| Bienvenida | Lista «1, 2, 3» y «997 alimentos y 471 platos» | Cabecera verde con la hoja y 3 beneficios con ícono: *Qué comer hoy*, *A tu medida*, *Cuida tu salud* | Los números parecían pasos que había que seguir; la cifra del catálogo es un dato técnico |
| Crear cuenta | Al terminar, iba a «Iniciar sesión» y había que escribir de nuevo correo y contraseña | **Inicia sesión sola** y pasa al perfil. Si falla la red, va al login con el aviso, como antes | Un paso repetido menos (Nielsen 7, eficiencia) |
| Crear cuenta / Iniciar sesión | Sin título en la pantalla; «Mostrar» como un botón grande al lado del campo | Título y una línea de qué hacer; «Mostrar» dentro del campo; «Siguiente» en el teclado pasa del correo a la contraseña | Jerarquía clara y menos ruido |
| Consentimiento | «Puedo verlos o borrarlos cuando quiera» (pero la app no tenía cómo) | «…borrar mi cuenta cuando quiera, desde Perfil», y el botón existe | La promesa ahora se cumple (LOPDP) |
| Perfil, paso 1 | «Te la volveremos a preguntar cada año» | «Se actualiza sola cada año» | Era falso: la edad se actualiza sola desde ACT-09.1 |
| Perfil, paso 2 | Botones «Bajar / Mantener / Subir» | Tarjetas con lo que significa cada objetivo («unas 500 kcal menos de las que gastas al día») | Se entiende qué pasa con el menú |
| Perfil, paso 3 | Solo la casilla marcaba diabetes o hipertensión | Se marca tocando toda la tarjeta; «Marca solo lo que te haya diagnosticado un médico» | Objetivo táctil más grande |

## 2. Hoy y las opciones de una comida

| Antes | Ahora |
|---|---|
| La tarjeta mostraba la primera sugerencia sin decir que era solo una sugerencia | Etiqueta **«Sugerencia»** o **«✓ Elegida»** arriba a la derecha |
| Pie «3 opciones · toca para verlas» | «Ver las 3 opciones ›» o «Cambiar mi elección ›», como un enlace |
| Solo «Llevas hoy 485 de 1 410 kcal» | Además «Te faltan 925 kcal para tu meta» |
| El aviso «NutriApp no reemplaza…» repetido al final de Hoy y de cada comida | Solo en la bienvenida y en Perfil |
| Opciones: el título repetía el nombre de la comida y abajo «Tu almuerzo pide proteína 25 g · …» | «Elige tu almuerzo», la meta y una línea de qué hacer |
| Cada opción mostraba el grupo («Carnes y embutidos» en una ensalada con jamón) | Sin el grupo (sigue en el «¿Por qué?») |
| «98 % de tu almuerzo» | «Cubre el 98 % de tu almuerzo» |
| Al tocar «Elegir», la confirmación salía arriba, fuera de la vista | También dentro de la tarjeta: «✓ Es tu almuerzo de hoy: ya quedó registrada.» |
| «¿Por qué?»: «… (similitud 0,998; 1 = idéntica)» | «… : la mezcla es casi idéntica.» El número sigue en la API (`similitud`) y en Swagger para la demostración |

## 3. Registrar, Agua, Progreso y Perfil

| Pantalla | Antes | Ahora |
|---|---|---|
| Registrar | Al tocar un resultado de abajo, la tarjeta de la porción aparecía arriba, fuera de la vista | Mientras eliges la porción, la lista de resultados se oculta |
| Registrar | Sin explicar para qué es | «Anota lo que ya comiste · Si lo elegiste en el menú de Hoy, ya está registrado» |
| Agua | La cámara se abría sola cada vez que se tocaba la pestaña, y había que cerrarla para ver los vasos o los recordatorios | El botón «📷 Tomar foto» va primero. La cámara se abre sola **solo** al tocar un recordatorio |
| Agua | El mismo texto («cada foto cuenta como un vaso») dos veces | Una sola vez |
| Progreso | «Para anotar tu peso de hoy: Registrar → Peso.» | Botón **«Anotar mi peso de hoy»**, que abre Registrar en Peso |
| Progreso | «Azúcares: 30 g (referencia de azúcares libres: menos de 35 g)» | «Azúcares: 30 g · azúcar añadido recomendado: menos de 35 g» |
| Perfil | No se podía eliminar la cuenta | «Eliminar mi cuenta» → se confirma con la contraseña → se borra todo y vuelve a la bienvenida. Con la contraseña incorrecta no cierra la sesión |

## 4. Archivos

| Archivo | Cambio |
|---|---|
| `Mobile/Vistas/BienvenidaPage.xaml`, `LoginPage.xaml(.cs)`, `RegistroPage.xaml(.cs)`, `PerfilPage.xaml` | Inicio |
| `Mobile/Vistas/MenuDiaPage.xaml`, `ComidaMenuPage.xaml` | Hoy y opciones |
| `Mobile/Vistas/RegistrarPage.xaml`, `AguaPage.xaml(.cs)`, `ProgresoPage.xaml`, `MiPerfilPage.xaml` | Resto de pestañas |
| `Mobile/Resources/Styles/NutriApp.xaml` | Estilos nuevos: `IconoBeneficio`, `EmojiBeneficio`, `Insignia`, `TarjetaExito` |
| `Mobile/Platforms/Android/MainActivity.cs` | Al tocar el recordatorio, abre la cámara |
| `Mobile/MauiProgram.cs` | `ProgresoViewModel` con la navegación |
| `Mobile.Core/ViewModels/*` | `RegistroViewModel` (inicio de sesión automático), `PerfilViewModel` (tarjetas que se tocan), `MenuDiaViewModel` (`Restante`, `Insignia`, `Pie`), `ComidaMenuViewModel` (`Encabezado`, `Instruccion`, `MensajeElegida`), `RegistrarViewModel` (`modo=peso`, `MostrarResultados`), `ProgresoViewModel` (`AnotarPesoComando`, textos), `MiPerfilViewModel` (eliminar la cuenta), `TextosMenu.Ajuste` |
| `Mobile.Core/Api/ClienteNutriApp.cs` | `EliminarCuentaAsync` (el 401 aquí es «contraseña incorrecta», no cierra la sesión) |
| `Mobile.Core/Catalogos/Catalogos.cs`, `Navegacion/INavegacion.cs` | Textos de los objetivos; ruta `RegistrarPeso` |
| `Domain/Motor/parametros_motor.json` (ACT-12) | Texto de la mezcla de nutrientes sin el número de similitud |

## 5. Pruebas

- Nuevas: `tests/.../Movil/UsabilidadTests.cs` (11) y `Registro_correcto_inicia_sesion_y_va_al_inicio`.
- Ajustadas: `MenuTests` (pie, insignia, «Te faltan», «Cubre el …»), `PantallasTests` (el registro inicia sesión), `AppMovilFlujoTests` (criterio de ACT-13 con el inicio automático), `ExplicacionesTests` (texto de la mezcla).
- **Total esperado:** 810 + 12 = **822** con `dotnet test`.

## 6. Cómo probarlo en el emulador

1. Crear cuenta → debe entrar sola y llevar al perfil.
2. Perfil, paso 2 → cada objetivo explica qué pasa con la energía; paso 3 → tocar la tarjeta de diabetes la marca.
3. Hoy → cada comida dice «Sugerencia» o «✓ Elegida» y «Te faltan … kcal».
4. Abrir el almuerzo → «Elige tu almuerzo»; tocar «Elegir» en la última opción → la confirmación sale en esa tarjeta.
5. Registrar → buscar «arroz», tocar un resultado → la lista se oculta y queda la porción.
6. Agua → no se abre la cámara sola; el botón «Tomar foto» está arriba.
7. Progreso → «Anotar mi peso de hoy» abre Registrar en Peso.
8. Perfil → «Eliminar mi cuenta» con una contraseña incorrecta → «La contraseña no es correcta.» y sigue la sesión.

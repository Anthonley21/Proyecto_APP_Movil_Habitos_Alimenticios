# ACT-21 · Sesión recordada, datos del estudio y recordatorios de comidas

Preparación para la evaluación con usuarios (14 días).

## 1. «Mantener mi sesión iniciada»

| Dónde | Qué cambia |
| --- | --- |
| Login y Crear cuenta | Casilla «Mantener mi sesión iniciada» (sin marcar por defecto). |
| `POST /api/auth/login` | Acepta `recordar`. Sin marcar: token de 30 minutos (como antes). Marcada: token de `Jwt:DiasRecordar` días (60) con el claim `rec=1`. |
| `POST /api/cuenta/renovar` (nuevo) | Con un token recordado, entrega uno nuevo de 60 días. Los tokens de 30 minutos no se renuevan (400). |
| App al abrirse (`AppShell`) | Si la sesión es recordada y al token le quedan menos de 30 días, lo renueva sola. |

Mientras la persona abra la app al menos una vez cada 60 días, no vuelve a iniciar sesión. Cerrar sesión en el
celular borra el token; cambiar la contraseña o `POST /api/cuenta/cerrar-sesion` lo invalida en todos los
dispositivos (sello de seguridad).

## 2. Datos del estudio (CSV)

Dos endpoints protegidos con una clave propia del estudio (no con el token de una persona):

- `GET /api/estudio/dias.csv`: una fila por participante y día (`kcal_meta`, `kcal_consumidas`, `porcentaje_meta`,
  `estado`, `dentro_meta` con ±10 %, `registros_comida`, `vasos_agua`, `peso_kg`).
- `GET /api/estudio/resumen.csv`: una fila por participante (días con uso, días dentro de la meta,
  `porcentaje_cumplimiento`, promedio de kcal, vasos de agua, peso inicial y final).

Parámetros opcionales: `desde`, `hasta` (sin valores: los últimos 14 días; máximo 92) y `conCorreo=true` para
agregar el correo. Sin ese parámetro, cada participante sale solo con un código (`P` + número de perfil).

**Configurar en Render** (Environment): variable `Estudio__Clave` con una clave larga (24 caracteres o más).
Sin esa variable el endpoint responde 404. La clave nunca va en el repositorio ni en el chat.

**Descargar desde PowerShell:**

```powershell
$clave = Read-Host "Clave del estudio" -AsSecureString
$texto = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($clave))
Invoke-WebRequest "https://nutriapp-espe.onrender.com/api/estudio/resumen.csv" -Headers @{ "X-Clave-Estudio" = $texto } -OutFile resumen.csv
Invoke-WebRequest "https://nutriapp-espe.onrender.com/api/estudio/dias.csv" -Headers @{ "X-Clave-Estudio" = $texto } -OutFile dias.csv
```

El CSV va en UTF-8, separado por comas y con punto decimal (listo para Python, R o Excel con «Datos › Desde texto»).
La meta de cada día es la del perfil actual de la persona, igual que en la pantalla Progreso.

## 3. Recordatorios de comidas

Tarjeta «Recordarme mis comidas» en Perfil: un interruptor y, por cada comida, si se avisa y a qué hora
(predeterminadas: 07:30, 12:30, 16:00 y 19:00). El aviso dice «¿Ya elegiste tu almuerzo? 🍽» y abre la app en Hoy.
Funciona como los recordatorios de agua: alarma de Android, con la app cerrada, sin internet y tras reiniciar el
celular. La configuración se guarda solo en el celular (no en la API).

## Pruebas nuevas

- `Api/SesionRecordadaYEstudioTests`: duración del token con y sin recordar, renovación, clave del estudio, contenido de los CSV y límite del periodo.
- `Movil/SesionRecordadaTests`: la casilla se envía y se guarda, la sesión sigue al abrir la app y se renueva cuando le quedan menos de 30 días.
- `Movil/RecordatoriosComidaTests`: próximo aviso, guardado en el celular y la tarjeta de Perfil.

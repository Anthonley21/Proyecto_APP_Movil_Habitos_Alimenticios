# NutriApp

Aplicación móvil que recomienda qué comer en cada comida del día con alimentos y platos del Ecuador, según la energía que necesita cada persona y respetando su diabetes, su presión y sus alergias. Además registra lo que come, el agua (verificada con una foto) y el peso, y muestra su progreso.

Proyecto de la ESPE · Anthony Morales y Sebastián.

## Arquitectura

```mermaid
flowchart LR
    subgraph Celular["Celular Android"]
        App["App .NET MAUI<br/>NutriApp.Mobile"]
        Core["ViewModels y cliente HTTP<br/>NutriApp.Mobile.Core"]
        MLKit["Google ML Kit<br/>(reconoce el vaso en la foto)"]
        App --> Core
        App --> MLKit
    end

    subgraph Render["Render (Docker)"]
        Api["API ASP.NET Core<br/>NutriApp.Api<br/>JWT · límites · ProblemDetails"]
        Motor["Motor de recomendación<br/>NutriApp.Domain<br/>requerimiento → filtro → ranking coseno → explicación"]
        Infra["EF Core + Npgsql<br/>NutriApp.Infrastructure"]
        Api --> Motor
        Api --> Infra
    end

    Neon[("Neon PostgreSQL<br/>base nutriapp<br/>27 tablas")]

    Core -- "HTTPS · JSON" --> Api
    Infra --> Neon
```

| Proyecto | Qué hace |
|---|---|
| `src/NutriApp.Domain` | Entidades y el motor: requerimiento de energía (Mifflin-St Jeor), filtro de reglas de salud y alérgenos, ranking por similitud coseno, explicaciones, agua, peso y calibración. Los parámetros y sus fuentes están en `Motor/parametros_motor.json`. |
| `src/NutriApp.Infrastructure` | Base de datos (EF Core, PostgreSQL), migraciones y carga del catálogo. |
| `src/NutriApp.Api` | API REST con autenticación JWT. Swagger solo en desarrollo. |
| `src/NutriApp.Mobile.Core` | ViewModels, cliente de la API y sesión, sin MAUI: se prueban con xUnit. |
| `src/NutriApp.Mobile` | Pantallas MAUI (Hoy, Registrar, Progreso, Perfil), cámara y ML Kit. |
| `tests/NutriApp.Tests` | Pruebas del motor (20 perfiles), de la API en memoria y de los ViewModels. |
| `datos/bd` | Catálogo normalizado: 997 alimentos y 471 platos, porciones, alérgenos y fuentes. |

**El flujo de una recomendación:** perfil → meta de energía del día y de cada comida → se descartan los alimentos y platos que no cumplen las reglas (alérgenos, diabetes, hipertensión, tipo de comida, energía ±10 %) → se ordenan por parecido con la mezcla de proteína, carbohidratos y grasa que pide la comida → 3 a 5 alternativas, cada una con su «¿Por qué?».

**El presupuesto** del proyecto es el presupuesto de **energía** de cada comida (meta en kcal ± tolerancia). El presupuesto en dinero se quitó porque los datasets no traen precios.

## Cómo correrlo

Requisitos: SDK de .NET 10 (o más nuevo), la carga de trabajo de MAUI para Android y una base PostgreSQL (Neon).

```powershell
# 1. Secretos (nunca en el repo)
dotnet user-secrets set "ConnectionStrings:NutriApp" "Host=...;Database=nutriapp;Username=...;Password=...;SSL Mode=Require" --project src/NutriApp.Api
dotnet user-secrets set "Jwt:Clave" "<una clave de 32 caracteres o más>" --project src/NutriApp.Api

# 2. Base de datos y catálogo (solo la primera vez)
dotnet ef database update --project src/NutriApp.Infrastructure --startup-project src/NutriApp.Api
dotnet run --project src/NutriApp.Api -- cargar-datos "$PWD\datos\bd"

# 3. API (http://localhost:5222/swagger)
dotnet run --project src/NutriApp.Api

# 4. Pruebas
dotnet test
```

**La app:** abre `NutriApp.slnx` en Visual Studio, elige el emulador o el celular y ejecuta `NutriApp.Mobile`. A qué API se conecta lo decide `src/NutriApp.Mobile/Servicios/ConfiguracionApi.cs`:

| Modo | Para qué |
|---|---|
| `Render` | La API publicada (para el APK): cualquier celular con internet. |
| `Emulador` | La API en la PC, desde el emulador (`10.0.2.2`). |
| `CableUsb` | La API en la PC, desde un celular por USB (`adb reverse tcp:5222 tcp:5222`). |
| `Wifi` | La API en la PC, desde un celular en la misma red. |

## Publicación

- **API:** Render, servicio web gratuito con el `Dockerfile` de la raíz. Variables de entorno: `ConnectionStrings__NutriApp` y `Jwt__Clave`. Comprobación: `/api/salud/bd`. El plan gratuito se duerme tras 15 minutos sin uso y tarda cerca de un minuto en despertar.
- **App:** APK de Android (ACT-19): `.\scripts\generar-apk.ps1` deja `entregas\NutriApp-Hito4.apk`, que usa la API de Render. Ver `docs/ACT-19_APK.md`.

## Documentación

Cada actividad tiene su documento en `docs/` (ACT-06 a ACT-18): modelo de datos, normalización del catálogo, requerimiento, seguridad, filtro, ranking, explicaciones, app, pruebas E2E y correcciones.

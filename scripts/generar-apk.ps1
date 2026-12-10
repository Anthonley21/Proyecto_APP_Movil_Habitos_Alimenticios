# ACT-19 · Genera el APK de NutriApp para el Hito 4.
#
#   .\scripts\generar-apk.ps1            → APK firmado con la llave de NutriApp (la crea la primera vez)
#   .\scripts\generar-apk.ps1 -SinFirma  → APK firmado con la llave de depuración de .NET (se instala igual)
#
# Resultado: entregas\NutriApp-Hito4.apk (usa la API de Render).
# La llave queda en ..\claves\nutriapp.keystore, FUERA del repo, y su contraseña solo se escribe aquí (no se guarda).
param([switch]$SinFirma)
$ErrorActionPreference = 'Stop'

$raiz     = Split-Path -Parent $PSScriptRoot
$proyecto = Join-Path $raiz 'src\NutriApp.Mobile\NutriApp.Mobile.csproj'
$salida   = Join-Path $raiz 'entregas'
$llave    = Join-Path (Split-Path -Parent $raiz) 'claves\nutriapp.keystore'

function Leer-Clave([string]$texto) {
    $segura = Read-Host $texto -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

function Buscar-Keytool {
    $cmd = Get-Command keytool -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $candidatos = @()
    if ($env:JAVA_HOME) { $candidatos += Join-Path $env:JAVA_HOME 'bin\keytool.exe' }
    $candidatos += Get-ChildItem 'C:\Program Files\Microsoft\jdk-*\bin\keytool.exe' -ErrorAction SilentlyContinue | ForEach-Object FullName
    $candidatos += Get-ChildItem 'C:\Program Files\Android\openjdk\*\bin\keytool.exe' -ErrorAction SilentlyContinue | ForEach-Object FullName
    $candidatos += Get-ChildItem 'C:\Program Files\Android\Android Studio\jbr\bin\keytool.exe' -ErrorAction SilentlyContinue | ForEach-Object FullName
    $hallado = $candidatos | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $hallado) { throw 'No se encontró keytool (viene con el JDK de Android). Usa -SinFirma o instala el JDK.' }
    return $hallado
}

try {
    if (-not $SinFirma) {
        if (-not (Test-Path $llave)) {
            Write-Host "No existe la llave de NutriApp; se crea en $llave" -ForegroundColor Yellow
            Write-Host 'Guarda la contraseña y una copia de la llave: sin ellas no se puede actualizar la app.'
            $clave = Leer-Clave 'Contraseña nueva para la llave (mínimo 6 caracteres)'
            if ($clave.Length -lt 6) { throw 'La contraseña debe tener al menos 6 caracteres.' }
            if ($clave -ne (Leer-Clave 'Repite la contraseña')) { throw 'Las contraseñas no coinciden.' }
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $llave) | Out-Null
            & (Buscar-Keytool) -genkeypair -keystore $llave -alias nutriapp -keyalg RSA -keysize 2048 -validity 10000 `
                -storepass $clave -keypass $clave -dname 'CN=NutriApp, OU=ESPE, O=ESPE, L=Sangolqui, C=EC'
            if ($LASTEXITCODE -ne 0) { throw 'keytool no pudo crear la llave.' }
        }
        else {
            $clave = Leer-Clave 'Contraseña de la llave de NutriApp'
        }
        $env:NUTRIAPP_KEYSTORE = $llave
        $env:NUTRIAPP_KEY_PASS = $clave
    }

    Write-Host 'Compilando el APK en Release (tarda unos minutos)...' -ForegroundColor Cyan
    dotnet publish $proyecto -f net10.0-android -c Release
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falló; revisa los errores de arriba.' }

    $apk = Get-ChildItem (Join-Path $raiz 'src\NutriApp.Mobile\bin\Release\net10.0-android') -Recurse -Filter '*-Signed.apk' |
           Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $apk) { throw 'No se encontró el APK firmado en bin\Release.' }

    New-Item -ItemType Directory -Force -Path $salida | Out-Null
    $destino = Join-Path $salida 'NutriApp-Hito4.apk'
    Copy-Item $apk.FullName $destino -Force
    $mb = [math]::Round((Get-Item $destino).Length / 1MB, 1)
    Write-Host "Listo: $destino ($mb MB)" -ForegroundColor Green
    Write-Host 'Para instalarlo en el emulador o en un celular por USB:  adb install -r entregas\NutriApp-Hito4.apk'
}
finally {
    Remove-Item Env:NUTRIAPP_KEYSTORE -ErrorAction SilentlyContinue
    Remove-Item Env:NUTRIAPP_KEY_PASS -ErrorAction SilentlyContinue
}

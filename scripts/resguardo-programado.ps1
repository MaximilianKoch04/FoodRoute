<#
  Resguardo programado de FoodRouteDB (T07).
  SQL Server Express no incluye el Agente SQL, por eso la política se ejecuta con el
  Programador de tareas de Windows:
    - Domingo 02:00      -> backup COMPLETO
    - Lunes a sábado 02:00 -> backup DIFERENCIAL
  Cada archivo se verifica con RESTORE VERIFYONLY y se borran los .bak de más de 30 días.

  Uso manual:     powershell -File scripts\resguardo-programado.ps1
  Programarlo:    powershell -File scripts\resguardo-programado.ps1 -Programar   (como administrador)
#>
param(
    [string]$Servidor = "localhost\SQLEXPRESS",
    [string]$Base = "FoodRouteDB",
    [string]$Carpeta = "",
    [int]$DiasRetencion = 30,
    [switch]$Programar
)

$ErrorActionPreference = "Stop"

if ($Programar) {
    $accion = New-ScheduledTaskAction -Execute "powershell.exe" `
        -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Servidor `"$Servidor`" -Base `"$Base`""
    $disparador = New-ScheduledTaskTrigger -Daily -At "02:00"
    Register-ScheduledTask -TaskName "FoodRoute - Resguardo diario" -Action $accion -Trigger $disparador `
        -Description "Backup completo los domingos y diferencial de lunes a sábado (política T07)" `
        -RunLevel Highest -Force | Out-Null
    Write-Host "Tarea 'FoodRoute - Resguardo diario' programada a las 02:00."
    return
}

$tipo = if ((Get-Date).DayOfWeek -eq "Sunday") { "FULL" } else { "DIFF" }
$sqlcmd = (Get-Command sqlcmd -ErrorAction SilentlyContinue).Source
if (-not $sqlcmd) {
    $sqlcmd = Get-ChildItem "C:\Program Files\Microsoft SQL Server" -Recurse -Filter SQLCMD.EXE -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $sqlcmd) { throw "No se encontró sqlcmd." }

if (-not $Carpeta) {
    # Carpeta de backups por defecto de la instancia
    $Carpeta = (& $sqlcmd -S $Servidor -E -C -h -1 -W -Q "SET NOCOUNT ON; SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400))").Trim()
}

# Si hoy toca diferencial pero no existe ningún completo previo, se hace un completo.
if ($tipo -eq "DIFF") {
    $hayCompleto = (& $sqlcmd -S $Servidor -E -C -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM msdb.dbo.backupset WHERE database_name = '$Base' AND type = 'D'").Trim()
    if ($hayCompleto -eq "0") { $tipo = "FULL" }
}

$archivo = Join-Path $Carpeta ("{0}_{1}_{2:yyyyMMdd_HHmmss}.bak" -f $Base, $tipo, (Get-Date))
$opciones = if ($tipo -eq "DIFF") { "DIFFERENTIAL, INIT, CHECKSUM" } else { "INIT, CHECKSUM" }

Write-Host "Generando backup $tipo en $archivo ..."
& $sqlcmd -S $Servidor -E -C -b -Q "BACKUP DATABASE [$Base] TO DISK = N'$archivo' WITH $opciones, NAME = N'FoodRoute $tipo (programado)'"
if ($LASTEXITCODE -ne 0) { throw "Falló el backup." }

& $sqlcmd -S $Servidor -E -C -b -Q "RESTORE VERIFYONLY FROM DISK = N'$archivo' WITH CHECKSUM"
if ($LASTEXITCODE -ne 0) { throw "El backup se generó pero NO pasó la verificación." }

try {
    Get-ChildItem $Carpeta -Filter "$($Base)_*.bak" -ErrorAction Stop |
        Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$DiasRetencion) } |
        Remove-Item -Force -ErrorAction Stop
} catch {
    Write-Warning "No se pudieron depurar los backups de más de $DiasRetencion días (ejecutar como administrador): $($_.Exception.Message)"
}

Write-Host "Backup $tipo generado y verificado."

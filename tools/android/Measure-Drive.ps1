#requires -Version 7.0
<#
  Medición de la superficie 3D de Unity, sin modificar la pantalla ni los ajustes.
  Iniciar la conducción antes de ejecutar el script. -Replay analiza otra vez
  una lista de marcas de presentación, en nanosegundos, una por línea.
#>
[CmdletBinding(DefaultParameterSetName='Capture')]
param(
    [Parameter(ParameterSetName='Capture')][string] $Adb = 'adb',
    [Parameter(ParameterSetName='Capture')][ValidateRange(5,600)][int] $Seconds = 60,
    [Parameter(ParameterSetName='Capture')][ValidatePattern('^[a-zA-Z0-9_-]+$')]
    [string] $Label = (Get-Date -Format 'yyyyMMdd-HHmmss'),
    [Parameter(ParameterSetName='Replay', Mandatory)][string] $Replay
)
$ErrorActionPreference = 'Stop'

function Get-DriveSummary([long[]] $Frames) {
    if ($Frames.Count -lt 3) { throw 'Faltan presentaciones de Unity.' }
    $ms = for ($i = 1; $i -lt $Frames.Count; $i++) {
        if ($Frames[$i] -le $Frames[$i - 1]) { throw 'Marcas desordenadas o repetidas.' }
        ($Frames[$i] - $Frames[$i - 1]) / 1e6
    }
    $elapsed = ($Frames[-1] - $Frames[0]) / 1e9
    $sorted = @($ms | Sort-Object)
    [pscustomobject]@{
        Intervals = $ms.Count
        Seconds = [math]::Round($elapsed, 2)
        FPS = [math]::Round($ms.Count / $elapsed, 2)
        P50_ms = [math]::Round($sorted[[math]::Ceiling(.50 * $ms.Count) - 1], 3)
        P95_ms = [math]::Round($sorted[[math]::Ceiling(.95 * $ms.Count) - 1], 3)
        P99_ms = [math]::Round($sorted[[math]::Ceiling(.99 * $ms.Count) - 1], 3)
        Longest_ms = [math]::Round($sorted[-1], 3)
        Within17_5ms_pct = [math]::Round(100 * @($ms | Where-Object { $_ -le 17.5 }).Count / $ms.Count, 2)
    }
}

if ($Replay) {
    Get-DriveSummary (Get-Content -LiteralPath $Replay)
    return
}

function Confirm-DrivingWindow {
    $focus = & $Adb -d shell dumpsys window | Select-String 'mCurrentFocus=' | Select-Object -First 1
    if ($focus -notmatch 'com\.TaxiDriver\.TaxiDriver/com\.unity3d\.player\.UnityPlayerGameActivity') {
        throw 'Taxi Driver debe estar en primer plano.'
    }
}

Confirm-DrivingWindow
$pattern = '^SurfaceView - com\.TaxiDriver\.TaxiDriver/com\.unity3d\.player\.UnityPlayerGameActivity@[0-9a-f]+@\d+#\d+$'
$layers = @(& $Adb -d shell dumpsys SurfaceFlinger --list | Where-Object { $_ -cmatch $pattern })
if ($layers.Count -ne 1) { throw 'No se pudo identificar una única SurfaceView del juego.' }
$layer = $layers[0]
$frames = [System.Collections.Generic.List[long]]::new()
$readings = [System.Collections.Generic.List[object]]::new()
$clock = [Diagnostics.Stopwatch]::StartNew()
do {
    $lines = & $Adb -d shell "dumpsys SurfaceFlinger --latency '$layer'"
    $sample = foreach ($line in $lines) {
        if ($line -match '^\s*\d+\s+(\d+)\s+\d+\s*$') {
            $timestamp = [long]$Matches[1]
            if ($timestamp -gt 0 -and $timestamp -lt [long]::MaxValue) { $timestamp }
        }
    }
    $sample = @($sample | Sort-Object -Unique)
    if (!$sample.Count) { throw 'SurfaceFlinger no devolvió presentaciones de la capa activa.' }
    if (!$frames.Count) {
        # Excluir el historial anterior al inicio de la muestra.
        $frames.Add($sample[-1])
    } elseif ($sample -notcontains $frames[-1]) {
        throw 'Se perdió el solapamiento del historial de SurfaceFlinger. Repetir la medición.'
    }
    foreach ($t in $sample) { if ($t -gt $frames[-1]) { $frames.Add($t) } }

    # Contadores opcionales de Adreno. Conservar la lectura bruta, sin forzar frecuencias.
    $counters = (& $Adb -d shell 'cat /sys/class/kgsl/kgsl-3d0/gpubusy /sys/class/kgsl/kgsl-3d0/gpuclk 2>/dev/null') -join ' '
    if ($counters -match '^\s*(\d+)\s+(\d+)\s+(\d+)\s*$') {
        $readings.Add([pscustomobject]@{Seconds=[math]::Round($clock.Elapsed.TotalSeconds,3)
            Busy=$Matches[1]; Total=$Matches[2]; Hz=$Matches[3]})
    }
    if ($clock.Elapsed.TotalSeconds -ge $Seconds) { break }
    Start-Sleep -Milliseconds 650
} while ($true)
Confirm-DrivingWindow
if (($frames[-1] - $frames[0]) / 1e9 -lt $Seconds - 1) {
    throw 'El tiempo observado es incompleto. Comprobar que el juego siga activo.'
}
$summary = Get-DriveSummary $frames
$dir = Join-Path $PSScriptRoot '../../Logs'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$frames | Set-Content -LiteralPath "$dir/$Label-frames.txt"
if ($readings.Count) { $readings | Export-Csv -LiteralPath "$dir/$Label-gpu.csv" -NoTypeInformation }
$summary

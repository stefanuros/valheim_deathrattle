param(
    [string]$ValheimManagedDir = "D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed",
    [string]$BepInExCoreDir = (Join-Path $env:APPDATA "Thunderstore Mod Manager\DataFolder\Valheim\profiles\Default\BepInEx\core"),
    [string]$OutFile = (Join-Path (Split-Path -Parent $PSScriptRoot) "ForWhomTheBellTolls\ForWhomTheBellTolls.dll")
)

$ErrorActionPreference = "Stop"

$cscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $cscPath)) {
    throw "C# compiler not found at '$cscPath'."
}

$sourceFile = Join-Path $PSScriptRoot "ForWhomTheBellTolls.cs"
if (-not (Test-Path -LiteralPath $sourceFile)) {
    throw "Source file not found at '$sourceFile'."
}

$deathBellWav = Join-Path $PSScriptRoot "death_bell.wav"
if (-not (Test-Path -LiteralPath $deathBellWav)) {
    throw "Sound file not found at '$deathBellWav'."
}

$managedRefs = @(
    "mscorlib.dll",
    "netstandard.dll",
    "System.dll",
    "System.Core.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.AudioModule.dll",
    "UnityEngine.UI.dll",
    "Unity.TextMeshPro.dll",
    "assembly_valheim.dll"
)

$bepInExRefs = @(
    "BepInEx.dll",
    "0Harmony.dll"
)

$refArgs = New-Object System.Collections.Generic.List[string]

foreach ($dll in $managedRefs) {
    $path = Join-Path $ValheimManagedDir $dll
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required Valheim assembly not found: '$path'."
    }
    $refArgs.Add("/r:$path")
}

foreach ($dll in $bepInExRefs) {
    $path = Join-Path $BepInExCoreDir $dll
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required BepInEx assembly not found: '$path'."
    }
    $refArgs.Add("/r:$path")
}

$outDir = Split-Path -Parent $OutFile
if (-not [string]::IsNullOrEmpty($outDir) -and -not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$cscArgs = @(
    "/nologo",
    "/noconfig",
    "/nostdlib+",
    "/target:library",
    "/optimize+",
    "/out:$OutFile",
    "/resource:$deathBellWav,ForWhomTheBellTolls.death_bell.wav"
) + $refArgs.ToArray() + @($sourceFile)

& $cscPath @cscArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Output "Built $OutFile"

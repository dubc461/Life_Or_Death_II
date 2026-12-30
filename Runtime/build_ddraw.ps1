# Build the x86 proxy and its managed companion. Keep ilasm's working
# filenames ASCII even when the checkout or user profile contains Unicode.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\Build-Common.ps1')

$ilasm = Join-Path $lordFramework 'ilasm.exe'
if (-not (Test-Path -LiteralPath $ilasm -PathType Leaf)) { throw "Missing assembler: $ilasm" }
$sources = $lordSharedSources + @(
    foreach ($name in @(
        'DdrawProxy.cs', 'BattleCursor.cs', 'PatchEngine.cs', 'PatchFixes_UiInput.cs', 'PatchFixes_MapAiSave.cs',
        'PatchFixes_SimCombat.cs', 'PatchFixes_GfxMedia.cs', 'PatchFixes_ThingNet.cs'
    )) { Join-Path $lordRuntimeSourceDir $name }
)

$stageName = 'lord2_ddraw_build_' + [Guid]::NewGuid().ToString('N')
$stageDir = Join-Path ([IO.Path]::GetTempPath()) $stageName
New-Item -ItemType Directory -Path $stageDir | Out-Null
try {
    $impl = Join-Path $stageDir 'DdrawProxyImpl.dll'
    Invoke-LordCompiler library $impl $sources @('/unsafe', '/r:System.Drawing.dll')

    Copy-Item -LiteralPath (Join-Path $lordRuntimeSourceDir 'ddraw_export.il') -Destination $stageDir
    Push-Location -LiteralPath $stageDir
    try {
        & $ilasm /nologo /dll /quiet ddraw_export.il /output:ddraw.dll
        if ($LASTEXITCODE -ne 0) { throw "ilasm.exe failed with exit code $LASTEXITCODE" }
    } finally {
        Pop-Location
    }

    New-Item -ItemType Directory -Force -Path $lordRuntimeBin | Out-Null
    foreach ($name in $lordPatchOutputs) {
        $outputPath = Join-Path $lordRuntimeBin $name
        Copy-Item -LiteralPath (Join-Path $stageDir $name) -Destination $outputPath -Force
        Write-LordArtifact $outputPath
    }
} finally {
    $job = Get-Item -LiteralPath $stageDir -Force -ErrorAction SilentlyContinue
    if ($job -and $job.FullName -eq $stageDir -and $job.Name -eq $stageName -and
        $job.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and
        -not ($job.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $job.FullName -Recurse -Force -ErrorAction Continue
    }
}

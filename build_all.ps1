[CmdletBinding()]
param([switch]$Clean)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Build-Common.ps1')

if ($Clean) {
    # Leave unrelated files and validation archives in dist alone.
    $suite = Join-Path $lordDistDir $lordSuiteName
    $zip = "$suite.zip"
    foreach ($path in @($lordRuntimeRoot, $lordLauncherRoot, $lordDistDir, $zip)) {
        if ((Test-Path -LiteralPath $path) -and
            ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing to clean a redirected path: $path"
        }
    }
    if (Test-Path -LiteralPath $zip -PathType Container) { throw "Unexpected directory: $zip" }
    Assert-LordBuildTree $lordRuntimeBin $lordPatchOutputs
    Assert-LordBuildTree $suite $lordSuiteOutputs
    foreach ($path in @($lordRuntimeBin, $suite, $zip)) {
        if (-not (Test-Path -LiteralPath $path)) { continue }
        $item = Get-Item -LiteralPath $path -Force
        if ($item.FullName -ne $path -or -not $item.FullName.StartsWith(
                $PSScriptRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Unexpected output path: $path"
        }
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
        Write-Host "Cleaned: $path"
    }
    return
}

# Each step checks the exit code of its own native tools and throws on failure.
foreach ($step in @('Runtime\build_ddraw.ps1', 'Launcher\build_dist.ps1')) {
    Write-Host "=== $step ==="
    & (Join-Path $PSScriptRoot $step)
}
Write-Host '=== build_all.ps1 complete ==='

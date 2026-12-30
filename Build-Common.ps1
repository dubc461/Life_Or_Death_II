# Windows PowerShell 5.1. The launcher and the in-game DLL share the same
# resource/configuration code.
$lordFramework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$lordRuntimeRoot = Join-Path $PSScriptRoot 'Runtime'
$lordLauncherRoot = Join-Path $PSScriptRoot 'Launcher'
$lordSharedRoot = Join-Path $PSScriptRoot 'Shared'
$lordAssetsRoot = Join-Path $PSScriptRoot 'Assets'
$lordLauncherIcon = Join-Path $lordAssetsRoot 'AUTORUN.ICO'
$lordRuntimeSourceDir = Join-Path $lordRuntimeRoot 'src'
$lordLauncherSourceDir = Join-Path $lordLauncherRoot 'src'
$lordRuntimeBin = Join-Path $lordRuntimeRoot 'bin'
$lordDistDir = Join-Path $lordLauncherRoot 'dist'

$lordSharedSources = foreach ($name in @(
    'AssemblyInfo.cs', 'PatchIni.cs', 'PatchConfig.cs', 'GameResources.cs', 'SaveCompatibility.cs'
)) { Join-Path $lordSharedRoot $name }

$lordPatchOutputs = @('ddraw.dll', 'DdrawProxyImpl.dll')
$lordAudioInputs = [ordered]@{}
foreach ($track in @('LordII_Track2', 'LordII_Track3')) {
    $lordAudioInputs["bgm\$track.flac"] = Join-Path $lordAssetsRoot "bgm\$track.wav"
}
$lordSuiteName = 'Lord2_Setup_Suite'
$lordSetupName = 'Lord2Launcher.exe'

# The same manifest drives copying, publication checks and targeted cleanup.
$lordPayload = [ordered]@{
    'THIRD_PARTY_NOTICES.md' = Join-Path $PSScriptRoot 'THIRD_PARTY_NOTICES.md'
    'tools\ffmpeg.exe' = Join-Path $lordAssetsRoot 'tools\ffmpeg.exe'
    'tools\ffmpeg-arm64.exe' = Join-Path $lordAssetsRoot 'tools\ffmpeg-arm64.exe'
    'tools\ffmpeg.LICENSE.txt' = Join-Path $lordAssetsRoot 'tools\ffmpeg.LICENSE.txt'
}
foreach ($file in $lordPatchOutputs) {
    $lordPayload["patch\$file"] = Join-Path $lordRuntimeBin $file
}
$lordPayload['patch\lord2patch.ini'] = Join-Path $lordAssetsRoot 'lord2patch.ini'
$lordSuiteOutputs = @($lordSetupName) + @($lordPayload.Keys) + @($lordAudioInputs.Keys)

function Invoke-LordCompiler([string]$Target, [string]$Output, [string[]]$Sources, [string[]]$Options) {
    $compiler = Join-Path $lordFramework 'csc.exe'
    foreach ($file in @($compiler) + $Sources) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing build input: $file" }
    }
    & $compiler /nologo /platform:x86 /codepage:65001 /optimize+ /debug- "/target:$Target" "/out:$Output" @Options @Sources
    if ($LASTEXITCODE -ne 0) { throw "csc.exe failed for $Output with exit code $LASTEXITCODE" }
}

function Write-LordArtifact([string]$Path) {
    $item = Get-Item -LiteralPath $Path
    $hash = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
    Write-Host ("Built: {0} ({1:N0} B, SHA-256: {2})" -f $item.FullName, $item.Length, $hash)
}

function Assert-LordPcmTrack([string]$Path) {
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($Path))
    try {
        $stream = $reader.BaseStream
        if ($reader.ReadUInt32() -ne 0x46464952 -or $reader.ReadUInt32() + 8L -ne $stream.Length -or
            $reader.ReadUInt32() -ne 0x45564157) { throw "Invalid RIFF/WAVE header: $Path" }
        $pcm = $false
        $audio = $false
        while ($stream.Position -lt $stream.Length) {
            $tag = $reader.ReadUInt32()
            $length = $reader.ReadUInt32()
            $next = $stream.Position + $length + ($length -band 1)
            if ($next -gt $stream.Length) { throw "Truncated WAV chunk: $Path" }
            if ($tag -eq 0x20746D66) { # fmt
                $pcm = $length -ge 16 -and $reader.ReadUInt16() -eq 1 -and $reader.ReadUInt16() -eq 2 -and
                    $reader.ReadUInt32() -eq 44100 -and $reader.ReadUInt32() -eq 176400 -and
                    $reader.ReadUInt16() -eq 4 -and $reader.ReadUInt16() -eq 16
            } elseif ($tag -eq 0x61746164) { # data
                $audio = $length -gt 0 -and $length % 4 -eq 0
            }
            $stream.Position = $next
        }
        if (-not ($pcm -and $audio)) { throw "Expected 44.1 kHz, 16-bit stereo PCM audio: $Path" }
    } finally { $reader.Dispose() }
}

# Refuse to remove or replace directories containing user data or redirections.
function Assert-LordBuildTree([string]$Root, [string[]]$Files) {
    if (-not (Test-Path -LiteralPath $Root)) { return }
    $item = Get-Item -LiteralPath $Root -Force
    if (-not $item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected build directory: $Root"
    }
    $folders = foreach ($file in $Files) { Split-Path -Parent $file }
    foreach ($child in (Get-ChildItem -LiteralPath $Root -Recurse -Force)) {
        $key = $child.FullName.Substring($item.FullName.Length + 1)
        if (($child.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            ($child.PSIsContainer -and $key -notin $folders) -or
            (-not $child.PSIsContainer -and $key -notin $Files)) {
            throw "Refusing to replace a non-build item: $($child.FullName)"
        }
    }
}

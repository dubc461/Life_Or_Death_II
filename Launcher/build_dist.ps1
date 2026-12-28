[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\Build-Common.ps1')
. (Join-Path $PSScriptRoot 'Publish-Suite.ps1')

$manifest = Join-Path $lordLauncherSourceDir 'app.manifest'
$xaml = Join-Path $lordLauncherSourceDir 'MainWindow.xaml'
$sources = $lordSharedSources + @(
    foreach ($name in @(
        'GameLaunch.cs', 'SupportedGame.cs',
        'Is5Archive.cs', 'DiscImage.cs', 'IsoAndIs3.cs', 'PatchBackup.cs',
        'FileBatch.cs', 'PatchIni.Editor.cs', 'LauncherLogs.cs', 'MainWindow.cs', 'App.cs'
    )) { Join-Path $lordLauncherSourceDir $name }
)

# Validate the release inputs before spending time compiling or copying.
foreach ($file in @($manifest, $xaml, $lordLauncherIcon) + @($lordPayload.Values)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -eq 0) {
        throw "Missing or empty build input: $file"
    }
}
foreach ($source in $lordAudioInputs.Values) { Assert-LordPcmTrack $source }

$forbidden = '\b(VirtualAllocEx|WriteProcessMemory|ReadProcessMemory|VirtualProtectEx|CREATE_SUSPENDED|PAGE_EXECUTE_READWRITE)\b'
$scanDirs = @($lordRuntimeSourceDir, $lordLauncherSourceDir, $lordSharedRoot)
$scanFiles = Get-ChildItem -LiteralPath $scanDirs -Filter '*.cs' -File
foreach ($file in $scanFiles) {
    if ([IO.File]::ReadAllText($file.FullName) -match $forbidden) {
        throw "Forbidden token '$($Matches[0])' in $($file.FullName)"
    }
}
Write-Host "Source scan passed for $($scanFiles.Count) C# files."

New-Item -ItemType Directory -Force -Path $lordDistDir | Out-Null
$stageRoot = Join-Path $PSScriptRoot ('.lord2-build-' + [Guid]::NewGuid().ToString('N'))
$script:keepLordStage = $false
New-Item -ItemType Directory -Path $stageRoot | Out-Null
try {
    $suiteOutDir = Join-Path $stageRoot $lordSuiteName
    $zipPath = "$suiteOutDir.zip"
    $outExe = Join-Path $suiteOutDir $lordSetupName
    New-Item -ItemType Directory -Path $suiteOutDir | Out-Null

    # Only the XAML and icon belong in the WPF assembly. All payload files
    # are shipped separately and checked against the release manifest.
    $wpf = Join-Path $lordFramework 'WPF'
    $options = @(
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll', "/r:$lordFramework\System.Xaml.dll",
        "/r:$wpf\WindowsBase.dll", "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll",
        "/win32manifest:$manifest", "/win32icon:$lordLauncherIcon",
        "/resource:$xaml,MainWindow.xaml", "/resource:$lordLauncherIcon,app.ico"
    )
    if (@($options -like '/resource:*').Count -ne 2) { throw 'Expected exactly two UI resources.' }
    Invoke-LordCompiler winexe $outExe $sources $options
    if ((Get-Item -LiteralPath $outExe).Length -ge 1MB) { throw 'Installer size must remain below 1 MB.' }

    foreach ($entry in $lordPayload.GetEnumerator()) {
        $destination = Join-Path $suiteOutDir $entry.Key
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $destination))
        Copy-Item -LiteralPath $entry.Value -Destination $destination
    }
    # Keep the source PCM files for disc tools. Only lossless FLAC goes into the suite.
    $ffmpeg = $lordPayload['tools\ffmpeg.exe']
    [void][IO.Directory]::CreateDirectory((Join-Path $suiteOutDir 'bgm'))
    foreach ($track in $lordAudioInputs.GetEnumerator()) {
        $destination = Join-Path $suiteOutDir $track.Key
        & $ffmpeg -nostdin -n -v error -xerror -i $track.Value -map 0:a:0 -map_metadata -1 -c:a flac -compression_level 12 -f flac $destination
        if ($LASTEXITCODE -ne 0) { throw "FLAC encoding failed: $($track.Value)" }
        Write-Host ("Encoded: {0} ({1:N0} B)" -f $track.Key, (Get-Item -LiteralPath $destination).Length)
    }
    Assert-LordBuildTree $suiteOutDir $lordSuiteOutputs

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($suiteOutDir, $zipPath,
        [IO.Compression.CompressionLevel]::Optimal, $true)
    Test-LordSuiteArchive $suiteOutDir $zipPath
    Publish-LordSuite $stageRoot $lordDistDir

    Write-LordArtifact (Join-Path $lordDistDir "$lordSuiteName\$lordSetupName")
    Write-LordArtifact (Join-Path $lordDistDir "$lordSuiteName.zip")
} finally {
    if (-not $script:keepLordStage -and (Test-Path -LiteralPath $stageRoot)) {
        $job = Get-Item -LiteralPath $stageRoot -Force
        if ($job.Parent.FullName -eq [IO.Path]::GetFullPath($PSScriptRoot) -and
            $job.Name -match '^\.lord2-build-[a-f0-9]{32}$' -and
            -not ($job.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Remove-Item -LiteralPath $job.FullName -Recurse -Force -ErrorAction Continue
        }
    }
}

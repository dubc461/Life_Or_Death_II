[CmdletBinding()]
param(
    [string]$SourceDir = "",
    [string]$OutputIso = "",
    [string]$VolumeLabel = "LORD2_CD",
    [string]$StageDir = "",
    [switch]$Verify,
    [switch]$KeepStage,
    [switch]$PureTrack1,
    [switch]$Force
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot '..\Build-Common.ps1')
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..\..")).Path

if ([string]::IsNullOrWhiteSpace($SourceDir)) {
    $SourceDir = $env:LORD2_DISC_DIR
}

if ([string]::IsNullOrWhiteSpace($SourceDir) -or -not (Test-Path -LiteralPath $SourceDir -PathType Container)) {
    throw "Usage: .\build_iso.ps1 -SourceDir <original disc files dir> [-OutputIso <path.iso>] [-VolumeLabel LORD2_CD] [-Verify] [-PureTrack1] (or set env var LORD2_DISC_DIR)."
}

$SourceDir = (Resolve-Path -LiteralPath $SourceDir).Path
if (-not (Test-Path -LiteralPath (Join-Path $SourceDir "GROUND.RES"))) {
    throw "Source directory does not look like a Lord2 original disc root (missing GROUND.RES): $SourceDir"
}

if ([string]::IsNullOrWhiteSpace($OutputIso)) {
    $sourceParent = Split-Path -Parent $SourceDir
    $OutputIso = Join-Path $sourceParent "Lord2_MoRiChuanShuo_CD.iso"
}

$fullOutIso = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputIso)
$repoPrefix = $repoRoot.TrimEnd('\') + '\'
if ($fullOutIso.StartsWith($repoPrefix, [System.StringComparison]::OrdinalIgnoreCase) -or $fullOutIso -ieq $repoRoot) {
    throw "Refusing to write ISO image inside the source/docs repository ($repoRoot). Pass -OutputIso pointing outside Life_or_Death_2."
}
$OutputIso = $fullOutIso

$sourcePrefix = $SourceDir.TrimEnd('\') + '\'
if ([IO.Path]::GetExtension($OutputIso) -ine '.iso' -or $OutputIso.StartsWith($sourcePrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Choose an .iso path outside the input disc.'
}
if ((Test-Path -LiteralPath $OutputIso) -and -not $Force) { throw 'Output already exists. Choose a new name or pass -Force.' }
if ($VolumeLabel -notmatch '^[A-Za-z0-9_]{1,32}$') { throw 'Invalid ISO volume label.' }
$hasCab = Test-Path -LiteralPath (Join-Path $SourceDir 'INSTALL\data1.cab') -PathType Leaf
$hasIs3 = Test-Path -LiteralPath (Join-Path $SourceDir 'INSTALL\_SETUP.1') -PathType Leaf
if (!$hasCab -and !$hasIs3) { throw 'Missing INSTALL\data1.cab or INSTALL\_SETUP.1.' }
foreach ($required in @((0..17 | ForEach-Object {"$_.msn"})) + @('Name.avi','END.AVI','M0.AVI','M1.AVI','M2.AVI','M3.AVI','M4.AVI')) {
    if (-not (Test-Path -LiteralPath (Join-Path $SourceDir $required) -PathType Leaf)) { throw "Missing disc file $required" }
}
if ([string]::IsNullOrWhiteSpace($StageDir)) { $StageDir = [IO.Path]::GetTempPath() }
$stageParent = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StageDir).TrimEnd('\') + '\'
if ($stageParent.StartsWith($sourcePrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Stage parent must be outside the source.' }
$stageName = 'lord2-iso-' + [guid]::NewGuid().ToString('N')
$privateDir = [IO.Path]::GetFullPath((Join-Path $stageParent $stageName))
$StageDir = Join-Path $privateDir 'disc'
$verifyTree = Join-Path $privateDir 'verify'
$tmpIso = Join-Path (Split-Path -Parent $OutputIso) ($stageName + '.iso')
[void][IO.Directory]::CreateDirectory((Split-Path -Parent $OutputIso))
if ((Test-Path -LiteralPath $privateDir) -or (Test-Path -LiteralPath $tmpIso)) { throw 'Temporary path collision.' }
if (-not ("ImapiIsoWriter" -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

public static class ImapiIsoWriter
{
    public static long WriteStreamToFile(object comStream, string outputPath)
    {
        IStream stream = (IStream)comStream;
        byte[] buffer = new byte[1024 * 1024];
        IntPtr readPtr = Marshal.AllocCoTaskMem(sizeof(int));
        long total = 0;
        try
        {
            using (FileStream fs = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length))
            {
                while (true)
                {
                    Marshal.WriteInt32(readPtr, 0);
                    stream.Read(buffer, buffer.Length, readPtr);
                    int read = Marshal.ReadInt32(readPtr);
                    if (read <= 0)
                    {
                        break;
                    }
                    fs.Write(buffer, 0, read);
                    total += read;
                }
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(readPtr);
        }
        return total;
    }
}
"@
}

function Copy-LordDiscFile([string]$Source, [string]$Relative) {
    $path = Join-Path $StageDir $Relative
    [void][IO.Directory]::CreateDirectory((Split-Path -Parent $path))
    Copy-Item -LiteralPath $Source -Destination $path -Force
    $item = Get-Item -LiteralPath $path -Force
    if ($item.IsReadOnly) { $item.IsReadOnly = $false }
}

Write-Host "CD root      : $SourceDir"
Write-Host "Output ISO   : $OutputIso"
Write-Host "Stage dir    : $StageDir"
Write-Host "Volume label : $VolumeLabel"
Write-Host "PureTrack1   : $([bool]$PureTrack1)"

try {
    New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

    foreach ($file in (Get-ChildItem -LiteralPath $SourceDir -Recurse -Force -File)) {
        $rel = $file.FullName.Substring($sourcePrefix.Length)
        if ($rel -match '^(RE\\|-$|(INSTALL|NETWAR)\\SETUP_16bit\.EXE\.bak$)' -or
            ($PureTrack1 -and $rel -match '^CDDA\\')) { continue }
        Copy-LordDiscFile $file.FullName $rel
    }
    if (-not $PureTrack1) {
        foreach ($bundled in $lordAudioInputs.Values) {
            $relative = Join-Path 'CDDA' (Split-Path -Leaf $bundled)
            if (Test-Path -LiteralPath (Join-Path $StageDir $relative) -PathType Leaf) { continue }
            Assert-LordPcmTrack $bundled
            Copy-LordDiscFile $bundled $relative
        }
    }

    $stagedFiles = @(Get-ChildItem -LiteralPath $StageDir -File -Force -Recurse)
    $payloadBytes = ($stagedFiles | Measure-Object -Sum -Property Length).Sum
    Write-Host ("Staged {0} files ({1:N0} bytes)" -f $stagedFiles.Count, $payloadBytes)

    # Build ISO9660 + Joliet image via built-in Windows IMAPI2FS
    $fsi = New-Object -ComObject IMAPI2FS.MsftFileSystemImage
    $fsi.FileSystemsToCreate = 3 # FsiFileSystemISO9660 (1) | FsiFileSystemJoliet (2)
    $fsi.VolumeName = $VolumeLabel
    $fsi.FreeMediaBlocks = 0 # No fixed 650MB ceiling; still stays well within CD limits

    $fsi.Root.AddTree($StageDir, $false)

    $result = $fsi.CreateResultImage()
    $expectedIsoBytes = [int64]$result.TotalBlocks * [int64]$result.BlockSize
    Write-Host ("IMAPI2FS image: {0} blocks x {1} B = {2:N0} B" -f $result.TotalBlocks, $result.BlockSize, $expectedIsoBytes)

    $writtenBytes = [ImapiIsoWriter]::WriteStreamToFile($result.ImageStream, $tmpIso)
    if ($writtenBytes -ne $expectedIsoBytes) {
        throw "ISO write size mismatch: wrote $writtenBytes B, expected $expectedIsoBytes B"
    }

    # Release COM references promptly
    [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($result)
    [void][System.Runtime.InteropServices.Marshal]::ReleaseComObject($fsi)
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()

    if ($Verify) {
        $pvd = [IO.File]::OpenRead($tmpIso)
        try {
            $pvd.Position = 16 * 2048
            $block = New-Object byte[] 2048
            if ($pvd.Read($block,0,2048) -ne 2048 -or [Text.Encoding]::ASCII.GetString($block,1,5) -ne 'CD001') { throw 'Invalid PVD.' }
            $foundLabel = [Text.Encoding]::ASCII.GetString($block,40,32).TrimEnd(' ',[char]0)
            if ($foundLabel -ine $VolumeLabel) { throw "Volume label mismatch $foundLabel" }
        } finally { $pvd.Dispose() }
        # Use the same built-in ISO reader as the suite's icon extraction.
        # Verification never mounts the image or alters drive selection.
        New-Item -ItemType Directory -Path $verifyTree | Out-Null
        & "$env:WINDIR\System32\tar.exe" -xf $tmpIso -C $verifyTree
        if ($LASTEXITCODE -ne 0) { throw 'ISO verification extraction failed.' }
        $map = [Collections.Generic.Dictionary[string,long]]::new([StringComparer]::Ordinal)
        foreach ($entry in $stagedFiles) {
            $map.Add($entry.FullName.Substring($StageDir.Length + 1), $entry.Length)
        }
        $count = 0
        foreach ($file in (Get-ChildItem -LiteralPath $verifyTree -File -Force -Recurse)) {
            $rel = $file.FullName.Substring($verifyTree.Length + 1)
            if (!$map.ContainsKey($rel) -or $map[$rel] -ne $file.Length) { throw "Path, case or length mismatch $rel" }
            $expected = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $StageDir $rel)).Hash
            if ((Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash -ne $expected) { throw "SHA-256 mismatch $rel" }
            [void]$map.Remove($rel)
            $count++
        }
        if ($map.Count) { throw "Missing $($map.Count) files in ISO." }
        Write-Host "Verified all $count files (relative path, exact case, length and SHA-256)."
    }

    # Publish only after verification. Never remove another run's temporary file.
    if ($Force -and (Test-Path -LiteralPath $OutputIso)) { [IO.File]::Replace($tmpIso,$OutputIso,$null) }
    else { [IO.File]::Move($tmpIso,$OutputIso) }
    $isoSha256 = (Get-FileHash -LiteralPath $OutputIso -Algorithm SHA256).Hash
    Write-Host ("Created ISO {0} ({1:N0} B, SHA-256 {2})" -f $OutputIso, $writtenBytes, $isoSha256)
} finally {
    if (Test-Path -LiteralPath $tmpIso -PathType Leaf) { Remove-Item -LiteralPath $tmpIso -Force }
    if (!$KeepStage -and (Test-Path -LiteralPath $privateDir -PathType Container)) {
        $resolved = (Resolve-Path -LiteralPath $privateDir).Path
        if ($resolved -ine ($stageParent + $stageName) -or (Split-Path -Leaf $resolved) -notmatch '^lord2-iso-[0-9a-f]{32}$' -or
            ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Refusing to clean an unexpected working directory.'
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

# Uses the release manifest from Build-Common.ps1. The staging directory
# and dist share a volume so publication uses renames, including rollback.
function Test-LordSuiteArchive([string]$Folder, [string]$Zip) {
    $pending = @{}
    foreach ($relative in $lordSuiteOutputs) {
        if ($relative -match '(\.(avi|res|msn)$|(^|\\)Lord2(_n)?\.exe$)') {
            throw "Forbidden game file in release manifest: $relative"
        }
        $name = "$lordSuiteName/$relative".Replace('\','/')
        $pending[$name] = (Get-FileHash -LiteralPath (Join-Path $Folder $relative) -Algorithm SHA256).Hash
    }
    $archive = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        foreach ($entry in $archive.Entries) {
            $name = $entry.FullName.Replace('\','/')
            if (-not $pending.ContainsKey($name)) { throw "Unknown or duplicate ZIP entry: $name" }
            $stream = $entry.Open()
            try { $digest = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
            finally { $stream.Dispose() }
            if ($digest -ne $pending[$name]) { throw "ZIP content mismatch: $name" }
            $pending.Remove($name)
        }
        if ($pending.Count) { throw "Incomplete ZIP: $($pending.Keys -join ', ')" }
        Write-Host "Verified all $($archive.Entries.Count) ZIP entries against the staged files."
    } finally { $archive.Dispose() }
}

function Publish-LordSuite([string]$Stage, [string]$Destination) {
    $parent = [IO.Path]::GetFullPath($PSScriptRoot)
    $Stage = [IO.Path]::GetFullPath($Stage)
    $Destination = [IO.Path]::GetFullPath($Destination)
    if ((Split-Path -Parent $Stage) -ne $parent -or (Split-Path -Leaf $Stage) -notmatch '^\.lord2-build-[a-f0-9]{32}$' -or
        $Destination -ne (Join-Path $parent 'dist')) { throw 'Unexpected build directory.' }

    $liveDir = Join-Path $Destination $lordSuiteName
    $liveZip = "$liveDir.zip"
    $newDir = Join-Path $Stage $lordSuiteName
    $newZip = "$newDir.zip"
    $prevDir = Join-Path $Stage 'previous'
    $prevZip = Join-Path $Stage 'previous.zip'
    $lockPath = Join-Path $parent '.lord2-publish.lock'
    $lock = [IO.FileStream]::new($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite,
        [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
    try {
        foreach ($path in @($Stage,$Destination,$liveDir,$liveZip,$newDir,$newZip)) {
            if ((Test-Path -LiteralPath $path) -and
                ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw "Refusing to replace a redirected output: $path"
            }
        }
        if ((Test-Path -LiteralPath $liveDir -PathType Leaf) -or (Test-Path -LiteralPath $liveZip -PathType Container)) {
            throw 'The suite output path is occupied by a different file type.'
        }
        Assert-LordBuildTree $liveDir $lordSuiteOutputs
        $hasNewDir = $false
        try {
            if (Test-Path -LiteralPath $liveDir) { [IO.Directory]::Move($liveDir,$prevDir) }
            if (Test-Path -LiteralPath $liveZip) { [IO.File]::Move($liveZip,$prevZip) }
            [IO.Directory]::Move($newDir,$liveDir)
            $hasNewDir = $true
            [IO.File]::Move($newZip,$liveZip)
        } catch {
            try {
                if ($hasNewDir) { [IO.Directory]::Move($liveDir,$newDir) }
                if (Test-Path -LiteralPath $prevDir) { [IO.Directory]::Move($prevDir,$liveDir) }
                if (Test-Path -LiteralPath $prevZip) { [IO.File]::Move($prevZip,$liveZip) }
            } catch {
                $script:keepLordStage = $true
                throw "Publish rollback incomplete. Previous files retained at $Stage. $_"
            }
            throw
        }
    } finally { $lock.Dispose() }
}


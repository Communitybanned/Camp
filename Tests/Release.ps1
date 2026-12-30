$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Push-Location $root
try {
    $source = Get-Content Updates.cs -Raw
    if ($source -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)') { throw 'Missing version' }
    $version = $Matches[1]
    $guide = 'Прочти.txt'
    foreach ($doc in 'README.md', $guide) {
        if (!(Get-Content $doc -First 1 -Encoding UTF8).Contains("Camp $version ")) { throw "Version mismatch in $doc" }
    }
    & ./release.ps1 -Tag "v$version"
    $manifest = Get-Content .camp/release/CampUpdate.json -Raw | ConvertFrom-Json
    $asset = $manifest.assets[0]
    $zip = Get-Item .camp/release/CampFriends.zip
    if ($manifest.tag_name -cne "v$version" -or $asset.name -cne $zip.Name -or
        $asset.size -ne $zip.Length -or $asset.digest -ne ('sha256:' + (Get-FileHash $zip.FullName).Hash)) { throw 'Invalid update metadata' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($zip.FullName)
    try {
        if (Compare-Object @('Camp.exe',$guide) @($archive.Entries.FullName) -CaseSensitive) { throw 'Unexpected release contents' }
    } finally { $archive.Dispose() }
    $work = New-Item -ItemType Directory -Path ('.camp/check-' + [guid]::NewGuid().ToString('N'))
    [IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName,$work.FullName)
    foreach ($file in 'Camp.exe',$guide) {
        $original = if ($file -eq 'Camp.exe') { '.camp/release/Camp.exe' } else { $guide }
        if ((Get-FileHash $original).Hash -ne (Get-FileHash (Join-Path $work.FullName $file)).Hash) { throw "Archive mismatch $file" }
    }
    Set-Location $work.FullName
    foreach ($suite in 'Profiles','Worlds') {
        & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll (Join-Path $PSScriptRoot "$suite.cs")
        if ($LASTEXITCODE) { throw "Compile failed $suite" }
        & ".\$suite.exe"
        if ($LASTEXITCODE) { throw "Failed $suite" }
    }
    foreach ($arg in '--test','--ui-test','--sync-test') {
        $proc = Start-Process .\Camp.exe -ArgumentList $arg -WindowStyle Hidden -PassThru
        if (!$proc.WaitForExit(90000)) { $proc.Kill(); throw "Timeout $arg" }
        if ($proc.ExitCode -ne 0) { throw "Failed $arg in $work" }
        "OK $arg"
    }
    "PASS Camp $version | $work"
} finally { Pop-Location }
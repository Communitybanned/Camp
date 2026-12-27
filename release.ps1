param([Parameter(Mandatory=$true)][ValidatePattern('^v\d+\.\d+\.\d+$')][string]$Tag)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    & .\build.cmd release
    if ($LASTEXITCODE) { throw 'Build failed' }
    $dir = (Resolve-Path .camp/release).Path
    $exe = Join-Path $dir 'Camp.exe'
    $meta = [Reflection.AssemblyName]::GetAssemblyName($exe)
    if ($meta.Name -cne 'Camp' -or $meta.Version.ToString() -cne ($Tag.Substring(1) + '.0')) {
        throw "Unexpected assembly for $Tag - $meta"
    }
    $zip = Join-Path $dir 'CampFriends.zip'
    Compress-Archive -LiteralPath $exe, (Join-Path $PSScriptRoot 'Прочти.txt') -DestinationPath $zip -Force
    $asset = @{
        name = 'CampFriends.zip'
        size = (Get-Item $zip).Length
        digest = 'sha256:' + (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    @{tag_name=$Tag; assets=@($asset)} | ConvertTo-Json -Depth 4 |
        Set-Content (Join-Path $dir 'CampUpdate.json') -Encoding ascii
    Get-Content (Join-Path $dir 'CampUpdate.json')
} finally { Pop-Location }

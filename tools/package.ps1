$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE)" }
}
Invoke-Dotnet @('restore', 'PTCC.slnx', '--locked-mode')
Invoke-Dotnet @('run', '-c', 'Release', '--project', 'tests/PTCC.Checks', '--', '.')
$releaseRoot = Join-Path 'out' ('build-' + [guid]::NewGuid().ToString('N'))
$release = Join-Path $releaseRoot 'GTM'
Invoke-Dotnet @('publish', 'src/PTCC.Desktop', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-o', $release)
Copy-Item README.md $release
Copy-Item docs $release -Recurse
Copy-Item demo (Join-Path $release 'demo-materials') -Recurse
Compress-Archive -Path $release -DestinationPath (Join-Path $releaseRoot 'GTM-win-x64.zip')
Write-Host (Resolve-Path $releaseRoot)

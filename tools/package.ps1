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
Copy-Item tools/Start-Demo.cmd (Join-Path $release 'Start Demo.cmd')
Copy-Item tools/Start-Night-Demo.cmd (Join-Path $release 'Start Night Demo.cmd')
Compress-Archive -Path $release -DestinationPath (Join-Path $releaseRoot 'GTM-0.3.2-preview-win-x64.zip')
$demoRelease = Join-Path $releaseRoot 'GTM-Demo'
Copy-Item $release $demoRelease -Recurse
Copy-Item docs/DEMO-QUICKSTART.md (Join-Path $demoRelease 'Quick start.md')
New-Item -ItemType File -Path (Join-Path $demoRelease "GTM.demo") | Out-Null
Compress-Archive -Path $demoRelease -DestinationPath (Join-Path $releaseRoot 'GTM-Demo-win-x64.zip')
& (Join-Path $PSScriptRoot '../tests/windows_startup.ps1') -Archive @(
    (Join-Path $releaseRoot 'GTM-0.3.2-preview-win-x64.zip'),
    (Join-Path $releaseRoot 'GTM-Demo-win-x64.zip')
)
Write-Host (Resolve-Path $releaseRoot)

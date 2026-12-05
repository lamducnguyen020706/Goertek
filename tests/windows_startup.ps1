# Smoke-test the distributed Windows app in a fresh, disposable workspace.
param([Parameter(Mandatory)][string[]]$Archive)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$log = Join-Path $env:LOCALAPPDATA 'Goertek/GTM/logs/startup-error.log'
if (Get-Process -Name GTM -ErrorAction SilentlyContinue) {
    throw 'The startup check requires a Windows session without an existing GTM instance.'
}
foreach ($path in $Archive) {
    $root = Join-Path ([IO.Path]::GetTempPath()) ('GTM-startup-' + [guid]::NewGuid().ToString('N'))
    $process = $null
    try {
        [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $path).Path, $root)
        $exe = @(Get-ChildItem $root -Filter GTM.exe -Recurse)
        if ($exe.Count -ne 1) { throw "Expected one GTM.exe in $path" }
        $folder = $exe[0].DirectoryName
        $began = [DateTime]::UtcNow
        $process = Start-Process -FilePath $exe[0].FullName -WorkingDirectory $folder -PassThru
        $ready = $false
        $deadline = $began.AddMinutes(2)
        do {
            $process.Refresh()
            if ($process.HasExited) { throw "GTM exited with code $($process.ExitCode)" }
            if ((Test-Path $log) -and (Get-Item $log).LastWriteTimeUtc -ge $began) { throw (Get-Content $log -Raw) }
            $socket = Get-NetTCPConnection -State Listen -OwningProcess $process.Id -ErrorAction SilentlyContinue |
                Where-Object LocalAddress -eq '127.0.0.1' | Select-Object -First 1
            if ($socket) {
                $url = "http://127.0.0.1:$($socket.LocalPort)/"
                $response = Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 10
                $ready = $response.StatusCode -eq 200 -and $response.Content.Contains('Goertek Task Management')
            }
            if (-not $ready) { Start-Sleep -Milliseconds 500 }
        } until ($ready -or [DateTime]::UtcNow -gt $deadline)
        if (-not $ready) { throw "GTM did not serve the workspace from $path" }
        $second = Start-Process -FilePath $exe[0].FullName -WorkingDirectory $folder -PassThru
        try {
            if (-not $second.WaitForExit(10000) -or $second.ExitCode -ne 0) { throw 'Reopening GTM did not return to the running instance.' }
        } finally {
            if (-not $second.HasExited) { $second.Kill(); $second.WaitForExit() }
            $second.Dispose()
        }
        Start-Sleep -Seconds 2
        if ((Test-Path $log) -and (Get-Item $log).LastWriteTimeUtc -ge $began) { throw (Get-Content $log -Raw) }
        if ((Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 10).StatusCode -ne 200) { throw 'Workspace stopped after reopening.' }
        $dataRoot = if (Test-Path (Join-Path $folder 'GTM.demo')) { Join-Path $folder 'DEMO' } else { $folder }
        if (-not (Test-Path (Join-Path $dataRoot 'data/PTCC.sqlite'))) { throw 'Expected station data was not initialized.' }
        Write-Output "PASS $path opened from its ZIP and served GTM after a second launch."
    } finally {
        if ($process) {
            if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
            $process.Dispose()
        }
        if (Test-Path $root) { Remove-Item $root -Recurse -Force }
    }
}

# Day8 Launcher installer for Windows (PowerShell 5.1 and 7):
#   irm https://day8.steelhullstudio.nl/win/ | iex
# Installs to %LOCALAPPDATA%\Day8\Launcher, next to the other Day8 data (no administrator rights needed), checks the download
# against the SHA-256 in latest.json, adds Start menu and desktop shortcuts and starts the launcher.
# A file fetched by PowerShell carries no "downloaded from the internet" mark, so SmartScreen does
# not stop the launcher. Smart App Control (Windows 11) checks every program; see the end.
& {
  try {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $base = 'https://day8.steelhullstudio.nl/downloads/launcher/'
    $dir = Join-Path $env:LOCALAPPDATA 'Day8\Launcher'
    $exe = Join-Path $dir 'Day8Launcher.exe'
    $tmp = "$exe.download"

    Write-Host ''
    Write-Host '  Day8 Launcher installer' -ForegroundColor Red
    Write-Host ''
    $latest = Invoke-RestMethod ($base + 'latest.json')
    $entry = $latest.files.'app-win-x64'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null

    Write-Host "  Downloading Day8 Launcher $($latest.version)..."
    Invoke-WebRequest -UseBasicParsing -Uri ($base + $entry.file) -OutFile $tmp
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $tmp).Hash.ToLowerInvariant()
    if ($hash -ne $entry.sha256) {
        Remove-Item -Force -LiteralPath $tmp
        throw 'The download is damaged (checksum mismatch). Please run the installer again.'
    }

    # An open launcher keeps its exe locked; the game itself keeps running.
    Get-Process -Name Day8Launcher -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
    Start-Sleep -Milliseconds 500
    Move-Item -Force -LiteralPath $tmp -Destination $exe
    Unblock-File -LiteralPath $exe

    $shell = New-Object -ComObject WScript.Shell
    foreach ($folder in @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop'))) {
        if (-not $folder) { continue }
        $lnk = $shell.CreateShortcut((Join-Path $folder 'Day8 Launcher.lnk'))
        $lnk.TargetPath = $exe
        $lnk.WorkingDirectory = $dir
        $lnk.Description = 'Day8 Launcher for 7 Days to Die'
        $lnk.Save()
    }

    Start-Sleep -Seconds 2
    if (-not (Test-Path -LiteralPath $exe)) {
        Write-Host ''
        Write-Host '  Windows Security removed the launcher right after the download.' -ForegroundColor Yellow
        Write-Host '  Open Windows Security > Virus & threat protection > Protection history,'
        Write-Host '  choose the Day8Launcher entry and pick Restore, then run this installer again.'
        Write-Host '  Day8 is new and not signed yet, which is why Windows does not know it.'
        Read-Host '  Press Enter to close'
        return
    }
    Write-Host "  Installed to $exe" -ForegroundColor Green
    Write-Host '  Start it later from the Start menu or the desktop: Day8 Launcher.'

    $sac = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -Name VerifiedAndReputablePolicyState -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
    if ($sac -eq 1) {
        Write-Host ''
        Write-Host '  Smart App Control is on in this Windows.' -ForegroundColor Yellow
        Write-Host '  It blocks every program that is not signed by a known publisher, and Day8 is not'
        Write-Host '  signed yet. Windows has no exception list for it. If you see "Part of this app has'
        Write-Host '  been blocked", the launcher can only run with Smart App Control off'
        Write-Host '  (Windows Security > App & browser control > Smart App Control settings).'
    }

    Write-Host ''
    Write-Host '  Starting the Day8 Launcher...'
    Start-Process -FilePath $exe -WorkingDirectory $dir
  } catch {
    Write-Host ''
    Write-Host "  The Day8 installer stopped: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host '  Help: https://day8.steelhullstudio.nl/launcher/'
    Write-Host ''
    Read-Host '  Press Enter to close'
  }
}

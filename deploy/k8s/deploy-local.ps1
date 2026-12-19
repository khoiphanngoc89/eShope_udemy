# One command for the whole local stack, from Windows PowerShell:
#   .\deploy\k8s\deploy-local.ps1        (Ctrl+C stops the port-forwards)
# Installs what is missing inside WSL2 (systemd, k3s, .NET 10, openssl, python3),
# then runs deploy-local.sh. Safe to re-run: finished steps are skipped.
# Everything inside WSL runs as root, so there is no sudo password prompt.
# Only thing it cannot do for you: install WSL itself (needs admin + reboot).
param([string]$Distro = 'Ubuntu')

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

function Step($m) { Write-Host "`n==> $m" -ForegroundColor Cyan }

# Run a bash script inside the distro as root (stdin, LF endings) with a spinner.
# Returns the script output; on failure prints it and throws.
function Invoke-Root([string]$Label, [string]$Script) {
    # base64 on the command line: piping text adds a trailing CR that breaks bash.
    $b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($Script -replace "`r", '')))
    $job = Start-Job -ArgumentList $Distro, $b64 -ScriptBlock {
        param($d, $b)
        $o = wsl.exe -d $d -u root bash -c "echo $b | base64 -d | bash" 2>&1 | Out-String
        [pscustomobject]@{ Code = $LASTEXITCODE; Out = $o }
    }
    $frames = '|', '/', '-', '\'
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $i = 0
    while ($job.State -eq 'Running') {
        Write-Host ("`r  {0} {1}  {2:mm\:ss}  " -f $frames[$i++ % 4], $Label, $sw.Elapsed) -NoNewline -ForegroundColor Yellow
        Start-Sleep -Milliseconds 120
    }
    $r = Receive-Job $job
    Remove-Job $job
    if ($r.Code -ne 0) {
        Write-Host ("`r  [FAIL] {0}  {1:mm\:ss}          " -f $Label, $sw.Elapsed) -ForegroundColor Red
        Write-Host $r.Out
        throw "$Label failed (exit $($r.Code))."
    }
    Write-Host ("`r  [ OK ] {0}  {1:mm\:ss}          " -f $Label, $sw.Elapsed) -ForegroundColor Green
    return $r.Out
}

# 1. WSL + distro
Step "Check WSL and the '$Distro' distro"
if (-not (Get-Command wsl.exe -ErrorAction SilentlyContinue)) {
    throw "wsl.exe not found. Run 'wsl --install -d $Distro' in an admin PowerShell, reboot, then run this script again."
}
$distros = (wsl.exe -l -q) -replace "`0", '' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
if ($distros -notcontains $Distro) {
    throw "Distro '$Distro' is not installed. Run 'wsl --install -d $Distro' (admin PowerShell), finish its first-run user setup, then run this script again. Or pass -Distro <name>."
}

# 2. Packages + systemd flag
Step 'Prepare WSL'
$restart = $false
$out = Invoke-Root 'Install packages, enable systemd' @'
set -e
export DEBIAN_FRONTEND=noninteractive
need=
for t in curl openssl python3; do command -v $t >/dev/null 2>&1 || need=1; done
if [ -n "$need" ]; then
  apt-get update -qq
  apt-get install -y -qq curl openssl python3 ca-certificates
fi
if ! grep -qsE '^systemd *= *true' /etc/wsl.conf; then
  if grep -qs '^\[boot\]' /etc/wsl.conf; then sed -i '/^\[boot\]/a systemd=true' /etc/wsl.conf
  else printf '\n[boot]\nsystemd=true\n' >> /etc/wsl.conf; fi
  echo NEED_RESTART
fi
'@
if ($out -match 'NEED_RESTART') { $restart = $true }

if ($restart) {
    Step 'Restart WSL so systemd starts (one time)'
    wsl.exe --terminate $Distro
    Write-Host '  [ OK ] WSL restarted' -ForegroundColor Green
}

# 3. Wait for systemd, then k3s + .NET 10
Step 'Install k3s and .NET 10 if missing'
[void](Invoke-Root 'Wait for systemd, install k3s and .NET 10' @'
set -e
for i in $(seq 1 60); do
  s=$(systemctl is-system-running 2>/dev/null || true)
  case "$s" in running|degraded) break ;; esac
  sleep 2
done
case "$s" in running|degraded) ;; *) echo "systemd is not running in WSL (state: $s)" >&2; exit 1 ;; esac

if ! command -v k3s >/dev/null 2>&1; then
  curl -sfL https://get.k3s.io | INSTALL_K3S_EXEC="--disable traefik --disable servicelb" sh -
fi

if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  curl -fsSL https://dot.net/v1/dotnet-install.sh | bash /dev/stdin --channel 10.0 --install-dir /usr/share/dotnet
  ln -sf /usr/share/dotnet/dotnet /usr/local/bin/dotnet
fi
dotnet --version
'@)

# 4. Deploy (as root: no sudo prompt)
Step 'Deploy the stack'
wsl.exe -d $Distro -u root --cd $repo bash deploy/k8s/deploy-local.sh
exit $LASTEXITCODE

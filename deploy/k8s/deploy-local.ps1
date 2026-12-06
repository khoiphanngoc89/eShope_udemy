# Windows entry point: runs deploy-local.sh inside WSL2, where k3s lives.
# Run from PowerShell: .\deploy\k8s\deploy-local.ps1   (Ctrl+C stops the forwards)
param([string]$Distro = 'Ubuntu')

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
wsl.exe -d $Distro --cd $repo bash deploy/k8s/deploy-local.sh
exit $LASTEXITCODE

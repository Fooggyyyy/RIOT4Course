# Preflight for Lab 10: tools Jenkins (and you) need on the agent PATH.
$ErrorActionPreference = 'Continue'

function Show-Tool([string]$Name, [scriptblock]$Probe) {
    Write-Host "=== $Name ===" -ForegroundColor Cyan
    try {
        & $Probe
        Write-Host "OK: $Name" -ForegroundColor Green
    } catch {
        Write-Host "FAIL: $Name - $($_.Exception.Message)" -ForegroundColor Red
    }
    Write-Host
}

Show-Tool 'git'      { git --version }
Show-Tool 'dotnet'   { dotnet --version }
Show-Tool 'docker'   { docker --version; docker info 2>$null | Select-Object -First 5 }
Show-Tool 'kubectl'  { kubectl version --client }
Show-Tool 'minikube' { minikube version }
Show-Tool 'helm'     {
    $env:Path = "$env:LOCALAPPDATA\helm\windows-amd64;$env:Path"
    helm version
}

Write-Host 'If any tool FAIL - install it or fix PATH for the Jenkins service account.' -ForegroundColor Yellow

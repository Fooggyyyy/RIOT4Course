param(
    [int]$Port = 8085,
    [string]$JenkinsDir = "C:\Users\Host\jenkins-local"
)

$ErrorActionPreference = 'Stop'

$warPath = Join-Path $JenkinsDir "jenkins.war"
$jenkinsHome = Join-Path $JenkinsDir "home"

if (-not (Test-Path $warPath)) {
    throw "Jenkins WAR not found at $warPath"
}

$javaExe = (Get-Command java -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1)
if (-not $javaExe) {
    $candidates = @(
        "C:\Program Files\Android\Android Studio\jbr\bin\java.exe",
        "C:\Program Files\Eclipse Adoptium\jdk-21*\bin\java.exe",
        "C:\Program Files\Java\jdk-21*\bin\java.exe"
    )
    foreach ($pattern in $candidates) {
        $match = Get-Item $pattern -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($match) {
            $javaExe = $match.FullName
            break
        }
    }
}

if (-not $javaExe) {
    throw "Java executable not found. Install JDK 21+ or set PATH."
}

$env:JENKINS_HOME = $jenkinsHome
$helmDir = "$env:LOCALAPPDATA\helm\windows-amd64"
if ((Test-Path $helmDir) -and ($env:Path -notlike "*$helmDir*")) {
    $env:Path = "$helmDir;$env:Path"
}

Write-Host "Starting Jenkins LTS on http://localhost:$Port (JENKINS_HOME=$jenkinsHome)" -ForegroundColor Cyan
Write-Host "Using Java: $javaExe" -ForegroundColor Gray

& $javaExe "-Djenkins.install.runSetupWizard=false" -jar $warPath "--httpPort=$Port"

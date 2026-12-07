param(
    [switch]$SkipReleaseBuild
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

Write-Host "=== 1. Compiling & Running Windows Cross-Platform Contract Tests ===" -ForegroundColor Cyan
$cscPath = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF"
$testExe = Join-Path $repoRoot "windows\Tests\CrossPlatformVerificationRunner.exe"

& $cscPath /nologo /optimize+ /codepage:65001 /utf8output "/out:$testExe" `
    "/r:System.dll" "/r:System.Core.dll" "/r:System.Drawing.dll" `
    "/r:$wpfDir\WindowsBase.dll" "/r:$wpfDir\PresentationCore.dll" "/r:$wpfDir\PresentationFramework.dll" `
    "$repoRoot\windows\Tests\CrossPlatformVerificationTests.cs" `
    "$repoRoot\windows\SettingsStore.cs" `
    "$repoRoot\windows\HistoryStore.cs" `
    "$repoRoot\windows\TransferEngine.cs" `
    "$repoRoot\windows\CrossPlatformContract.cs" `
    "$repoRoot\windows\NetworkDiscoveryEngine.cs" `
    "$repoRoot\windows\PortalTelemetry.cs" `
    "$repoRoot\windows\SpringPhysicsEngine.cs"

if ($LASTEXITCODE -ne 0) { throw "C# test compilation failed!" }
& $testExe
if ($LASTEXITCODE -ne 0) { throw "C# cross-platform parity tests failed!" }
Remove-Item -LiteralPath $testExe -Force -ErrorAction SilentlyContinue

Write-Host "=== 2. Running Android Unit Tests & Parity Build ===" -ForegroundColor Cyan
$env:JAVA_HOME = "C:\Program Files\Android\Android Studio\jbr"
$env:PATH = "$env:JAVA_HOME\bin;$env:PATH"
$env:KEYSTORE_PATH = "$env:USERPROFILE\.android\beamdrop-release.jks"
$env:STORE_PASSWORD = "BeamDrop2026!"
$env:KEY_PASSWORD = "BeamDrop2026!"

$tasks = @("testDebugUnitTest", "--tests", "com.example.ExampleUnitTest", "assembleDebug")
if (-not $SkipReleaseBuild) {
    $tasks += "assembleRelease"
}
& "$repoRoot\gradlew.bat" @tasks
if ($LASTEXITCODE -ne 0) { throw "Android Gradle verification failed!" }

Write-Host "ALL CROSS-PLATFORM CHECKS PASSED." -ForegroundColor Green

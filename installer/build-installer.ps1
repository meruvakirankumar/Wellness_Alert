param(
    [string]$Version = "1.0.0",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$staging = Join-Path $PSScriptRoot "staging"
$output = Join-Path $PSScriptRoot "output"
$iss = Join-Path $PSScriptRoot "WellnessFlag.iss"

if (-not $SkipTests) {
    Write-Host "Running unit checks..."
    dotnet run --project (Join-Path $repoRoot "Tests\WellnessFlag.Tests.csproj") -c Release
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}

if (Test-Path $staging) { Remove-Item -Recurse -Force $staging }
New-Item -ItemType Directory -Force $staging, $output | Out-Null

Write-Host "Publishing self-contained win-x64 release..."
dotnet publish (Join-Path $repoRoot "WellnessFlag.csproj") `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:Version=$Version `
    -o $staging
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

$iscc = (Get-Command iscc -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source)
if (-not $iscc) {
    $iscc = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}
$tempTool = $null
if (-not $iscc) {
    Write-Host "Inno Setup not installed locally; fetching portable Tools.InnoSetup from NuGet..."
    $tempTool = Join-Path $PSScriptRoot "staging-iscc"
    New-Item -ItemType Directory -Force $tempTool | Out-Null
    @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="Tools.InnoSetup" Version="6.*" /></ItemGroup>
</Project>
'@ | Set-Content (Join-Path $tempTool "Tool.csproj")
    dotnet restore (Join-Path $tempTool "Tool.csproj") --packages (Join-Path $tempTool "pkgs") | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to restore Tools.InnoSetup from NuGet." }
    $iscc = Get-ChildItem (Join-Path $tempTool "pkgs") -Recurse -Filter "ISCC.exe" | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $iscc) {
    throw "Inno Setup 6 (ISCC.exe) could not be found or restored."
}

try {
    Write-Host "Compiling installer with Inno Setup ($iscc)..."
    & $iscc "/DMyAppVersion=$Version" $iss
    if ($LASTEXITCODE -ne 0) { throw "ISCC failed." }
}
finally {
    if (Test-Path $staging) { Remove-Item -Recurse -Force $staging }
    if ($tempTool -and (Test-Path $tempTool)) { Remove-Item -Recurse -Force $tempTool }
}

$setupExe = Join-Path $output "WellnessFlag-Setup.exe"
$sizeMb = [math]::Round((Get-Item $setupExe).Length / 1MB, 2)
$sha256 = (Get-FileHash $setupExe -Algorithm SHA256).Hash
Write-Host ""
Write-Host "Built:  $setupExe ($sizeMb MB)"
Write-Host "SHA256: $sha256"

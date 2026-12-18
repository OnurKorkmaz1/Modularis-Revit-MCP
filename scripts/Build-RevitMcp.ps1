<#
.SYNOPSIS
  Modularis Revit MCP eklentisini Revit 2025, 2026 ve 2027 için derler ve kurar.

.DESCRIPTION
  Her sürüm için "Release.R<yy>" yapılandırmasıyla derler. Nice3point SDK (DeployAddin) derlenen
  eklentiyi %APPDATA%\Autodesk\Revit\Addins\<yıl>\ altına kopyalar; gateway eklentinin MCP\ klasörüne konur.
  Bilgisayarda kurulu olmayan Revit sürümleri atlanır (-All ile hepsi derlenir).
  Revit açıkken DLL'ler kilitli olduğundan derleme başarısız olur; önce Revit'i kapatın.

.EXAMPLE
  .\scripts\Build-RevitMcp.ps1                 # kurulu sürümler
  .\scripts\Build-RevitMcp.ps1 -Versions 2026  # yalnızca 2026
  .\scripts\Build-RevitMcp.ps1 -All            # 2025, 2026, 2027 hepsi
#>
param(
    [int[]] $Versions = @(2025, 2026, 2027),
    [switch] $All,
    [ValidateSet('Release', 'Debug')] [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\Connectors\Revit\Plugin\Modularis.Revit.Mcp.csproj'

if (Get-Process -Name Revit -ErrorAction SilentlyContinue) {
    throw 'Revit açık. Derlemeden önce tüm Revit pencerelerini kapatın.'
}

# Claude/Codex'in başlattığı çalışan gateway süreçleri Addins\<yıl>\...\MCP\ DLL'lerini kilitler (MSB3027).
# Derlemeden önce kapatılır; Claude bir sonraki araç çağrısında yeniden başlatır.
$gatewayProcesses = Get-Process -Name 'Modularis.MCP.Revit.Gateway' -ErrorAction SilentlyContinue
if ($gatewayProcesses) {
    Write-Host "Çalışan Revit gateway süreçleri kapatılıyor ($($gatewayProcesses.Count))..." -ForegroundColor DarkGray
    $gatewayProcesses | Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

# Gateway (MCP sunucusu) tüm Revit sürümleri için ortak; bir kez derlenir, eklenti onu MCP\ klasörüne kopyalar.
$gateway = Join-Path $root 'src\Platform\RevitGateway\Modularis.MCP.Revit.Gateway.csproj'
Write-Host '=== Revit gateway ===' -ForegroundColor Cyan
dotnet build $gateway -c Release
if ($LASTEXITCODE -ne 0) { throw 'Revit gateway derlenemedi.' }

$results = @()
foreach ($version in $Versions) {
    $installed = Test-Path "C:\Program Files\Autodesk\Revit $version\Revit.exe"
    if (-not $installed -and -not $All) {
        Write-Host "Revit $version kurulu değil, atlanıyor." -ForegroundColor DarkGray
        $results += [pscustomobject]@{ Revit = $version; Result = 'atlandı (kurulu değil)' }
        continue
    }

    $config = "$Configuration.R$($version % 100)"
    Write-Host "`n=== Revit $version ($config) ===" -ForegroundColor Cyan
    dotnet build $project -c $config
    if ($LASTEXITCODE -ne 0) {
        $results += [pscustomobject]@{ Revit = $version; Result = 'HATA' }
        continue
    }

    $addin = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$version\Modularis.Revit.Mcp.addin"
    $state = if (Test-Path $addin) { 'kuruldu' } else { 'derlendi (addin bulunamadı)' }
    $results += [pscustomobject]@{ Revit = $version; Result = $state }
}

Write-Host ''
$results | Format-Table -AutoSize
if ($results.Result -contains 'HATA') { exit 1 }

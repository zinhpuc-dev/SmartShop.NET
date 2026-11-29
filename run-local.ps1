$ErrorActionPreference = 'Stop'
$sourceRoot = $PSScriptRoot
$backendDir = Join-Path $sourceRoot 'S4_Nhom05\ChuongTrinh\SourceCode\Backend'
$frontendDir = Join-Path $sourceRoot 'S4_Nhom05\ChuongTrinh\SourceCode\Frontend'
$backendOutput = Join-Path $env:TEMP 'SmartShopBackendLocal'
$apiLog = Join-Path $env:TEMP 'SmartShop-backend.log'
$apiErrorLog = Join-Path $env:TEMP 'SmartShop-backend-error.log'

$env:SMARTSHOP_CONNECTION_STRING = 'Server=localhost\SQLEXPRESS;Database=SmartShop;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5080'

if (Get-NetTCPConnection -State Listen -LocalPort 5080 -ErrorAction SilentlyContinue) {
    throw 'Port 5080 is already in use. Stop the existing backend and run this script again.'
}

Write-Host 'Building backend...'
$backendProject = Join-Path $backendDir 'SmartShop.Backend.csproj'
dotnet build $backendProject --output $backendOutput -p:UseAppHost=false
if ($LASTEXITCODE -ne 0) { throw 'Backend build failed.' }

Write-Host 'Starting backend with Windows Authentication...'
$backendDll = Join-Path $backendOutput 'SmartShop.Backend.dll'
$backendDllArgument = '"' + $backendDll + '"'
$backend = Start-Process -FilePath 'dotnet' `
    -ArgumentList @($backendDllArgument, '--urls', 'http://127.0.0.1:5080') `
    -WorkingDirectory $backendDir -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput $apiLog -RedirectStandardError $apiErrorLog

try {
    $ready = $false
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        Start-Sleep -Seconds 1
        try {
            $products = Invoke-RestMethod 'http://127.0.0.1:5080/api/products' -TimeoutSec 3
            $ready = $true
            Write-Host "SQL Server connected. Loaded $($products.Count) products from SmartShop."
            break
        } catch {
            if ($backend.HasExited) { break }
        }
    }

    if (-not $ready) {
        Get-Content $apiLog -Tail 25 -ErrorAction SilentlyContinue
        Get-Content $apiErrorLog -Tail 25 -ErrorAction SilentlyContinue
        throw 'Backend could not read SmartShop. Confirm SQL Express is running and this PowerShell is opened as your Windows account.'
    }

    Write-Host 'Starting frontend (Vite will choose the next port if 5173 is busy).'
    Push-Location $frontendDir
    try { npm.cmd run dev -- --host 127.0.0.1 }
    finally { Pop-Location }
}
finally {
    if ($backend -and -not $backend.HasExited) { Stop-Process -Id $backend.Id -Force -ErrorAction SilentlyContinue }
}

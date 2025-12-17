# Install GRC Windows Service
# Run this script as Administrator

param(
    [string]$ServiceName = "SharePoint-GRC-Service",
    [string]$BinaryPath = "C:\GRC\bin\GRC.WindowsService.exe",
    [string]$ServiceAccount = "NT AUTHORITY\NETWORK SERVICE"  # Or use gMSA: "DOMAIN\gMSA-GRC$"
)

Write-Host "======================================" -ForegroundColor Cyan
Write-Host "SharePoint GRC Platform - Service Installation" -ForegroundColor Cyan
Write-Host "======================================" -ForegroundColor Cyan

# Stop existing service if running
if (Get-Service $ServiceName -ErrorAction SilentlyContinue) {
    Write-Host "Stopping existing service..." -ForegroundColor Yellow
    Stop-Service $ServiceName -Force
    Start-Sleep -Seconds 2
    
    Write-Host "Removing existing service..." -ForegroundColor Yellow
    sc.exe delete $ServiceName
    Start-Sleep -Seconds 2
}

# Create service
Write-Host "Creating new service..." -ForegroundColor Green
sc.exe create $ServiceName `
    binPath= $BinaryPath `
    obj= $ServiceAccount `
    DisplayName= "SharePoint GRC Platform" `
    start= auto

if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to create service. Exit code: $LASTEXITCODE" -ForegroundColor Red
    exit 1
}

# Set service description
sc.exe description $ServiceName "Enterprise governance, risk, and compliance platform for SharePoint Online. Performs site discovery, permission auditing, and long-term log retention."

# Set failure recovery options (restart on failure)
sc.exe failure $ServiceName reset= 86400 actions= restart/60000/restart/120000/restart/300000

# Grant service permissions to log directory
$logPath = "C:\GRC\logs"
if (!(Test-Path $logPath)) {
    New-Item -ItemType Directory -Path $logPath -Force
}

# Start service
Write-Host "Starting service..." -ForegroundColor Green
sc.exe start $ServiceName

Start-Sleep -Seconds 3

# Check status
$service = Get-Service $ServiceName
if ($service.Status -eq 'Running') {
    Write-Host "Service installed and started successfully!" -ForegroundColor Green
    Write-Host "Service Name: $ServiceName" -ForegroundColor Cyan
    Write-Host "Status: $($service.Status)" -ForegroundColor Cyan
    Write-Host "Binary: $BinaryPath" -ForegroundColor Cyan
} else {
    Write-Host "Service created but failed to start. Status: $($service.Status)" -ForegroundColor Yellow
    Write-Host "Check event logs for details: Get-EventLog -LogName Application -Source $ServiceName -Newest 10" -ForegroundColor Yellow
}

Write-Host "`nTo manage the service:" -ForegroundColor Cyan
Write-Host "  Start:   Start-Service $ServiceName" -ForegroundColor White
Write-Host "  Stop:    Stop-Service $ServiceName" -ForegroundColor White
Write-Host "  Restart: Restart-Service $ServiceName" -ForegroundColor White
Write-Host "  Status:  Get-Service $ServiceName" -ForegroundColor White

# Instala USBPcap (driver de captura USB) e Wireshark. RODAR COMO ADMINISTRADOR.
# Depois de instalar o USBPcap e preciso REINICIAR o Windows para o driver carregar.
$ErrorActionPreference = 'Continue'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { Write-Host "Abra o PowerShell como administrador e rode de novo." -ForegroundColor Red; exit 1 }

Write-Host "Instalando USBPcap..." -ForegroundColor Cyan
winget install --id USBPcap.USBPcap --exact --accept-source-agreements --accept-package-agreements
Write-Host "Instalando Wireshark (opcional, so para abrir o .pcap na interface grafica)..." -ForegroundColor Cyan
winget install --id WiresharkFoundation.Wireshark --exact --accept-source-agreements --accept-package-agreements

if (Test-Path "C:\Program Files\USBPcap\USBPcapCMD.exe") {
    Write-Host "`nUSBPcap instalado. REINICIE o Windows antes de capturar." -ForegroundColor Green
} else {
    Write-Host "`nUSBPcapCMD.exe nao encontrado. Baixe em https://desowin.org/usbpcap/ e instale manualmente." -ForegroundColor Yellow
}

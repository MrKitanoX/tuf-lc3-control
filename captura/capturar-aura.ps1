# Captura o trafego USB do controlador Aura (0B05:19AF) com o USBPcap. RODAR COMO ADMINISTRADOR.
# Uso:  .\capturar-aura.ps1 [-Saida aura.pcap] [-Dispositivo 0B05:19AF]
# Enquanto captura, faca as mudancas no Armoury Crate e anote o horario de cada uma.
# Pressione ENTER na janela para encerrar. Depois: python analisar-aura.py aura.pcap
param(
    [string]$Saida = (Join-Path $PSScriptRoot ("aura-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + ".pcap")),
    [string]$Dispositivo = "0B05:19AF"
)
$ErrorActionPreference = 'Stop'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { Write-Host "Abra o PowerShell como administrador e rode de novo." -ForegroundColor Red; exit 1 }

$cmd = "C:\Program Files\USBPcap\USBPcapCMD.exe"
if (-not (Test-Path $cmd)) { Write-Host "USBPcap nao instalado. Rode instalar-ferramentas.ps1 (como admin) e reinicie." -ForegroundColor Red; exit 1 }

# 1) Descobre em qual root hub (\\.\USBPcapN) o dispositivo esta.
$vid = $Dispositivo.Split(':')[0]; $pid_ = $Dispositivo.Split(':')[1]
$dev = Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like "USB\VID_$vid&PID_$pid_\*" } | Select-Object -First 1
if (-not $dev) { Write-Host "Dispositivo $Dispositivo nao encontrado no USB." -ForegroundColor Red; exit 1 }
$addr = (Get-PnpDeviceProperty -InstanceId $dev.InstanceId -KeyName 'DEVPKEY_Device_Address').Data
Write-Host "Dispositivo: $($dev.FriendlyName) [$($dev.InstanceId)] endereco USB $addr"

$ifaces = & $cmd --extcap-interfaces 2>$null | Where-Object { $_ -match 'interface \{value=(\\\\\.\\USBPcap\d+)\}' } | ForEach-Object { $Matches[1] }
if (-not $ifaces) { Write-Host "Nenhum root hub listado pelo USBPcap. O driver carregou? (reinicie apos instalar)" -ForegroundColor Red; exit 1 }

$alvo = $null
foreach ($i in $ifaces) {
    $cfg = & $cmd --extcap-interface $i --extcap-config 2>$null
    $texto = ($cfg -join "`n")
    if ($texto -match [regex]::Escape("VID_$vid") -and $texto -match [regex]::Escape("PID_$pid_")) { $alvo = $i; break }
    if ($texto -match 'AURA LED') { $alvo = $i; break }
}
if (-not $alvo) {
    Write-Host "Nao achei o hub pelo nome; hubs disponiveis: $($ifaces -join ', ')" -ForegroundColor Yellow
    $alvo = Read-Host "Digite o hub (ex.: \\.\USBPcap2)"
}
Write-Host "Capturando no $alvo -> $Saida" -ForegroundColor Green
Write-Host "Agora abra o Armoury Crate, mude UMA coisa de cada vez e anote o horario (relogio do PC)." -ForegroundColor Cyan
Write-Host "Pressione ENTER aqui para encerrar a captura." -ForegroundColor Cyan

# 2) Captura o root hub inteiro (o analisador filtra pelo dispositivo). -A: inclui dispositivos conectados depois.
$p = Start-Process -FilePath $cmd -ArgumentList @('-d', $alvo, '-o', "`"$Saida`"", '-A', '-s', '65535', '-b', '16777216') -PassThru -NoNewWindow
[void](Read-Host)
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
Start-Sleep -Milliseconds 500
if (Test-Path $Saida) {
    $tam = (Get-Item $Saida).Length
    Write-Host "Captura salva: $Saida ($tam bytes)" -ForegroundColor Green
    Write-Host "Analise com:  python `"$PSScriptRoot\analisar-aura.py`" `"$Saida`"" -ForegroundColor Cyan
} else {
    Write-Host "Arquivo nao foi criado." -ForegroundColor Red
}

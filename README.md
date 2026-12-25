# TUF LC III Control

Substituto leve do Armoury Crate para duas funções do **ASUS TUF Gaming LC III 360 ARGB LCD**
numa placa **ASUS TUF Gaming B850-E WiFi**:

1. **Fans ARGB**: cor, efeito e brilho dos headers ARGB da placa-mãe (controlador "AURA LED Controller",
   USB `0B05:19AF`), com gravação na memória do chip para o efeito persistir sem o app e após reiniciar.
2. **LCD de 2,8"** do cooler (USB `0B05:1C7B`): brilho, imagem estática, GIF animado e, opcionalmente,
   temperatura da CPU sobreposta (precisa do driver PawnIO e do app como administrador).

Fica na bandeja do sistema, inicia minimizado, usa um único `.exe` self-contained (.NET 8, WinForms,
HidSharp) e não instala serviço nem driver. Interface em português.

> Não tem relação com a ASUS. Protocolo do Aura portado do [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB)
> (GPL-2.0); protocolo do LCD levantado de captura USB pública
> ([liquidctl#936](https://github.com/liquidctl/liquidctl/issues/936) e o caso
> [asus-tuf-lc3](https://github.com/emirmrkaljevic/usb-rea/blob/main/docs/case-studies/asus-tuf-lc3.md) do usb-rea).

## Instalação

Pré-requisitos: Windows 10/11 x64. Nenhum runtime extra. O Armoury Crate / LightingService precisam
estar **parados** (eles disputam o mesmo dispositivo HID e sobrescrevem os comandos).

Downloads prontos (instalador e exe portátil): https://github.com/MrKitanoX/tuf-lc3-control/releases

**Com o instalador (recomendado):** execute `TufLc3Control-Setup-0.2.1.exe` (na página de releases ou gerado em
`installer\output\`). Ele instala por
usuário em `%LOCALAPPDATA%\Programs\TufLc3Control` sem pedir administrador (há opção "para todos os usuários"),
cria o atalho no menu Iniciar, oferece **Iniciar com o Windows** (marcado) e atalho na área de trabalho (desmarcado),
fecha uma instância aberta antes de atualizar e abre o app ao terminar. A desinstalação (Configurações › Aplicativos)
fecha o app, remove a entrada de inicialização e pergunta se apaga as configurações em `%APPDATA%\TufLc3Control`.
Instalação silenciosa: `TufLc3Control-Setup-0.2.1.exe /VERYSILENT /NORESTART` (`/TASKS=` para não criar a entrada
de inicialização). Para gerar o instalador: `installer\build-installer.ps1` (precisa do Inno Setup 6:
`winget install --id JRSoftware.InnoSetup --scope user`).

**Sem instalador:**

1. Copie `publish\TufLc3Control.exe` para uma pasta fixa (por exemplo `C:\Ferramentas\TufLc3Control\`).
2. Execute. O ícone aparece na bandeja (anel colorido). Clique duplo abre o painel; fechar a janela só a esconde.
3. Na aba **Geral**, marque **Iniciar com o Windows** (cria a entrada `TufLc3Control` em
   `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, sem tarefa agendada nem serviço).

Para compilar do código-fonte (SDK .NET 8):

```powershell
dotnet publish -c Release -o publish
```

As configurações ficam em `%APPDATA%\TufLc3Control\settings.json`.

## Uso

A janela tem três páginas na barra lateral (Fans ARGB, LCD, Geral). Em Fans e LCD a coluna da direita fica fixa com a
**prévia** (anel de LEDs animado / imagem do LCD) e os botões de ação; a coluna da esquerda tem os ajustes em cartões, e
as linhas que não se aplicam ao modo atual ficam escondidas. Passe o mouse sobre um rótulo com a marquinha "i" para ver
a dica; ela some ao tirar o mouse.

### Fans ARGB

No topo escolha o modo: **Efeito do controlador** (gravado no chip da placa, funciona com o app fechado) ou
**Multicor (app)** (várias cores animadas pelo app).

| Controle | O que faz |
|---|---|
| Headers | Quais headers da placa recebem o efeito (a TUF B850-E expõe 3; as fans do cooler ficam no(s) header(s) onde foram ligadas). Deixe todos marcados se não souber. |
| Brilho | Escala as cores (0 a 100 %). Nos efeitos do controlador sem cor (arco-íris, ciclo) o protocolo não tem brilho. |
| Efeito | Desligado, cor estática, respiração, piscar, ciclo de cores, arco-íris, perseguição, onda etc. (lista do firmware Aura). |
| Cor | Clique no retângulo ou numa bolinha. Só aparece para efeitos "com cor". |
| Aplicar | Envia ao controlador. Vale até a placa desligar da energia. |
| Salvar no controlador | Envia **e grava na flash** do chip Aura (comando commit). O efeito continua após reiniciar e com o app fechado. |
| Aplicar ao abrir o app | Reenvia o efeito (ou inicia o multicor, conforme o modo) sempre que o app abre. |

**Efeito multicor (calculado pelo app).** O chip Aura só grava efeitos de uma cor por header, então as animações
com várias cores são calculadas pelo app e enviadas LED a LED em **modo direto** (~20 quadros/s), e só existem enquanto
o app estiver aberto (ele fica na bandeja e pode iniciar com o Windows). Efeitos: Gradiente, Segmentos, Respiração multicor,
Ciclo de cores, Cometa, Onda, Cintilação e Céu estrelado (primeira cor = céu, demais = estrelas, como o Starry-Night do
Armoury), com 1 a 8 cores, velocidade e "LEDs por header" (quantas LEDs o app anima em cada
header; aumente se parte das fans ficar apagada, diminua se o efeito "passar" das fans). "Parar" reenvia o efeito de cor
única do controlador; ao sair do app o mesmo acontece, para as fans não ficarem paradas no último quadro.

### LCD

A **prévia mostra a imagem exatamente como aparece no cooler**. Se o cooler mostrar a imagem girada em relação à
prévia, ajuste **Tela › Orientação** (0°, 90°, 180°, 270°): ela corrige a montagem física e vale só para o que é enviado
ao LCD, sem girar a prévia. No TUF LC III testado o painel precisa de **180°**, que é o padrão numa instalação nova.
Ao atualizar da versão 0.1, a antiga "Rotação" vira essa orientação automaticamente (o cooler continua mostrando o
mesmo e a prévia passa a ficar em pé).

| Controle | O que faz |
|---|---|
| Brilho | 0 a 100 %, aplicado ao soltar o controle. Também é reaplicado quando o cooler reconecta. |
| Orientação | Correção da montagem do cooler, aplicada só ao quadro enviado (ver acima). |
| Imagem ou GIF | PNG/JPG/BMP/GIF. GIF animado é tocado quadro a quadro com os atrasos do arquivo (até 400 quadros, limitado por "fps máx. GIF"). |
| Ajuste / fundo | Preencher (corta bordas), caber inteira (bordas na cor de fundo) ou esticar; cor de fundo. |
| Zoom e posição | Zoom da imagem (10 a 400 %) sobre o ajuste escolhido e deslocamento X/Y em pixels. |
| Girar / Espelhar | Gira o conteúdo (0°, 90°, 180°, 270°) e/ou espelha horizontal/vertical, texto incluído. Aparece na prévia. |
| Tamanhos / Posição do texto | Tamanho de fonte separado para relógio, data e temperatura; posição (centro/acima/abaixo) mais deslocamento fino X/Y e cor. |
| Texto sobre a imagem | Relógio do sistema (HH:mm, opcionalmente com segundos), data (ex.: "sex, 27/11") e temperatura da CPU (com rótulo "CPU"), em qualquer combinação; posição, tamanho e cor configuráveis. Funciona sem imagem (fundo liso). Com segundos, o reenvio é limitado a 1 s para o relógio não atrasar. |
| Avançado | Reenvio da imagem estática (ms), qualidade JPEG inicial, máximo de pacotes por quadro, fps máximo de GIF. |
| Exibir no LCD / Parar | Inicia ou para a thread que envia quadros. "Exibir ao iniciar o app" liga sozinho na abertura. |

A prévia usa a temperatura de exemplo "47°C" quando o texto de temperatura está ligado. Os ajustes avançados do LCD
(reenvio, qualidade JPEG, máx. pacotes, fps de GIF) ficam na página Geral.

A interface usa tema escuro com fontes Segoe UI Variable e ícones Segoe Fluent (Windows 11), cartões arredondados,
chaves liga/desliga, seletores segmentados e botões desenhados pelo próprio app, com barra de título escura.

**Temperatura da CPU** usa a LibreHardwareMonitorLib e precisa de duas coisas; sem elas o overlay mostra `--°C`, e a
página LCD indica o que falta e mostra um botão para resolver:

1. **Driver [PawnIO](https://pawnio.eu/)** instalado: `winget install --id namazso.PawnIO --exact`. Até a versão 0.2.0 o
   app usava o WinRing0, que o Windows Defender hoje marca como vulnerável.
2. **App como administrador**: botão "Reabrir como administrador" na página LCD.

Para ter a temperatura já no logon, sem UAC a cada vez, ligue **Geral › Iniciar como administrador**. A chave Run é
trocada por uma tarefa agendada com privilégios mais altos (o UAC aparece só ao ligar ou desligar). Nesse caso prefira
instalar "para todos os usuários", em Arquivos de Programas: na pasta do usuário, qualquer programa poderia trocar o
exe e ser aberto como administrador no próximo logon.

### Linha de comando

```
TufLc3Control.exe --minimized          inicia direto na bandeja (usado pela chave Run)
TufLc3Control.exe --show               abre o painel
TufLc3Control.exe --log                grava log.txt na pasta de configurações
TufLc3Control.exe --settings arq.json  usa outro settings.json (perfis ou testes sem mexer no seu)
TufLc3Control.exe --diag [opções]      modo de teste sem interface; escreve diag.txt ao lado do exe
   --out arquivo.txt                   caminho do relatório
   --fans MODO R G B [save]            ex.: --fans Static 255 60 0 save   (MODO = nome do enum AuraMode)
   --lcd-brightness N                  brilho 0..100
   --lcd-image caminho [segundos]      envia a imagem uma vez e, se houver segundos, segue reenviando
   --make-icon app.ico                 regenera o ícone
   --cpu-temp                          só lê a temperatura da CPU (rode como administrador)
TufLc3Control.exe --quit               fecha o app aberto, mesmo que esteja como administrador
```

## Memória e tamanho

Medido nesta máquina (Ryzen 7 9800X3D, Windows 11) com o exe publicado, minimizado na bandeja, enviando
uma imagem ao LCD a cada 250 ms com o overlay de temperatura ligado:

| Métrica | Valor |
|---|---|
| Working set | ~72 MB |
| Memória privada | ~24 MB |
| CPU acumulada em 20 s de stream | < 1 s |
| Exe em disco | ~149 MB |

Ajustes aplicados: GC workstation não concorrente, `System.GC.ConserveMemory=5`, sem ReadyToRun (gastava
+7 MB de RAM e +20 MB em disco), sem serviço nem driver, LibreHardwareMonitor só é carregado quando o overlay
de temperatura está ativo.

O exe é grande porque o modo self-contained embute o runtime WindowsDesktop inteiro (inclusive WPF) e o WinForms
não suporta trimming. Se preferir um exe de ~1 MB que depende do ".NET 8 Desktop Runtime" instalado:

```powershell
dotnet publish -c Release -o publish-fd --self-contained false -p:PublishSingleFile=true
```

## Diagnóstico

- `TufLc3Control.exe --log` grava `%APPDATA%\TufLc3Control\log.txt` (conexões, estado do player, acks perdidos, temperatura).
- `TufLc3Control.exe --show --screenshot C:\tmp\tela` salva uma imagem de cada aba (`tela-1.png`…) e sai.
- GIF testado: 6 quadros a 200 ms, 61 quadros enviados em 14 s sem ack perdido, ~70 MB de working set.
- `TufLc3Control.exe --diag …` testa os dispositivos sem interface (ver "Linha de comando").

## Protocolos (resumo)

### Aura USB (placa-mãe, `0B05:19AF`, interface HID com usage page `0xFF72`)

Relatórios de 65 bytes com report ID `0xEC`. Firmware desta placa: `AULA3-AR32-0309`;
tabela de configuração indica 3 headers ARGB e 0 LEDs fixos.

| Pacote | Bytes |
|---|---|
| Versão do firmware | `EC 82` → resposta `EC 02 <ascii>` |
| Tabela de configuração | `EC B0` → resposta `EC 30 00 00 <60 bytes>` (byte 2 = nº de headers ARGB) |
| Inicialização (OpenRGB "SetGen1") | `EC 52 53 00 01` |
| Efeito por canal | `EC 35 <canal> 00 00 <modo>` |
| Cor dos efeitos | `EC 36 <mask hi> <mask lo> 00 <R G B por slot>` (slot *i* em 5+3*i*) |
| Modo direto (por LED) | `EC 40 <canal|0x80 no último> <offset> <qtd> <RGB…>` até 20 LEDs por pacote |
| Salvar na flash | `EC 3F 55` |

Modos: 0 desligado, 1 estático, 2 respiração, 3 piscar, 4 ciclo de cores, 5 arco-íris, 6 respiração arco-íris,
7 perseguição com fade, 8 idem arco-íris, 9 perseguição, 10 perseguição arco-íris, 11 onda arco-íris,
12 pulso arco-íris, 13 cintilação, 16 transição suave, 17 propagação de onda, 18 idem com pausa, 19 pulso vermelho,
255 direto. Com o firmware `AULA3-AR32` os canais de efeito dos headers ARGB começam em 0 (tratamento idêntico ao OpenRGB).

### LCD (`0B05:1C7B`)

Duas interfaces HID, sem report ID (byte 0 do buffer Windows = `0x00`):

| Interface | Relatório | Função |
|---|---|---|
| MI_00 (EP 0x01 OUT / 0x82 IN) | saída 440 bytes | brilho: `12 01 00 80 <0..100>` + zeros |
| MI_01 (EP 0x03 OUT / 0x84 IN) | saída 1024, entrada 16 | quadro JPEG |

Quadro: JPEG **baseline 320×320** (JFIF, 4:2:0), fatiado em pacotes de 1024 bytes = cabeçalho de 4 + 1020 de dados.
Primeiro pacote `08 <nº de pacotes> 00 80`, seguintes `08 <índice> 00 00`, último preenchido com zeros.
Após o quadro o painel devolve `08 81 00 …` (16 bytes). Não há handshake além do `SET_CONFIGURATION`.
O app oficial reenvia quadros continuamente (~77 fps na captura), por isso este app reenvia a imagem estática
a cada `reenvio (ms)` (padrão 250 ms, ~40 KB/s).

Testado aqui: brilho aceito; imagem de 7 pacotes com ack a cada quadro (12/12 em 3 s de stream pelo modo
--diag; 61 quadros sem ack perdido em 20 s pelo app na bandeja).

## Limites e o que falta

- **Verificação visual**: o Aura não confirma comandos; a cor nas fans e a persistência após reboot precisam ser
  conferidas a olho. O LCD confirma cada quadro com ack.
- **Brilho em efeitos sem cor** (arco-íris etc.): o protocolo público do Aura não tem byte de brilho; o OpenRGB também não implementa.
- **Velocidade/direção dos efeitos**: não implementadas (não documentadas no OpenRGB para este controlador).
- **Quadros acima de 10 pacotes (~10 KB)**: nunca observados no app oficial; o padrão fica em 10 e a qualidade JPEG
  é reduzida automaticamente até caber. Pode-se aumentar em "máx. pacotes", por conta própria.
- **Se o LCD voltar à animação padrão entre reenvios**, diminua "reenvio (ms)" (50 ms ainda é 1/4 do que o app oficial manda).
- **Comandos do LCD não cobertos** pela captura pública: desligar a tela, rotação, modos nativos (relógio, sensores
  do próprio firmware), leitura de temperatura do líquido / rpm da bomba. O cooler expõe só essas duas interfaces HID,
  então tudo isso, se existir, passa pelos mesmos relatórios de 440/1024 bytes. Para levantar:
  1. Rode `reverter-asus.ps1` como administrador para reativar os serviços ASUS e abra o Armoury Crate / InfoHub.
  2. Instale USBPcap + Wireshark; capture no root hub do cooler filtrando por `usb.idProduct == 0x1c7b` (ou pelo endereço do dispositivo).
  3. Troque **uma coisa de cada vez** no app oficial (ex.: rotação, modo relógio, desligar tela) anotando o horário.
  4. Olhe os relatórios de 440 bytes na interface 0 (`12 xx …`) que não sejam brilho; são os comandos novos.
  5. Depois pare os serviços de novo (o `reverter-asus.ps1` tem a lista de nomes) para não disputar o dispositivo.
  Não envie comandos adivinhados em massa ao painel; só o que aparecer na captura.
- **Efeito multicor gravado no controlador Aura: não existe, nem no Armoury Crate.** Verificado nos binários instalados
  (27/11/2026, LightingService 3.11.08, Armoury Crate 6.7.6): a lista de efeitos do serviço para os headers ARGB é
  Static, Breathing, Strobing, Color cycle, Rainbow, Breath rainbow, Rainbow Comet, Comet, Moving-Flash, Flash and Dash,
  Wave, Glowing Yoyo, Starry-Night, Smart e Music, com os atributos `cansetcolor`/`cansetspeed`/`cansetdirection` e uma
  `ecmodelist` (modos que o chip executa sozinho, uma cor cada). O único efeito com segunda cor na interface do Armoury
  é o Starry-Night (`Starry_R/G/B` + `Starry_2R/2G/2B`), que o serviço renderiza por script no PC (viewports
  `StaticBackGroundSingleEff` + `StarSingleEff` em `LightingService\script\LastScript.xml`), ou seja, o mesmo modo direto
  que este app usa; no standby/desligado o Armoury grava um efeito de hardware de uma cor (Rainbow por padrão). Portanto o
  comportamento do TUF LC III Control é o máximo que o hardware permite. A pasta `captura\` (USBPcap + `analisar-aura.py`)
  fica como ferramenta caso apareça um firmware ou Armoury novo.

## Estrutura do código

```
TufLc3Control.csproj      net8.0-windows, WinForms, single-file self-contained, ReadyToRun
Program.cs                instância única, modo --diag, inicialização
UI/TrayContext.cs         ícone da bandeja, menu, ciclo de vida
UI/MainForm.cs            abas Fans ARGB / LCD / Geral (layout em código, sem designer)
DeviceHub.cs              conexões, reconexão automática, aplicação das configurações
Devices/AuraMainboard.cs  protocolo Aura USB (OpenRGB)
Devices/Lc3Lcd.cs         protocolo do LCD (brilho + stream JPEG)
LcdPlayer.cs              thread de envio de quadros (estático, GIF, overlay)
Imaging/*.cs              ajuste 320x320, JPEG dentro do limite, GIF, overlay
Sensors/CpuTemperature.cs LibreHardwareMonitorLib + PawnIO (carregado sob demanda)
AppSettings.cs            settings.json em %APPDATA%
StartupRegistry.cs        início normal: chave Run do HKCU
StartupTask.cs            início como administrador: tarefa agendada
Elevation.cs              consulta de administrador e reabertura com UAC
Diagnostics.cs            testes por linha de comando
```

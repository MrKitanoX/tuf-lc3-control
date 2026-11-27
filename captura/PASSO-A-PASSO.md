# Captura USB do Armoury Crate: existe comando de efeito multicor no Aura?

> **Respondido sem captura (27/11/2026).** Inspecionando o LightingService 3.11.08 e o Armoury Crate 6.7.6 instalados:
> os efeitos de hardware (`ecmodelist`) dos headers ARGB têm uma cor cada; o único efeito de duas cores (Starry-Night)
> é renderizado por script no PC. Não há o que capturar. O roteiro abaixo fica para o caso de um firmware/Armoury novo.

Objetivo: descobrir se o Armoury Crate consegue gravar no controlador Aura (`0B05:19AF`) um efeito com
várias cores nas fans ARGB. Se existir, ele aparece como um pacote que o OpenRGB não documenta, e o
`analisar-aura.py` marca como **UNKNOWN**. Com esse pacote em mãos dá para replicá-lo no TUF LC III Control.

Tempo estimado: 30 a 40 minutos, com dois reinícios.

## 0. Antes de começar

- Feche o **TUF LC III Control** (bandeja → Sair do app). Ele e o Armoury disputam o mesmo dispositivo.
- Tudo abaixo roda num **PowerShell como administrador** (botão direito → Executar como administrador).

## 1. Instalar as ferramentas (uma vez)

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force; & ".\instalar-ferramentas.ps1"
```

Instala o USBPcap (driver de captura) e o Wireshark (opcional). **Reinicie o Windows** depois, senão o driver não carrega.

## 2. Reativar o Armoury Crate (temporário)

```powershell
& "C:\caminho\para\reverter-asus.ps1"   # o script que reativa os serviços ASUS que você desativou
```

Reinicie de novo e abra o Armoury Crate. Confirme que ele enxerga o cooler / os headers ARGB.

## 3. Capturar

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force; & ".\capturar-aura.ps1"
```

O script acha sozinho o root hub onde o Aura está e começa a gravar `captura\aura-<data>.pcap`.
Com ele rodando, no Armoury Crate (aba Aura Sync / dispositivo da placa-mãe ou do cooler), **uma mudança de cada vez,
anotando o horário do relógio do PC** para cada uma:

1. Escolha um efeito de **uma cor** (ex.: Estático vermelho) e aplique. Espere 5 s.
2. Troque para **outra cor** (azul). Espere 5 s.
3. Escolha um efeito que o Armoury ofereça **com várias cores** (se houver: procure por "Multicolor", "Color cycle" com
   paleta editável, "Comet" com mais de uma cor, "Starry night"...). Defina 2 ou 3 cores bem diferentes
   (ex.: vermelho, verde, azul) e aplique. Espere 5 s.
4. Mude apenas **uma** das cores desse efeito e aplique. Espere 5 s.
5. Se existir botão/opção de **salvar no dispositivo / aplicar ao hardware** (ou feche o Armoury e veja se o efeito
   continua), faça isso e anote.
6. Volte a um efeito de uma cor e aplique.

Volte ao PowerShell e pressione **ENTER** para encerrar. Se o Armoury não tiver nenhuma opção multicor para os
headers ARGB, anote isso: já é a resposta (o firmware não tem o recurso).

## 4. Analisar

```powershell
python .\analisar-aura.py .\aura-XXXX.pcap --saida relatorio.txt
```

O relatório lista cada pacote em ordem com o tempo relativo, separando pausas maiores que 1 s (bate com os horários
anotados). No fim há um resumo por comando e a lista de **comandos não documentados**, com um exemplo em hex de cada.
Me mande o `relatorio.txt` (ou o `.pcap`) junto com as anotações de horário.

O que eu procuro nele:

- Um `EFFECT COLORS` com **mais de um slot por header** na máscara → o firmware aceita cor por LED em efeito de hardware.
- Um comando `UNKNOWN` que aparece só nos passos 3 e 4 → é o pacote do efeito multicor.
- Se aparecer só `EFFECT`/`EFFECT COLORS`/`COMMIT` com uma cor por slot → confirmado que não existe, e o modo direto
  do app continua sendo a única forma.

## 5. Desfazer

Pare os serviços ASUS de novo (a lista de nomes está no `reverter-asus.ps1`; troque `Automatic`/`Start-Service` por
`Disabled`/`Stop-Service`) ou desinstale o Armoury, e reabra o TUF LC III Control. O USBPcap pode ficar instalado;
ele não roda sozinho.

## Segurança

Capturar é passivo: nada é enviado ao controlador além do que o próprio Armoury Crate manda. O analisador só lê o
arquivo. Nenhum comando desconhecido é enviado ao hardware até você decidir, depois de ver o relatório.

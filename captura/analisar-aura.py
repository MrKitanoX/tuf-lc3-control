#!/usr/bin/env python3
"""Decodifica os pacotes do controlador ASUS Aura USB (0B05:19AF) numa captura USBPcap (.pcap, linktype 249).

Uso:  python analisar-aura.py captura.pcap [--todos] [--saida relatorio.txt]

Mostra, em ordem, cada relatorio HID enviado ao controlador (65 bytes, prefixo EC) e as respostas,
decodificando os comandos conhecidos (OpenRGB) e destacando em UNKNOWN os que ninguem documentou.
Pausas maiores que 1 s viram separadores, para casar com o horario anotado de cada mudanca no Armoury Crate.
"""
import struct, sys, gzip, argparse
from collections import Counter, defaultdict

MODES = {0: "off", 1: "static", 2: "breathing", 3: "flashing", 4: "spectrum cycle", 5: "rainbow",
         6: "spectrum cycle breathing", 7: "chase fade", 8: "spectrum cycle chase fade", 9: "chase",
         10: "spectrum cycle chase", 11: "spectrum cycle wave", 12: "chase rainbow pulse", 13: "random flicker",
         14: "music", 16: "gentle transition", 17: "wave propagation", 18: "wave propagation pause",
         19: "red pulse", 0xFF: "direct"}
KNOWN = {0x82: "firmware?", 0x02: "firmware reply", 0xB0: "config table?", 0x30: "config table reply",
         0x35: "EFFECT", 0x36: "EFFECT COLORS", 0x3F: "COMMIT (save)", 0x40: "DIRECT", 0x52: "init (SetGen1)"}


def read_pcap(path):
    raw = open(path, 'rb').read()
    if raw[:2] == b'\x1f\x8b':
        raw = gzip.decompress(raw)
    magic = raw[:4]
    if magic == b'\x0a\x0d\x0d\x0a':
        sys.exit("Arquivo pcapng: salve/converta como .pcap (no Wireshark: Arquivo > Salvar como > pcap) ou capture com USBPcapCMD.")
    le = magic == b'\xd4\xc3\xb2\xa1'
    E = '<' if le else '>'
    linktype = struct.unpack(E + 'I', raw[20:24])[0]
    if linktype != 249:
        sys.exit(f"Linktype {linktype}: esperado 249 (USBPcap).")
    off, i = 24, 0
    while off + 16 <= len(raw):
        ts_s, ts_us, incl, _orig = struct.unpack(E + 'IIII', raw[off:off + 16]); off += 16
        pkt = raw[off:off + incl]; off += incl; i += 1
        if len(pkt) < 27:
            continue
        hl = struct.unpack('<H', pkt[0:2])[0]
        irp, status, func, info, bus, devaddr, ep, ttype, dlen = struct.unpack('<QIHBHHBBI', pkt[2:27])
        yield dict(n=i, t=ts_s + ts_us / 1e6, func=func, dir_in=bool(info & 1), bus=bus, dev=devaddr,
                   ep=ep, ttype=ttype, data=pkt[hl:hl + dlen])


def find_device(pkts, vid, pid):
    """Endereco (bus, dev) pelo GET_DESCRIPTOR, se a enumeracao estiver na captura."""
    for p in pkts:
        d = p['data']
        if p['ttype'] == 2 and p['dir_in'] and len(d) >= 18 and d[1] == 1:
            v, pr = struct.unpack('<HH', d[8:12])
            if v == vid and pr == pid:
                return (p['bus'], p['dev'])
    return None


def guess_device(pkts):
    """Sem descritor: dispositivo cujos OUT de 65 bytes comecam com EC."""
    c = Counter((p['bus'], p['dev']) for p in pkts if not p['dir_in'] and len(p['data']) == 65 and p['data'][0] == 0xEC)
    return c.most_common(1)[0][0] if c else None


def rgb(d, off, count):
    return " ".join("#%02X%02X%02X" % (d[off + 3 * i], d[off + 3 * i + 1], d[off + 3 * i + 2]) for i in range(count))


def decode(d, dir_in):
    cmd = d[1]
    if cmd == 0x35 and not dir_in:
        return f"EFFECT canal={d[2]} shutdown={d[4]} modo={d[5]} ({MODES.get(d[5], '?')})"
    if cmd == 0x36 and not dir_in:
        mask = (d[2] << 8) | d[3]
        slots = [i for i in range(16) if mask & (1 << i)]
        cores = ", ".join(f"slot{i}={'#%02X%02X%02X' % (d[5 + 3 * i], d[6 + 3 * i], d[7 + 3 * i])}" for i in slots)
        extra = [i for i in range(20) if i not in slots and any(d[5 + 3 * i:8 + 3 * i])]
        s = f"EFFECT COLORS mask=0x{mask:04X} shutdown={d[4]} {cores}"
        if extra:
            s += " | slots fora da mascara com cor: " + ", ".join(f"slot{i}={'#%02X%02X%02X' % (d[5 + 3 * i], d[6 + 3 * i], d[7 + 3 * i])}" for i in extra)
        return s
    if cmd == 0x3F and not dir_in:
        return f"COMMIT (grava na flash) arg=0x{d[2]:02X}"
    if cmd == 0x40 and not dir_in:
        ch = d[2] & 0x0F; apply_ = bool(d[2] & 0x80); ovf = bool(d[2] & 0x10)
        return f"DIRECT canal={ch} apply={apply_} overflow={ovf} offset={d[3]} leds={d[4]} cores={rgb(d, 5, min(d[4], 20))}"
    if cmd == 0x52 and not dir_in:
        return f"init SetGen1 {d[2]:02X} {d[3]:02X} {d[4]:02X}"
    if cmd == 0x82 and not dir_in:
        return "pede firmware"
    if cmd == 0x02 and dir_in:
        return "firmware = " + d[2:18].split(b'\0')[0].decode('ascii', 'replace')
    if cmd == 0xB0 and not dir_in:
        return "pede tabela de configuracao"
    if cmd == 0x30 and dir_in:
        return "tabela de configuracao = " + d[4:64].hex(' ')
    return None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('pcap')
    ap.add_argument('--todos', action='store_true', help='mostra tambem os pacotes conhecidos repetidos (direct etc.)')
    ap.add_argument('--saida', help='grava o relatorio neste arquivo')
    ap.add_argument('--vid', default='0B05'); ap.add_argument('--pid', default='19AF')
    a = ap.parse_args()
    vid, pid = int(a.vid, 16), int(a.pid, 16)

    pkts = list(read_pcap(a.pcap))
    out = []
    def w(s=""):
        out.append(s)

    dev = find_device(pkts, vid, pid) or guess_device(pkts)
    w(f"captura: {a.pcap}  pacotes: {len(pkts)}")
    if dev is None:
        w("Nenhum pacote do Aura (65 bytes comecando com EC) encontrado. Capturou no root hub certo?")
        print("\n".join(out)); return
    w(f"dispositivo Aura: bus={dev[0]} endereco={dev[1]}")

    mine = [p for p in pkts if (p['bus'], p['dev']) == dev and p['ttype'] == 1 and len(p['data']) > 0]
    w(f"relatorios HID do Aura: {len(mine)} (OUT={sum(1 for p in mine if not p['dir_in'])}, IN={sum(1 for p in mine if p['dir_in'])})")
    w()

    unknown = Counter(); unknown_examples = {}
    counts = Counter()
    last_t = None; t0 = mine[0]['t'] if mine else 0
    direct_run = 0
    for p in mine:
        d = p['data']
        if last_t is not None and p['t'] - last_t > 1.0:
            w(f"---- pausa de {p['t'] - last_t:.1f} s ----")
        last_t = p['t']
        if d[0] != 0xEC:
            w(f"[{p['n']}] t=+{p['t'] - t0:8.3f}s {'IN ' if p['dir_in'] else 'OUT'} sem prefixo EC: {d[:16].hex(' ')} ...")
            continue
        cmd = d[1]
        counts[(cmd, p['dir_in'])] += 1
        dec = decode(d, p['dir_in'])
        if dec is None:
            unknown[(cmd, p['dir_in'])] += 1
            unknown_examples.setdefault((cmd, p['dir_in']), d)
            w(f"[{p['n']}] t=+{p['t'] - t0:8.3f}s {'IN ' if p['dir_in'] else 'OUT'} UNKNOWN cmd=0x{cmd:02X}: {d.hex(' ')}")
            direct_run = 0
            continue
        if cmd == 0x40 and not a.todos:
            direct_run += 1
            if direct_run > 3:
                continue
            if direct_run == 3:
                w(f"[{p['n']}] ... (modo direto continua; use --todos para ver tudo)")
                continue
        else:
            direct_run = 0
        w(f"[{p['n']}] t=+{p['t'] - t0:8.3f}s {'IN ' if p['dir_in'] else 'OUT'} {dec}")

    w(); w("== resumo por comando ==")
    for (cmd, din), n in sorted(counts.items()):
        w(f"  {'IN ' if din else 'OUT'} 0x{cmd:02X} {KNOWN.get(cmd, 'UNKNOWN'):22s} x{n}")
    if unknown:
        w(); w("== comandos NAO documentados (candidatos ao efeito multicor) ==")
        for (cmd, din), n in unknown.most_common():
            w(f"  {'IN ' if din else 'OUT'} 0x{cmd:02X} x{n}  exemplo: {unknown_examples[(cmd, din)].hex(' ')}")
    else:
        w(); w("Nenhum comando desconhecido: o Armoury so usou os mesmos pacotes do OpenRGB (uma cor por slot).")
    # efeitos com mais de um slot colorido por header = pista de multicor
    multi = [p for p in mine if not p['dir_in'] and p['data'][1] == 0x36 and bin((p['data'][2] << 8) | p['data'][3]).count('1') > 3]
    if multi:
        w(); w(f"Pacotes EFFECT COLORS com mais de 3 slots na mascara: {len(multi)} (ver acima; pode ser cor por LED em efeito de hardware)")

    text = "\n".join(out)
    print(text)
    if a.saida:
        open(a.saida, 'w', encoding='utf-8').write(text)


if __name__ == '__main__':
    main()

#!/usr/bin/env python3
"""Copies the phone's screenshots (Pictures/Screenshots) to a folder over USB. Read only.
usage: lumia_shots.py [folder]     Take one on the phone with Power + Volume Up."""
import ctypes as C, struct, sys, os

L = C.CDLL('/opt/homebrew/lib/libusb-1.0.dylib')
P = C.c_void_p; B = C.c_uint8; H = C.c_uint16
class Ep(C.Structure): _fields_ = [('len', B), ('type', B), ('addr', B), ('attr', B), ('max', H), ('iv', B), ('r', B), ('s', B), ('x', P), ('xl', C.c_int)]
class Alt(C.Structure): _fields_ = [('len', B), ('type', B), ('num', B), ('alt', B), ('neps', B), ('cls', B), ('sub', B), ('proto', B), ('i', B), ('eps', C.POINTER(Ep)), ('x', P), ('xl', C.c_int)]
class Itf(C.Structure): _fields_ = [('alts', C.POINTER(Alt)), ('n', C.c_int)]
class Cfg(C.Structure): _fields_ = [('len', B), ('type', B), ('total', H), ('n', B), ('val', B), ('i', B), ('attr', B), ('pow', B), ('itfs', C.POINTER(Itf)), ('x', P), ('xl', C.c_int)]
class Dev(C.Structure): _fields_ = [('len', B), ('type', B), ('usb', H), ('cls', B), ('sub', B), ('proto', B), ('m0', B), ('vid', H), ('pid', H), ('bcd', H), ('a', B), ('b', B), ('c', B), ('n', B)]
L.libusb_get_device_list.argtypes = [P, C.POINTER(C.POINTER(P))]; L.libusb_get_device_list.restype = C.c_ssize_t
L.libusb_get_device_descriptor.argtypes = [P, C.POINTER(Dev)]
L.libusb_get_active_config_descriptor.argtypes = [P, C.POINTER(C.POINTER(Cfg))]
L.libusb_open.argtypes = [P, C.POINTER(P)]
L.libusb_claim_interface.argtypes = [P, C.c_int]; L.libusb_release_interface.argtypes = [P, C.c_int]
L.libusb_bulk_transfer.argtypes = [P, B, P, C.c_int, C.POINTER(C.c_int), C.c_uint]
L.libusb_error_name.restype = C.c_char_p

ctx = P(); L.libusb_init(C.byref(ctx))
lst = C.POINTER(P)(); n = L.libusb_get_device_list(ctx, C.byref(lst))
found = None
for k in range(n):
    d = Dev(); L.libusb_get_device_descriptor(lst[k], C.byref(d))
    if d.vid not in (0x0421, 0x045e): continue
    cfg = C.POINTER(Cfg)()
    if L.libusb_get_active_config_descriptor(lst[k], C.byref(cfg)): continue
    for i in range(cfg.contents.n):
        a = cfg.contents.itfs[i].alts[0]
        eps = [a.eps[j] for j in range(a.neps)]
        bulk = [e.addr for e in eps if e.attr & 3 == 2]
        print('interface', a.num, 'classe', hex(a.cls), a.sub, a.proto, [hex(e.addr) for e in eps], file=sys.stderr)
        if len(bulk) == 2 and len(eps) == 3 and not found: found = (lst[k], a.num, bulk)
if not found: sys.exit('Lumia sem interface de arquivos no USB (desbloqueie a tela dele)')
h = P(); r = L.libusb_open(found[0], C.byref(h))
if r: sys.exit('abrir: ' + L.libusb_error_name(r).decode())
r = L.libusb_claim_interface(h, found[1])
if r: sys.exit('interface ocupada: ' + L.libusb_error_name(r).decode())
IN = [e for e in found[2] if e & 0x80][0]; OUT = [e for e in found[2] if not e & 0x80][0]
tid = 0

def read(size=1 << 20):
    buf = C.create_string_buffer(size); got = C.c_int()
    r = L.libusb_bulk_transfer(h, IN, buf, size, C.byref(got), 15000)
    if r: sys.exit('leitura: ' + L.libusb_error_name(r).decode())
    return buf.raw[:got.value]

def op(code, *args):
    """One MTP operation; returns (response code, data)."""
    global tid
    p = struct.pack('<IHHI', 12 + 4 * len(args), 1, code, tid) + struct.pack('<%dI' % len(args), *args); tid += 1
    done = C.c_int(); r = L.libusb_bulk_transfer(h, OUT, p, len(p), C.byref(done), 5000)
    if r: sys.exit('envio: ' + L.libusb_error_name(r).decode())
    data = b''; b = read()
    if struct.unpack_from('<H', b, 4)[0] == 2:
        total = struct.unpack_from('<I', b)[0]
        while len(b) < total: b += read()
        data = b[12:total]; b = b[total:] or read()
        while not b: b = read()
    return struct.unpack_from('<H', b, 6)[0], data

def ints(d): return struct.unpack_from('<%dI' % struct.unpack_from('<I', d)[0], d, 4) if len(d) >= 4 else ()
def name(handle):
    d = op(0x1008, handle)[1]; c = d[52]
    return d[53:53 + 2 * c].decode('utf-16le').rstrip('\0')
def child(store, parent, wanted):
    for o in ints(op(0x1007, store, 0, parent)[1]):
        if name(o).lower() in wanted: return o

try:
    rc, _ = op(0x1002, 1)
    stores = ints(op(0x1004)[1]); print('sessão', hex(rc), 'armazenamentos', len(stores), file=sys.stderr)
    out = sys.argv[1] if len(sys.argv) > 1 else 'prints'; os.makedirs(out, exist_ok=True)
    for s in stores:
        pics = child(s, 0xFFFFFFFF, ('pictures', 'imagens'))
        shots = pics and child(s, pics, ('screenshots', 'capturas de tela'))
        if not shots: print('sem pasta de capturas ainda', file=sys.stderr); continue
        for o in ints(op(0x1007, s, 0, shots)[1]):
            f = os.path.join(out, os.path.basename(name(o)))
            if not os.path.exists(f):
                open(f, 'wb').write(op(0x1009, o)[1]); print(f)
finally:
    op(0x1003); L.libusb_release_interface(h, found[1])

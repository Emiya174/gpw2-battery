# -*- coding: utf-8 -*-
from probe_hidpp import HidPP

hp = HidPP()
r = hp.request(1, 3, 0, b"", timeout_ms=2000)
print("r1:", repr(r))
if r:
    print("name len:", r[0])
    out = b""
    for off in range(0, r[0], 14):
        rr = hp.request(1, 3, 1, bytes([off]), timeout_ms=2000)
        print("frag:", repr(rr))
        if rr:
            out += rr[: max(0, r[0] - len(out))]
    print("NAME bytes:", out)

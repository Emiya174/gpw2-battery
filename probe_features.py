# -*- coding: utf-8 -*-
"""Temporary probe: enumerate HID++ 2.0 features of the mouse on device index 1 and read battery."""
import struct
import time

from probe_hidpp import HidPP

DEV = 1


def main():
    hp = HidPP()
    # FeatureSet index was returned by Root.getFeatureID(0x0001) = 1.
    r = hp.request(DEV, 0x0001, 0, b"")
    print("FeatureSet getCount:", r.hex() if r else None)
    count = r[0] if r else 0
    print("count =", count)

    feats = {}
    for i in range(count + 1):
        try:
            r = hp.request(DEV, 0x0001, 1, bytes([i]))
            if r:
                fid = struct.unpack("!H", r[:2])[0]
                flags, version = r[2], r[3]
                feats[i] = (fid, flags, version)
                print("  feat idx %3d: 0x%04X flags=0x%02X version=%d" % (i, fid, flags, version))
        except Exception as e:
            print("feat idx", i, "err", e)
    print()
    print("Interesting:", {hex(k): v for k, v in feats.items() if v[0] in (0x1000, 0x1001, 0x1004, 0x1F20, 0x1005)})

    # Try the battery read functions.
    for idx, (fid, fl, ver) in feats.items():
        if fid == 0x1004:
            for fn in range(0, 4):
                try:
                    r = hp.request(DEV, idx, fn, b"")
                    print("0x1004 fn %d ->" % fn, r.hex() if r else None, list(r[:8]) if r else None)
                except Exception as e:
                    print("0x1004 fn %d err:" % fn, e)
        if fid == 0x1001:
            for fn in range(0, 2):
                try:
                    r = hp.request(DEV, idx, fn, b"")
                    print("0x1001 fn %d ->" % fn, r.hex() if r else None, list(r[:8]) if r else None)
                except Exception as e:
                    print("0x1001 fn %d err:" % fn, e)
        if fid == 0x1000:
            try:
                r = hp.request(DEV, idx, 0, b"")
                print("0x1000 fn 0 ->", r.hex() if r else None, list(r[:8]) if r else None)
            except Exception as e:
                print("0x1000 err:", e)
        if fid == 0x1F20:
            try:
                r = hp.request(DEV, idx, 0, b"")
                print("0x1F20 fn 0 ->", r.hex() if r else None, list(r[:8]) if r else None)
            except Exception as e:
                print("0x1F20 err:", e)


if __name__ == "__main__":
    main()

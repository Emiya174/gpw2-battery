# -*- coding: utf-8 -*-
"""Temporary probe: speak HID++ 2.0 to the Logitech LIGHTSPEED receiver over Windows HID."""
import ctypes
from ctypes import wintypes
import struct
import time

from probe_hid import enumerate_hid, get_caps

k32 = ctypes.WinDLL("kernel32", use_last_error=True)

GENERIC_READ = 0x80000000
GENERIC_WRITE = 0x40000000
FILE_SHARE_READ = 0x1
FILE_SHARE_WRITE = 0x2
OPEN_EXISTING = 3
FILE_FLAG_OVERLAPPED = 0x40000000
ERROR_IO_PENDING = 997


class OVERLAPPED(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_size_t), ("InternalHigh", ctypes.c_size_t),
                ("Offset", wintypes.DWORD), ("OffsetHigh", wintypes.DWORD),
                ("hEvent", wintypes.HANDLE)]


k32.CreateFileW.restype = wintypes.HANDLE
k32.CreateFileW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, ctypes.c_void_p,
                             wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE]
k32.ReadFile.restype = wintypes.BOOL
k32.ReadFile.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD,
                         ctypes.POINTER(wintypes.DWORD), ctypes.POINTER(OVERLAPPED)]
k32.WriteFile.restype = wintypes.BOOL
k32.WriteFile.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD,
                          ctypes.POINTER(wintypes.DWORD), ctypes.POINTER(OVERLAPPED)]
k32.CreateEventW.restype = wintypes.HANDLE
k32.CreateEventW.argtypes = [ctypes.c_void_p, wintypes.BOOL, wintypes.BOOL, wintypes.LPCWSTR]
k32.WaitForSingleObject.restype = wintypes.DWORD
k32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
k32.GetOverlappedResult.restype = wintypes.BOOL
k32.GetOverlappedResult.argtypes = [wintypes.HANDLE, ctypes.POINTER(OVERLAPPED),
                                     ctypes.POINTER(wintypes.DWORD), wintypes.BOOL]
k32.ResetEvent.argtypes = [wintypes.HANDLE]
k32.CancelIoEx.argtypes = [wintypes.HANDLE, ctypes.POINTER(OVERLAPPED)]
k32.CloseHandle.argtypes = [wintypes.HANDLE]


class HidHandle:
    """A Windows HID collection opened with overlapped I/O."""

    def __init__(self, path, report_len):
        self.path = path
        self.report_len = report_len
        h = k32.CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                            None, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, None)
        if h == wintypes.HANDLE(-1).value or not h:
            raise OSError(ctypes.get_last_error(), "CreateFileW failed: " + path)
        self.h = h
        self.ev = k32.CreateEventW(None, True, False, None)

    def write(self, data):
        buf = ctypes.create_string_buffer(bytes(data), self.report_len)
        ov = OVERLAPPED()
        ov.hEvent = self.ev
        n = wintypes.DWORD(0)
        ok = k32.WriteFile(self.h, buf, self.report_len, ctypes.byref(n), ctypes.byref(ov))
        if not ok:
            err = ctypes.get_last_error()
            if err != ERROR_IO_PENDING:
                raise OSError(err, "WriteFile failed")
            k32.WaitForSingleObject(self.ev, 1000)
            k32.GetOverlappedResult(self.h, ctypes.byref(ov), ctypes.byref(n), True)
        k32.ResetEvent(self.ev)
        return n.value

    def read(self, timeout_ms=1000):
        buf = ctypes.create_string_buffer(self.report_len)
        ov = OVERLAPPED()
        ov.hEvent = self.ev
        n = wintypes.DWORD(0)
        ok = k32.ReadFile(self.h, buf, self.report_len, ctypes.byref(n), ctypes.byref(ov))
        if not ok:
            err = ctypes.get_last_error()
            if err != ERROR_IO_PENDING:
                return None
            r = k32.WaitForSingleObject(self.ev, timeout_ms)
            if r != 0:  # WAIT_OBJECT_0 = 0
                k32.CancelIoEx(self.h, ctypes.byref(ov))
                return None
            k32.GetOverlappedResult(self.h, ctypes.byref(ov), ctypes.byref(n), True)
        k32.ResetEvent(self.ev)
        if n.value == 0:
            return None
        return buf.raw[: n.value]

    def close(self):
        k32.CloseHandle(self.h)
        k32.CloseHandle(self.ev)


def find_hidpp_collections():
    res = {}
    for p in enumerate_hid():
        c = get_caps(p)
        if c.get("vendor") == "0x46d" and c.get("usage_page") == "0xff00":
            if c.get("usage") == "0x1":
                res["short"] = (p, c["in"])
            elif c.get("usage") == "0x2":
                res["long"] = (p, c["in"])
    return res


SW_ID = 0x0B


class HidPP:
    def __init__(self):
        cols = find_hidpp_collections()
        print("collections:", {k: (v[0][-70:], v[1]) for k, v in cols.items()})
        self.short = HidHandle(cols["short"][0], cols["short"][1])
        self.long = HidHandle(cols["long"][0], cols["long"][1])

    def request(self, dev, feature, func, params=b"", timeout_ms=1000, long_msg=True):
        """Send a HID++ 2.0 request. Returns reply params bytes or raises."""
        if len(params) < 3:
            params = params + b"\x00" * (3 - len(params))
        h = self.long if (long_msg or len(params) > 3) else self.short
        msg = struct.pack("!BBBB", 0x11 if h is self.long else 0x10, dev, feature,
                          (func << 4) | SW_ID) + params
        msg = msg.ljust(h.report_len, b"\x00")
        h.write(msg)
        deadline = time.time() + timeout_ms / 1000.0
        while time.time() < deadline:
            data = h.read(max(1, int((deadline - time.time()) * 1000)))
            if not data:
                break
            if len(data) < 4:
                continue
            rid, rdev = data[0], data[1]
            if rid in (0x10, 0x11) and rdev == dev:
                # response data begins at byte 2
                f, fs = data[2], data[3]
                if f == 0xFF and fs == ((func << 4) | SW_ID):
                    raise RuntimeError("HID++ error code 0x%02X" % data[4])
                if f == feature and fs == ((func << 4) | SW_ID):
                    return bytes(data[4:])
            # print ignored notification briefly
            print("  ignored:", data[:8].hex())
        return None


def main():
    hp = HidPP()
    # Ping each device index with Root.getFeatureID(FEATURE_SET=0x0001)
    for dev in range(1, 7):
        try:
            r = hp.request(dev, 0x00, 0, struct.pack("!H", 0x0001), timeout_ms=600)
            print("dev", dev, "->", r.hex() if r else None)
        except Exception as e:
            print("dev", dev, "err", e)


if __name__ == "__main__":
    main()

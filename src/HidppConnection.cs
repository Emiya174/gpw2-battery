// Minimal HID++ 2.0 client for Windows HID collections (long report, report id 0x11).
// Uses OVERLAPPED (asynchronous) I/O with explicit waits: synchronous WriteFile on HID
// can block for seconds/tens of seconds, while the OVERLAPPED pair usually answers in
// a few milliseconds (same pattern as the working Python probe).
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace GPW2Battery
{
    /// <summary>HID++ 2.0 transport: write 20-byte report 0x11, then read matching input reports.</summary>
    public sealed class HidppConnection : IDisposable
    {
        public const byte ReportIdLong = 0x11;
        public const byte SoftwareId = 0x0B;   // arbitrary host-side session id (low nibble)
        public static bool Trace = false;

        private readonly IntPtr _handle;
        private readonly int _reportLength;
        private readonly IntPtr _event;
        private readonly Stopwatch _life = Stopwatch.StartNew();
        private bool _disposed;

        public HidppConnection(string devicePath, int reportLength)
        {
            if (reportLength < 20) reportLength = 20;
            _reportLength = reportLength;
            _handle = HidNative.CreateFileW(devicePath,
                HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE,
                IntPtr.Zero, HidNative.OPEN_EXISTING, HidNative.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (_handle == HidNative.InvalidHandleValue || _handle == IntPtr.Zero)
                throw new IOException("无法打开 HID 设备 (Win32 错误 " + Marshal.GetLastWin32Error() + "): " + devicePath);

            _event = HidNative.CreateEventW(IntPtr.Zero, true, false, null);
            if (_event == IntPtr.Zero)
            {
                HidNative.CloseHandle(_handle);
                throw new IOException("无法创建 HID 事件 (Win32 错误 " + Marshal.GetLastWin32Error() + ")");
            }
            if (Trace) Console.Error.WriteLine("[hidpp] opened with OVERLAPPED I/O @" + _life.ElapsedMilliseconds + "ms");
        }

        private void WriteFrame(byte deviceIndex, byte featureIndex, byte function, byte[] parameters)
        {
            byte[] frame = new byte[_reportLength];
            frame[0] = ReportIdLong;
            frame[1] = deviceIndex;
            frame[2] = featureIndex;
            frame[3] = (byte)((function << 4) | SoftwareId);
            int n = parameters == null ? 0 : parameters.Length;
            if (n > _reportLength - 4) n = _reportLength - 4;
            if (n > 0) Array.Copy(parameters, 0, frame, 4, n);

            HidNative.OVERLAPPED ov = new HidNative.OVERLAPPED();
            ov.hEvent = _event;
            uint written;
            bool ok = HidNative.WriteFile(_handle, frame, (uint)_reportLength, out written, ref ov);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != HidNative.ERROR_IO_PENDING)
                    throw new IOException("向 HID 设备写入 HID++ 请求失败 (Win32 错误 " + err + ")");
                uint w = HidNative.WaitForSingleObject(_event, 2000);
                if (w != HidNative.WAIT_OBJECT_0)
                {
                    HidNative.CancelIoExOverlapped(_handle, ref ov);
                    HidNative.WaitForSingleObject(_event, 1000);
                    uint dummy;
                    HidNative.GetOverlappedResult(_handle, ref ov, out dummy, false);
                    HidNative.ResetEvent(_event);
                    throw new IOException("向 HID 设备写入 HID++ 请求超时");
                }
                if (!HidNative.GetOverlappedResult(_handle, ref ov, out written, true))
                    throw new IOException("HID++ 写入未完成 (Win32 错误 " + Marshal.GetLastWin32Error() + ")");
            }
            HidNative.ResetEvent(_event);
            if (written != _reportLength)
                throw new IOException("HID++ 请求只写入了 " + written + " 字节");
        }

        /// <summary>Read one input report, waiting at most timeoutMs. False on timeout.</summary>
        private bool ReadMessage(byte[] buf, int timeoutMs, out int count)
        {
            count = 0;
            HidNative.OVERLAPPED ov = new HidNative.OVERLAPPED();
            ov.hEvent = _event;
            uint n;
            bool ok = HidNative.ReadFile(_handle, buf, (uint)_reportLength, out n, ref ov);
            if (ok)
            {
                count = (int)n;
                return true;
            }

            int err = Marshal.GetLastWin32Error();
            if (err != HidNative.ERROR_IO_PENDING)
            {
                if (Trace) Console.Error.WriteLine("[hidpp] ReadFile error " + err);
                return false;
            }

            uint wait = HidNative.WaitForSingleObject(_event, (uint)(timeoutMs < 0 ? 0 : timeoutMs));
            if (wait != HidNative.WAIT_OBJECT_0)
            {
                // Timed out: cancel this pending read and consume its completion.
                HidNative.CancelIoExOverlapped(_handle, ref ov);
                HidNative.WaitForSingleObject(_event, 1000);
                uint dummy;
                HidNative.GetOverlappedResult(_handle, ref ov, out dummy, false);
                HidNative.ResetEvent(_event);
                return false;
            }

            if (!HidNative.GetOverlappedResult(_handle, ref ov, out n, true))
            {
                HidNative.ResetEvent(_event);
                return false;
            }
            HidNative.ResetEvent(_event);
            count = (int)n;
            return true;
        }

        /// <summary>
        /// Send a HID++ 2.0 feature request and wait for the matching reply.
        /// Returns the reply payload (bytes after the 4-byte report header), or null on timeout.
        /// Throws HidppErrorException when the device answers with a HID++ error frame.
        /// </summary>
        public byte[] Request(byte deviceIndex, byte featureIndex, byte function, byte[] parameters, int timeoutMs)
        {
            byte expected = (byte)((function << 4) | SoftwareId);
            Stopwatch sw = Stopwatch.StartNew();

            long beforeWrite = sw.ElapsedMilliseconds;
            WriteFrame(deviceIndex, featureIndex, function, parameters);
            if (Trace) Console.Error.WriteLine("[hidpp] write done in " + (sw.ElapsedMilliseconds - beforeWrite) + "ms");

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            byte[] buf = new byte[_reportLength];
            while (true)
            {
                int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                if (remaining < 0) remaining = 0;

                int got;
                bool received = ReadMessage(buf, remaining, out got);
                if (!received)
                {
                    if (Trace) Console.Error.WriteLine("[hidpp] req d=" + deviceIndex + " f=0x" + featureIndex.ToString("X2") + " fn=" + function + " -> TIMEOUT " + sw.ElapsedMilliseconds + "ms");
                    return null;
                }

                if (got < 4) continue;
                if (got >= 20 && Trace) Console.Error.WriteLine("[hidpp] got report " + BitConverter.ToString(buf, 0, got) + " @" + sw.ElapsedMilliseconds + "ms");

                if (buf[1] != deviceIndex) continue;
                if (buf[2] == 0xFF && buf[3] == expected)
                    throw new HidppErrorException(buf.Length > 4 ? buf[4] : (byte)0);

                if (buf[2] == featureIndex && buf[3] == expected)
                {
                    byte[] payload = new byte[got - 4];
                    Array.Copy(buf, 4, payload, 0, payload.Length);
                    if (Trace) Console.Error.WriteLine("[hidpp] req d=" + deviceIndex + " f=0x" + featureIndex.ToString("X2") + " fn=" + function + " -> ok " + sw.ElapsedMilliseconds + "ms");
                    return payload;
                }
                // Other reports (notifications, unrelated responses) are ignored until the deadline.
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { HidNative.CancelIoEx(_handle, IntPtr.Zero); } catch { }
            try { HidNative.CloseHandle(_handle); } catch { }
            try { if (_event != IntPtr.Zero) HidNative.CloseHandle(_event); } catch { }
        }
    }

    public sealed class HidppErrorException : Exception
    {
        public readonly byte Code;
        public HidppErrorException(byte code) : base("HID++ error 0x" + code.ToString("X2")) { Code = code; }
    }
}

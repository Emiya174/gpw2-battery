// Enumerates Windows HID interfaces and finds Logitech HID++ vendor collections.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GPW2Battery
{
    public sealed class HidInterfaceInfo
    {
        public string Path;
        public ushort VendorId;
        public ushort ProductId;
        public ushort UsagePage;
        public ushort Usage;
        public int InputLength;
        public int OutputLength;
        public string Product;

        public override string ToString()
        {
            return string.Format("VID=0x{0:X4} PID=0x{1:X4} UsagePage=0x{2:X4} Usage=0x{3:X4} in={4} out={5}",
                VendorId, ProductId, UsagePage, Usage, InputLength, OutputLength);
        }
    }

    internal static class HidDiscovery
    {
        private static Guid HidInterfaceGuid = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");

        /// <summary>Enumerate every present HID top-level collection together with its caps.</summary>
        public static List<HidInterfaceInfo> Enumerate()
        {
            var result = new List<HidInterfaceInfo>();
            IntPtr set = HidNative.SetupDiGetClassDevsW(ref HidInterfaceGuid, IntPtr.Zero, IntPtr.Zero,
                HidNative.DIGCF_PRESENT | HidNative.DIGCF_DEVICEINTERFACE);
            if (set == HidNative.InvalidHandleValue || set == IntPtr.Zero)
                return result;

            try
            {
                for (uint index = 0; ; index++)
                {
                    HidNative.SP_DEVICE_INTERFACE_DATA data = new HidNative.SP_DEVICE_INTERFACE_DATA();
                    data.cbSize = Marshal.SizeOf(typeof(HidNative.SP_DEVICE_INTERFACE_DATA));
                    if (!HidNative.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref HidInterfaceGuid, index, ref data))
                        break;

                    int needed = 0;
                    HidNative.SetupDiGetDeviceInterfaceDetailW(set, ref data, IntPtr.Zero, 0,
                        out needed, IntPtr.Zero);
                    if (needed <= 0)
                        continue;

                    IntPtr detail = Marshal.AllocHGlobal(needed);
                    try
                    {
                        // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W is 8 on x64 and 6 on x86.
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        int got = 0;
                        if (!HidNative.SetupDiGetDeviceInterfaceDetailW(set, ref data, detail, needed,
                                out got, IntPtr.Zero))
                            continue;

                        string path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
                        HidInterfaceInfo info = Describe(path);
                        if (info != null)
                            result.Add(info);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detail);
                    }
                }
            }
            finally
            {
                HidNative.SetupDiDestroyDeviceInfoList(set);
            }
            return result;
        }

        private static HidInterfaceInfo Describe(string path)
        {
            IntPtr h = HidNative.CreateFileW(path, 0,
                HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE, IntPtr.Zero,
                HidNative.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h == HidNative.InvalidHandleValue || h == IntPtr.Zero)
                return null;

            try
            {
                HidNative.HIDD_ATTRIBUTES attrs = new HidNative.HIDD_ATTRIBUTES();
                attrs.Size = Marshal.SizeOf(typeof(HidNative.HIDD_ATTRIBUTES));
                if (!HidNative.HidD_GetAttributes(h, ref attrs))
                    return null;

                HidNative.HIDP_CAPS caps = new HidNative.HIDP_CAPS();
                caps.Reserved = new ushort[17];
                IntPtr preparsed;
                if (!HidNative.HidD_GetPreparsedData(h, out preparsed))
                    return null;
                try
                {
                    HidNative.HidP_GetCaps(preparsed, ref caps);
                }
                finally
                {
                    HidNative.HidD_FreePreparsedData(preparsed);
                }

                string product = "";
                IntPtr buf = Marshal.AllocHGlobal(512);
                try
                {
                    if (HidNative.HidD_GetProductString(h, buf, 512))
                        product = Marshal.PtrToStringUni(buf) ?? "";
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }

                HidInterfaceInfo info = new HidInterfaceInfo();
                info.Path = path;
                info.VendorId = attrs.VendorID;
                info.ProductId = attrs.ProductID;
                info.UsagePage = caps.UsagePage;
                info.Usage = caps.Usage;
                info.InputLength = caps.InputReportByteLength;
                info.OutputLength = caps.OutputReportByteLength;
                info.Product = product;
                return info;
            }
            finally
            {
                HidNative.CloseHandle(h);
            }
        }

        /// <summary>
        /// Find HID++ long-report collections exposed by Logitech receivers / devices.
        /// HID++ 2.0 uses usage page 0xFF00 (vendor defined): usage 0x0001 = short report
        /// (7 bytes), usage 0x0002 = long report (20 bytes).
        /// </summary>
        public static List<HidInterfaceInfo> FindLogitechHidppLong()
        {
            var list = new List<HidInterfaceInfo>();
            foreach (HidInterfaceInfo i in Enumerate())
            {
                if (i.VendorId == 0x046D && i.UsagePage == 0xFF00 && i.Usage == 0x0002 && i.OutputLength >= 20)
                    list.Add(i);
            }
            return list;
        }
    }
}

// High-level battery service: discovers the Logitech receiver, speaks HID++ 2.0 and
// reads the battery using the Unified Battery feature (0x1004), with a legacy fallback.
using System;
using System.Collections.Generic;
using System.Text;

namespace GPW2Battery
{
    public sealed class BatteryReading
    {
        public bool Ok;
        public int Percent = -1;
        public string StatusKey = "unknown";
        public string StatusText = "未知";
        public bool Charging;
        public string DeviceName = "";
        public string Product = "";
        public string Message = "";
        public DateTime Time = DateTime.Now;
        public string FeatureUsed = "";
    }

    public static class BatteryService
    {
        private const int RequestTimeoutMs = 2000;

        public static BatteryReading Read()
        {
            BatteryReading reading = new BatteryReading();
            reading.Time = DateTime.Now;

            List<HidInterfaceInfo> interfaces = HidDiscovery.FindLogitechHidppLong();
            if (interfaces.Count == 0)
            {
                reading.Message = "未找到 Logitech HID++ 设备。请确认 LIGHTSPEED 接收器已插入 USB 口。";
                return reading;
            }

            string lastProblem = null;
            foreach (HidInterfaceInfo info in interfaces)
            {
                try
                {
                    using (HidppConnection conn = new HidppConnection(info.Path, info.InputLength))
                    {
                        reading.Product = info.Product;

                        byte deviceIndex = FindDeviceIndex(conn);
                        if (deviceIndex == 0)
                        {
                            lastProblem = "接收器已连接，但鼠标没有响应（可能已休眠，请移动鼠标后重试）。";
                            continue;
                        }

                        // Preferred: Unified Battery (0x1004), function 1 = getStatus.
                        int unified = GetFeatureIndex(conn, deviceIndex, 0x1004);
                        if (unified != 0)
                        {
                            byte[] resp = conn.Request(deviceIndex, (byte)unified, 0x01, new byte[0], RequestTimeoutMs);
                            if (resp == null)
                                resp = conn.Request(deviceIndex, (byte)unified, 0x01, new byte[0], RequestTimeoutMs);
                            if (resp != null && resp.Length >= 3)
                            {
                                ApplyUnified(reading, resp);
                                reading.Ok = true;
                                reading.FeatureUsed = "HID++ 2.0 Unified Battery (0x1004)";
                                reading.DeviceName = ReadDeviceName(conn, deviceIndex);
                                if (reading.DeviceName.Length == 0) reading.DeviceName = "PRO X Wireless";
                                reading.Message = "";
                                return reading;
                            }
                        }

                        // Fallback: Battery Status (0x1000), function 0.
                        int legacy = GetFeatureIndex(conn, deviceIndex, 0x1000);
                        if (legacy != 0)
                        {
                            byte[] resp = conn.Request(deviceIndex, (byte)legacy, 0x00, new byte[0], RequestTimeoutMs);
                            if (resp != null && resp.Length >= 3)
                            {
                                ApplyLegacy(reading, resp);
                                reading.Ok = true;
                                reading.FeatureUsed = "HID++ 2.0 Battery Status (0x1000)";
                                reading.DeviceName = ReadDeviceName(conn, deviceIndex);
                                if (reading.DeviceName.Length == 0) reading.DeviceName = "PRO X Wireless";
                                reading.Message = "";
                                return reading;
                            }
                        }

                        lastProblem = "已连接鼠标，但未找到电量特征（该设备可能不支持 HID++ 电池读取）。";
                    }
                }
                catch (HidppErrorException ex)
                {
                    lastProblem = "HID++ 通信错误: " + ex.Message;
                }
                catch (Exception ex)
                {
                    lastProblem = "读取失败: " + ex.Message;
                }
            }

            reading.Message = lastProblem ?? "读取失败：未知错误。";
            return reading;
        }

        private static void ApplyUnified(BatteryReading reading, byte[] resp)
        {
            int percent = resp[0];
            int level = resp[1];
            byte status = resp[2];

            if (percent == 0)
            {
                // Coarse level fallback, same mapping as Solaar's BatteryLevelApproximation.
                switch (level)
                {
                    case 8: percent = 90; break;
                    case 4: percent = 50; break;
                    case 2: percent = 20; break;
                    case 1: percent = 5; break;
                    default: percent = 0; break;
                }
            }
            reading.Percent = percent;
            ApplyStatus(reading, status);
        }

        private static void ApplyLegacy(BatteryReading reading, byte[] resp)
        {
            reading.Percent = resp[0];
            ApplyStatus(reading, resp[2]);
        }

        private static void ApplyStatus(BatteryReading reading, byte status)
        {
            switch (status)
            {
                case 0: reading.StatusKey = "discharging"; reading.StatusText = "放电中"; reading.Charging = false; break;
                case 1: reading.StatusKey = "charging"; reading.StatusText = "充电中"; reading.Charging = true; break;
                case 2: reading.StatusKey = "almost_full"; reading.StatusText = "即将充满"; reading.Charging = true; break;
                case 3: reading.StatusKey = "full"; reading.StatusText = "已充满"; reading.Charging = true; break;
                case 4: reading.StatusKey = "slow_recharge"; reading.StatusText = "慢速充电"; reading.Charging = true; break;
                case 5: reading.StatusKey = "invalid_battery"; reading.StatusText = "电池异常"; reading.Charging = false; break;
                case 6: reading.StatusKey = "thermal_error"; reading.StatusText = "温度异常"; reading.Charging = false; break;
                default: reading.StatusKey = "unknown"; reading.StatusText = "未知状态 (0x" + status.ToString("X2") + ")"; break;
            }
        }

        /// <summary>Try receiver device slots 1..6, then 0xFF (direct USB style device number).</summary>
        private static byte FindDeviceIndex(HidppConnection conn)
        {
            byte[] featureSetQuery = new byte[] { 0x00, 0x01 };  // Root.getFeatureID(FEATURE_SET=0x0001)
            for (byte d = 1; d <= 6; d++)
            {
                try
                {
                    byte[] r = conn.Request(d, 0x00, 0x00, featureSetQuery, 300);
                    if (r != null) return d;
                }
                catch (HidppErrorException) { }
            }
            try
            {
                byte[] r = conn.Request(0xFF, 0x00, 0x00, featureSetQuery, 500);
                if (r != null) return 0xFF;
            }
            catch (HidppErrorException) { }
            return 0;
        }

        private static int GetFeatureIndex(HidppConnection conn, byte deviceIndex, ushort featureId)
        {
            try
            {
                byte[] r = conn.Request(deviceIndex, 0x00, 0x00,
                    new byte[] { (byte)(featureId >> 8), (byte)(featureId & 0xFF) }, 800);
                if (r != null && r.Length >= 1 && r[0] != 0) return r[0];
            }
            catch (HidppErrorException) { }
            return 0;
        }

        private static string ReadDeviceName(HidppConnection conn, byte deviceIndex)
        {
            try
            {
                int fi = GetFeatureIndex(conn, deviceIndex, 0x0005);
                if (fi == 0) return "";
                byte[] r = conn.Request(deviceIndex, (byte)fi, 0x00, new byte[0], 1000);
                if (r == null || r.Length == 0) return "";
                int len = r[0];
                if (len <= 0 || len > 64) return "";
                byte[] name = new byte[len];
                int got = 0;
                while (got < len)
                {
                    byte[] frag = conn.Request(deviceIndex, (byte)fi, 0x01, new byte[] { (byte)got }, 1000);
                    if (frag == null) break;
                    int take = Math.Min(len - got, frag.Length);
                    Array.Copy(frag, 0, name, got, take);
                    got += take;
                }
                string s = Encoding.UTF8.GetString(name).TrimEnd('\0').Trim();
                return s;
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}

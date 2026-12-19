// GPW2 Battery - local battery-sample history used by the GUI energy curve.
// Kept as a small CSV under %LOCALAPPDATA%\GPW2Battery\history.csv.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GPW2Battery
{
    public sealed class BatterySample
    {
        public DateTime Time;
        public int Percent;
        public bool Charging;
        public string StatusKey = "";
    }

    public static class BatteryHistoryStore
    {
        private const int MaxSamples = 20000;   // about 27 hours at one sample per 5 s
        private const int MaxAgeDays = 30;

        private static string _filePath;

        public static string FilePath
        {
            get
            {
                if (_filePath == null) _filePath = ResolveFilePath();
                return _filePath;
            }
        }

        private static string ResolveFilePath()
        {
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string dir = Path.Combine(local, "GPW2Battery");
                Directory.CreateDirectory(dir);
                if (Directory.Exists(dir)) return Path.Combine(dir, "history.csv");
            }
            catch { }
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
                Directory.CreateDirectory(dir);
                if (Directory.Exists(dir)) return Path.Combine(dir, "history.csv");
            }
            catch { }
            return Path.Combine(Path.GetTempPath(), "GPW2Battery-history.csv");
        }

        public static List<BatterySample> Load()
        {
            List<BatterySample> list = new List<BatterySample>();
            try
            {
                if (!File.Exists(FilePath)) return list;
                string[] lines = File.ReadAllLines(FilePath, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string[] p = raw.Split(',');
                    if (p.Length < 3) continue;
                    DateTime t;
                    if (!DateTime.TryParseExact(p[0].Trim(), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                                                DateTimeStyles.None, out t)) continue;
                    int pct;
                    if (!int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out pct)) continue;
                    if (pct < 0 || pct > 100) continue;
                    string cs = p[2].Trim();
                    bool charging = cs == "1" || cs.Equals("true", StringComparison.OrdinalIgnoreCase);
                    string sk = p.Length >= 4 ? p[3].Trim() : "";
                    list.Add(new BatterySample { Time = t, Percent = pct, Charging = charging, StatusKey = sk });
                }
            }
            catch { }
            list.Sort(delegate(BatterySample a, BatterySample b) { return a.Time.CompareTo(b.Time); });
            Trim(list);
            return list;
        }

        /// <summary>Append one successful reading and persist the list. Never throws.</summary>
        public static void Add(List<BatterySample> samples, BatteryReading r)
        {
            if (samples == null || r == null || !r.Ok) return;
            try
            {
                samples.Add(new BatterySample
                {
                    Time = r.Time,
                    Percent = Math.Max(0, Math.Min(100, r.Percent)),
                    Charging = r.Charging,
                    StatusKey = r.StatusKey ?? ""
                });
                Trim(samples);
                Save(samples);
            }
            catch
            {
            }
        }

        private static void Trim(List<BatterySample> list)
        {
            DateTime cutoff = DateTime.Now.AddDays(-MaxAgeDays);
            int drop = 0;
            while (drop < list.Count && list[drop].Time < cutoff) drop++;
            if (drop > 0) list.RemoveRange(0, drop);
            if (list.Count > MaxSamples) list.RemoveRange(0, list.Count - MaxSamples);
        }

        private static void Save(List<BatterySample> list)
        {
            string path = FilePath;
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            StringBuilder sb = new StringBuilder(list.Count * 32);
            for (int i = 0; i < list.Count; i++)
            {
                BatterySample s = list[i];
                sb.Append(s.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                sb.Append(',').Append(s.Percent.ToString(CultureInfo.InvariantCulture));
                sb.Append(',').Append(s.Charging ? '1' : '0');
                sb.Append(',').Append(s.StatusKey ?? "");
                sb.Append('\n');
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}

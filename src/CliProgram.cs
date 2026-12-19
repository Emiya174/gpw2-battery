// GPW2 Battery - console front-end (script friendly): plain text, --json, --watch.
using System;
using System.Globalization;
using System.Text;
using System.Threading;

namespace GPW2Battery
{
    internal static class CliProgram
    {
        private static string JsonEscape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private static string ToJson(BatteryReading r)
        {
            return "{" +
                "\"ok\":" + (r.Ok ? "true" : "false") + "," +
                "\"percent\":" + (r.Ok ? r.Percent.ToString(CultureInfo.InvariantCulture) : "null") + "," +
                "\"status\":\"" + JsonEscape(r.StatusKey) + "\"," +
                "\"statusText\":\"" + JsonEscape(r.StatusText) + "\"," +
                "\"charging\":" + (r.Charging ? "true" : "false") + "," +
                "\"device\":\"" + JsonEscape(r.DeviceName) + "\"," +
                "\"protocol\":\"" + JsonEscape(r.FeatureUsed) + "\"," +
                "\"time\":\"" + r.Time.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture) + "\"," +
                "\"message\":\"" + JsonEscape(r.Message) + "\"" +
                "}";
        }

        private static string ToText(BatteryReading r)
        {
            if (!r.Ok)
                return "GPW2 电量检测: 读取失败 - " + r.Message;
            return "GPW2 电量检测\r\n" +
                   "设备: " + r.DeviceName + "\r\n" +
                   "电量: " + r.Percent + "%\r\n" +
                   "状态: " + r.StatusText + "\r\n" +
                   "读取方式: " + r.FeatureUsed + "\r\n" +
                   "时间: " + r.Time.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private static void PrintHelp()
        {
            Console.WriteLine("用法: gpw2-battery-cli [选项]");
            Console.WriteLine("  --json              以 JSON 格式输出");
            Console.WriteLine("  --watch             持续检测 (默认每 5 秒)");
            Console.WriteLine("  --interval SECONDS  watch 间隔秒数 (默认 5)");
            Console.WriteLine("  --count N           watch 时输出 N 次后退出 (默认无限)");
            Console.WriteLine("  --trace             打印 HID++ 收发日志 (排查问题)");
            Console.WriteLine("  -h, --help          显示本帮助");
        }

        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }

            bool json = false, watch = false;
            int interval = 5, count = 0;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--json") json = true;
                else if (a == "--watch") watch = true;
                else if (a == "--trace") HidppConnection.Trace = true;
                else if (a == "--interval" && i + 1 < args.Length) { int.TryParse(args[++i], out interval); }
                else if (a == "--count" && i + 1 < args.Length) { int.TryParse(args[++i], out count); }
                else if (a == "-h" || a == "--help" || a == "/?") { PrintHelp(); return 0; }
            }
            if (interval < 1) interval = 1;

            bool stop = false;
            Console.CancelKeyPress += delegate(object s, ConsoleCancelEventArgs e) { e.Cancel = true; stop = true; };

            int printed = 0;
            do
            {
                BatteryReading r = BatteryService.Read();
                Console.WriteLine(json ? ToJson(r) : ToText(r));
                printed++;
                if (!watch) return r.Ok ? 0 : 1;
                if (count > 0 && printed >= count) break;
                for (int waited = 0; waited < interval * 1000 && !stop; waited += 100)
                    Thread.Sleep(100);
            }
            while (!stop && (count == 0 || printed < count));
            return 0;
        }
    }
}

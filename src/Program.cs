// GPW2 Battery - WinForms GUI (C# 5 compatible, compiles with the in-box csc.exe).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GPW2Battery
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(14, 18, 25);
        public static readonly Color Card = Color.FromArgb(23, 30, 42);
        public static readonly Color Row = Color.FromArgb(30, 38, 52);
        public static readonly Color Border = Color.FromArgb(42, 54, 72);
        public static readonly Color Text = Color.FromArgb(241, 245, 250);
        public static readonly Color Muted = Color.FromArgb(126, 141, 162);
        public static readonly Color Accent = Color.FromArgb(67, 133, 255);
        public static readonly Color Green = Color.FromArgb(62, 210, 140);
        public static readonly Color Yellow = Color.FromArgb(246, 196, 83);
        public static readonly Color Red = Color.FromArgb(243, 106, 106);
        public static readonly Color Blue = Color.FromArgb(86, 184, 255);
    }

    internal static class DrawUtil
    {
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color BatteryColor(int percent, bool charging)
        {
            if (charging) return Theme.Blue;
            if (percent <= 15) return Theme.Red;
            if (percent <= 40) return Theme.Yellow;
            return Theme.Green;
        }
    }

    /// <summary>Rounded card panel used by the info block.</summary>
    internal sealed class RoundPanel : Panel
    {
        public RoundPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = DrawUtil.RoundRect(new RectangleF(0, 0, Width - 1, Height - 1), 14))
            using (SolidBrush b = new SolidBrush(Theme.Card))
            using (Pen pen = new Pen(Theme.Border, 1f))
            {
                e.Graphics.FillPath(b, p);
                e.Graphics.DrawPath(pen, p);
            }
            base.OnPaint(e);
        }
    }

    /// <summary>Custom-drawn battery graphic: percentage, fill level and status pill.</summary>
    internal sealed class BatteryCard : Control
    {
        private bool _hasData;
        private bool _charging;
        private int _percent;
        private string _statusText = "";
        private string _statusKey = "unknown";

        public BatteryCard()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Bg;
        }

        public void SetReading(BatteryReading r)
        {
            _hasData = r.Ok;
            if (r.Ok)
            {
                _percent = Math.Max(0, Math.Min(100, r.Percent));
                _charging = r.Charging;
                _statusText = r.StatusText;
                _statusKey = r.StatusKey;
            }
            Invalidate();
        }

        public void SetWaiting()
        {
            if (!_hasData) { _statusText = "读取中…"; _statusKey = "waiting"; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = Width, h = Height;

            // Card background
            using (GraphicsPath card = DrawUtil.RoundRect(new RectangleF(0, 0, w - 1, h - 1), 18))
            using (SolidBrush sb = new SolidBrush(Theme.Card))
            using (Pen pb = new Pen(Theme.Border, 1f))
            {
                g.FillPath(sb, card);
                g.DrawPath(pb, card);
            }

            // Caption
            using (Font f = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(Theme.Muted))
                g.DrawString("当前电量", f, b, 22f, 17f);

            // Status pill (top-right)
            Color pillColor;
            string pillText;
            if (!_hasData) { pillColor = Theme.Muted; pillText = (_statusKey == "waiting" ? "读取中…" : "等待读取"); }
            else { pillColor = DrawUtil.BatteryColor(_percent, _charging); pillText = _statusText; }

            using (Font pf = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold))
            {
                SizeF ts = g.MeasureString(pillText, pf);
                float pw = ts.Width + 30f;
                float ph = 28f;
                RectangleF pr = new RectangleF(w - 20f - pw, 14f, pw, ph);
                using (GraphicsPath pp = DrawUtil.RoundRect(pr, 14f))
                using (SolidBrush pbg = new SolidBrush(Color.FromArgb(38, pillColor)))
                    g.FillPath(pbg, pp);

                using (SolidBrush dot = new SolidBrush(pillColor))
                    g.FillEllipse(dot, pr.X + 11f, pr.Y + 11f, 6f, 6f);

                using (SolidBrush tb = new SolidBrush(pillColor))
                    g.DrawString(pillText, pf, tb, pr.X + 21f, pr.Y + 4f);
            }

            // Battery body geometry
            float bw = 200f, bh = 112f;
            float bx = (w - bw) / 2f - 4f;
            float by = 62f;
            RectangleF body = new RectangleF(bx, by, bw, bh);
            RectangleF term = new RectangleF(body.Right + 3f, by + bh / 2f - 20f, 9f, 40f);

            Color levelColor = DrawUtil.BatteryColor(_percent, _charging);

            using (GraphicsPath tp = DrawUtil.RoundRect(term, 3f))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(120, Theme.Border)))
                g.FillPath(tb, tp);

            using (GraphicsPath bp = DrawUtil.RoundRect(body, 16f))
            using (SolidBrush bb = new SolidBrush(Color.FromArgb(18, 24, 34)))
            using (Pen outline = new Pen(Color.FromArgb(71, 88, 110), 3f))
            {
                g.FillPath(bb, bp);
                g.DrawPath(outline, bp);
            }

            if (_hasData)
            {
                // Inner fill, clipped to the battery interior.
                RectangleF inner = new RectangleF(body.X + 6f, body.Y + 6f, body.Width - 12f, body.Height - 12f);
                float fillW = (inner.Width * _percent / 100f);
                if (_percent > 0 && fillW < 6f) fillW = 6f;

                if (fillW > 0f)
                {
                    using (GraphicsPath clip = DrawUtil.RoundRect(inner, 11f))
                    {
                        g.SetClip(clip);
                        RectangleF fr = new RectangleF(inner.X, inner.Y, fillW, inner.Height);
                        using (LinearGradientBrush gb = new LinearGradientBrush(
                            new RectangleF(inner.X, inner.Y, Math.Max(fillW, 20f), inner.Height),
                            ControlPaint.Light(levelColor, 0.18f), levelColor, 0f))
                            g.FillRectangle(gb, fr);
                        g.ResetClip();
                    }
                }
            }

            // Percentage text, centred on the battery body.
            string big = _hasData ? _percent.ToString() + "%" : "--";
            using (Font bf = new Font("Segoe UI", 34f, FontStyle.Bold))
            using (SolidBrush fb = new SolidBrush(_hasData ? Theme.Text : Theme.Muted))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(big, bf, fb, body, sf);
            }

            // Bottom hint line
            string hint = _hasData ? "HID++ 2.0 · Unified Battery (0x1004)" : "正在通过 HID++ 2.0 读取鼠标电量…";
            using (Font hf = new Font("Microsoft YaHei UI", 8.5f))
            using (SolidBrush hb = new SolidBrush(Theme.Muted))
            using (StringFormat hsf = new StringFormat())
            {
                hsf.Alignment = StringAlignment.Center;
                g.DrawString(hint, hf, hb, new RectangleF(0, h - 32f, w, 20f), hsf);
            }
        }
    }

    /// <summary>Custom-drawn "energy" (battery %) history curve. Click the top-right pill to switch range.</summary>
    internal sealed class BatteryChart : Control
    {
        private static readonly string[] RangeNames = { "1 小时", "6 小时", "24 小时", "全部时段" };
        private static readonly int[] RangeSeconds = { 3600, 21600, 86400, 0 };
        private int _rangeIndex = 3; // default: all available samples
        private RectangleF _rangeRect;
        private List<BatterySample> _samples = new List<BatterySample>();

        public BatteryChart()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Bg;
            Cursor = Cursors.Hand;
        }

        public void SetSamples(List<BatterySample> samples)
        {
            _samples = samples ?? new List<BatterySample>();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_rangeRect.Contains(e.Location))
            {
                _rangeIndex = (_rangeIndex + 1) % RangeNames.Length;
                Invalidate();
            }
        }

        private static string FormatTick(DateTime t, TimeSpan span)
        {
            if (span.TotalMinutes < 3) return t.ToString("HH:mm:ss");
            if (span.TotalDays < 1) return t.ToString("HH:mm");
            return t.ToString("MM-dd HH:mm");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = Width, h = Height;
            using (GraphicsPath card = DrawUtil.RoundRect(new RectangleF(0, 0, w - 1, h - 1), 16))
            using (SolidBrush sb = new SolidBrush(Theme.Card))
            using (Pen pb = new Pen(Theme.Border, 1f))
            {
                g.FillPath(sb, card);
                g.DrawPath(pb, card);
            }

            using (Font tf = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(Theme.Text))
                g.DrawString("能耗曲线", tf, tb, 20f, 12f);

            // Range selector: click the pill to cycle 1h -> 6h -> 24h -> all.
            string rangeText = _rangeIndex == RangeNames.Length - 1 ? RangeNames[_rangeIndex] : "近 " + RangeNames[_rangeIndex];
            using (Font rf = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            {
                SizeF rs = g.MeasureString(rangeText, rf);
                float rw = rs.Width + 24f;
                _rangeRect = new RectangleF(w - 20f - rw, 13f, rw, 26f);
                using (GraphicsPath rp = DrawUtil.RoundRect(_rangeRect, 13f))
                using (SolidBrush rbb = new SolidBrush(Color.FromArgb(34, Theme.Accent)))
                    g.FillPath(rbb, rp);
                using (StringFormat rsf = new StringFormat())
                using (SolidBrush rb = new SolidBrush(Theme.Accent))
                {
                    rsf.Alignment = StringAlignment.Center;
                    rsf.LineAlignment = StringAlignment.Center;
                    g.DrawString(rangeText, rf, rb, _rangeRect, rsf);
                }
            }

            // Apply the selected time window.
            DateTime now = DateTime.Now;
            int seconds = RangeSeconds[_rangeIndex];
            List<BatterySample> win = new List<BatterySample>();
            for (int i = 0; i < _samples.Count; i++)
            {
                BatterySample s = _samples[i];
                if (seconds == 0 || (now - s.Time).TotalSeconds <= seconds) win.Add(s);
            }

            using (Font sf = new Font("Microsoft YaHei UI", 8f))
            using (SolidBrush sb2 = new SolidBrush(Theme.Muted))
            {
                string sub = "电量 % 随时间变化";
                if (win.Count > 0) sub += " · 窗口内 " + win.Count + " 个采样点";
                g.DrawString(sub, sf, sb2, 20f, 40f);
            }

            float left = 44f, right = w - 18f, top = 62f, bottom = h - 32f;
            RectangleF plot = new RectangleF(left, top, right - left, bottom - top);

            if (win.Count == 0)
            {
                using (Pen grid = new Pen(Theme.Border, 1f)) { grid.DashStyle = DashStyle.Dot; g.DrawLine(grid, left, (top + bottom) / 2f, right, (top + bottom) / 2f); }
                using (Font f1 = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
                using (Font f2 = new Font("Microsoft YaHei UI", 8f))
                using (SolidBrush b1 = new SolidBrush(Theme.Muted))
                using (SolidBrush b2 = new SolidBrush(Color.FromArgb(96, 112, 134)))
                using (StringFormat c = new StringFormat())
                {
                    c.Alignment = StringAlignment.Center;
                    c.LineAlignment = StringAlignment.Center;
                    g.DrawString("暂无能耗数据", f1, b1, plot, c);
                    g.DrawString("开始检测后，这里会显示电量随时间的变化", f2, b2, new RectangleF(plot.X, plot.Y + 26f, plot.Width, 20f), c);
                }
                return;
            }

            DateTime start, end;
            if (seconds == 0)
            {
                start = win[0].Time;
                end = win[win.Count - 1].Time;
            }
            else
            {
                end = now;
                start = now.AddSeconds(-seconds);
            }
            if (end <= start) start = end.AddMinutes(-10);
            TimeSpan span = end - start;

            int minVal = 100, maxVal = -1;
            for (int i = 0; i < win.Count; i++)
            {
                int p = win[i].Percent;
                if (p < minVal) minVal = p;
                if (p > maxVal) maxVal = p;
            }
            int pad = Math.Max(2, (maxVal - minVal) / 4);
            int yLow = Math.Max(0, minVal - pad);
            int yHigh = Math.Min(100, maxVal + pad);
            if (yHigh <= yLow) { yLow = Math.Max(0, minVal - 5); yHigh = Math.Min(100, maxVal + 5); }
            if (yHigh <= yLow) yHigh = yLow + 1;

            // Horizontal grid and Y labels.
            using (Font yf = new Font("Microsoft YaHei UI", 7.5f))
            using (SolidBrush yb = new SolidBrush(Color.FromArgb(103, 120, 143)))
            using (StringFormat ysf = new StringFormat())
            {
                ysf.Alignment = StringAlignment.Far;
                ysf.LineAlignment = StringAlignment.Center;
                for (int i = 0; i <= 2; i++)
                {
                    float gy = top + plot.Height * i / 2f;
                    using (Pen gp = new Pen(Color.FromArgb(52, 66, 86), 1f))
                    {
                        gp.DashStyle = DashStyle.Dot;
                        g.DrawLine(gp, left, gy, right, gy);
                    }
                    int val = (int)Math.Round(yHigh - (yHigh - yLow) * i / 2.0);
                    g.DrawString(val + "%", yf, yb, new RectangleF(0f, gy - 8f, left - 7f, 16f), ysf);
                }
            }

            // Vertical guides + X tick labels.
            using (Pen vg = new Pen(Color.FromArgb(34, 46, 64), 1f))
            {
                for (int i = 1; i <= 3; i++)
                {
                    float gx = left + plot.Width * i / 4f;
                    g.DrawLine(vg, gx, top, gx, bottom);
                }
            }
            using (Font xf = new Font("Microsoft YaHei UI", 7.5f))
            using (SolidBrush xb = new SolidBrush(Color.FromArgb(103, 120, 143)))
            {
                string st = FormatTick(start, span);
                string et = FormatTick(end, span);
                g.DrawString(st, xf, xb, left - 2f, bottom + 4f);
                SizeF es = g.MeasureString(et, xf);
                g.DrawString(et, xf, xb, right - es.Width, bottom + 4f);
            }

            // Downsample for drawing if there are lots of samples.
            int step = Math.Max(1, win.Count / 180);
            List<PointF> pts = new List<PointF>();
            for (int i = 0; i < win.Count; i += step) pts.Add(Map(win[i], start, span, yLow, yHigh, plot));
            PointF lastPoint = Map(win[win.Count - 1], start, span, yLow, yHigh, plot);
            if (pts.Count == 0 || pts[pts.Count - 1].X != lastPoint.X || pts[pts.Count - 1].Y != lastPoint.Y) pts.Add(lastPoint);

            Color line = DrawUtil.BatteryColor(win[win.Count - 1].Percent, win[win.Count - 1].Charging);

            if (pts.Count >= 2)
            {
                List<PointF> area = new List<PointF>(pts);
                area.Add(new PointF(pts[pts.Count - 1].X, bottom));
                area.Add(new PointF(pts[0].X, bottom));
                using (LinearGradientBrush gb = new LinearGradientBrush(
                    new RectangleF(left, top, plot.Width, plot.Height),
                    Color.FromArgb(78, line), Color.FromArgb(4, line), 90f))
                    g.FillPolygon(gb, area.ToArray());

                using (Pen lp = new Pen(line, 2.2f))
                {
                    lp.LineJoin = LineJoin.Round;
                    g.DrawLines(lp, pts.ToArray());
                }
            }

            using (SolidBrush dot = new SolidBrush(line))
            {
                if (pts.Count <= 40)
                {
                    for (int i = 0; i < pts.Count; i++)
                        g.FillEllipse(dot, pts[i].X - 1.8f, pts[i].Y - 1.8f, 3.6f, 3.6f);
                }
                g.FillEllipse(dot, lastPoint.X - 4.2f, lastPoint.Y - 4.2f, 8.4f, 8.4f);
                using (Pen ring = new Pen(Color.FromArgb(200, Theme.Text), 1.2f))
                    g.DrawEllipse(ring, lastPoint.X - 4.2f, lastPoint.Y - 4.2f, 8.4f, 8.4f);
            }

            if (win.Count == 1)
            {
                using (Font wf = new Font("Microsoft YaHei UI", 8.5f))
                using (SolidBrush wb = new SolidBrush(Theme.Muted))
                using (StringFormat c = new StringFormat())
                {
                    c.Alignment = StringAlignment.Center;
                    g.DrawString("已记录 1 个采样点，等待更多数据…", wf, wb, new RectangleF(left, top + 10f, plot.Width, 20f), c);
                }
            }
        }

        private static PointF Map(BatterySample s, DateTime start, TimeSpan span, int yLow, int yHigh, RectangleF plot)
        {
            float x = plot.X + (float)((s.Time - start).TotalSeconds / span.TotalSeconds) * plot.Width;
            if (x < plot.X) x = plot.X;
            if (x > plot.Right) x = plot.Right;
            float y = plot.Bottom - (float)(s.Percent - yLow) / (yHigh - yLow) * plot.Height;
            if (y < plot.Top) y = plot.Top;
            if (y > plot.Bottom) y = plot.Bottom;
            return new PointF(x, y);
        }
    }

    internal sealed class MainForm : Form
    {
        private const int AutoRefreshMs = 5000;

        private BatteryCard _card;
        private BatteryChart _chart;
        private List<BatterySample> _history;
        private Label _valDevice;
        private Label _valProtocol;
        private Label _valTime;
        private Label _lblMessage;
        private Button _btnRefresh;
        private CheckBox _chkAuto;
        private NotifyIcon _tray;
        private System.Windows.Forms.Timer _autoTimer;
        private bool _busy;
        private bool _lowWarned;
        private bool _trayHintShown;

        public MainForm()
        {
            Text = "GPW2 电量检测";
            ClientSize = new Size(420, 880);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Microsoft YaHei UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            BuildTray();
            BuildTimer();

            Resize += delegate
            {
                if (WindowState == FormWindowState.Minimized)
                {
                    // Leave the minimized window in the taskbar. The tray icon is
                    // not reliably registered on Windows 11, so hiding here would
                    // make the app impossible to find.
                }
            };
            FormClosing += delegate
            {
                if (_autoTimer != null) _autoTimer.Stop();
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
            };
            Shown += delegate
            {
                RefreshData();
                // Recreate the tray icon once the message loop is fully running;
                // Windows 11 can ignore a NotifyIcon created in the constructor.
                BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
                        BuildTray();
                    }
                    catch { }
                }));
            };
        }

        private static Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.BackColor = Color.Transparent;
            l.ForeColor = color;
            l.Font = new Font("Microsoft YaHei UI", size, style);
            l.UseMnemonic = false;
            return l;
        }

        private void BuildUi()
        {
            Label title = MakeLabel("GPW2 电量检测", 20f, FontStyle.Bold, Theme.Text);
            title.Location = new Point(24, 16);
            Controls.Add(title);

            Label sub = MakeLabel("Logitech G PRO X SUPERLIGHT · LIGHTSPEED 无线", 9f, FontStyle.Regular, Theme.Muted);
            sub.Location = new Point(28, 55);
            Controls.Add(sub);

            _card = new BatteryCard();
            _card.Location = new Point(24, 86);
            _card.Size = new Size(372, 250);
            Controls.Add(_card);

            RoundPanel info = new RoundPanel();
            info.Location = new Point(24, 350);
            info.Size = new Size(372, 156);
            info.BackColor = Theme.Bg;
            Controls.Add(info);

            _valDevice = AddRow(info, 14, "设备名称", "—");
            _valProtocol = AddRow(info, 46, "读取协议", "—");
            AddRow(info, 78, "连接方式", "LIGHTSPEED 接收器");
            _valTime = AddRow(info, 110, "上次刷新", "—");

            _history = BatteryHistoryStore.Load();
            _chart = new BatteryChart();
            _chart.Location = new Point(24, 516);
            _chart.Size = new Size(372, 230);
            _chart.SetSamples(_history);
            Controls.Add(_chart);

            _btnRefresh = new Button();
            _btnRefresh.Text = "立即刷新";
            _btnRefresh.Location = new Point(24, 762);
            _btnRefresh.Size = new Size(170, 44);
            _btnRefresh.FlatStyle = FlatStyle.Flat;
            _btnRefresh.FlatAppearance.BorderSize = 0;
            _btnRefresh.BackColor = Theme.Accent;
            _btnRefresh.ForeColor = Color.White;
            _btnRefresh.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            _btnRefresh.Cursor = Cursors.Hand;
            _btnRefresh.TabStop = true;
            _btnRefresh.Click += delegate { RefreshData(); };
            _btnRefresh.MouseEnter += delegate { try { _btnRefresh.BackColor = Color.FromArgb(90, 150, 255); } catch { } };
            _btnRefresh.MouseLeave += delegate { try { _btnRefresh.BackColor = Theme.Accent; } catch { } };
            Controls.Add(_btnRefresh);

            _chkAuto = new CheckBox();
            _chkAuto.Text = "自动刷新（5 秒）";
            _chkAuto.AutoSize = true;
            _chkAuto.ForeColor = Theme.Muted;
            _chkAuto.BackColor = Theme.Bg;
            _chkAuto.Font = new Font("Microsoft YaHei UI", 9f);
            _chkAuto.Location = new Point(216, 776);
            _chkAuto.Checked = true;
            _chkAuto.CheckedChanged += delegate { if (_autoTimer != null) { if (_chkAuto.Checked) _autoTimer.Start(); else _autoTimer.Stop(); } };
            Controls.Add(_chkAuto);

            _lblMessage = MakeLabel("", 8.5f, FontStyle.Regular, Theme.Red);
            _lblMessage.AutoSize = false;
            _lblMessage.Location = new Point(24, 814);
            _lblMessage.Size = new Size(372, 20);
            _lblMessage.AutoEllipsis = true;
            _lblMessage.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(_lblMessage);

            Label foot = MakeLabel("数据来自鼠标固件 · HID++ 2.0 Unified Battery (0x1004)", 8f, FontStyle.Regular, Color.FromArgb(90, 104, 124));
            foot.Location = new Point(24, 844);
            Controls.Add(foot);
        }

        private static Label AddRow(Control parent, int y, string caption, string value)
        {
            Label c = MakeLabel(caption, 9f, FontStyle.Regular, Theme.Muted);
            c.Location = new Point(20, y + 1);
            parent.Controls.Add(c);

            Label v = MakeLabel(value, 9.5f, FontStyle.Bold, Theme.Text);
            v.AutoSize = false;
            v.Location = new Point(110, y);
            v.Size = new Size(242, 22);
            v.TextAlign = ContentAlignment.MiddleLeft;
            v.AutoEllipsis = true;
            parent.Controls.Add(v);
            return v;
        }

        private void BuildTray()
        {
            _tray = new NotifyIcon();
            try { _tray.Icon = Icon ?? SystemIcons.Information; }
            catch { _tray.Icon = SystemIcons.Information; }
            _tray.Text = "GPW2 电量检测";
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowFromTray(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem show = new ToolStripMenuItem("显示主窗口");
            show.Click += delegate { ShowFromTray(); };
            ToolStripMenuItem refresh = new ToolStripMenuItem("立即刷新");
            refresh.Click += delegate { RefreshData(); };
            ToolStripMenuItem exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { Close(); };
            menu.Items.Add(show);
            menu.Items.Add(refresh);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exit);
            _tray.ContextMenuStrip = menu;
        }

        private void BuildTimer()
        {
            _autoTimer = new System.Windows.Forms.Timer();
            _autoTimer.Interval = AutoRefreshMs;
            _autoTimer.Tick += delegate { RefreshData(); };
            _autoTimer.Start();
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void RefreshData()
        {
            if (_busy) return;
            _busy = true;
            _btnRefresh.Enabled = false;
            _btnRefresh.Text = "读取中…";
            _card.SetWaiting();

            Thread th = new Thread(delegate()
            {
                BatteryReading r = BatteryService.Read();
                try
                {
                    BeginInvoke(new Action(delegate { ApplyReading(r); }));
                }
                catch (Exception) { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private static string ShortProtocol(string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            if (full.IndexOf("0x1004", StringComparison.Ordinal) >= 0) return "HID++ 2.0 Unified Battery";
            if (full.IndexOf("0x1000", StringComparison.Ordinal) >= 0) return "HID++ 2.0 Battery Status";
            return full;
        }

        private void ApplyReading(BatteryReading r)
        {
            _busy = false;
            _btnRefresh.Enabled = true;
            _btnRefresh.Text = "立即刷新";
            _card.SetReading(r);

            _valTime.Text = r.Time.ToString("HH:mm:ss");
            if (r.Ok)
            {
                _valDevice.Text = r.DeviceName;
                _valProtocol.Text = ShortProtocol(r.FeatureUsed);
                _lblMessage.Text = "";
                _lblMessage.ForeColor = Theme.Red;

                if (_history != null)
                {
                    BatteryHistoryStore.Add(_history, r);
                    if (_chart != null) _chart.SetSamples(_history);
                }

                if (!_lowWarned && !r.Charging && r.Percent <= 15 && _tray != null)
                {
                    _lowWarned = true;
                    try
                    {
                        _tray.ShowBalloonTip(4000, "GPW2 电量不足",
                            "鼠标电量仅剩 " + r.Percent + "%，请及时充电。", ToolTipIcon.Warning);
                    }
                    catch { }
                }
            }
            else
            {
                _valDevice.Text = "—";
                _valProtocol.Text = "—";
                _lblMessage.Text = r.Message;
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int v = 1;
                DwmSetWindowAttribute(Handle, 20, ref v, 4);
                DwmSetWindowAttribute(Handle, 19, ref v, 4);
            }
            catch { }
        }
    }

    internal static class TrayNative
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATA data);

        public static bool Add(IntPtr hwnd, IntPtr hicon, string tip)
        {
            NOTIFYICONDATA data = new NOTIFYICONDATA();
            data.cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA));
            data.hWnd = hwnd;
            data.uID = 0x47505732;
            data.uFlags = 0x1 | 0x2 | 0x4;
            data.uCallbackMessage = 0x8123;
            data.hIcon = hicon;
            data.szTip = tip;
            data.szInfo = "";
            data.szInfoTitle = "";
            return Shell_NotifyIconW(0, ref data);
        }

        public static bool AddPlain(IntPtr hwnd, IntPtr hicon, string tip)
        {
            NOTIFYICONDATA data = new NOTIFYICONDATA();
            data.cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA));
            data.hWnd = hwnd;
            data.uID = 0x47505732;
            data.uFlags = 0x2 | 0x4;
            data.hIcon = hicon;
            data.szTip = tip;
            data.szInfo = "";
            data.szInfoTitle = "";
            return Shell_NotifyIconW(0, ref data);
        }

        public static bool Remove(IntPtr hwnd)
        {
            NOTIFYICONDATA data = new NOTIFYICONDATA();
            data.cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA));
            data.hWnd = hwnd;
            data.uID = 0x47505732;
            return Shell_NotifyIconW(2, ref data);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--tray-probe2")
            {
                Form f = new Form();
                f.Text = "TrayProbeWin32";
                f.StartPosition = FormStartPosition.CenterScreen;
                f.Width = 300;
                f.Height = 150;
                f.Show();
                bool ok = TrayNative.Add(f.Handle, SystemIcons.Information.Handle, "GPW2WIN32PROBE");
                int err = Marshal.GetLastWin32Error();
                bool ok2 = TrayNative.AddPlain(f.Handle, SystemIcons.Information.Handle, "GPW2WIN32PROBE");
                int err2 = Marshal.GetLastWin32Error();
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "win32probe.log"), "first=" + ok + "; err=" + err + "; plain=" + ok2 + "; err2=" + err2 + "; size=" + Marshal.SizeOf(typeof(TrayNative.NOTIFYICONDATA)) + "; hwnd=" + f.Handle.ToInt64()); } catch { }
                for (int i = 0; i < 300; i++)
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(100);
                }
                TrayNative.Remove(f.Handle);
                f.Close();
                return;
            }
            if (args.Length > 0 && args[0] == "--tray-probe")
            {
                Form f = new Form();
                f.Text = "TrayProbeCSharp2";
                f.StartPosition = FormStartPosition.CenterScreen;
                f.Width = 300;
                f.Height = 150;
                f.Show();
                NotifyIcon ni = new NotifyIcon();
                ni.Icon = SystemIcons.Information;
                ni.Text = "GPW2CSPROBE2";
                ni.Visible = true;
                for (int i = 0; i < 300; i++)
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(100);
                }
                ni.Visible = false;
                ni.Dispose();
                f.Close();
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}

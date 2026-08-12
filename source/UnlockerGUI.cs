using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace AutoUnlockUI
{
    internal enum RowKind
    {
        Info,
        Ok,
        Warn,
        Err,
        Dim,
        Header,
    }

    internal class LogRow
    {
        public string Text;
        public RowKind Kind;
        public double Added;
    }

    internal static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);

        [DllImport("user32.dll")]
        public static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        public const int WmNcLButtonDown = 0x00A1;
        public const int HtCaption = 0x0002;
    }

    internal static class Ui
    {
        public static Color ColorOk = Color.FromArgb(126, 224, 163);
        public static Color ColorWarn = Color.FromArgb(242, 201, 76);
        public static Color ColorErr = Color.FromArgb(255, 107, 107);
        public static Color ColorDim = Color.FromArgb(112, 120, 145);
        public static Color ColorInfo = Color.FromArgb(169, 180, 216);
        public static Color ColorHeader = Color.FromArgb(216, 222, 240);
        public static Color Accent1 = Color.FromArgb(108, 140, 255);
        public static Color Accent2 = Color.FromArgb(176, 108, 255);
        public static Color BgTop = Color.FromArgb(21, 22, 29);
        public static Color BgBottom = Color.FromArgb(27, 33, 48);
        public static Color PanelBg = Color.FromArgb(20, 24, 33);
        public static Color Track = Color.FromArgb(35, 39, 54);

        public static Color KindColor(RowKind kind)
        {
            switch (kind)
            {
                case RowKind.Ok: return Ui.ColorOk;
                case RowKind.Warn: return Ui.ColorWarn;
                case RowKind.Err: return Ui.ColorErr;
                case RowKind.Header: return Ui.ColorHeader;
                case RowKind.Dim: return Ui.ColorDim;
                default: return Ui.ColorInfo;
            }
        }

        public static Color Blend(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal class GlowButton : Control
    {
        public enum BtnState
        {
            Idle,
            Running,
            Stopping,
        }

        private BtnState _state = BtnState.Idle;
        private double _phase;
        public bool Hover;
        public bool Pressed;

        public BtnState State
        {
            get { return this._state; }
            set { this._state = value; this.Invalidate(); }
        }

        public GlowButton()
        {
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor |
                ControlStyles.ResizeRedraw, true);
            this.SetStyle(ControlStyles.Selectable, false);
            this.BackColor = Color.Transparent;
            this.Cursor = Cursors.Hand;
        }

        public void UpdateVisual(double phase)
        {
            this._phase = phase;
            this.Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            this.Hover = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            this.Hover = false;
            this.Pressed = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                this.Pressed = true;
                this.Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            this.Pressed = false;
            this.Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;

            float cx = this.Width / 2f;
            float cy = this.Height / 2f;
            float r = Math.Min(this.Width, this.Height) / 2f - 8f;

            if (this.Pressed)
            {
                r *= 0.94f;
            }

            float pulse = this._state == BtnState.Idle
                ? 0f
                : (float)(Math.Sin(this._phase * 2.0) * 0.5 + 0.5);

            // Outer glow ring
            float glowR = r + 6f + pulse * 7f;
            using (var pen = new Pen(Color.FromArgb((int)(30 + 90 * pulse), Ui.Accent1), 2f))
            {
                g.DrawEllipse(pen, cx - glowR, cy - glowR, glowR * 2f, glowR * 2f);
            }

            if (this.Hover && this._state == BtnState.Idle)
            {
                using (var pen = new Pen(Color.FromArgb(80, Ui.Accent1), 2.5f))
                {
                    g.DrawEllipse(pen, cx - r - 5f, cy - r - 5f, (r + 5f) * 2f, (r + 5f) * 2f);
                }
            }

            // Circle body
            var circlePath = new GraphicsPath();
            circlePath.AddEllipse(cx - r, cy - r, r * 2f, r * 2f);
            using (var brush = new PathGradientBrush(circlePath))
            {
                brush.CenterColor = this._state == BtnState.Idle
                    ? Color.FromArgb(255, 76, 92, 148)
                    : Color.FromArgb(255, 56, 68, 112);
                brush.SurroundColors = new[] { Color.FromArgb(255, 28, 32, 52) };
                brush.CenterPoint = new PointF(cx, cy - r * 0.4f);
                g.FillPath(brush, circlePath);
            }

            using (var pen = new Pen(Color.FromArgb(120, 190, 204, 255), 1.5f))
            {
                g.DrawPath(pen, circlePath);
            }

            if (this._state == BtnState.Running)
            {
                // Spinner
                float a1 = (float)(this._phase * 360.0);
                float a2 = (float)(this._phase * 360.0 + 150.0);
                float rr = r * 0.72f;
                var rect = new RectangleF(cx - rr, cy - rr, rr * 2f, rr * 2f);
                using (var pen = new Pen(Color.FromArgb(235, 244, 255), 4f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, rect, a1, 300f);
                }
                using (var pen = new Pen(Color.FromArgb(120, 150, 200, 255), 4f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, rect, a2, 300f);
                }
            }
            else if (this._state == BtnState.Stopping)
            {
                string square = "■";
                float sq = r * 0.5f;
                using (var font = new Font("Segoe UI Symbol", sq * 0.55f, FontStyle.Regular))
                using (var brush = new SolidBrush(Color.FromArgb(235, 244, 255)))
                {
                    var sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                    };
                    g.DrawString(square, font, brush, new RectangleF(0, 0, this.Width, this.Height), sf);
                }
            }
            else
            {
                string play = "▶";
                float ps = r * 0.62f;
                using (var font = new Font("Segoe UI Symbol", ps, FontStyle.Regular))
                using (var brush = new SolidBrush(Color.FromArgb(240, 246, 255)))
                {
                    var sf = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                    };
                    var rect = new RectangleF(2, 0, this.Width, this.Height);
                    g.DrawString(play, font, brush, rect, sf);
                }
            }

            circlePath.Dispose();
        }
    }

    internal class GradientBar : Control
    {
        private double _target;
        private double _value;
        private double _phase;

        public double Target
        {
            get { return this._target; }
            set { this._target = value; }
        }

        public GradientBar()
        {
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.SetStyle(ControlStyles.Selectable, false);
        }

        public void UpdateVisual(double phase, double dt)
        {
            this._phase = phase;
            double delta = this._target - this._value;
            this._value += delta * Math.Min(1.0, dt * 0.005);
            this.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float h = this.Height;
            var track = new RectangleF(0, h / 2f - 6f, this.Width, 12f);
            using (var path = Ui.RoundRect(track, 6f))
            {
                using (var brush = new SolidBrush(Ui.Track))
                {
                    g.FillPath(brush, path);
                }
            }

            float frac = (float)Math.Max(0.0, Math.Min(1.0, this._value));
            if (frac <= 0.001f)
            {
                return;
            }

            float fillWidth = track.Width * frac;
            var fill = new RectangleF(0, track.Y, fillWidth, track.Height);
            using (var path = Ui.RoundRect(fill, 6f))
            using (var brush = new LinearGradientBrush(
                new RectangleF(0, 0, this.Width, this.Height), Ui.Accent1, Ui.Accent2, LinearGradientMode.Horizontal))
            {
                g.FillPath(brush, path);

                // Shine sweep
                float pos = (float)((this._phase * 1.4) % 1.0) * this.Width;
                using (var shine = new LinearGradientBrush(
                    new RectangleF(pos - 40f, 0, 80f, this.Height),
                    Color.FromArgb(0, 255, 255, 255),
                    Color.FromArgb(70, 255, 255, 255),
                    LinearGradientMode.Horizontal))
                {
                    var shinePath = Ui.RoundRect(fill, 6f);
                    g.SetClip(path);
                    g.FillRectangle(shine, pos - 40f, 0, 80f, this.Height);
                    g.ResetClip();
                    shinePath.Dispose();
                }
            }
        }
    }

    internal class RoundPanel : Control
    {
        public RoundPanel()
        {
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.SetStyle(ControlStyles.Selectable, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Ui.RoundRect(new RectangleF(1, 1, this.Width - 2, this.Height - 2), 14f))
            {
                using (var brush = new SolidBrush(Ui.PanelBg))
                {
                    g.FillPath(brush, path);
                }
                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }
    }

    internal class MainForm : Form
    {
        private const int FadeMs = 450;

        private readonly System.Windows.Forms.Timer _anim;
        private double _phase;

        private GlowButton _btn;
        private GradientBar _bar;
        private RoundPanel _panel;
        private ListView _log;
        private ImageList _logImages;
        private Bitmap _rowHeightBmp;
        private Stream _iconStream;

        private readonly List<LogRow> _rows = new List<LogRow>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private int _gamesTotal;
        private int _gamesDone;
        private long _unlockedCount;
        private string _status = "Нажмите на кнопку, чтобы разблокировать достижения";

        private bool _running;
        private bool _stopping;

        private bool _hoverMin;
        private bool _hoverClose;

        private readonly Font _fontTitle;
        private readonly Font _fontSub;
        private readonly Font _fontStatus;
        private readonly Font _fontCounter;
        private readonly Font _fontFooter;
        private readonly Font _fontLog;
        private readonly Font _fontWin;

        private readonly Regex _unlockRegex = new Regex(@"unlocked (\d+)", RegexOptions.Compiled);
        private readonly Regex _gameLineRegex =
            new Regex(@"^\[\d+/\d+\]\s*(\d+)\s+([^:]+?)\s*:", RegexOptions.Compiled);

        private string ExePath
        {
            get { return System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(
                    System.Reflection.Assembly.GetExecutingAssembly().Location), "AutoUnlock.exe"); }
        }

        public MainForm()
        {
            this.ClientSize = new Size(940, 680);
            this.MinimumSize = new Size(940, 680);
            this.MaximumSize = new Size(940, 680);
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Ui.BgTop;
            this.DoubleBuffered = true;
            this.Text = "AutoUnlock";
            this._iconStream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("unlocker.ico");
            if (this._iconStream != null)
            {
                this.Icon = new Icon(this._iconStream);
            }

            this._fontTitle = new Font("Segoe UI", 21f, FontStyle.Bold);
            this._fontSub = new Font("Segoe UI", 9.5f);
            this._fontStatus = new Font("Segoe UI", 13f, FontStyle.Bold);
            this._fontCounter = new Font("Segoe UI", 10f);
            this._fontFooter = new Font("Segoe UI", 8.5f);
            this._fontLog = new Font("Consolas", 9.5f);
            this._fontWin = new Font("Segoe UI", 12f);

            this.CreateControls();

            this._anim = new System.Windows.Forms.Timer { Interval = 33 };
            this._anim.Tick += this.OnAnimTick;
            this._anim.Start();
        }

        private void CreateControls()
        {
            this._btn = new GlowButton
            {
                Location = new Point((this.Width - 136) / 2, 148),
                Size = new Size(136, 136),
            };
            this._btn.Click += this.OnButtonClick;
            this.Controls.Add(this._btn);

            this._bar = new GradientBar
            {
                Location = new Point(28, 352),
                Size = new Size(this.Width - 56, 18),
            };
            this.Controls.Add(this._bar);

            this._panel = new RoundPanel
            {
                Location = new Point(20, 386),
                Size = new Size(this.Width - 40, this.Height - 432),
            };
            this.Controls.Add(this._panel);

            this._log = new ListView
            {
                View = View.Details,
                BorderStyle = BorderStyle.None,
                HeaderStyle = ColumnHeaderStyle.None,
                OwnerDraw = true,
                FullRowSelect = false,
                MultiSelect = false,
                HideSelection = true,
                BackColor = Ui.PanelBg,
                ForeColor = Color.FromArgb(216, 222, 240),
                Scrollable = true,
                Location = new Point(10, 10),
                Size = new Size(this._panel.Width - 20, this._panel.Height - 20),
            };
            this._log.Columns.Add("Log", -2);
            this._log.DrawColumnHeader += this.OnLogDrawHeader;
            this._log.DrawItem += this.OnLogDrawItem;
            this._log.DrawSubItem += this.OnLogDrawSubItem;

            this._logImages = new ImageList
            {
                ImageSize = new Size(16, 22),
                ColorDepth = ColorDepth.Depth32Bit,
            };
            this._rowHeightBmp = new Bitmap(16, 22);
            this._logImages.Images.Add(this._rowHeightBmp);
            this._log.SmallImageList = this._logImages;

            this._panel.Controls.Add(this._log);
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            this._phase += 0.05;
            this._btn.UpdateVisual(this._phase);
            this._bar.UpdateVisual(this._phase, 33.0);

            double now = this._clock.Elapsed.TotalMilliseconds;
            bool fade = false;
            for (int i = this._rows.Count - 1; i >= 0; i--)
            {
                if (now - this._rows[i].Added < FadeMs)
                {
                    fade = true;
                    break;
                }
            }
            if (fade)
            {
                this._log.Invalidate();
            }

            this.Invalidate();
        }

        private void OnButtonClick(object sender, EventArgs e)
        {
            if (this._running == false)
            {
                this.Start();
            }
            else
            {
                this._stopping = true;
                this._status = "Останавливаюсь... (дождусь текущей игры)";
                this._btn.State = GlowButton.BtnState.Stopping;
                this.Invalidate();
            }
        }

        private void Start()
        {
            this._stopping = false;
            this._running = true;
            this._gamesTotal = 0;
            this._gamesDone = 0;
            Interlocked.Exchange(ref this._unlockedCount, 0);
            this._rows.Clear();
            this._log.BeginUpdate();
            this._log.Items.Clear();
            this._log.EndUpdate();
            this._bar.Target = 0.0;
            this._status = "Загружаю список игр...";
            this._btn.State = GlowButton.BtnState.Running;
            this.Invalidate();

            var worker = new Thread(this.RunUnlockLoop) { IsBackground = true };
            worker.Start();
        }

        private void RunUnlockLoop()
        {
            try
            {
                this.UiLog("=== РАЗБЛОКИРОВКА ВСЕХ ДОСТИЖЕНИЙ ===", RowKind.Header);
                List<uint> apps;
                try
                {
                    apps = this.FetchOwnedApps();
                }
                catch (Exception ex)
                {
                    this.UiLog("Ошибка: " + ex.Message, RowKind.Err);
                    this.Finish(false);
                    return;
                }

                if (apps == null || apps.Count == 0)
                {
                    this.UiLog("Не удалось получить список игр. Steam запущен и выполнен вход?", RowKind.Err);
                    this.Finish(false);
                    return;
                }

                this.UiSetGamesTotal(apps.Count);
                this.UiUpdateBar();

                string exe = this.ExePath;
                int total = apps.Count;
                for (int i = 0; i < total; i++)
                {
                    if (this._stopping)
                    {
                        break;
                    }

                    uint appId = apps[i];
                    int number = i + 1;
                    this.UiSetStatus("Обработка: appid " + appId + "   [" + number + "/" + total + "]");
                    this.UiLog("[game " + number + "/" + total + "] appid " + appId, RowKind.Header);

                    try
                    {
                        this.RunChild(exe, "unlock --appid " + appId);
                    }
                    catch (Exception ex)
                    {
                        this.UiLog("Ошибка запуска: " + ex.Message, RowKind.Err);
                    }

                    this.UiSetGamesDone(number);
                    this.UiUpdateBar();
                }

                if (this._stopping)
                {
                    this.UiLog("Остановлено пользователем.", RowKind.Dim);
                    this.Finish(false);
                }
                else
                {
                    this.UiLog("Готово! Все игры обработаны.", RowKind.Ok);
                    this.Finish(true);
                }
            }
            catch (Exception ex)
            {
                this.UiLog("Непредвиденная ошибка: " + ex.Message, RowKind.Err);
                this.Finish(false);
            }
        }

        private List<uint> FetchOwnedApps()
        {
            var apps = new List<uint>();
            string exe = this.ExePath;
            if (System.IO.File.Exists(exe) == false)
            {
                this.UiLog("Не найден AutoUnlock.exe рядом с программой.", RowKind.Err);
                return null;
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "owned",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = System.IO.Path.GetDirectoryName(exe),
            };

            using (Process process = Process.Start(psi))
            {
                process.BeginErrorReadLine();
                process.ErrorDataReceived += delegate (object s, DataReceivedEventArgs args)
                {
                    if (string.IsNullOrEmpty(args.Data) == false)
                    {
                        this.UiLog(args.Data, RowKind.Err);
                    }
                };

                string line;
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    uint appId;
                    if (uint.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out appId))
                    {
                        apps.Add(appId);
                    }
                    else if (trimmed.StartsWith("Owned games:", StringComparison.Ordinal))
                    {
                        this.UiLog(trimmed, RowKind.Dim);
                    }
                    else if (trimmed.Length > 0)
                    {
                        this.UiLog(trimmed, RowKind.Dim);
                    }
                }

                process.WaitForExit();
                Thread.Sleep(250);
                return apps;
            }
        }

        private void RunChild(string exe, string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = System.IO.Path.GetDirectoryName(exe),
            };

            using (Process process = Process.Start(psi))
            {
                process.BeginErrorReadLine();
                process.ErrorDataReceived += delegate (object s, DataReceivedEventArgs args)
                {
                    if (string.IsNullOrEmpty(args.Data) == false)
                    {
                        this.UiLog(args.Data, RowKind.Err);
                    }
                };

                string line;
                while ((line = process.StandardOutput.ReadLine()) != null)
                {
                    if (line.Length > 0)
                    {
                        this.OnChildLine(line);
                    }
                }

                process.WaitForExit();
                int code = process.ExitCode;
                if (code != 0)
                {
                    this.UiLog("дочерний процесс завершился с кодом " + code, RowKind.Err);
                }
            }
        }

        private void OnChildLine(string line)
        {
            RowKind kind = ClassifyLine(line);
            this.UiLog(line, kind);

            Match unlockMatch = this._unlockRegex.Match(line);
            if (unlockMatch.Success)
            {
                int value;
                if (int.TryParse(unlockMatch.Groups[1].Value, out value) && value > 0)
                {
                    Interlocked.Add(ref this._unlockedCount, value);
                }
            }

            Match gameMatch = this._gameLineRegex.Match(line);
            if (gameMatch.Success)
            {
                this.UiSetStatus("Обработка: appid " + gameMatch.Groups[1].Value + " " + gameMatch.Groups[2].Value.Trim());
            }
        }

        private static RowKind ClassifyLine(string line)
        {
            if (line.IndexOf("StoreStats FAILED", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return RowKind.Err;
            }
            if (Regex.IsMatch(line, @"\berror\b", RegexOptions.IgnoreCase))
            {
                return RowKind.Err;
            }
            if (Regex.IsMatch(line, @"\bfailed\s+[1-9]", RegexOptions.IgnoreCase))
            {
                return RowKind.Warn;
            }
            if (Regex.IsMatch(line, @"\bunlocked\s+\d+", RegexOptions.IgnoreCase))
            {
                return RowKind.Ok;
            }
            if (Regex.IsMatch(line, @"\balready\s+\d+", RegexOptions.IgnoreCase))
            {
                return RowKind.Ok;
            }
            if (line.IndexOf("protected", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return RowKind.Warn;
            }
            if (line.IndexOf("no schema", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("0 achievements", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return RowKind.Dim;
            }
            if (Regex.IsMatch(line, @"^\[\d+/\d+\]\s*\d+"))
            {
                return RowKind.Header;
            }
            if (line.IndexOf("дочерний процесс", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return RowKind.Err;
            }
            return RowKind.Dim;
        }

        private void Finish(bool success)
        {
            this.InvokeUi(delegate
            {
                this._running = false;
                this._stopping = false;
                this._status = success
                    ? "Готово!"
                    : "Остановлено.";
                this._btn.State = GlowButton.BtnState.Idle;
                this.Invalidate();
            });
        }

        private void UiLog(string text, RowKind kind)
        {
            this.InvokeUi(delegate
            {
                var row = new LogRow
                {
                    Text = text,
                    Kind = kind,
                    Added = this._clock.Elapsed.TotalMilliseconds,
                };
                this._rows.Add(row);

                var item = new ListViewItem(text) { Tag = row };
                this._log.BeginUpdate();
                this._log.Items.Add(item);
                this._log.EndUpdate();
                this._log.EnsureVisible(item.Index);
            });
        }

        private void UiSetGamesTotal(int value)
        {
            this.InvokeUi(delegate
            {
                this._gamesTotal = value;
                this.Invalidate();
            });
        }

        private void UiSetGamesDone(int value)
        {
            this.InvokeUi(delegate
            {
                this._gamesDone = value;
                this.Invalidate();
            });
        }

        private void UiUpdateBar()
        {
            this.InvokeUi(delegate
            {
                double target = this._gamesTotal > 0
                    ? (double)this._gamesDone / (double)this._gamesTotal
                    : 0.0;
                this._bar.Target = target;
            });
        }

        private void UiSetStatus(string text)
        {
            this.InvokeUi(delegate
            {
                this._status = text;
                this.Invalidate();
            });
        }

        private void InvokeUi(Action action)
        {
            if (this.IsDisposed)
            {
                return;
            }
            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch
            {
            }
        }

        private void OnLogDrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
        }

        private void OnLogDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
        }

        private void OnLogDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var row = e.Item.Tag as LogRow;
            RowKind kind = row != null ? row.Kind : RowKind.Info;
            Color baseColor = Ui.KindColor(kind);

            double now = this._clock.Elapsed.TotalMilliseconds;
            double age = row != null ? now - row.Added : 999999;
            float alpha = age >= FadeMs ? 1f : (float)(age / FadeMs);

            Color rowBg = (e.ItemIndex % 2 == 0)
                ? Ui.PanelBg
                : Ui.Blend(Ui.PanelBg, Color.FromArgb(255, 255, 255, 255), 0.015f);
            Color fg = Ui.Blend(Ui.PanelBg, baseColor, alpha);

            using (var bgBrush = new SolidBrush(rowBg))
            {
                g.FillRectangle(bgBrush, e.Item.Bounds);
            }

            float cy = e.Item.Bounds.Y + e.Item.Bounds.Height / 2f;
            using (var dotBrush = new SolidBrush(Color.FromArgb((int)(120 * alpha), fg)))
            {
                g.FillEllipse(dotBrush, e.Item.Bounds.X + 10f, cy - 3f, 6f, 6f);
            }

            var textRect = new RectangleF(e.Item.Bounds.X + 24f, e.Item.Bounds.Y, e.Item.Bounds.Width - 30f, e.Item.Bounds.Height);
            using (var textBrush = new SolidBrush(fg))
            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter,
            })
            {
                g.DrawString(e.Item.Text, this._fontLog, textBrush, textRect, sf);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = this.Width;
            int h = this.Height;

            using (var bg = new LinearGradientBrush(
                new Rectangle(0, 0, w, h), Ui.BgTop, Ui.BgBottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, 0, 0, w, h);
            }

            // Soft animated glow behind the button
            float cx = w / 2f;
            float glowY = this._btn.Top + this._btn.Height / 2f;
            float pulse = (float)(Math.Sin(this._phase * 1.6) * 0.5 + 0.5);
            float rad = 230f + pulse * 30f;
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - rad, glowY - rad, rad * 2f, rad * 2f);
                using (var glow = new PathGradientBrush(gp))
                {
                    glow.CenterColor = Color.FromArgb(36, Ui.Accent1);
                    glow.SurroundColors = new[] { Color.FromArgb(0, Ui.Accent1) };
                    g.FillPath(glow, gp);
                }
            }

            // Title
            if (this.Icon != null)
            {
                g.DrawIcon(this.Icon, new Rectangle(28, 22, 40, 40));
            }
            using (var brush = new SolidBrush(Color.FromArgb(236, 240, 252)))
            {
                g.DrawString("AutoUnlock", this._fontTitle, brush, 82f, 24f);
            }
            using (var brush = new SolidBrush(Color.FromArgb(150, 158, 184)))
            {
                g.DrawString("разблокировка достижений Steam", this._fontSub, brush, 84f, 60f);
            }

            // Window buttons
            var minRect = new Rectangle(w - 24 - 68, 20, 34, 30);
            var closeRect = new Rectangle(w - 24 - 34, 20, 34, 30);
            this.DrawWindowButton(g, minRect, this._hoverMin, false, "—", this._fontWin, Color.FromArgb(170, 178, 204));
            this.DrawWindowButton(g, closeRect, this._hoverClose, true, "✕", this._fontWin, Color.FromArgb(170, 178, 204));

            // Status
            using (var brush = new SolidBrush(Color.FromArgb(228, 233, 248)))
            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            })
            {
                g.DrawString(this._status, this._fontStatus, brush, new RectangleF(0, 286, w, 40), sf);
            }

            // Counters
            string counters = string.Format(CultureInfo.InvariantCulture,
                "Игр обработано: {0}/{1}      Достижений открыто: {2}",
                this._gamesDone, this._gamesTotal, this._unlockedCount);
            using (var brush = new SolidBrush(Color.FromArgb(165, 173, 200)))
            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            })
            {
                g.DrawString(counters, this._fontCounter, brush, new RectangleF(0, 324, w, 22), sf);
            }

            // Footer
            using (var brush = new SolidBrush(Color.FromArgb(120, 126, 150)))
            {
                g.DrawString("Steam должен быть запущен и выполнен вход • AutoUnlock.exe должен лежать рядом с программой",
                    this._fontFooter, brush, 28f, h - 28f);
            }

            base.OnPaint(e);
        }

        private void DrawWindowButton(Graphics g, Rectangle rect, bool hover, bool isClose, string symbol, Font font, Color idle)
        {
            using (var path = Ui.RoundRect(rect, 8f))
            {
                if (hover)
                {
                    Color fill = isClose ? Color.FromArgb(220, 232, 72, 72) : Color.FromArgb(60, 255, 255, 255);
                    using (var brush = new SolidBrush(fill))
                    {
                        g.FillPath(brush, path);
                    }
                    using (var pen = new Pen(isClose ? Color.FromArgb(255, 200, 100, 100) : Color.FromArgb(120, 255, 255, 255), 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }

                using (var brush = new SolidBrush(hover ? Color.White : idle))
                using (var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                })
                {
                    g.DrawString(symbol, font, brush, rect, sf);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var minRect = new Rectangle(this.Width - 24 - 68, 20, 34, 30);
            var closeRect = new Rectangle(this.Width - 24 - 34, 20, 34, 30);
            bool newMin = minRect.Contains(e.Location);
            bool newClose = closeRect.Contains(e.Location);
            if (newMin != this._hoverMin || newClose != this._hoverClose)
            {
                this._hoverMin = newMin;
                this._hoverClose = newClose;
                this.Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            var minRect = new Rectangle(this.Width - 24 - 68, 20, 34, 30);
            var closeRect = new Rectangle(this.Width - 24 - 34, 20, 34, 30);
            if (e.Button == MouseButtons.Left)
            {
                if (minRect.Contains(e.Location))
                {
                    this.WindowState = FormWindowState.Minimized;
                    return;
                }
                if (closeRect.Contains(e.Location))
                {
                    this.Close();
                    return;
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < 84)
            {
                var minRect = new Rectangle(this.Width - 24 - 68, 20, 34, 30);
                var closeRect = new Rectangle(this.Width - 24 - 34, 20, 34, 30);
                if (minRect.Contains(e.Location) || closeRect.Contains(e.Location))
                {
                    base.OnMouseDown(e);
                    return;
                }

                Native.ReleaseCapture();
                Native.SendMessage(this.Handle, Native.WmNcLButtonDown, (IntPtr)Native.HtCaption, IntPtr.Zero);            }
            base.OnMouseDown(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyRoundedRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (this.IsHandleCreated)
            {
                ApplyRoundedRegion();
            }
        }

        private void ApplyRoundedRegion()
        {
            IntPtr region = Native.CreateRoundRectRgn(0, 0, this.Width + 1, this.Height + 1, 16, 16);
            Native.SetWindowRgn(this.Handle, region, true);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            this._anim.Stop();
            this._fontTitle.Dispose();
            this._fontSub.Dispose();
            this._fontStatus.Dispose();
            this._fontCounter.Dispose();
            this._fontFooter.Dispose();
            this._fontLog.Dispose();
            this._fontWin.Dispose();
            if (this._rowHeightBmp != null)
            {
                this._rowHeightBmp.Dispose();
                this._rowHeightBmp = null;
            }
            this._logImages.Dispose();
            if (this._iconStream != null)
            {
                this._iconStream.Dispose();
                this._iconStream = null;
            }
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                Native.SetProcessDPIAware();
            }
            catch
            {
            }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e)
            {
                LogCrash(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
            {
                LogCrash(e.ExceptionObject as Exception);
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                LogCrash(ex);
            }
        }

        private static void LogCrash(Exception ex)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(
                    System.Reflection.Assembly.GetExecutingAssembly().Location);
                string path = System.IO.Path.Combine(dir, "gui_crash.log");
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
                    (ex != null ? ex.ToString() : "unknown error");
                System.IO.File.WriteAllText(path, text);
            }
            catch
            {
            }
        }
    }
}

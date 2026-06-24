using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmartTrafficController
{
    // ══════════════════════════════════════════════════════════════════════════
    //  TrafficUI  –  Premium WinForms UI (clean rebuild)
    // ══════════════════════════════════════════════════════════════════════════
    public class TrafficUI : Form
    {
        // ── Palette ──────────────────────────────────────────────────────────
        static readonly Color C_Bg       = Color.FromArgb(15,  16,  22);
        static readonly Color C_Card     = Color.FromArgb(24,  25,  36);
        static readonly Color C_CardBrd  = Color.FromArgb(44,  46,  64);
        static readonly Color C_Header   = Color.FromArgb(18,  19,  28);
        static readonly Color C_LogBg    = Color.FromArgb(11,  11,  17);
        static readonly Color C_Text     = Color.FromArgb(235, 237, 245);
        static readonly Color C_Muted    = Color.FromArgb(120, 125, 155);
        static readonly Color C_Blue     = Color.FromArgb(59,  130, 246);
        static readonly Color C_Green    = Color.FromArgb(34,  197, 94);
        static readonly Color C_Amber    = Color.FromArgb(245, 158, 11);
        static readonly Color C_Red      = Color.FromArgb(239, 68,  68);

        // ── State badge map ───────────────────────────────────────────────────
        static readonly Dictionary<string, (Color bg, Color fg, string text)> S_Theme = new()
        {
            ["GREEN"]     = (Color.FromArgb(28, 34,  197, 94),  Color.FromArgb(74,  222, 128), "● GREEN"),
            ["YELLOW"]    = (Color.FromArgb(28, 245, 158, 11),  Color.FromArgb(253, 224, 71),  "● YELLOW"),
            ["RED"]       = (Color.FromArgb(28, 239, 68,  68),  Color.FromArgb(252, 165, 165), "● RED"),
            ["EMERGENCY"] = (Color.FromArgb(28, 59,  130, 246), Color.FromArgb(147, 197, 253), "🚨 EMERGENCY"),
            ["PAUSED"]    = (Color.FromArgb(28, 100, 116, 139), Color.FromArgb(203, 213, 225), "⏸ PAUSED"),
            ["STOPPED"]   = (Color.FromArgb(28, 71,  85,  105), Color.FromArgb(148, 163, 184), "■ STOPPED"),
        };

        // ── Per-road state ────────────────────────────────────────────────────
        readonly Dictionary<string, TrafficSignal>       _signals  = new();
        readonly Dictionary<string, TrafficLightPainter> _painters = new();
        readonly Dictionary<string, Label>               _badges   = new();
        readonly Dictionary<string, Label>               _timers   = new();
        readonly Dictionary<string, DateTime>            _since    = new();

        FlowLayoutPanel _flow  = null!;
        RichTextBox     _log   = null!;
        Label           _dot   = null!;
        System.Windows.Forms.Timer _anim  = null!;
        System.Windows.Forms.Timer _clock = null!;
        int _tick;
        int _roadCount;

        // ═════════════════════════════════════════════════════════════════════
        public TrafficUI()
        {
            SuspendLayout();
            Text           = "Smart Traffic Controller";
            BackColor      = C_Bg;
            ForeColor      = C_Text;
            Size           = new Size(1180, 820);
            MinimumSize    = new Size(900, 650);
            StartPosition  = FormStartPosition.CenterScreen;
            Font           = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            _roadCount = ShowSetup();
            Build();
            Populate();
            ResumeLayout(true);

            _anim  = new System.Windows.Forms.Timer { Interval = 50 };
            _clock = new System.Windows.Forms.Timer { Interval = 1000 };
            _anim.Tick  += OnAnimTick;
            _clock.Tick += OnClockTick;
            _anim.Start();
            _clock.Start();
        }

        int ShowSetup()
        {
            using var dlg = new SetupDialog();
            if (dlg.ShowDialog() == DialogResult.OK) return dlg.RoadCount;
            Application.Exit(); return 0;
        }

        // ── Build layout ──────────────────────────────────────────────────────
        void Build()
        {
            // ─ Card area (DockStyle.Fill) ─────────────────────────────────────
            // MUST be added to Controls FIRST so docking is computed correctly.
            _flow = new FlowLayoutPanel
            {
                Dock          = DockStyle.Fill,
                AutoScroll    = true,
                BackColor     = C_Bg,
                Padding       = new Padding(20),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents  = true,
            };
            Controls.Add(_flow);    // ← added FIRST (lowest Z-order → Fill gets correct space)

            // ─ Log panel (DockStyle.Bottom) ───────────────────────────────────
            var logPanel = new DoublePanel
            {
                Dock      = DockStyle.Bottom,
                Height    = 158,
                BackColor = C_LogBg,
            };
            var logHdr = new Label
            {
                Dock      = DockStyle.Top,
                Height    = 24,
                Text      = "   📋  LIVE SYSTEM LOG",
                Font      = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(75, 80, 110),
                TextAlign = ContentAlignment.MiddleLeft,
            };
            _log = new RichTextBox
            {
                Dock        = DockStyle.Fill,
                BackColor   = C_LogBg,
                ForeColor   = Color.FromArgb(140, 145, 175),
                Font        = new Font("Consolas", 8.5f),
                ReadOnly    = true,
                BorderStyle = BorderStyle.None,
                ScrollBars  = RichTextBoxScrollBars.Vertical,
            };
            logPanel.Controls.Add(_log);
            logPanel.Controls.Add(logHdr);
            logPanel.Paint += (s, e) =>
            {
                using var p = new Pen(Color.FromArgb(36, 38, 54));
                e.Graphics.DrawLine(p, 0, 0, logPanel.Width, 0);
            };
            Controls.Add(logPanel);   // ← added SECOND

            // ─ Header (DockStyle.Top) ─────────────────────────────────────────
            // Added LAST so it has the highest Z-order → docks to Top first.
            var header = new DoublePanel
            {
                Dock      = DockStyle.Top,
                Height    = 68,
                BackColor = C_Header,
            };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                // Bottom accent gradient
                using var br = new LinearGradientBrush(
                    new Rectangle(0, header.Height - 3, header.Width, 3),
                    C_Blue, Color.FromArgb(139, 92, 246), LinearGradientMode.Horizontal);
                g.FillRectangle(br, 0, header.Height - 3, header.Width, 3);
            };

            _dot = new Label
            {
                Text     = "●",
                Font     = new Font("Segoe UI", 11f),
                ForeColor = C_Green,
                AutoSize = true,
                Location = new Point(20, 20),
            };
            var titleLbl = new Label
            {
                Text      = "SMART TRAFFIC CONTROLLER",
                Font      = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = C_Text,
                AutoSize  = true,
                Location  = new Point(42, 14),
            };
            var subLbl = new Label
            {
                Text      = $"Active Roads: {_roadCount}  ·  Real-time simulation",
                Font      = new Font("Segoe UI", 8f),
                ForeColor = C_Muted,
                AutoSize  = true,
                Location  = new Point(44, 40),
            };

            var btnPauseAll   = HeaderBtn("⏸  Pause All",   C_Amber, PauseAll);
            var btnResumeAll  = HeaderBtn("▶  Resume All",  C_Green, ResumeAll);

            header.Controls.AddRange(new Control[] { _dot, titleLbl, subLbl, btnPauseAll, btnResumeAll });
            header.Resize += (_, __) =>
            {
                btnResumeAll.Location = new Point(header.Width - 128, 19);
                btnPauseAll.Location  = new Point(header.Width - 248, 19);
            };
            btnResumeAll.Location = new Point(Size.Width - 128, 19);
            btnPauseAll.Location  = new Point(Size.Width - 248, 19);

            Controls.Add(header);   // ← added LAST (highest Z-order → processed first by layout engine)
        }

        // ── Road cards ────────────────────────────────────────────────────────
        void Populate()
        {
            for (int i = 1; i <= _roadCount; i++)
            {
                var name = $"Road {i}";
                AddCard(name);
                var sig = new TrafficSignal(name, UpdateSignal);
                _signals[name] = sig;
                _since[name]   = DateTime.Now;
                sig.Start();
            }
        }

        void AddCard(string road)
        {
            // Card dimensions chosen so ALL content is comfortably visible
            const int CW = 355, CH = 235;

            var card = new DoublePanel
            {
                Size      = new Size(CW, CH),
                BackColor = C_Card,
                Margin    = new Padding(10),
                Tag       = road,
            };
            card.Paint += (s, e) => PaintCard(e.Graphics, (Panel)s!, road);

            // ── Traffic light (left column) ───────────────────────────────────
            var light = new TrafficLightPainter
            {
                Location  = new Point(16, 16),
                Size      = new Size(52, CH - 32),
                BackColor = C_Card,
                State     = "RED",
            };
            _painters[road] = light;
            card.Controls.Add(light);

            // ── Info panel (right column) ─────────────────────────────────────
            var info = new Panel
            {
                Location  = new Point(80, 0),
                Size      = new Size(CW - 88, CH),
                BackColor = Color.Transparent,
            };

            // Road name
            var nameLabel = new Label
            {
                Text      = road.ToUpper(),
                Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = C_Text,
                AutoSize  = false,
                Size      = new Size(info.Width - 4, 30),
                Location  = new Point(0, 18),
                TextAlign = ContentAlignment.MiddleLeft,
            };
            info.Controls.Add(nameLabel);

            // State badge
            var badge = new Label
            {
                Text      = "● RED",
                Font      = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(252, 165, 165),
                BackColor = Color.FromArgb(28, 239, 68, 68),
                AutoSize  = false,
                Size      = new Size(info.Width - 4, 26),
                Location  = new Point(0, 54),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding   = new Padding(8, 0, 0, 0),
            };
            badge.Paint += (s, e) =>
            {
                var lbl = (Label)s!;
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var br   = new SolidBrush(lbl.BackColor);
                using var path = RRect(new Rectangle(0, 0, lbl.Width - 1, lbl.Height - 1), 6);
                g.FillPath(br, path);
                TextRenderer.DrawText(g, lbl.Text, lbl.Font, lbl.ClientRectangle, lbl.ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            };
            _badges[road] = badge;
            info.Controls.Add(badge);

            // Timer label
            var timerLbl = new Label
            {
                Text      = "0s in state",
                Font      = new Font("Segoe UI", 8f),
                ForeColor = C_Muted,
                AutoSize  = false,
                Size      = new Size(info.Width - 4, 18),
                Location  = new Point(2, 86),
                TextAlign = ContentAlignment.MiddleLeft,
            };
            _timers[road] = timerLbl;
            info.Controls.Add(timerLbl);

            // Separator
            var sep = new Panel
            {
                Location  = new Point(0, 112),
                Size      = new Size(info.Width - 4, 1),
                BackColor = Color.FromArgb(38, 40, 56),
            };
            info.Controls.Add(sep);

            // Pause + Resume (side by side)
            int btnW = (info.Width - 8) / 2;
            var btnPause   = CardBtn("⏸  Pause",   C_Blue,  () => PauseRoad(road));
            var btnResume  = CardBtn("▶  Resume",  C_Green, () => ResumeRoad(road));
            btnPause.Size  = btnResume.Size = new Size(btnW - 4, 32);
            btnPause.Location  = new Point(0, 120);
            btnResume.Location = new Point(btnW, 120);
            info.Controls.Add(btnPause);
            info.Controls.Add(btnResume);

            // Emergency (full width, solid red)
            var btnEmergency = new Button
            {
                Text      = "🚨  Emergency Override",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(185, 28, 28),
                ForeColor = Color.FromArgb(254, 202, 202),
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Size      = new Size(info.Width - 4, 34),
                Location  = new Point(0, 160),
                Cursor    = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            btnEmergency.FlatAppearance.BorderSize         = 0;
            btnEmergency.FlatAppearance.MouseOverBackColor = Color.FromArgb(220, 38, 38);
            btnEmergency.Click += (_, __) => TriggerEmergency(road);
            info.Controls.Add(btnEmergency);

            card.Controls.Add(info);
            _flow.Controls.Add(card);
        }

        void PaintCard(Graphics g, Panel card, string road)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1, 1, card.Width - 2, card.Height - 2);
            using var path = RRect(rect, 12);
            using var bg   = new SolidBrush(C_Card);
            g.FillPath(bg, path);

            bool emergency = _signals.TryGetValue(road, out var sig) && sig.CurrentState == "EMERGENCY";
            var  borderCol = emergency ? C_Blue : C_CardBrd;
            using var pen  = new Pen(borderCol, emergency ? 2f : 1.2f);
            g.DrawPath(pen, path);
        }

        // ── Timers ───────────────────────────────────────────────────────────

        void OnAnimTick(object? s, EventArgs e)
        {
            _tick++;
            foreach (var p in _painters.Values) { p.AnimTick = _tick; p.Invalidate(); }
            double pulse = Math.Sin(_tick * 0.15) * 0.5 + 0.5;
            _dot.ForeColor = Color.FromArgb((int)(140 + 115 * pulse), 34, 197, 94);
        }

        void OnClockTick(object? s, EventArgs e)
        {
            foreach (var kv in _timers)
                if (_since.TryGetValue(kv.Key, out var t))
                    kv.Value.Text = $"{(int)(DateTime.Now - t).TotalSeconds}s in state";
        }

        // ── Signal actions ───────────────────────────────────────────────────

        void PauseRoad(string road)
        {
            _signals[road].PauseSignal();
            UpdateSignal(road, "PAUSED");
            Log($"⏸  {road} → PAUSED", C_Amber);
        }

        void ResumeRoad(string road)
        {
            _signals[road].ResumeSignal();
            Log($"▶  {road} → RESUMED", C_Green);
        }

        void PauseAll()
        {
            foreach (var kv in _signals) { kv.Value.PauseSignal(); UpdateSignal(kv.Key, "PAUSED"); }
            Log("⏸  All roads paused", C_Amber);
        }

        void ResumeAll()
        {
            foreach (var kv in _signals) kv.Value.ResumeSignal();
            Log("▶  All roads resumed", C_Green);
        }

        void TriggerEmergency(string road)
        {
            foreach (var kv in _signals)
                if (kv.Key != road) { kv.Value.PauseSignal(); UpdateSignal(kv.Key, "RED"); }
            new EmergencyVehicle(_signals[road]).Dispatch();
            Log($"🚨 EMERGENCY on {road} — all others paused", C_Red);
        }

        // ── UI update (thread-safe) ──────────────────────────────────────────

        public void UpdateSignal(string road, string state)
        {
            if (InvokeRequired) { Invoke(() => UpdateSignal(road, state)); return; }

            _since[road] = DateTime.Now;

            if (_painters.TryGetValue(road, out var p)) { p.State = state; p.Invalidate(); }

            if (_badges.TryGetValue(road, out var badge))
            {
                (Color bg, Color fg, string text) = S_Theme.TryGetValue(state, out var t)
                    ? t : (Color.FromArgb(28, 71, 85, 105), Color.FromArgb(148, 163, 184), $"● {state}");
                badge.BackColor = bg; badge.ForeColor = fg; badge.Text = text;
                badge.Invalidate();
            }

            Color lc = state switch
            {
                "GREEN"     => Color.FromArgb(74,  222, 128),
                "YELLOW"    => Color.FromArgb(253, 224, 71),
                "RED"       => Color.FromArgb(252, 165, 165),
                "EMERGENCY" => Color.FromArgb(147, 197, 253),
                "PAUSED"    => Color.FromArgb(203, 213, 225),
                _           => Color.FromArgb(148, 163, 184),
            };
            Log($"[{DateTime.Now:HH:mm:ss}]  {road,-12} → {state}", lc);
        }

        void Log(string msg, Color col)
        {
            if (_log.InvokeRequired) { _log.Invoke(() => Log(msg, col)); return; }
            _log.SelectionStart  = _log.TextLength;
            _log.SelectionLength = 0;
            _log.SelectionColor  = col;
            _log.AppendText(msg + "\n");
            _log.ScrollToCaret();
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        Button HeaderBtn(string text, Color accent, Action act)
        {
            var b = new Button
            {
                Text      = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(28, 30, 44),
                ForeColor = accent,
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Size      = new Size(112, 30),
                Cursor    = Cursors.Hand,
            };
            b.FlatAppearance.BorderSize  = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(44, 46, 64);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(36, 38, 58);
            b.Click += (_, __) => act();
            return b;
        }

        Button CardBtn(string text, Color accent, Action act)
        {
            var b = new Button
            {
                Text      = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(28, 30, 44),
                ForeColor = Color.FromArgb(200, 205, 225),
                Font      = new Font("Segoe UI", 8f, FontStyle.Bold),
                Cursor    = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            b.FlatAppearance.BorderSize  = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(44, 46, 64);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(36, 38, 58);
            b.MouseEnter += (_, __) => { b.ForeColor = accent; b.FlatAppearance.BorderColor = accent; };
            b.MouseLeave += (_, __) => { b.ForeColor = Color.FromArgb(200, 205, 225); b.FlatAppearance.BorderColor = Color.FromArgb(44, 46, 64); };
            b.Click += (_, __) => act();
            return b;
        }

        static GraphicsPath RRect(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _anim?.Stop(); _clock?.Stop();
            foreach (var s in _signals.Values) s.Stop();
            base.OnFormClosing(e);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  TrafficLightPainter
    // ══════════════════════════════════════════════════════════════════════════
    public class TrafficLightPainter : Control
    {
        public string State    { get; set; } = "RED";
        public int    AnimTick { get; set; }

        static readonly Color OFF = Color.FromArgb(42, 44, 60);

        public TrafficLightPainter()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint  |
                     ControlStyles.UserPaint, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode     = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            // Housing — full pill-shaped capsule
            var house = new Rectangle(2, 2, Width - 4, Height - 4);
            using var hp  = RRect(house, Width / 2);
            using var hbr = new SolidBrush(Color.FromArgb(28, 30, 44));
            g.FillPath(hbr, hp);
            using var hpen = new Pen(Color.FromArgb(44, 46, 64), 1.4f);
            g.DrawPath(hpen, hp);

            int cx = Width / 2;
            int d  = (int)(Width * 0.52f);  // bulb diameter relative to housing width

            // Evenly spaced: 25%, 50%, 75% of Height
            int yR = Height / 4;
            int yY = Height / 2;
            int yG = Height * 3 / 4;

            bool isRed   = State is "RED" or "PAUSED" or "STOPPED";
            bool isYellow= State is "YELLOW";
            bool isGreen = State is "GREEN" or "EMERGENCY";

            Color cR = isRed    ? Color.FromArgb(239, 68,  68)  : OFF;
            Color cY = isYellow ? Color.FromArgb(250, 204, 21)  : OFF;
            Color cG = isGreen  ? GreenColor(State, AnimTick)   : OFF;

            DrawBulb(g, cx, yR, d, cR, isRed);
            DrawBulb(g, cx, yY, d, cY, isYellow);
            DrawBulb(g, cx, yG, d, cG, isGreen);
        }

        static Color GreenColor(string state, int tick) =>
            state == "EMERGENCY"
                ? Blend(Color.FromArgb(59, 130, 246), Color.FromArgb(96, 165, 250),
                        (float)(Math.Sin(tick * 0.25) * 0.5 + 0.5))
                : Color.FromArgb(34, 197, 94);

        static void DrawBulb(Graphics g, int cx, int cy, int d, Color col, bool lit)
        {
            // Glow ring
            if (lit)
            {
                using var gp = new GraphicsPath();
                gp.AddEllipse(cx - d, cy - d, d * 2, d * 2);
                using var pgb = new PathGradientBrush(gp)
                {
                    CenterColor    = Color.FromArgb(110, col),
                    SurroundColors = new[] { Color.Transparent },
                };
                g.FillEllipse(pgb, cx - d, cy - d, d * 2, d * 2);
            }

            // Main bulb
            var rc = new Rectangle(cx - d / 2, cy - d / 2, d, d);
            using var br = new SolidBrush(col);
            g.FillEllipse(br, rc);

            // Specular highlight
            if (lit)
            {
                int hs = d / 4;
                using var shineBr = new SolidBrush(Color.FromArgb(100, 255, 255, 255));
                g.FillEllipse(shineBr, cx - d / 2 + 3, cy - d / 2 + 3, hs, hs);
            }

            // Subtle ring
            using var rp = new Pen(Color.FromArgb(18, 18, 30), 1f);
            g.DrawEllipse(rp, rc);
        }

        static Color Blend(Color a, Color b, float t) =>
            Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));

        static GraphicsPath RRect(Rectangle r, int rad)
        {
            rad = Math.Min(rad, Math.Min(r.Width / 2, r.Height / 2));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            p.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  Double-buffered panel
    // ══════════════════════════════════════════════════════════════════════════
    public class DoublePanel : Panel
    {
        public DoublePanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint  |
                     ControlStyles.UserPaint, true);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  SetupDialog
    // ══════════════════════════════════════════════════════════════════════════
    public class SetupDialog : Form
    {
        public int RoadCount { get; private set; } = 3;
        NumericUpDown _spin = null!;

        static readonly Color Bg  = Color.FromArgb(15,  16,  22);
        static readonly Color Cd  = Color.FromArgb(24,  25,  36);
        static readonly Color Txt = Color.FromArgb(235, 237, 245);
        static readonly Color Sub = Color.FromArgb(120, 125, 155);
        static readonly Color Acc = Color.FromArgb(59,  130, 246);

        public SetupDialog()
        {
            Text = "Setup"; Size = new Size(460, 340);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg; ForeColor = Txt;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            var top = new Panel { Dock = DockStyle.Top, Height = 95, BackColor = Cd };
            top.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var br = new LinearGradientBrush(new Rectangle(0, 92, top.Width, 3), Acc, Color.FromArgb(139, 92, 246), LinearGradientMode.Horizontal);
                g.FillRectangle(br, 0, 92, top.Width, 3);
                using var ef = new Font("Segoe UI Emoji", 30f);
                g.DrawString("🚦", ef, Brushes.White, 16f, 18f);
            };
            top.Controls.Add(Lbl("SMART TRAFFIC CONTROLLER", new Font("Segoe UI", 13f, FontStyle.Bold), Txt, new Point(88, 20), new Size(340, 30)));
            top.Controls.Add(Lbl("Real-time multi-road signal simulation", new Font("Segoe UI", 8.5f), Sub, new Point(90, 55), new Size(340, 22)));
            Controls.Add(top);

            Controls.Add(Lbl("Number of roads:", new Font("Segoe UI", 10f), Txt, new Point(28, 118), new Size(260, 28)));
            _spin = new NumericUpDown
            {
                Minimum = 1, Maximum = 9, Value = 3,
                Location = new Point(306, 118), Size = new Size(96, 28),
                BackColor = Cd, ForeColor = Txt,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center,
                BorderStyle = BorderStyle.FixedSingle,
            };
            Controls.Add(_spin);
            Controls.Add(Lbl("1 – 9 roads · auto-wrapping scrollable layout", new Font("Segoe UI", 8.5f), Sub, new Point(28, 152), new Size(380, 22)));

            string[] chips = { "🟢 Signal cycling", "⏸ Pause / Resume", "🚨 Emergency override", "📋 Live event log" };
            for (int i = 0; i < chips.Length; i++)
            {
                var chip = new Label
                {
                    Text = chips[i], Font = new Font("Segoe UI", 8f),
                    ForeColor = Color.FromArgb(160, 165, 195), BackColor = Color.FromArgb(22, 24, 36),
                    AutoSize = false, Size = new Size(190, 22),
                    Location = new Point(28 + (i % 2) * 205, 182 + (i / 2) * 27),
                    TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0),
                };
                Controls.Add(chip);
            }

            var go = new Button
            {
                Text = "▶   START SIMULATION", FlatStyle = FlatStyle.Flat,
                BackColor = Acc, ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Size = new Size(196, 40), Location = new Point(133, 270), Cursor = Cursors.Hand,
            };
            go.FlatAppearance.BorderSize = 0;
            go.FlatAppearance.MouseOverBackColor = Color.FromArgb(37, 99, 235);
            go.Click += (_, __) => { RoadCount = (int)_spin.Value; DialogResult = DialogResult.OK; Close(); };
            Controls.Add(go);
        }

        static Label Lbl(string text, Font font, Color fg, Point loc, Size sz) =>
            new Label { Text = text, Font = font, ForeColor = fg, AutoSize = false, Location = loc, Size = sz, TextAlign = ContentAlignment.MiddleLeft };
    }
}

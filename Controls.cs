using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace DiskTidy
{
    public static class Theme
    {
        public static Color Bg = Color.FromArgb(245, 245, 247), Side = Color.FromArgb(236, 236, 240), Card = Color.White, Line = Color.FromArgb(227, 227, 232);
        public static Color Text = Color.FromArgb(29, 29, 31), Sub = Color.FromArgb(110, 110, 115);
        public static Color Blue = Color.FromArgb(0, 122, 255), Green = Color.FromArgb(52, 199, 89), Orange = Color.FromArgb(255, 149, 0), Red = Color.FromArgb(255, 59, 48), Purple = Color.FromArgb(175, 82, 222), Gray = Color.FromArgb(142, 142, 147);
        public static string Face = "Segoe UI";
        public static bool Dark;
        public static Color Row = Color.White, RowSel = Color.FromArgb(246, 246, 249), RowChk = Color.FromArgb(235, 243, 255), Hair = Color.FromArgb(238, 238, 242), Hov = Color.FromArgb(235, 235, 240), Dis = Color.FromArgb(209, 209, 214), Track = Color.FromArgb(222, 222, 228), SideSel = Color.FromArgb(214, 214, 222), SideHov = Color.FromArgb(226, 226, 232);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string a, string b);
        public static void TitleBar(IntPtr h) { if (!Dark) return; int one = 1; try { DwmSetWindowAttribute(h, 20, ref one, 4); DwmSetWindowAttribute(h, 19, ref one, 4); } catch { } }
        public static void DarkScroll(IntPtr h) { if (Dark) try { SetWindowTheme(h, "DarkMode_Explorer", null); } catch { } }
        public static void Init()
        {
            try { var v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1); Dark = (v is int && (int)v == 0); } catch { }
            if (!Dark) return;
            Bg = Color.FromArgb(28, 28, 30); Side = Color.FromArgb(38, 38, 41); Card = Color.FromArgb(44, 44, 47); Line = Color.FromArgb(68, 68, 72);
            Text = Color.FromArgb(245, 245, 247); Sub = Color.FromArgb(152, 152, 160);
            Blue = Color.FromArgb(10, 132, 255); Green = Color.FromArgb(48, 209, 88); Orange = Color.FromArgb(255, 159, 10); Red = Color.FromArgb(255, 69, 58); Purple = Color.FromArgb(191, 90, 242); Gray = Color.FromArgb(152, 152, 157);
            Row = Color.FromArgb(30, 30, 33); RowSel = Color.FromArgb(40, 40, 44); RowChk = Color.FromArgb(24, 44, 72); Hair = Color.FromArgb(50, 50, 54); Hov = Color.FromArgb(62, 62, 67); Dis = Color.FromArgb(70, 70, 75); Track = Color.FromArgb(62, 62, 67); SideSel = Color.FromArgb(62, 62, 68); SideHov = Color.FromArgb(50, 50, 55);
        }
        public static Font F(float size, bool bold) { return new Font(Face, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
        public static GraphicsPath RR(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        public static Color For(Cls c)
        {
            switch (c) { case Cls.Safe: return Green; case Cls.Review: return Orange; case Cls.Data: return Red; case Cls.App: return Purple; default: return Gray; }
        }
    }

    public class Base : Control
    {
        public Base()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Theme.F(9.5f, false);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Bg); }
        protected void Smooth(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; }
    }

    public class RoundButton : Base
    {
        public Color Fill = Theme.Blue; public bool Outline; bool hover, down;
        public RoundButton() { Cursor = Cursors.Hand; Font = Theme.F(10f, true); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            Color f = Fill; if (!Enabled) f = Theme.Dis; else if (down) f = ControlPaint.Dark(Fill, 0.1f); else if (hover) f = ControlPaint.Light(Fill, 0.15f);
            using (var p = Theme.RR(r, Height / 2.6f))
            {
                if (Outline) { using (var b = new SolidBrush(hover ? Theme.Hov : Theme.Card)) g.FillPath(b, p); using (var pen = new Pen(Theme.Line)) g.DrawPath(pen, p); }
                else using (var b = new SolidBrush(f)) g.FillPath(b, p);
            }
            var tf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var b = new SolidBrush(Outline ? (Enabled ? Theme.Text : Theme.Gray) : Color.White)) g.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height), tf);
        }
    }

    public class SideItem : Base
    {
        public string Title = "", Badge = ""; public Color Dot = Theme.Gray; public bool Selected; bool hover;
        public SideItem() { Cursor = Cursors.Hand; Height = 36; Font = Theme.F(10f, false); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Smooth(g);
            var r = new RectangleF(6, 2, Width - 12, Height - 4);
            if (Selected || hover) using (var p = Theme.RR(r, 7)) using (var b = new SolidBrush(Selected ? Theme.SideSel : Theme.SideHov)) g.FillPath(b, p);
            using (var b = new SolidBrush(Dot)) g.FillEllipse(b, 18, Height / 2 - 5, 10, 10);
            var tf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(Title, Selected ? Theme.F(10f, true) : Font, b, new RectangleF(38, 0, Width - 100, Height), tf);
            var rf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            using (var b = new SolidBrush(Theme.Sub)) g.DrawString(Badge, Theme.F(8.5f, false), b, new RectangleF(Width - 80, 0, 68, Height), rf);
        }
    }

    public class DiskBar : Base
    {
        public long Total, Free, Clean;
        public DiskBar() { Height = 54; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Smooth(g);
            long used = Math.Max(0, Total - Free);
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(Total == 0 ? "" : Fmt.Size(used) + " used of " + Fmt.Size(Total), Theme.F(10f, true), b, 0, 0);
            var rf = new StringFormat { Alignment = StringAlignment.Far };
            using (var b = new SolidBrush(Theme.Sub)) g.DrawString(Total == 0 ? "" : Fmt.Size(Free) + " free", Theme.F(10f, false), b, new RectangleF(0, 0, Width, 20), rf);
            var bar = new RectangleF(0, 28, Width - 1, 14);
            using (var p = Theme.RR(bar, 7)) { using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p); g.SetClip(p); }
            if (Total > 0)
            {
                float w = bar.Width; float uw = w * used / Total; float cw = Math.Min(uw, w * Clean / Total);
                using (var b = new SolidBrush(Theme.Blue)) g.FillRectangle(b, 0, 28, uw - cw, 14);
                using (var b = new SolidBrush(Theme.Green)) g.FillRectangle(b, uw - cw, 28, cw, 14);
            }
            g.ResetClip();
        }
    }

    public class CatCard : Base
    {
        public string Title = "", Value = "", Caption = ""; public Color Accent = Theme.Blue; bool hover;
        public CatCard() { Cursor = Cursors.Hand; BackColor = Theme.Bg; Height = 120; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            using (var p = Theme.RR(r, 12)) { using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p); using (var pen = new Pen(hover ? Accent : Theme.Line, hover ? 1.5f : 1f)) g.DrawPath(pen, p); }
            using (var b = new SolidBrush(Accent)) g.FillEllipse(b, 16, 18, 12, 12);
            using (var b = new SolidBrush(Theme.Text)) { g.DrawString(Title, Theme.F(10.5f, true), b, 36, 13); g.DrawString(Value, Theme.F(20f, true), b, 14, 38); }
            using (var b = new SolidBrush(Theme.Sub)) g.DrawString(Caption, Theme.F(8.5f, false), b, new RectangleF(16, 80, Width - 28, 36));
        }
    }

    public class Stripe : Base
    {
        int pos; Timer t = new Timer();
        public Stripe() { Height = 8; t.Interval = 25; t.Tick += (s, e) => { pos = (pos + 7) % (Math.Max(Width, 1) + 160); Invalidate(); }; }
        public void Run(bool on) { if (on) t.Start(); else t.Stop(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Smooth(g);
            var bar = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var p = Theme.RR(bar, 4)) { using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p); g.SetClip(p); }
            using (var b = new SolidBrush(Theme.Blue)) g.FillRectangle(b, pos - 160, 0, 160, Height);
            g.ResetClip();
        }
    }

    public class FastList : ListView
    {
        public FastList() { DoubleBuffered = true; }
    }
}

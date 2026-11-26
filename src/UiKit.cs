using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CrosshairFree
{
    /// <summary>Tema: dark mode monocromatico (preto, cinzas e branco).</summary>
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(11, 11, 13);
        public static readonly Color Surface = Color.FromArgb(18, 18, 21);
        public static readonly Color Surface2 = Color.FromArgb(28, 28, 32);
        public static readonly Color Hover = Color.FromArgb(38, 38, 43);
        public static readonly Color Border = Color.FromArgb(44, 44, 50);
        public static readonly Color BorderHi = Color.FromArgb(82, 82, 90);
        public static readonly Color Text = Color.FromArgb(242, 242, 244);
        public static readonly Color Muted = Color.FromArgb(140, 140, 148);
        public static readonly Color Faint = Color.FromArgb(78, 78, 86);

        public static float K = 1f;
        public static Font Body, Small, Strong, Title, Section, Big;

        public static int P(float v) { return (int)Math.Round(v * K); }

        public static void Init(float dpi)
        {
            K = dpi / 96f;
            Body = new Font("Segoe UI", 9f);
            Small = new Font("Segoe UI", 8f);
            Strong = new Font("Segoe UI Semibold", 9f);
            Big = new Font("Segoe UI Semibold", 11f);
            Title = new Font("Segoe UI Semibold", 13f);
            Section = new Font("Segoe UI Semibold", 7.5f);
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float rad)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Color c, RectangleF r, float rad, float w = 1f)
        {
            using (var p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr h, string app, string idList);

        /// <summary>Barra de titulo escura (Windows 10 20H1+ / 11).</summary>
        public static void DarkTitle(IntPtr h)
        {
            try { int one = 1; if (DwmSetWindowAttribute(h, 20, ref one, 4) != 0) DwmSetWindowAttribute(h, 19, ref one, 4); } catch { }
        }

        /// <summary>Barras de rolagem escuras.</summary>
        public static void DarkScroll(Control c) { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }
        public static void DarkCombo(Control c) { try { SetWindowTheme(c.Handle, "DarkMode_CFD", null); } catch { } }
    }

    // ===================================================================== base

    internal abstract class DarkControl : Control
    {
        protected bool hover, pressed;

        protected DarkControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                   | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            BackColor = Theme.Surface; ForeColor = Theme.Text; Font = Theme.Body;
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null) BackColor = Parent.BackColor;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected Graphics Prep(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return g;
        }

        protected static void Txt(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c, flags | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }

    // ===================================================================== textos

    internal sealed class SectionHeader : DarkControl
    {
        public SectionHeader() { Height = Theme.P(34); SetStyle(ControlStyles.Selectable, false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            Txt(g, (Text ?? "").ToUpperInvariant(), Theme.Section, Theme.Muted,
                new Rectangle(0, 0, Width, Height - Theme.P(6)), TextFormatFlags.Left | TextFormatFlags.Bottom);
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    internal sealed class Brand : DarkControl
    {
        public string Subtitle = "";
        public bool ShowIcon = true;
        public Brand() { Height = Theme.P(64); SetStyle(ControlStyles.Selectable, false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            int s = ShowIcon ? Theme.P(30) : 0, y0 = (Height - Theme.P(30)) / 2;
            if (ShowIcon) DrawIcon(g, s, y0);
            int tx = ShowIcon ? s + Theme.P(12) : 0;
            Txt(g, Text, Theme.Title, Theme.Text, new Rectangle(tx, y0 - Theme.P(4), Width - tx, Theme.P(22)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Txt(g, Subtitle, Theme.Small, Theme.Muted, new Rectangle(tx, y0 + Theme.P(18), Width - tx, Theme.P(16)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        private static void DrawIcon(Graphics g, int s, int y0)
        {
            var box = new RectangleF(0.5f, y0 + 0.5f, s - 1, s - 1);
            Theme.FillRound(g, Theme.Text, box, Theme.P(7));
            // icone: mira preta dentro do quadrado branco
            float cx = box.X + box.Width / 2f, cy = box.Y + box.Height / 2f, a = Theme.P(8), gp = Theme.P(3), th = Math.Max(2f, Theme.K * 2f);
            using (var pen = new Pen(Theme.Bg, th))
            {
                g.DrawLine(pen, cx - a, cy, cx - gp, cy); g.DrawLine(pen, cx + gp, cy, cx + a, cy);
                g.DrawLine(pen, cx, cy - a, cx, cy - gp); g.DrawLine(pen, cx, cy + gp, cx, cy + a);
            }
        }
    }

    // ===================================================================== slider

    internal sealed class SliderRow : DarkControl
    {
        public string Label = "", Suffix = "";
        private int min, max = 100, val;
        private bool drag;
        public event EventHandler ValueChanged;

        public SliderRow()
        {
            Height = Theme.P(50);
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
        }

        public int Minimum { get { return min; } set { min = value; if (max < min) max = min; val = Clamp(val); Invalidate(); } }
        public int Maximum { get { return max; } set { max = value; if (min > max) min = max; val = Clamp(val); Invalidate(); } }

        public int Value
        {
            get { return val; }
            set
            {
                int v = Clamp(value);
                if (v == val) return;
                val = v; Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetSilently(int v) { val = Clamp(v); Invalidate(); }
        private int Clamp(int v) { return v < min ? min : (v > max ? max : v); }

        private float X0 { get { return Theme.P(9); } }
        private float X1 { get { return Width - Theme.P(9); } }
        private float TrackY { get { return Height - Theme.P(14); } }
        private float XOf(int v) { return X0 + (X1 - X0) * (v - min) / Math.Max(1f, max - min); }
        private int ValOf(float x) { return min + (int)Math.Round((x - X0) / Math.Max(1f, X1 - X0) * (max - min)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var top = new Rectangle(0, Theme.P(4), Width, Theme.P(20));
            Txt(g, Label, Theme.Body, Theme.Muted, top, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Txt(g, val + Suffix, Theme.Strong, Theme.Text, top, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            float y = TrackY, h = Math.Max(3f, Theme.K * 4f);
            Theme.FillRound(g, Theme.Border, new RectangleF(X0, y - h / 2, X1 - X0, h), h / 2);
            int zero = (min < 0 && max > 0) ? 0 : min;
            float a = XOf(zero), b = XOf(val);
            if (Math.Abs(b - a) > 0.5f)
                Theme.FillRound(g, Color.FromArgb(225, 225, 228), new RectangleF(Math.Min(a, b), y - h / 2, Math.Abs(b - a), h), h / 2);

            float r = (hover || drag || Focused) ? Theme.P(8) : Theme.P(7);
            using (var sh = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillEllipse(sh, b - r - 1, y - r + 1, 2 * r + 2, 2 * r + 2);
            using (var br = new SolidBrush(Theme.Text)) g.FillEllipse(br, b - r, y - r, 2 * r, 2 * r);
            if (Focused) using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255), Math.Max(1f, Theme.K))) g.DrawEllipse(pen, b - r - Theme.P(3), y - r - Theme.P(3), 2 * r + Theme.P(6), 2 * r + Theme.P(6));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus(); drag = true; Capture = true; Value = ValOf(e.X); Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (drag) Value = ValOf(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            drag = false; Capture = false; Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // so altera com a roda se estiver selecionado; senao a roda rola o painel
            if (Focused)
            {
                Value += Math.Sign(e.Delta);
                var h = e as HandledMouseEventArgs; if (h != null) h.Handled = true;
            }
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value--;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value++;
            else if (e.KeyCode == Keys.PageDown) Value -= 10;
            else if (e.KeyCode == Keys.PageUp) Value += 10;
            else if (e.KeyCode == Keys.Home) Value = min;
            else if (e.KeyCode == Keys.End) Value = max;
        }
    }

    // ===================================================================== interruptor

    internal sealed class ToggleRow : DarkControl
    {
        public string Label = "";
        private bool on;
        public event EventHandler CheckedChanged;

        public ToggleRow()
        {
            Height = Theme.P(34);
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return on; }
            set { if (value == on) return; on = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); }
        }

        public void SetSilently(bool v) { on = v; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            int w = Theme.P(36), h = Theme.P(20);
            Txt(g, Label, Theme.Body, Enabled ? Theme.Text : Theme.Muted,
                new Rectangle(0, 0, Width - w - Theme.P(10), Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var r = new RectangleF(Width - w - 1, (Height - h) / 2f, w, h);
            Theme.FillRound(g, on ? Theme.Text : (hover ? Theme.BorderHi : Theme.Border), r, h / 2f);
            float k = h - Theme.P(6);
            float kx = on ? r.Right - Theme.P(3) - k : r.X + Theme.P(3);
            using (var b = new SolidBrush(on ? Theme.Bg : Theme.Text)) g.FillEllipse(b, kx, r.Y + Theme.P(3), k, k);
            if (Focused) Theme.StrokeRound(g, Color.FromArgb(120, 255, 255, 255), RectangleF.Inflate(r, Theme.P(2), Theme.P(2)), h / 2f + Theme.P(2), Math.Max(1f, Theme.K));
        }

        protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) Checked = !Checked;
        }
    }

    // ===================================================================== botao

    internal sealed class DarkButton : DarkControl, IButtonControl
    {
        public bool Primary;
        public DialogResult DialogResult { get; set; }

        public DarkButton()
        {
            Height = Theme.P(34);
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
        }

        public void NotifyDefault(bool value) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            var f = FindForm();
            if (f != null && DialogResult != DialogResult.None) f.DialogResult = DialogResult;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) PerformClick();
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float rad = Theme.P(7);
            Color fill, text;
            if (Primary)
            {
                fill = !Enabled ? Theme.Faint : pressed ? Color.FromArgb(190, 190, 194) : hover ? Color.FromArgb(222, 222, 226) : Theme.Text;
                text = Theme.Bg;
                Theme.FillRound(g, fill, r, rad);
            }
            else
            {
                fill = pressed ? Theme.Border : hover ? Theme.Hover : Theme.Surface2;
                text = Enabled ? Theme.Text : Theme.Faint;
                Theme.FillRound(g, fill, r, rad);
                Theme.StrokeRound(g, hover ? Theme.BorderHi : Theme.Border, r, rad);
            }
            if (Focused) Theme.StrokeRound(g, Color.FromArgb(150, 255, 255, 255), RectangleF.Inflate(r, -Theme.P(2), -Theme.P(2)), rad - Theme.P(2), Math.Max(1f, Theme.K));
            Txt(g, Text, Theme.Strong, text, new Rectangle(0, 0, Width, Height),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // ===================================================================== cor

    internal sealed class ColorRow : DarkControl
    {
        public string Label = "";
        private Color val = Color.White;
        public event EventHandler ValueChanged;

        public ColorRow()
        {
            Height = Theme.P(34);
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
        }

        public Color Value
        {
            get { return val; }
            set { if (value.ToArgb() == val.ToArgb()) return; val = value; Invalidate(); ValueChanged?.Invoke(this, EventArgs.Empty); }
        }

        public void SetSilently(Color c) { val = c; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            int sw = Theme.P(44), sh = Theme.P(22);
            var sr = new RectangleF(Width - sw - 1, (Height - sh) / 2f, sw, sh);
            Txt(g, Label, Theme.Body, Theme.Text, new Rectangle(0, 0, Width, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            Txt(g, Theme.Hex(val), Theme.Body, Theme.Muted, new Rectangle(0, 0, (int)sr.X - Theme.P(10), Height), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            Theme.FillRound(g, Color.FromArgb(255, val), sr, Theme.P(6));
            Theme.StrokeRound(g, hover || Focused ? Theme.Text : Theme.BorderHi, sr, Theme.P(6), Math.Max(1f, Theme.K));
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            using (var d = new ColorPickerDialog(val))
                if (d.ShowDialog(FindForm()) == DialogResult.OK) Value = d.Value;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }
    }

    // ===================================================================== combo

    internal sealed class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Surface2;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ItemHeight = Theme.P(24);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkCombo(this); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            var g = e.Graphics;
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(sel ? Theme.Hover : Theme.Surface2)) g.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
            {
                var r = new Rectangle(e.Bounds.X + Theme.P(6), e.Bounds.Y, e.Bounds.Width - Theme.P(8), e.Bounds.Height);
                TextRenderer.DrawText(g, GetItemText(Items[e.Index]), Font, r, Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ===================================================================== previa

    internal sealed class PreviewPanel : DarkControl
    {
        public Bitmap Image;
        public int Zoom = 8;
        public Color Canvas = Color.FromArgb(16, 16, 18);

        public PreviewPanel() { SetStyle(ControlStyles.Selectable, false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float rad = Theme.P(12);
            using (var clip = Theme.Round(area, rad))
            {
                g.SetClip(clip);
                g.Clear(Canvas);

                bool dark = Canvas.GetBrightness() < 0.5f;
                Color dot = dark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0);
                int step = Theme.P(22);
                using (var b = new SolidBrush(dot))
                    for (int y = step / 2; y < Height; y += step)
                        for (int x = step / 2; x < Width; x += step)
                            g.FillRectangle(b, x, y, Math.Max(1, Theme.P(1.5f)), Math.Max(1, Theme.P(1.5f)));

                Color lbl = dark ? Theme.Muted : Color.FromArgb(90, 90, 96);
                TextRenderer.DrawText(g, "PRÉVIA", Theme.Section, new Point(Theme.P(16), Theme.P(14)), lbl);
                TextRenderer.DrawText(g, Zoom + "x", Theme.Strong, new Rectangle(0, Theme.P(12), Width - Theme.P(16), Theme.P(20)), lbl, TextFormatFlags.Right);

                if (Image != null)
                {
                    g.SmoothingMode = SmoothingMode.None;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    int w = Image.Width * Zoom, h = Image.Height * Zoom;
                    g.DrawImage(Image, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h));

                    // inset tamanho real
                    int box = Theme.P(104);
                    var ib = new Rectangle(Width - box - Theme.P(14), Height - box - Theme.P(14), box, box);
                    using (var b = new SolidBrush(dark ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(30, 0, 0, 0))) g.FillRectangle(b, ib);
                    using (var pen = new Pen(dark ? Theme.Border : Color.FromArgb(70, 0, 0, 0))) g.DrawRectangle(pen, ib);
                    g.SetClip(ib, CombineMode.Intersect);
                    g.DrawImage(Image, new Rectangle(ib.X + (box - Image.Width) / 2, ib.Y + (box - Image.Height) / 2, Image.Width, Image.Height));
                    g.ResetClip();
                    TextRenderer.DrawText(g, "1:1", Theme.Small, new Point(ib.X + Theme.P(6), ib.Y + Theme.P(4)), lbl);
                }
                g.ResetClip();
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.StrokeRound(g, Theme.Border, area, rad);
        }
    }

    // ===================================================================== card de mira salva

    internal sealed class PresetTile : DarkControl
    {
        public int Index;
        public string Title = "";
        public Bitmap Thumb;
        public bool Selected, Dirty;

        public PresetTile()
        {
            Size = new Size(Theme.P(104), Theme.P(108));
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            Theme.FillRound(g, hover ? Theme.Hover : Theme.Surface2, r, Theme.P(10));
            Theme.StrokeRound(g, Selected ? Theme.Text : (hover ? Theme.BorderHi : Theme.Border), r, Theme.P(10), Selected ? Math.Max(1.5f, 1.5f * Theme.K) : 1f);

            int area = Theme.P(64);
            var ar = new Rectangle((Width - area) / 2, Theme.P(10), area, area);
            if (Thumb != null)
            {
                int z = Math.Max(1, Math.Min(4, area / Math.Max(1, Thumb.Width - Theme.P(6))));
                // mostra o miolo da mira (corta bordas vazias)
                g.SmoothingMode = SmoothingMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                var st = g.Save();
                g.SetClip(ar);
                int w = Thumb.Width * z, h = Thumb.Height * z;
                g.DrawImage(Thumb, new Rectangle(ar.X + (area - w) / 2, ar.Y + (area - h) / 2, w, h));
                g.Restore(st);
                g.SmoothingMode = SmoothingMode.AntiAlias;
            }
            Txt(g, Title, Theme.Small, Selected ? Theme.Text : Theme.Muted,
                new Rectangle(Theme.P(6), Height - Theme.P(30), Width - Theme.P(12), Theme.P(22)),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Selected && Dirty)
                using (var b = new SolidBrush(Theme.Text)) g.FillEllipse(b, Width - Theme.P(16), Theme.P(9), Theme.P(6), Theme.P(6));
        }
    }

    // ===================================================================== texto explicativo

    internal sealed class NoteText : DarkControl
    {
        public NoteText() { SetStyle(ControlStyles.Selectable, false); Height = Theme.P(36); }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            Txt(g, Text, Theme.Small, Theme.Muted, new Rectangle(0, 0, Width, Height), TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
        }
    }

    // ===================================================================== lista

    internal sealed class DarkList : ListBox
    {
        public Func<object, string> MainText = o => o == null ? "" : o.ToString();
        public Func<object, string> SubText = o => "";
        public string EmptyText = "";

        public DarkList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Surface2;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ItemHeight = Theme.P(36);
            IntegralHeight = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkScroll(this); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            var g = e.Graphics;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Theme.Hover : Theme.Surface2)) g.FillRectangle(b, e.Bounds);
            if (sel) using (var b = new SolidBrush(Theme.Text)) g.FillRectangle(b, e.Bounds.X, e.Bounds.Y + Theme.P(8), Theme.P(3), e.Bounds.Height - Theme.P(16));
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var item = Items[e.Index];
            string sub = SubText(item) ?? "";
            int pad = Theme.P(14);
            var r = new Rectangle(e.Bounds.X + pad, e.Bounds.Y, e.Bounds.Width - 2 * pad, e.Bounds.Height);
            var subSize = TextRenderer.MeasureText(g, sub, Theme.Body);
            int subW = Math.Min(subSize.Width, r.Width / 2);
            TextRenderer.DrawText(g, MainText(item), Theme.Strong, new Rectangle(r.X, r.Y, r.Width - subW - Theme.P(10), r.Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, sub, Theme.Body, new Rectangle(r.Right - subW, r.Y, subW, r.Height), Theme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && Items.Count == 0 && !string.IsNullOrEmpty(EmptyText)) // WM_PAINT
                using (var g = CreateGraphics())
                    TextRenderer.DrawText(g, EmptyText, Theme.Body, ClientRectangle, Theme.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }
    }

    // ===================================================================== gravador de atalho

    internal sealed class HotkeyBox : DarkControl
    {
        private HotkeySpec val = new HotkeySpec();
        private string flash;
        private readonly Timer flashTimer = new Timer { Interval = 1800 };
        public event EventHandler ValueChanged;

        public HotkeyBox()
        {
            Height = Theme.P(34);
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            flashTimer.Tick += (s, e) => { flashTimer.Stop(); flash = null; Invalidate(); };
        }

        public HotkeySpec Value
        {
            get { return val; }
            set { val = value ?? new HotkeySpec(); Invalidate(); }
        }

        protected override void OnClick(EventArgs e) { Focus(); base.OnClick(e); }

        protected override bool IsInputKey(Keys k) { return true; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            e.Handled = true; e.SuppressKeyPress = true;
            var k = e.KeyCode;
            if (k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin) { Invalidate(); return; }
            if (k == Keys.Escape) { FindForm()?.SelectNextControl(this, true, true, true, true); return; }
            if ((k == Keys.Back || k == Keys.Delete) && !e.Control && !e.Alt && !e.Shift)
            {
                val = new HotkeySpec(); Invalidate(); ValueChanged?.Invoke(this, EventArgs.Empty); return;
            }
            int mods = (e.Control ? HotkeySpec.Ctrl : 0) | (e.Alt ? HotkeySpec.Alt : 0) | (e.Shift ? HotkeySpec.Shift : 0);
            bool fkey = k >= Keys.F1 && k <= Keys.F24;
            if (mods == 0 && !fkey)
            {
                flash = "Use junto com Ctrl, Alt ou Shift";
                flashTimer.Stop(); flashTimer.Start(); Invalidate(); return;
            }
            val = new HotkeySpec { Mods = mods, Key = (int)k };
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
            FindForm()?.SelectNextControl(this, true, true, true, true);
        }

        protected override void OnKeyUp(KeyEventArgs e) { e.Handled = true; Invalidate(); base.OnKeyUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Theme.FillRound(g, Focused ? Theme.Hover : (hover ? Theme.Hover : Theme.Surface2), r, Theme.P(7));
            Theme.StrokeRound(g, Focused ? Theme.Text : (hover ? Theme.BorderHi : Theme.Border), r, Theme.P(7), Focused ? Math.Max(1.5f, 1.5f * Theme.K) : 1f);
            string text; Color c;
            if (flash != null) { text = flash; c = Theme.Muted; }
            else if (Focused)
            {
                var m = Control.ModifierKeys;
                var parts = new System.Collections.Generic.List<string>();
                if ((m & Keys.Control) != 0) parts.Add("Ctrl");
                if ((m & Keys.Alt) != 0) parts.Add("Alt");
                if ((m & Keys.Shift) != 0) parts.Add("Shift");
                text = parts.Count > 0 ? string.Join(" + ", parts) + " + …" : "Pressione as teclas…";
                c = Theme.Text;
            }
            else { text = val.ToString(); c = val.IsEmpty ? Theme.Muted : Theme.Text; }
            Txt(g, text, Theme.Strong, c, new Rectangle(0, 0, Width, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing) { if (disposing) flashTimer.Dispose(); base.Dispose(disposing); }
    }

    // ===================================================================== dialogos

    internal class DarkDialog : Form
    {
        protected DarkDialog(string title)
        {
            Text = title;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.Body;
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(Handle); }

        protected void AddOkCancel(string ok, int bottom)
        {
            int bw = Theme.P(110), gap = Theme.P(10);
            var okB = new DarkButton { Text = ok, Primary = true, DialogResult = DialogResult.OK, Width = bw };
            var noB = new DarkButton { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = bw };
            okB.Location = new Point(ClientSize.Width - Theme.P(20) - bw, bottom - okB.Height);
            noB.Location = new Point(okB.Left - gap - bw, okB.Top);
            Controls.Add(noB); Controls.Add(okB);
            AcceptButton = okB; CancelButton = noB;
        }

        protected Label AddLabel(string text, int x, int y, int w, Color c)
        {
            var l = new Label { Text = text, Location = new Point(x, y), Width = w, AutoSize = false, Height = Theme.P(40), ForeColor = c, BackColor = Color.Transparent };
            Controls.Add(l);
            return l;
        }

        protected static TextBox DarkText(string text)
        {
            return new TextBox
            {
                Text = text, BackColor = Theme.Surface2, ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10f)
            };
        }
    }

    internal sealed class NameDialog : DarkDialog
    {
        private readonly TextBox box;
        public string Value { get { return box.Text.Trim(); } }

        public NameDialog(string title, string prompt, string initial) : base(title)
        {
            ClientSize = new Size(Theme.P(380), Theme.P(160));
            AddLabel(prompt, Theme.P(20), Theme.P(18), Theme.P(340), Theme.Muted).Height = Theme.P(22);
            box = DarkText(initial);
            box.Location = new Point(Theme.P(20), Theme.P(46));
            box.Width = Theme.P(340);
            Controls.Add(box);
            AddOkCancel("Salvar", ClientSize.Height - Theme.P(20));
            Shown += (s, e) => { box.Focus(); box.SelectAll(); };
        }
    }

    internal sealed class ConfirmDialog : DarkDialog
    {
        public ConfirmDialog(string title, string message, string ok) : base(title)
        {
            ClientSize = new Size(Theme.P(380), Theme.P(140));
            AddLabel(message, Theme.P(20), Theme.P(20), Theme.P(340), Theme.Text).Height = Theme.P(50);
            AddOkCancel(ok, ClientSize.Height - Theme.P(20));
        }
    }

    internal sealed class ColorSwatch : DarkControl
    {
        public Color C { get; set; }
        public bool Selected { get; set; }
        public ColorSwatch() { Size = new Size(Theme.P(32), Theme.P(32)); Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, false); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Prep(e);
            var r = new RectangleF(Theme.P(3), Theme.P(3), Width - Theme.P(6), Height - Theme.P(6));
            Theme.FillRound(g, C, r, Theme.P(6));
            Theme.StrokeRound(g, Theme.BorderHi, r, Theme.P(6));
            if (Selected || hover)
                Theme.StrokeRound(g, Selected ? Theme.Text : Theme.Muted, new RectangleF(1, 1, Width - 2, Height - 2), Theme.P(8), Math.Max(1.5f, 1.5f * Theme.K));
        }
    }

    internal sealed class ColorPickerDialog : DarkDialog
    {
        public Color Value { get; private set; }
        private readonly TextBox hex;
        private readonly ColorSwatch preview;
        private readonly System.Collections.Generic.List<ColorSwatch> swatches = new System.Collections.Generic.List<ColorSwatch>();
        private bool updating;

        private static readonly int[] Palette =
        {
            0xFF0000, 0xFF5A00, 0xFFA500, 0xFFFF00, 0x00FF00, 0x00FF99, 0x00FFFF, 0x0090FF,
            0xFF00FF, 0xFF4FC8, 0xA020F0, 0x8B0000, 0xFFFFFF, 0xC0C0C0, 0x707070, 0x000000,
        };

        public ColorPickerDialog(Color start) : base("Escolher cor")
        {
            Value = Color.FromArgb(255, start);
            ClientSize = new Size(Theme.P(340), Theme.P(250));
            int x0 = Theme.P(20), y0 = Theme.P(20), s = Theme.P(37);
            for (int i = 0; i < Palette.Length; i++)
            {
                var sw = new ColorSwatch { C = Color.FromArgb(255, Color.FromArgb(Palette[i])) };
                sw.Location = new Point(x0 + (i % 8) * s, y0 + (i / 8) * s);
                sw.Click += (o, e) => SetColor(((ColorSwatch)o).C);
                swatches.Add(sw); Controls.Add(sw);
            }

            int y = y0 + 2 * s + Theme.P(16);
            AddLabel("Hex", x0, y + Theme.P(4), Theme.P(40), Theme.Muted).Height = Theme.P(22);
            hex = DarkText(Theme.Hex(Value));
            hex.Location = new Point(x0 + Theme.P(42), y);
            hex.Width = Theme.P(100);
            hex.TextChanged += (o, e) =>
            {
                if (updating) return;
                Color c; if (TryHex(hex.Text, out c)) SetColor(c, false);
            };
            Controls.Add(hex);

            preview = new ColorSwatch { C = Value, Location = new Point(x0 + Theme.P(152), y - Theme.P(3)), Size = new Size(Theme.P(36), Theme.P(36)) };
            preview.Click += (o, e) => MoreColors();
            Controls.Add(preview);

            var more = new DarkButton { Text = "Mais cores…", Width = Theme.P(110), Location = new Point(ClientSize.Width - Theme.P(20) - Theme.P(110), y - Theme.P(2)) };
            more.Click += (o, e) => MoreColors();
            Controls.Add(more);

            AddOkCancel("Usar cor", ClientSize.Height - Theme.P(20));
            SetColor(Value);
        }

        private void MoreColors()
        {
            using (var d = new ColorDialog { Color = Value, FullOpen = true, AnyColor = true })
                if (d.ShowDialog(this) == DialogResult.OK) SetColor(d.Color);
        }

        private void SetColor(Color c, bool updateHex = true)
        {
            Value = Color.FromArgb(255, c);
            preview.C = Value; preview.Invalidate();
            foreach (var sw in swatches) { sw.Selected = sw.C.ToArgb() == Value.ToArgb(); sw.Invalidate(); }
            if (updateHex) { updating = true; hex.Text = Theme.Hex(Value); updating = false; }
        }

        private static bool TryHex(string s, out Color c)
        {
            c = Color.Empty;
            s = (s ?? "").Trim().TrimStart('#');
            if (s.Length != 6) return false;
            int v;
            if (!int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out v)) return false;
            c = Color.FromArgb(255, Color.FromArgb(v));
            return true;
        }
    }
}

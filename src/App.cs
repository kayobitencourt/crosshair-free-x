using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CrosshairFree
{
    internal sealed class App : ApplicationContext
    {
        public readonly AppSettings S;
        private readonly OverlayForm overlay;
        private EditorForm editor;
        private readonly NotifyIcon tray;
        private readonly HotkeyWindow hotkeys;
        private readonly Timer inputTimer, topTimer, saveTimer;
        private readonly ToolStripMenuItem toggleItem;

        private RenderResult last;
        private double bloomCur;
        private int bloomShown;
        private bool hiddenByAds;
        private ImageLayer imgCache;
        public string HotkeyProblem;
        public bool Exiting;

        public const int HK_TOGGLE = 1, HK_NEXT = 2, HK_EDITOR = 3, HK_PREV = 4;

        public App(bool startInTray)
        {
            S = AppSettings.Load();

            overlay = new OverlayForm();
            overlay.Show();

            Icon icon;
            try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { icon = SystemIcons.Application; }

            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir editor  (Ctrl+Shift+F3)", null, (s, e) => ShowEditor());
            toggleItem = new ToolStripMenuItem("Ocultar mira  (Ctrl+Shift+F1)", null, (s, e) => ToggleVisible());
            menu.Items.Add(toggleItem);
            menu.Items.Add("Proxima mira  (Ctrl+Shift+F2)", null, (s, e) => CyclePreset(1));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, (s, e) => Exit());

            tray = new NotifyIcon { Icon = icon, Text = "Crosshair Free", ContextMenuStrip = menu, Visible = true };
            tray.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowEditor(); };

            hotkeys = new HotkeyWindow();
            uint mods = Native.MOD_CONTROL | Native.MOD_SHIFT;
            bool ok = hotkeys.Register(HK_TOGGLE, mods, Keys.F1);
            ok &= hotkeys.Register(HK_NEXT, mods, Keys.F2);
            ok &= hotkeys.Register(HK_EDITOR, mods, Keys.F3);
            ok &= hotkeys.Register(HK_PREV, mods, Keys.F4);
            if (!ok) HotkeyProblem = "Algum atalho (Ctrl+Shift+F1..F4) ja esta em uso por outro programa.";
            hotkeys.Pressed += id =>
            {
                if (id == HK_TOGGLE) ToggleVisible();
                else if (id == HK_NEXT) CyclePreset(1);
                else if (id == HK_PREV) CyclePreset(-1);
                else if (id == HK_EDITOR) ShowEditor();
            };

            inputTimer = new Timer { Interval = 10 };
            inputTimer.Tick += (s, e) => InputTick();
            inputTimer.Start();

            topTimer = new Timer { Interval = 1500 };
            topTimer.Tick += (s, e) => overlay.BringToTop();
            topTimer.Start();

            saveTimer = new Timer { Interval = 700 };
            saveTimer.Tick += (s, e) => { saveTimer.Stop(); S.Save(); };

            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

            Render();
            UpdateToggleText();
            if (!startInTray) ShowEditor();
        }

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            try { overlay.BeginInvoke((Action)Render); } catch { }
        }

        // ---------------- Renderizacao ----------------

        public void Render()
        {
            int bmax = S.Bloom ? S.BloomAmount : 0;
            last = Renderer.Render(S.Current, (int)Math.Round(bloomCur), bmax, GetImage());
            bloomShown = (int)Math.Round(bloomCur);
            Push();
        }

        private void Push()
        {
            if (!S.Visible) { if (overlay.Visible) overlay.Hide(); return; }
            if (!overlay.Visible) overlay.Show();
            var b = GetScreen().Bounds;
            int cx = b.Left + b.Width / 2 + S.OffsetX;
            int cy = b.Top + b.Height / 2 + S.OffsetY;
            byte alpha = hiddenByAds ? (byte)0 : (byte)Renderer.Clamp(S.Current.Opacity * 255 / 100, 0, 255);
            overlay.SetContent(last.Pixels, last.Size, cx - last.Center, cy - last.Center, alpha);
            overlay.BringToTop();
        }

        public Screen GetScreen()
        {
            var all = Screen.AllScreens;
            if (S.Monitor >= 0 && S.Monitor < all.Length) return all[S.Monitor];
            return Screen.PrimaryScreen;
        }

        /// <summary>Bitmap de uma mira (previa / cards), com opacidade aplicada.</summary>
        public Bitmap RenderBitmap(Crosshair c)
        {
            var r = Renderer.Render(c, 0, 0, GetImage(c));
            var px = Renderer.WithOpacity(r.Pixels, Renderer.Clamp(c.Opacity, 0, 100) / 100f);
            var bmp = new Bitmap(r.Size, r.Size, PixelFormat.Format32bppPArgb);
            var data = bmp.LockBits(new Rectangle(0, 0, r.Size, r.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (data.Stride == r.Size * 4) Marshal.Copy(px, 0, data.Scan0, px.Length);
                else for (int y = 0; y < r.Size; y++) Marshal.Copy(px, y * r.Size, data.Scan0 + y * data.Stride, r.Size);
            }
            finally { bmp.UnlockBits(data); }
            return bmp;
        }

        // ---------------- Imagem PNG ----------------

        private readonly System.Collections.Generic.Dictionary<string, ImageLayer> imgCacheMap =
            new System.Collections.Generic.Dictionary<string, ImageLayer>();

        private ImageLayer GetImage() { return GetImage(S.Current); }

        private ImageLayer GetImage(Crosshair c)
        {
            if (!c.UseImage || string.IsNullOrEmpty(c.ImageFile) || !File.Exists(c.ImageFile)) return null;
            string key = c.ImageFile + "|" + c.ImageScale;
            ImageLayer cached;
            if (imgCacheMap.TryGetValue(key, out cached)) return cached;
            if (imgCacheMap.Count > 32) imgCacheMap.Clear();
            imgCache = LoadImage(c);
            imgCacheMap[key] = imgCache;
            return imgCache;
        }

        private ImageLayer LoadImage(Crosshair c)
        {
            ImageLayer imgCache = null;
            try
            {
                using (var ms = new MemoryStream(File.ReadAllBytes(c.ImageFile)))
                using (var src = Image.FromStream(ms))
                {
                    float sc = Renderer.Clamp(c.ImageScale, 5, 1000) / 100f;
                    int w = Math.Max(1, (int)Math.Round(src.Width * sc)), h = Math.Max(1, (int)Math.Round(src.Height * sc));
                    if (w > 1024 || h > 1024) { float k = 1024f / Math.Max(w, h); w = Math.Max(1, (int)(w * k)); h = Math.Max(1, (int)(h * k)); }
                    using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.Transparent);
                            g.InterpolationMode = sc >= 1f && Math.Abs(sc - Math.Round(sc)) < 0.001
                                ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(src, new Rectangle(0, 0, w, h));
                        }
                        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        var arr = new int[w * h];
                        try { for (int y = 0; y < h; y++) Marshal.Copy(data.Scan0 + y * data.Stride, arr, y * w, w); }
                        finally { bmp.UnlockBits(data); }
                        imgCache = new ImageLayer { W = w, H = h, Argb = arr };
                    }
                }
            }
            catch { imgCache = null; }
            return imgCache;
        }

        public void SetImageFromFile(string path)
        {
            Directory.CreateDirectory(AppSettings.ImagesDir);
            string dest = Path.Combine(AppSettings.ImagesDir,
                DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Path.GetFileName(path));
            File.Copy(path, dest, true);
            S.Current.ImageFile = dest;
            S.Current.UseImage = true;
            Changed();
        }

        // ---------------- Entrada (mouse) ----------------

        private void InputTick()
        {
#if UITEST
            return;
#endif
            if (!S.Visible || last == null) return;
            bool swap = Native.GetSystemMetrics(Native.SM_SWAPBUTTON) != 0;
            bool left = Native.IsDown(swap ? 0x02 : 0x01);
            bool right = Native.IsDown(swap ? 0x01 : 0x02);

            bool ads = S.HideOnRightClick && right;
            if (ads != hiddenByAds)
            {
                hiddenByAds = ads;
                overlay.SetAlpha(ads ? (byte)0 : (byte)Renderer.Clamp(S.Current.Opacity * 255 / 100, 0, 255));
            }

            double target = (S.Bloom && left) ? S.BloomAmount : 0;
            if (Math.Abs(bloomCur - target) > 0.001)
            {
                double step = Math.Max(1.0, S.BloomAmount / 3.0) * (target > bloomCur ? 1 : 0.6);
                bloomCur = target > bloomCur ? Math.Min(target, bloomCur + step) : Math.Max(target, bloomCur - step);
                if ((int)Math.Round(bloomCur) != bloomShown) Render();
            }
        }

        // ---------------- Acoes ----------------

        /// <summary>Chamado sempre que algo muda no editor.</summary>
        public void Changed()
        {
            Render();
            saveTimer.Stop(); saveTimer.Start();
        }

        public void ToggleVisible()
        {
            S.Visible = !S.Visible;
            Push();
            UpdateToggleText();
            editor?.RefreshAll();
            saveTimer.Stop(); saveTimer.Start();
        }

        private void UpdateToggleText()
        {
            toggleItem.Text = (S.Visible ? "Ocultar mira" : "Mostrar mira") + "  (Ctrl+Shift+F1)";
        }

        public void LoadPreset(int index)
        {
            if (index < 0 || index >= S.Presets.Count) return;
            S.PresetIndex = index;
            S.Current = S.Presets[index].Clone();
            Changed();
        }

        public void CyclePreset(int dir)
        {
            int n = S.Presets.Count; if (n == 0) return;
            LoadPreset(((S.PresetIndex + dir) % n + n) % n);
            editor?.RefreshAll();
        }

        public void ShowEditor()
        {
            if (editor == null || editor.IsDisposed) editor = new EditorForm(this);
            if (!editor.Visible) editor.Show();
            if (editor.WindowState == FormWindowState.Minimized) editor.WindowState = FormWindowState.Normal;
            editor.Activate();
        }

        /// <summary>Chamado de outra thread quando o usuario abre o .exe de novo.</summary>
        public void InvokeShowEditor()
        {
            try { overlay.BeginInvoke((Action)ShowEditor); } catch { }
        }

        public void EditorHidden()
        {
            if (!S.TrayTipShown)
            {
                S.TrayTipShown = true;
                tray.ShowBalloonTip(4000, "Crosshair Free continua ativo",
                    "A mira segue na tela. Clique duas vezes no icone perto do relogio para abrir o editor, ou use Ctrl+Shift+F3.",
                    ToolTipIcon.Info);
                saveTimer.Stop(); saveTimer.Start();
            }
        }

        public void Exit()
        {
            Exiting = true;
            S.Save();
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            inputTimer.Stop(); topTimer.Stop(); saveTimer.Stop();
            hotkeys.Dispose();
            tray.Visible = false; tray.Dispose();
            if (editor != null && !editor.IsDisposed) editor.Close();
            overlay.Close();
            ExitThread();
        }

        // ---------------- Iniciar com o Windows ----------------

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public bool AutoStart
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue("CrosshairFree") != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue("CrosshairFree", "\"" + Application.ExecutablePath + "\" --tray");
                        else k.DeleteValue("CrosshairFree", false);
                    }
                }
                catch { }
            }
        }
    }
}

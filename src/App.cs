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
        private readonly ToolStripMenuItem toggleItem, editorItem, nextItem;
        private readonly Timer focusTimer;
        private bool hiddenByFocus;
        private string activeProfileExe;
        private IntPtr lastFgHwnd;
        private string lastFgExe = "";
        private uint lastFgPid;
        private readonly int ownPid = System.Diagnostics.Process.GetCurrentProcess().Id;

        public string UpdateTag, UpdateUrl;
        public static readonly string Version = typeof(App).Assembly.GetName().Version.ToString(3);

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
            editorItem = new ToolStripMenuItem("Abrir editor", null, (s, e) => ShowEditor());
            toggleItem = new ToolStripMenuItem("Ocultar mira", null, (s, e) => ToggleVisible());
            nextItem = new ToolStripMenuItem("Próxima mira", null, (s, e) => CyclePreset(1));
            menu.Items.Add(editorItem);
            menu.Items.Add(toggleItem);
            menu.Items.Add(nextItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, (s, e) => Exit());

            tray = new NotifyIcon { Icon = icon, Text = "Crosshair Free", ContextMenuStrip = menu, Visible = true };
            tray.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowEditor(); };
            tray.BalloonTipClicked += (s, e) => { if (UpdateUrl != null && pendingUpdateBalloon) OpenUpdatePage(); };

            hotkeys = new HotkeyWindow();
            ApplyHotkeys();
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

            focusTimer = new Timer { Interval = 300 };
            focusTimer.Tick += (s, e) => FocusTick();
            focusTimer.Start();

            if (S.CheckUpdates) CheckForUpdates(false);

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
            overlay.SetContent(last.Pixels, last.Size, cx - last.Center, cy - last.Center, CurrentAlpha());
            overlay.BringToTop();
        }

        private byte CurrentAlpha()
        {
            if (hiddenByAds || hiddenByFocus) return 0;
            return (byte)Renderer.Clamp(S.Current.Opacity * 255 / 100, 0, 255);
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
                overlay.SetAlpha(CurrentAlpha());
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
            toggleItem.Text = S.Visible ? "Ocultar mira" : "Mostrar mira";
            toggleItem.ShortcutKeyDisplayString = S.HotkeyToggle.ToString();
            editorItem.ShortcutKeyDisplayString = S.HotkeyEditor.ToString();
            nextItem.ShortcutKeyDisplayString = S.HotkeyNext.ToString();
        }

        // ---------------- Atalhos ----------------

        /// <summary>(Re)registra os atalhos globais. Retorna os que falharam (ja em uso).</summary>
        public System.Collections.Generic.List<string> ApplyHotkeys()
        {
            var failed = new System.Collections.Generic.List<string>();
            hotkeys.UnregisterAll();
            Reg(HK_TOGGLE, S.HotkeyToggle, "Mostrar/ocultar", failed);
            Reg(HK_NEXT, S.HotkeyNext, "Próxima mira", failed);
            Reg(HK_PREV, S.HotkeyPrev, "Mira anterior", failed);
            Reg(HK_EDITOR, S.HotkeyEditor, "Abrir editor", failed);
            HotkeyProblem = failed.Count == 0 ? null
                : "Atalho já usado por outro programa: " + string.Join(", ", failed);
            if (toggleItem != null) UpdateToggleText();
            return failed;
        }

        private void Reg(int id, HotkeySpec h, string name, System.Collections.Generic.List<string> failed)
        {
            if (h == null || h.IsEmpty) return;
            uint mods = 0;
            if ((h.Mods & HotkeySpec.Alt) != 0) mods |= Native.MOD_ALT;
            if ((h.Mods & HotkeySpec.Ctrl) != 0) mods |= Native.MOD_CONTROL;
            if ((h.Mods & HotkeySpec.Shift) != 0) mods |= Native.MOD_SHIFT;
            if (!hotkeys.Register(id, mods, (Keys)h.Key)) failed.Add(name + " (" + h + ")");
        }

        public void SuspendHotkeys() { hotkeys.UnregisterAll(); }

        public void ScheduleSave() { saveTimer.Stop(); saveTimer.Start(); }

        // ---------------- Jogo em foco / perfis ----------------

        private void FocusTick()
        {
#if UITEST
            return;
#endif
            bool needs = S.OnlyInGame || S.Profiles.Count > 0;
            if (!needs)
            {
                if (hiddenByFocus) { hiddenByFocus = false; overlay.SetAlpha(CurrentAlpha()); }
                activeProfileExe = null;
                return;
            }

            IntPtr fg = Native.GetForegroundWindow();
            uint pid = 0;
            if (fg != IntPtr.Zero) Native.GetWindowThreadProcessId(fg, out pid);
            if (fg != lastFgHwnd || pid != lastFgPid)
            {
                lastFgHwnd = fg; lastFgPid = pid; lastFgExe = "";
                try { if (pid != 0) lastFgExe = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
                catch { }
            }
            bool own = pid == (uint)ownPid;
            if (own)
            {
                // editor do proprio app em foco: mostra a mira para ver as mudancas
                if (hiddenByFocus) { hiddenByFocus = false; overlay.SetAlpha(CurrentAlpha()); }
                return;
            }

            var prof = S.Profiles.Find(p => p.Exe == lastFgExe);
            if (prof != null)
            {
                if (activeProfileExe != prof.Exe)
                {
                    activeProfileExe = prof.Exe;
                    int idx = S.FindPreset(prof.Preset);
                    if (idx >= 0 && (idx != S.PresetIndex || S.Current.Name != S.Presets[idx].Name))
                    {
                        LoadPreset(idx);
                        editor?.RefreshAll();
                    }
                }
            }
            else activeProfileExe = null;

            bool isGame = prof != null || IsFullscreen(fg);
            bool hide = S.OnlyInGame && !isGame;
            if (hide != hiddenByFocus)
            {
                hiddenByFocus = hide;
                overlay.SetAlpha(CurrentAlpha());
            }
        }

        private static bool IsFullscreen(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            string cls = Native.ClassOf(h);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return false;
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) return false;
            var b = Screen.FromHandle(h).Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        /// <summary>Janelas abertas agora (para escolher um jogo).</summary>
        public static System.Collections.Generic.List<string[]> OpenWindows()
        {
            var list = new System.Collections.Generic.List<string[]>();
            var self = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (p.Id == self || p.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;
                    list.Add(new[] { p.ProcessName.ToLowerInvariant(), p.MainWindowTitle });
                }
                catch { }
                finally { p.Dispose(); }
            }
            list.Sort((a, b) => string.Compare(a[0], b[0], StringComparison.OrdinalIgnoreCase));
            return list;
        }

        // ---------------- Atualizacoes ----------------

        private bool pendingUpdateBalloon;

        public void CheckForUpdates(bool manual)
        {
            Updater.CheckAsync(Version, (tag, url) => overlay.BeginInvoke((Action)(() =>
            {
                if (tag == null)
                {
                    if (manual) editor?.Toast(url ?? "Você já está na versão mais recente (v" + Version + ")");
                    return;
                }
                UpdateTag = tag; UpdateUrl = url;
                editor?.ShowUpdate();
                pendingUpdateBalloon = true;
                tray.ShowBalloonTip(5000, "Nova versão do Crosshair Free",
                    "A versão " + tag + " está disponível. Clique aqui para baixar.", ToolTipIcon.Info);
            })));
        }

        public void OpenUpdatePage()
        {
            try { System.Diagnostics.Process.Start(UpdateUrl ?? Updater.ReleasesPage); } catch { }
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
            inputTimer.Stop(); topTimer.Stop(); saveTimer.Stop(); focusTimer.Stop();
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

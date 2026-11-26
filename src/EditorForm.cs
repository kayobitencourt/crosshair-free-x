using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CrosshairFree
{
    internal sealed class EditorForm : Form
    {
        private readonly App app;
        private AppSettings S { get { return app.S; } }
        private Crosshair C { get { return app.S.Current; } }

        private readonly List<Action> refreshers = new List<Action>();
        private bool loading;

        private Panel left;
        private int y, cx, cw;

        private PreviewPanel preview;
        private Bitmap previewBmp;
        private FlowLayoutPanel gallery;
        private readonly List<PresetTile> tiles = new List<PresetTile>();
        private ToggleRow visibleToggle;
        private DarkButton saveBtn;
        private DarkCombo monitorCombo;
        private Label toast, hint;
        private DarkButton updateBtn;
        private Timer toastTimer;
        private readonly DarkButton[] bgButtons = new DarkButton[3];
        private static readonly Color[] Canvases =
        {
            Color.FromArgb(16, 16, 18), Color.FromArgb(70, 70, 74), Color.FromArgb(214, 214, 216)
        };

        public EditorForm(App app)
        {
            this.app = app;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Crosshair Free";
            BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.Body;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Theme.P(1100), Theme.P(740));
            MinimumSize = new Size(Theme.P(940), Theme.P(640));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            SuspendLayout();
            BuildLeft();
            BuildRight();
            ResumeLayout(true);

            RebuildGallery();
            RefreshAll();
        }

        // ===================================================================== coluna esquerda

        private void BuildLeft()
        {
            left = new Panel { Dock = DockStyle.Left, Width = Theme.P(388), BackColor = Theme.Surface, AutoScroll = true };
            var divider = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Border };
            Controls.Add(left); left.BringToFront();
            Controls.Add(divider); divider.BringToFront();

            cx = Theme.P(26); cw = Theme.P(320); y = Theme.P(10);

            Add(new Brand { Text = "Crosshair Free", Subtitle = "v" + App.Version + " · uso pessoal" });

            Section("Linhas");
            Toggle("Mostrar linhas", () => C.Lines, v => C.Lines = v);
            Slider("Comprimento", 0, 60, " px", () => C.Length, v => C.Length = v);
            Slider("Espessura", 1, 20, " px", () => C.Thickness, v => C.Thickness = v);
            Slider("Espaço central", 0, 40, " px", () => C.Gap, v => C.Gap = v);
            Toggle("Estilo T (sem a linha de cima)", () => C.TStyle, v => C.TStyle = v);

            Section("Ponto central");
            Toggle("Mostrar ponto", () => C.Dot, v => C.Dot = v);
            Slider("Tamanho", 1, 20, " px", () => C.DotSize, v => C.DotSize = v);
            Toggle("Ponto redondo", () => C.DotRound, v => C.DotRound = v);

            Section("Círculo");
            Toggle("Mostrar círculo", () => C.Circle, v => C.Circle = v);
            Slider("Raio", 2, 80, " px", () => C.CircleRadius, v => C.CircleRadius = v);
            Slider("Espessura", 1, 10, " px", () => C.CircleThickness, v => C.CircleThickness = v);

            Section("Cor");
            ColorPick("Cor da mira", () => C.Color, v => C.Color = v);
            Slider("Opacidade", 10, 100, "%", () => C.Opacity, v => C.Opacity = v);

            Section("Contorno");
            Toggle("Mostrar contorno", () => C.Outline, v => C.Outline = v);
            Slider("Espessura", 1, 5, " px", () => C.OutlineThickness, v => C.OutlineThickness = v);
            ColorPick("Cor do contorno", () => C.OutlineColor, v => C.OutlineColor = v);

            Section("Imagem personalizada");
            var imgBtn = Add(new DarkButton { Text = "Escolher imagem (PNG)…" });
            imgBtn.Click += (s, e) => PickImage();
            Toggle("Usar imagem", () => C.UseImage, v => C.UseImage = v);
            Slider("Escala da imagem", 10, 400, "%", () => C.ImageScale, v => C.ImageScale = v);

            Section("Posição");
            monitorCombo = new DarkCombo();
            Add(monitorCombo);
            y += Theme.P(6);
            monitorCombo.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                S.Monitor = monitorCombo.SelectedIndex - 1;
                app.Changed();
            };
            Slider("Ajuste horizontal (X)", -300, 300, " px", () => S.OffsetX, v => S.OffsetX = v);
            Slider("Ajuste vertical (Y)", -300, 300, " px", () => S.OffsetY, v => S.OffsetY = v);
            var center = Add(new DarkButton { Text = "Centralizar" });
            center.Click += (s, e) => { S.OffsetX = 0; S.OffsetY = 0; app.Changed(); RefreshAll(); };

            Section("Comportamento");
            Toggle("Esconder ao mirar (botão direito)", () => S.HideOnRightClick, v => S.HideOnRightClick = v);
            Toggle("Abrir a mira ao atirar (bloom)", () => S.Bloom, v => S.Bloom = v);
            Slider("Abertura do bloom", 1, 30, " px", () => S.BloomAmount, v => S.BloomAmount = v);
            Toggle("Iniciar com o Windows", () => app.AutoStart, v => app.AutoStart = v);

            Section("Jogos");
            Toggle("Mostrar só quando estiver jogando", () => S.OnlyInGame, v => S.OnlyInGame = v);
            Add(new NoteText { Text = "Conta como jogo: tela cheia ou jogos dos seus perfis.", Height = Theme.P(24) });
            var profiles = Add(new DarkButton { Text = "Perfis por jogo…" });
            profiles.Click += (s, e) =>
            {
                using (var d = new ProfilesDialog(app)) d.ShowDialog(this);
                Toast(S.Profiles.Count == 0 ? "Nenhum perfil de jogo" : S.Profiles.Count + " perfil(is) de jogo");
            };

            Section("Atalhos");
            var keys = Add(new DarkButton { Text = "Configurar atalhos…" });
            keys.Click += (s, e) =>
            {
                using (var d = new HotkeysDialog(app)) d.ShowDialog(this);
                UpdateHint();
                Toast(app.HotkeyProblem ?? "Atalhos atualizados");
            };

            Section("Compartilhar e backup");
            int half = (cw - Theme.P(10)) / 2;
            var copy = new DarkButton { Text = "Copiar código", Location = new Point(cx, y), Width = half };
            var paste = new DarkButton { Text = "Colar código", Location = new Point(cx + half + Theme.P(10), y), Width = half };
            left.Controls.Add(copy); left.Controls.Add(paste);
            y += copy.Height + Theme.P(8);
            copy.Click += (s, e) => CopyCode();
            paste.Click += (s, e) => PasteCode();
            var export = new DarkButton { Text = "Exportar backup…", Location = new Point(cx, y), Width = half };
            var import = new DarkButton { Text = "Importar backup…", Location = new Point(cx + half + Theme.P(10), y), Width = half };
            left.Controls.Add(export); left.Controls.Add(import);
            y += export.Height + Theme.P(4);
            export.Click += (s, e) => ExportBackup();
            import.Click += (s, e) => ImportBackup();

            Section("Atualizações");
            Toggle("Avisar quando sair versão nova", () => S.CheckUpdates, v => S.CheckUpdates = v);
            var check = Add(new DarkButton { Text = "Verificar agora" });
            check.Click += (s, e) => { Toast("Verificando…"); app.CheckForUpdates(true); };

            y += Theme.P(22);
            var quit = Add(new DarkButton { Text = "Fechar o Crosshair Free" });
            quit.Click += (s, e) => app.Exit();
            y += Theme.P(20);
            left.Controls.Add(new Panel { Location = new Point(cx, y), Size = new Size(1, 1), BackColor = Theme.Surface });
        }

        private T Add<T>(T c) where T : Control
        {
            c.Location = new Point(cx, y);
            c.Width = cw;
            left.Controls.Add(c);
            y += c.Height + Theme.P(2);
            return c;
        }

        private void Section(string title)
        {
            y += Theme.P(12);
            var line = new Panel { Location = new Point(cx, y), Size = new Size(cw, 1), BackColor = Theme.Border };
            left.Controls.Add(line);
            y += Theme.P(4);
            Add(new SectionHeader { Text = title });
        }

        private SliderRow Slider(string label, int min, int max, string suffix, Func<int> get, Action<int> set)
        {
            var s = new SliderRow { Label = label, Minimum = min, Maximum = max, Suffix = suffix };
            s.SetSilently(get());
            s.ValueChanged += (o, e) => { if (loading) return; set(s.Value); Changed(); };
            refreshers.Add(() => s.SetSilently(get()));
            return Add(s);
        }

        private ToggleRow Toggle(string label, Func<bool> get, Action<bool> set)
        {
            var t = new ToggleRow { Label = label };
            t.SetSilently(get());
            t.CheckedChanged += (o, e) => { if (loading) return; set(t.Checked); Changed(); };
            refreshers.Add(() => t.SetSilently(get()));
            return Add(t);
        }

        private ColorRow ColorPick(string label, Func<int> get, Action<int> set)
        {
            var c = new ColorRow { Label = label };
            c.SetSilently(Color.FromArgb(get()));
            c.ValueChanged += (o, e) => { if (loading) return; set(Color.FromArgb(255, c.Value).ToArgb()); Changed(); };
            refreshers.Add(() => c.SetSilently(Color.FromArgb(get())));
            return Add(c);
        }

        // ===================================================================== coluna direita

        private void BuildRight()
        {
            var right = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Theme.Bg,
                Padding = new Padding(Theme.P(28), Theme.P(18), Theme.P(28), Theme.P(10))
            };
            Controls.Add(right); right.BringToFront();

            // --- cabecalho
            var header = new Panel { Dock = DockStyle.Top, Height = Theme.P(52), BackColor = Theme.Bg };
            var title = new Brand { Dock = DockStyle.Fill, ShowIcon = false, Text = "Editor de mira", Subtitle = "Tudo que você muda aparece na tela na hora" };
            visibleToggle = new ToggleRow { Label = "Mira na tela", Dock = DockStyle.Right, Width = Theme.P(150) };
            visibleToggle.CheckedChanged += (s, e) => { if (!loading && visibleToggle.Checked != S.Visible) app.ToggleVisible(); };
            updateBtn = new DarkButton { Primary = true, Visible = false, Width = Theme.P(170), Height = Theme.P(34) };
            updateBtn.Click += (s, e) => app.OpenUpdatePage();
            var updateHolder = new Panel { Dock = DockStyle.Right, Width = Theme.P(194), BackColor = Theme.Bg };
            updateHolder.Controls.Add(updateBtn);
            updateHolder.Resize += (s, e) => updateBtn.Location = new Point(0, (updateHolder.Height - updateBtn.Height) / 2);
            header.Controls.Add(title);
            header.Controls.Add(updateHolder); updateHolder.SendToBack();
            header.Controls.Add(visibleToggle); visibleToggle.SendToBack();

            // --- rodape
            var footer = new Panel { Dock = DockStyle.Bottom, Height = Theme.P(30), BackColor = Theme.Bg };
            hint = new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.Faint, Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
            };
            toast = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Text, Font = Theme.Strong, TextAlign = ContentAlignment.MiddleLeft, Visible = false, AutoEllipsis = true };
            footer.Controls.Add(hint); footer.Controls.Add(toast);
            toastTimer = new Timer { Interval = 3200 };
            toastTimer.Tick += (s, e) => { toastTimer.Stop(); toast.Visible = false; hint.Visible = true; };

            // --- galeria
            var galleryArea = new Panel { Dock = DockStyle.Bottom, Height = Theme.P(176), BackColor = Theme.Bg };
            var gHead = new Panel { Dock = DockStyle.Top, Height = Theme.P(46), BackColor = Theme.Bg };
            var gTitle = new SectionHeader { Dock = DockStyle.Fill, Text = "Minhas miras" };
            var del = new DarkButton { Text = "Excluir", Width = Theme.P(92), Dock = DockStyle.Right };
            var saveNew = new DarkButton { Text = "Salvar como nova", Width = Theme.P(150), Dock = DockStyle.Right };
            saveBtn = new DarkButton { Text = "Salvar", Width = Theme.P(96), Dock = DockStyle.Right };
            del.Click += (s, e) => DeletePreset();
            saveNew.Click += (s, e) => SaveAsNew();
            saveBtn.Click += (s, e) => SaveCurrent();
            // ordem: (de fora para dentro) Excluir | gap | Salvar como nova | gap | Salvar | titulo
            gHead.Controls.Add(gTitle);
            AddDockRight(gHead, del);
            AddDockRight(gHead, Spacer(Theme.P(8)));
            AddDockRight(gHead, saveNew);
            AddDockRight(gHead, Spacer(Theme.P(8)));
            AddDockRight(gHead, saveBtn);
            gTitle.BringToFront();
            foreach (Control c in gHead.Controls) if (c is DarkButton) { c.Dock = DockStyle.Right; }
            gHead.Padding = new Padding(0, Theme.P(6), 0, Theme.P(6));

            gallery = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, BackColor = Theme.Bg, AutoScroll = true, WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, Theme.P(2), 0, 0)
            };
            galleryArea.Controls.Add(gallery); galleryArea.Controls.Add(gHead);
            gallery.BringToFront();

            // --- previa
            var previewArea = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            preview = new PreviewPanel { Dock = DockStyle.Fill };
            var tools = new Panel { Dock = DockStyle.Bottom, Height = Theme.P(60), BackColor = Theme.Bg };
            var zoom = new SliderRow { Label = "Zoom da prévia", Minimum = 1, Maximum = 16, Suffix = "x", Width = Theme.P(260), Location = new Point(0, Theme.P(6)) };
            zoom.SetSilently(S.PreviewZoom);
            zoom.ValueChanged += (s, e) => { S.PreviewZoom = zoom.Value; preview.Zoom = zoom.Value; preview.Invalidate(); };
            tools.Controls.Add(zoom);
            string[] names = { "Escuro", "Cinza", "Claro" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = new DarkButton { Text = names[i], Width = Theme.P(76), Height = Theme.P(30) };
                b.Click += (s, e) => { S.PreviewBackground = idx; UpdateBgButtons(); };
                bgButtons[i] = b; tools.Controls.Add(b);
            }
            tools.Resize += (s, e) =>
            {
                int x = tools.Width;
                for (int i = 2; i >= 0; i--) { x -= bgButtons[i].Width; bgButtons[i].Location = new Point(x, Theme.P(22)); x -= Theme.P(6); }
            };
            previewArea.Controls.Add(preview); previewArea.Controls.Add(tools);
            preview.BringToFront();

            // montagem: de fora para dentro
            right.Controls.Add(header); header.BringToFront();
            right.Controls.Add(footer); footer.BringToFront();
            right.Controls.Add(galleryArea); galleryArea.BringToFront();
            var gap1 = new Panel { Dock = DockStyle.Bottom, Height = Theme.P(10), BackColor = Theme.Bg };
            right.Controls.Add(gap1); gap1.BringToFront();
            var gap2 = new Panel { Dock = DockStyle.Top, Height = Theme.P(14), BackColor = Theme.Bg };
            right.Controls.Add(gap2); gap2.BringToFront();
            right.Controls.Add(previewArea); previewArea.BringToFront();

            preview.Zoom = Renderer.Clamp(S.PreviewZoom, 1, 16);
            UpdateBgButtons();
            UpdateHint();
            if (app.UpdateTag != null) ShowUpdate();
        }

        private static Panel Spacer(int w) { return new Panel { Width = w, Dock = DockStyle.Right, BackColor = Theme.Bg }; }

        private static void AddDockRight(Control parent, Control c)
        {
            c.Dock = DockStyle.Right;
            parent.Controls.Add(c);
            c.BringToFront();
        }

        private void UpdateBgButtons()
        {
            int bg = Renderer.Clamp(S.PreviewBackground, 0, 2);
            for (int i = 0; i < 3; i++) { bgButtons[i].Primary = i == bg; bgButtons[i].Invalidate(); }
            preview.Canvas = Canvases[bg];
            preview.Invalidate();
        }

        // ===================================================================== estado

        private void Changed()
        {
            app.Changed();
            UpdatePreview();
        }

        public void RefreshAll()
        {
            loading = true;
            try
            {
                foreach (var r in refreshers) r();
                visibleToggle.SetSilently(S.Visible);
                FillMonitors();
            }
            finally { loading = false; }
            UpdatePreview();
        }

        private void FillMonitors()
        {
            monitorCombo.Items.Clear();
            monitorCombo.Items.Add("Monitor principal");
            var all = Screen.AllScreens;
            for (int i = 0; i < all.Length; i++)
                monitorCombo.Items.Add("Monitor " + (i + 1) + "  ·  " + all[i].Bounds.Width + "×" + all[i].Bounds.Height +
                                       (all[i].Primary ? "  (principal)" : ""));
            int sel = S.Monitor + 1;
            monitorCombo.SelectedIndex = sel >= 0 && sel < monitorCombo.Items.Count ? sel : 0;
        }

        private void UpdatePreview()
        {
            var old = previewBmp;
            previewBmp = app.RenderBitmap(C);
            preview.Image = previewBmp;
            preview.Invalidate();
            old?.Dispose();
            UpdateTiles();
        }

        private bool IsDirty()
        {
            if (S.PresetIndex < 0 || S.PresetIndex >= S.Presets.Count) return true;
            var p = S.Presets[S.PresetIndex];
            return p.ToShareCode() != C.ToShareCode() || p.UseImage != C.UseImage || p.ImageFile != C.ImageFile;
        }

        private void UpdateTiles()
        {
            bool dirty = IsDirty();
            foreach (var t in tiles)
            {
                bool sel = t.Index == S.PresetIndex;
                if (t.Selected != sel || t.Dirty != (sel && dirty)) { t.Selected = sel; t.Dirty = sel && dirty; t.Invalidate(); }
            }
            saveBtn.Primary = dirty;
            saveBtn.Invalidate();
        }

        private void RebuildGallery()
        {
            gallery.SuspendLayout();
            foreach (var t in tiles) { t.Thumb?.Dispose(); t.Dispose(); }
            tiles.Clear();
            gallery.Controls.Clear();
            for (int i = 0; i < S.Presets.Count; i++)
            {
                var p = S.Presets[i];
                var t = new PresetTile { Index = i, Title = p.Name, Thumb = app.RenderBitmap(p), Margin = new Padding(0, 0, Theme.P(10), 0) };
                t.Click += (s, e) => { app.LoadPreset(((PresetTile)s).Index); RefreshAll(); };
                tiles.Add(t);
                gallery.Controls.Add(t);
            }
            gallery.ResumeLayout(true);
            UpdateTiles();
        }

        // ===================================================================== acoes

        private void SaveCurrent()
        {
            int i = S.PresetIndex;
            if (i < 0 || i >= S.Presets.Count) { SaveAsNew(); return; }
            C.Name = S.Presets[i].Name;
            S.Presets[i] = C.Clone();
            app.Changed();
            RebuildGallery();
            Toast("Mira \"" + C.Name + "\" salva");
        }

        private void SaveAsNew()
        {
            using (var d = new NameDialog("Salvar como nova", "Nome da mira", "Minha mira " + (S.Presets.Count + 1)))
            {
                if (d.ShowDialog(this) != DialogResult.OK || d.Value.Length == 0) return;
                C.Name = d.Value;
                S.Presets.Add(C.Clone());
                S.PresetIndex = S.Presets.Count - 1;
            }
            app.Changed();
            RebuildGallery();
            if (tiles.Count > 0) gallery.ScrollControlIntoView(tiles[tiles.Count - 1]);
            Toast("Nova mira salva");
        }

        private void DeletePreset()
        {
            int i = S.PresetIndex;
            if (i < 0 || i >= S.Presets.Count) return;
            if (S.Presets.Count <= 1) { Toast("Precisa ficar pelo menos uma mira"); return; }
            using (var d = new ConfirmDialog("Excluir mira", "Excluir \"" + S.Presets[i].Name + "\"? Isso não pode ser desfeito.", "Excluir"))
                if (d.ShowDialog(this) != DialogResult.OK) return;
            S.Presets.RemoveAt(i);
            app.LoadPreset(Math.Min(i, S.Presets.Count - 1));
            RebuildGallery();
            RefreshAll();
            Toast("Mira excluída");
        }

        private void PickImage()
        {
            using (var d = new OpenFileDialog
            {
                Title = "Escolher imagem da mira",
                Filter = "Imagem PNG (fundo transparente)|*.png|Todas as imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif"
            })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    app.SetImageFromFile(d.FileName);
                    RefreshAll();
                    Toast("Imagem aplicada");
                }
                catch (Exception ex) { Toast("Não deu para usar a imagem: " + ex.Message); }
            }
        }

        private void CopyCode()
        {
            try { Clipboard.SetText(C.ToShareCode()); Toast("Código copiado"); }
            catch { Toast("Não foi possível copiar"); }
        }

        private void PasteCode()
        {
            Crosshair c = null;
            try { if (Clipboard.ContainsText()) Crosshair.TryParseShareCode(Clipboard.GetText(), out c); } catch { }
            if (c == null) { Toast("Nenhum código de mira copiado"); return; }
            S.Current = c;
            app.Changed();
            RefreshAll();
            Toast("Mira importada. Use \"Salvar como nova\" para guardar");
        }

        public void UpdateHint()
        {
            hint.Text = S.HotkeyToggle + "  mostrar/ocultar   ·   " + S.HotkeyNext + "  próxima   ·   " + S.HotkeyPrev + "  anterior   ·   " +
                        S.HotkeyEditor + "  editor";
        }

        public void ShowUpdate()
        {
            updateBtn.Text = "Baixar " + app.UpdateTag;
            updateBtn.Visible = true;
        }

        private void ExportBackup()
        {
            using (var d = new SaveFileDialog
            {
                Title = "Exportar backup das miras",
                Filter = "Backup do Crosshair Free (*.json)|*.json",
                FileName = "crosshair-free-backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json"
            })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { Backup.Export(S, d.FileName); Toast(S.Presets.Count + " miras exportadas"); }
                catch (Exception ex) { Toast("Erro ao exportar: " + ex.Message); }
            }
        }

        private void ImportBackup()
        {
            using (var d = new OpenFileDialog { Title = "Importar backup das miras", Filter = "Backup do Crosshair Free (*.json)|*.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int profs;
                    int n = Backup.Import(S, d.FileName, out profs);
                    app.ScheduleSave();
                    RebuildGallery();
                    Toast(n + " miras e " + profs + " perfis importados");
                }
                catch (Exception ex) { Toast("Arquivo inválido: " + ex.Message); }
            }
        }

        public void Toast(string msg)
        {
            toast.Text = "●  " + msg;
            hint.Visible = false; toast.Visible = true;
            toastTimer.Stop(); toastTimer.Start();
        }

        // ===================================================================== janela

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitle(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Theme.DarkScroll(left);
            Theme.DarkScroll(gallery);
            if (app.HotkeyProblem != null) Toast(app.HotkeyProblem);
#if UITEST
            if (Environment.GetEnvironmentVariable("UISCROLL") == "1") Shown += (s2, e2) => left.AutoScrollPosition = new Point(0, 5000);
            if (Environment.GetEnvironmentVariable("UITOAST") == "1") Toast("Código copiado");
            if (Environment.GetEnvironmentVariable("UIDIALOG") == "profiles") Shown += (s4, e4) => BeginInvoke((Action)(() => { using (var d = new ProfilesDialog(app)) d.ShowDialog(this); }));
            if (Environment.GetEnvironmentVariable("UIDIALOG") == "hotkeys") Shown += (s5, e5) => BeginInvoke((Action)(() => { using (var d = new HotkeysDialog(app)) d.ShowDialog(this); }));
            if (Environment.GetEnvironmentVariable("UICOLOR") == "1") Shown += (s3, e3) => BeginInvoke((Action)(() => { using (var d = new ColorPickerDialog(Color.Red)) d.ShowDialog(this); }));
#endif
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!app.Exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                app.EditorHidden();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                previewBmp?.Dispose();
                foreach (var t in tiles) t.Thumb?.Dispose();
                toastTimer?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

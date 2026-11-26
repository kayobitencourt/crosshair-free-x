using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CrosshairFree
{
    // ===================================================================== perfis por jogo

    internal sealed class ProfilesDialog : DarkDialog
    {
        private readonly App app;
        private readonly DarkList list;
        private readonly DarkCombo presetCombo;
        private readonly DarkButton removeBtn;
        private bool loading;

        private AppSettings S { get { return app.S; } }

        public ProfilesDialog(App app) : base("Perfis por jogo")
        {
            this.app = app;
            ClientSize = new Size(Theme.P(540), Theme.P(470));
            int x = Theme.P(22), w = ClientSize.Width - 2 * x, y = Theme.P(18);

            var title = new Brand { ShowIcon = false, Text = "Perfis por jogo", Subtitle = "", Location = new Point(x, y - Theme.P(14)), Width = w, Height = Theme.P(44) };
            Controls.Add(title);
            y += Theme.P(30);
            var note = new NoteText
            {
                Text = "Quando um destes jogos estiver em foco, a mira troca sozinha para a mira escolhida. " +
                       "Eles também contam como jogo na opção \"Mostrar só quando estiver jogando\".",
                Location = new Point(x, y), Width = w, Height = Theme.P(40)
            };
            Controls.Add(note);
            y += note.Height + Theme.P(8);

            list = new DarkList
            {
                Location = new Point(x, y), Size = new Size(w, Theme.P(190)),
                EmptyText = "Nenhum jogo adicionado ainda.\nAbra o jogo e use \"Adicionar jogo aberto\".",
                MainText = o => ((GameProfile)o).Exe + ".exe",
                SubText = o =>
                {
                    var p = (GameProfile)o;
                    return S.FindPreset(p.Preset) >= 0 ? "→  " + p.Preset : "→  (mira não encontrada)";
                }
            };
            list.SelectedIndexChanged += (s, e) => SyncSelection();
            Controls.Add(list);
            y += list.Height + Theme.P(12);

            int half = (w - Theme.P(10)) / 2;
            var addOpen = new DarkButton { Text = "Adicionar jogo aberto…", Location = new Point(x, y), Width = half };
            var browse = new DarkButton { Text = "Procurar .exe…", Location = new Point(x + half + Theme.P(10), y), Width = half };
            addOpen.Click += (s, e) => AddFromOpen();
            browse.Click += (s, e) => AddFromFile();
            Controls.Add(addOpen); Controls.Add(browse);
            y += addOpen.Height + Theme.P(16);

            var lbl = new Label { Text = "Mira para o jogo selecionado", Location = new Point(x, y), AutoSize = true, ForeColor = Theme.Muted, BackColor = Color.Transparent };
            Controls.Add(lbl);
            y += Theme.P(22);
            presetCombo = new DarkCombo { Location = new Point(x, y), Width = w - Theme.P(110) };
            removeBtn = new DarkButton { Text = "Remover", Location = new Point(x + w - Theme.P(100), y - Theme.P(4)), Width = Theme.P(100) };
            presetCombo.SelectedIndexChanged += (s, e) =>
            {
                var p = list.SelectedItem as GameProfile;
                if (loading || p == null || presetCombo.SelectedIndex < 0) return;
                p.Preset = S.Presets[presetCombo.SelectedIndex].Name;
                list.Invalidate();
                app.ScheduleSave();
            };
            removeBtn.Click += (s, e) => Remove();
            Controls.Add(presetCombo); Controls.Add(removeBtn);

            var close = new DarkButton { Text = "Fechar", Primary = true, DialogResult = DialogResult.OK, Width = Theme.P(110) };
            close.Location = new Point(ClientSize.Width - x - close.Width, ClientSize.Height - Theme.P(20) - close.Height);
            Controls.Add(close);
            AcceptButton = close; CancelButton = close;

            foreach (var p in S.Presets) presetCombo.Items.Add(p.Name);
            Reload(0);
        }

        private void Reload(int select)
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var p in S.Profiles) list.Items.Add(p);
            list.EndUpdate();
            if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(select, list.Items.Count - 1));
            SyncSelection();
            list.Invalidate();
        }

        private void SyncSelection()
        {
            var p = list.SelectedItem as GameProfile;
            loading = true;
            presetCombo.Enabled = p != null;
            removeBtn.Enabled = p != null;
            presetCombo.SelectedIndex = p == null ? -1 : S.FindPreset(p.Preset);
            loading = false;
        }

        private void Add(string exe)
        {
            exe = GameProfile.Normalize(exe);
            if (exe.Length == 0) return;
            int i = S.Profiles.FindIndex(p => p.Exe == exe);
            if (i < 0)
            {
                string preset = S.PresetIndex >= 0 && S.PresetIndex < S.Presets.Count ? S.Presets[S.PresetIndex].Name : S.Presets[0].Name;
                S.Profiles.Add(new GameProfile { Exe = exe, Preset = preset });
                i = S.Profiles.Count - 1;
                app.ScheduleSave();
            }
            Reload(i);
        }

        private void AddFromOpen()
        {
            using (var d = new ProcessPickerDialog())
                if (d.ShowDialog(this) == DialogResult.OK && d.Selected != null) Add(d.Selected);
        }

        private void AddFromFile()
        {
            using (var d = new OpenFileDialog { Title = "Escolher o .exe do jogo", Filter = "Programas (*.exe)|*.exe" })
                if (d.ShowDialog(this) == DialogResult.OK) Add(d.FileName);
        }

        private void Remove()
        {
            int i = list.SelectedIndex;
            if (i < 0) return;
            S.Profiles.RemoveAt(i);
            app.ScheduleSave();
            Reload(i);
        }
    }

    internal sealed class ProcessPickerDialog : DarkDialog
    {
        private readonly DarkList list;
        public string Selected { get; private set; }

        public ProcessPickerDialog() : base("Adicionar jogo aberto")
        {
            ClientSize = new Size(Theme.P(520), Theme.P(430));
            int x = Theme.P(22), w = ClientSize.Width - 2 * x;
            var note = new NoteText
            {
                Text = "Escolha o jogo na lista de janelas abertas. Se ele não aparecer, abra o jogo e clique em Atualizar.",
                Location = new Point(x, Theme.P(18)), Width = w, Height = Theme.P(36)
            };
            Controls.Add(note);
            list = new DarkList
            {
                Location = new Point(x, Theme.P(60)), Size = new Size(w, Theme.P(290)),
                EmptyText = "Nenhuma janela encontrada.",
                MainText = o => ((string[])o)[1],
                SubText = o => ((string[])o)[0] + ".exe"
            };
            list.DoubleClick += (s, e) => { if (list.SelectedItem != null) { Selected = ((string[])list.SelectedItem)[0]; DialogResult = DialogResult.OK; } };
            Controls.Add(list);

            var refresh = new DarkButton { Text = "Atualizar", Width = Theme.P(110) };
            refresh.Location = new Point(x, ClientSize.Height - Theme.P(20) - refresh.Height);
            refresh.Click += (s, e) => Fill();
            Controls.Add(refresh);

            var ok = new DarkButton { Text = "Adicionar", Primary = true, Width = Theme.P(110) };
            var cancel = new DarkButton { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = Theme.P(110) };
            ok.Location = new Point(ClientSize.Width - x - ok.Width, refresh.Top);
            cancel.Location = new Point(ok.Left - Theme.P(10) - cancel.Width, refresh.Top);
            ok.Click += (s, e) =>
            {
                if (list.SelectedItem == null) return;
                Selected = ((string[])list.SelectedItem)[0];
                DialogResult = DialogResult.OK;
            };
            Controls.Add(cancel); Controls.Add(ok);
            AcceptButton = ok; CancelButton = cancel;
            Fill();
        }

        private void Fill()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var w in App.OpenWindows()) list.Items.Add(w);
            list.EndUpdate();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            list.Invalidate();
        }
    }

    // ===================================================================== atalhos

    internal sealed class HotkeysDialog : DarkDialog
    {
        private readonly App app;
        private readonly HotkeyBox toggle, next, prev, editor;
        private readonly NoteText msg;

        public HotkeysDialog(App app) : base("Atalhos")
        {
            this.app = app;
            ClientSize = new Size(Theme.P(460), Theme.P(400));
            int x = Theme.P(22), w = ClientSize.Width - 2 * x, y = Theme.P(4);

            Controls.Add(new Brand { ShowIcon = false, Text = "Atalhos", Subtitle = "", Location = new Point(x, y), Width = w, Height = Theme.P(44) });
            y += Theme.P(44);
            Controls.Add(new NoteText
            {
                Text = "Clique num campo e pressione a combinação. Backspace apaga o atalho; Esc cancela.",
                Location = new Point(x, y), Width = w, Height = Theme.P(34)
            });
            y += Theme.P(42);

            toggle = Row("Mostrar/ocultar a mira", app.S.HotkeyToggle, x, w, ref y);
            next = Row("Próxima mira", app.S.HotkeyNext, x, w, ref y);
            prev = Row("Mira anterior", app.S.HotkeyPrev, x, w, ref y);
            editor = Row("Abrir o editor", app.S.HotkeyEditor, x, w, ref y);

            msg = new NoteText { Location = new Point(x, y + Theme.P(4)), Width = w, Height = Theme.P(36) };
            Controls.Add(msg);

            var reset = new DarkButton { Text = "Restaurar padrão", Width = Theme.P(140) };
            reset.Location = new Point(x, ClientSize.Height - Theme.P(20) - reset.Height);
            reset.Click += (s, e) =>
            {
                toggle.Value = HotkeySpec.Default(Keys.F1); next.Value = HotkeySpec.Default(Keys.F2);
                editor.Value = HotkeySpec.Default(Keys.F3); prev.Value = HotkeySpec.Default(Keys.F4);
                msg.Text = "";
            };
            Controls.Add(reset);

            var save = new DarkButton { Text = "Salvar", Primary = true, Width = Theme.P(100) };
            var cancel = new DarkButton { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = Theme.P(100) };
            save.Location = new Point(ClientSize.Width - x - save.Width, reset.Top);
            cancel.Location = new Point(save.Left - Theme.P(10) - cancel.Width, reset.Top);
            save.Click += (s, e) => Save();
            Controls.Add(cancel); Controls.Add(save);
            CancelButton = cancel;

            // enquanto grava, os atalhos globais ficam desligados (senao eles "comem" as teclas)
            app.SuspendHotkeys();
            FormClosed += (s, e) => app.ApplyHotkeys();
        }

        private HotkeyBox Row(string label, HotkeySpec v, int x, int w, ref int y)
        {
            var l = new Label { Text = label, Location = new Point(x, y + Theme.P(8)), AutoSize = true, ForeColor = Theme.Text, BackColor = Color.Transparent };
            var b = new HotkeyBox { Value = v.Clone(), Location = new Point(x + w - Theme.P(210), y), Width = Theme.P(210) };
            Controls.Add(l); Controls.Add(b);
            y += b.Height + Theme.P(10);
            return b;
        }

        private void Save()
        {
            var all = new[] { toggle.Value, next.Value, prev.Value, editor.Value };
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                    if (all[i].SameAs(all[j])) { msg.Text = "Dois atalhos estão iguais (" + all[i] + "). Troque um deles."; return; }
            app.S.HotkeyToggle = toggle.Value.Clone();
            app.S.HotkeyNext = next.Value.Clone();
            app.S.HotkeyPrev = prev.Value.Clone();
            app.S.HotkeyEditor = editor.Value.Clone();
            app.ScheduleSave();
            DialogResult = DialogResult.OK;
        }
    }
}

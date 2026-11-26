using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;

namespace CrosshairFree
{
    [DataContract]
    public sealed class AppSettings
    {
        [DataMember] public Crosshair Current;
        [DataMember] public List<Crosshair> Presets;
        [DataMember] public int PresetIndex;

        [DataMember] public bool Visible;
        [DataMember] public int Monitor;      // -1 = monitor principal
        [DataMember] public int OffsetX;
        [DataMember] public int OffsetY;

        [DataMember] public bool HideOnRightClick;
        [DataMember] public bool Bloom;
        [DataMember] public int BloomAmount;

        [DataMember] public int PreviewZoom;
        [DataMember] public int PreviewBackground;
        [DataMember] public bool TrayTipShown;

        // Jogos
        [DataMember] public bool OnlyInGame;
        [DataMember] public List<GameProfile> Profiles;

        // Atalhos
        [DataMember] public HotkeySpec HotkeyToggle;
        [DataMember] public HotkeySpec HotkeyNext;
        [DataMember] public HotkeySpec HotkeyPrev;
        [DataMember] public HotkeySpec HotkeyEditor;

        // Atualizacoes
        [DataMember] public bool CheckUpdates;

        public AppSettings() { SetDefaults(); }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext _) { SetDefaults(); }

        private void SetDefaults()
        {
            Current = null; Presets = null; PresetIndex = 0;
            Visible = true; Monitor = -1; OffsetX = 0; OffsetY = 0;
            HideOnRightClick = false; Bloom = false; BloomAmount = 4;
            PreviewZoom = 8; PreviewBackground = 1; TrayTipShown = false;
            OnlyInGame = false; Profiles = null;
            HotkeyToggle = HotkeySpec.Default(System.Windows.Forms.Keys.F1);
            HotkeyNext = HotkeySpec.Default(System.Windows.Forms.Keys.F2);
            HotkeyEditor = HotkeySpec.Default(System.Windows.Forms.Keys.F3);
            HotkeyPrev = HotkeySpec.Default(System.Windows.Forms.Keys.F4);
            CheckUpdates = true;
        }

        private void Fix()
        {
            if (Presets == null || Presets.Count == 0) Presets = Crosshair.BuiltInPresets();
            if (PresetIndex < 0 || PresetIndex >= Presets.Count) PresetIndex = 0;
            if (Current == null) Current = Presets[PresetIndex].Clone();
            if (Profiles == null) Profiles = new List<GameProfile>();
            Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Exe));
            if (HotkeyToggle == null) HotkeyToggle = HotkeySpec.Default(System.Windows.Forms.Keys.F1);
            if (HotkeyNext == null) HotkeyNext = HotkeySpec.Default(System.Windows.Forms.Keys.F2);
            if (HotkeyEditor == null) HotkeyEditor = HotkeySpec.Default(System.Windows.Forms.Keys.F3);
            if (HotkeyPrev == null) HotkeyPrev = HotkeySpec.Default(System.Windows.Forms.Keys.F4);
        }

        public int FindPreset(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            return Presets.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairFree"); }
        }
        public static string FilePath { get { return Path.Combine(Dir, "settings.json"); } }
        public static string ImagesDir { get { return Path.Combine(Dir, "images"); } }

        public static AppSettings Load()
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(FilePath)) s = Json.Deserialize<AppSettings>(File.ReadAllBytes(FilePath));
            }
            catch
            {
                try { File.Copy(FilePath, FilePath + ".corrompido", true); } catch { }
            }
            if (s == null) s = new AppSettings();
            s.Fix();
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var tmp = FilePath + ".tmp";
                File.WriteAllBytes(tmp, Json.Serialize(this, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch { /* sem disco/sem permissao: so nao salva */ }
        }
    }

    /// <summary>Associa um jogo (nome do processo, sem .exe) a uma mira salva.</summary>
    [DataContract]
    public sealed class GameProfile
    {
        [DataMember] public string Exe;
        [DataMember] public string Preset;

        public static string Normalize(string exeOrName)
        {
            if (string.IsNullOrWhiteSpace(exeOrName)) return "";
            var n = Path.GetFileName(exeOrName.Trim());
            if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            return n.ToLowerInvariant();
        }
    }

    /// <summary>Combinacao de teclas de um atalho global.</summary>
    [DataContract]
    public sealed class HotkeySpec
    {
        public const int Alt = 1, Ctrl = 2, Shift = 4;

        [DataMember] public int Mods;
        [DataMember] public int Key;

        public static HotkeySpec Default(System.Windows.Forms.Keys k) { return new HotkeySpec { Mods = Ctrl | Shift, Key = (int)k }; }

        public bool IsEmpty { get { return Key == 0; } }

        public HotkeySpec Clone() { return new HotkeySpec { Mods = Mods, Key = Key }; }

        public bool SameAs(HotkeySpec o) { return o != null && o.Mods == Mods && o.Key == Key && !IsEmpty; }

        public override string ToString()
        {
            if (IsEmpty) return "Nenhum";
            var parts = new List<string>();
            if ((Mods & Ctrl) != 0) parts.Add("Ctrl");
            if ((Mods & Alt) != 0) parts.Add("Alt");
            if ((Mods & Shift) != 0) parts.Add("Shift");
            parts.Add(KeyName((System.Windows.Forms.Keys)Key));
            return string.Join("+", parts);
        }

        public static string KeyName(System.Windows.Forms.Keys k)
        {
            if (k >= System.Windows.Forms.Keys.D0 && k <= System.Windows.Forms.Keys.D9) return ((int)(k - System.Windows.Forms.Keys.D0)).ToString();
            if (k >= System.Windows.Forms.Keys.NumPad0 && k <= System.Windows.Forms.Keys.NumPad9) return "Num " + (int)(k - System.Windows.Forms.Keys.NumPad0);
            switch (k)
            {
                case System.Windows.Forms.Keys.Prior: return "PageUp";
                case System.Windows.Forms.Keys.Next: return "PageDown";
                case System.Windows.Forms.Keys.Oemtilde: return "'";
                case System.Windows.Forms.Keys.OemMinus: return "-";
                case System.Windows.Forms.Keys.Oemplus: return "=";
                case System.Windows.Forms.Keys.Oemcomma: return ",";
                case System.Windows.Forms.Keys.OemPeriod: return ".";
                case System.Windows.Forms.Keys.Add: return "Num +";
                case System.Windows.Forms.Keys.Subtract: return "Num -";
                case System.Windows.Forms.Keys.Multiply: return "Num *";
                case System.Windows.Forms.Keys.Divide: return "Num /";
                case System.Windows.Forms.Keys.Insert: return "Insert";
                case System.Windows.Forms.Keys.Delete: return "Delete";
                default: return k.ToString();
            }
        }
    }
}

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

        public AppSettings() { SetDefaults(); }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext _) { SetDefaults(); }

        private void SetDefaults()
        {
            Current = null; Presets = null; PresetIndex = 0;
            Visible = true; Monitor = -1; OffsetX = 0; OffsetY = 0;
            HideOnRightClick = false; Bloom = false; BloomAmount = 4;
            PreviewZoom = 8; PreviewBackground = 1; TrayTipShown = false;
        }

        private void Fix()
        {
            if (Presets == null || Presets.Count == 0) Presets = Crosshair.BuiltInPresets();
            if (PresetIndex < 0 || PresetIndex >= Presets.Count) PresetIndex = 0;
            if (Current == null) Current = Presets[PresetIndex].Clone();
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
}

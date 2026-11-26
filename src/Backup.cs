using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;

namespace CrosshairFree
{
    /// <summary>Arquivo de backup: todas as miras, perfis de jogo e imagens PNG embutidas.</summary>
    [DataContract]
    internal sealed class BackupFile
    {
        [DataMember] public string App = "CrosshairFree";
        [DataMember] public int Format = 1;
        [DataMember] public string Created;
        [DataMember] public List<Crosshair> Presets = new List<Crosshair>();
        [DataMember] public List<GameProfile> Profiles = new List<GameProfile>();
        [DataMember] public List<BackupImage> Images = new List<BackupImage>();
    }

    [DataContract]
    internal sealed class BackupImage
    {
        [DataMember] public string Name;
        [DataMember] public string Data; // base64
    }

    internal static class Backup
    {
        public static void Export(AppSettings s, string path)
        {
            var b = new BackupFile { Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in s.Presets)
            {
                var c = p.Clone();
                if (!string.IsNullOrEmpty(c.ImageFile) && File.Exists(c.ImageFile))
                {
                    string n;
                    if (!names.TryGetValue(c.ImageFile, out n))
                    {
                        n = Path.GetFileName(c.ImageFile);
                        names[c.ImageFile] = n;
                        b.Images.Add(new BackupImage { Name = n, Data = Convert.ToBase64String(File.ReadAllBytes(c.ImageFile)) });
                    }
                    c.ImageFile = n;
                }
                else c.ImageFile = null;
                b.Presets.Add(c);
            }
            foreach (var g in s.Profiles) b.Profiles.Add(new GameProfile { Exe = g.Exe, Preset = g.Preset });
            File.WriteAllBytes(path, Json.Serialize(b, true));
        }

        /// <summary>Adiciona as miras/perfis do arquivo. Retorna quantas miras novas entraram.</summary>
        public static int Import(AppSettings s, string path, out int profilesAdded)
        {
            profilesAdded = 0;
            var b = Json.Deserialize<BackupFile>(File.ReadAllBytes(path));
            if (b == null || b.Presets == null) throw new InvalidDataException("Arquivo de backup inválido.");

            var imgMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (b.Images != null && b.Images.Count > 0)
            {
                Directory.CreateDirectory(AppSettings.ImagesDir);
                foreach (var im in b.Images)
                {
                    if (im == null || string.IsNullOrEmpty(im.Name) || string.IsNullOrEmpty(im.Data)) continue;
                    var dest = Path.Combine(AppSettings.ImagesDir, "import_" + DateTime.Now.ToString("yyyyMMddHHmmss") + "_" + Path.GetFileName(im.Name));
                    File.WriteAllBytes(dest, Convert.FromBase64String(im.Data));
                    imgMap[im.Name] = dest;
                }
            }

            int added = 0;
            foreach (var p in b.Presets)
            {
                if (p == null) continue;
                string img;
                p.ImageFile = (!string.IsNullOrEmpty(p.ImageFile) && imgMap.TryGetValue(p.ImageFile, out img)) ? img : null;
                if (p.ImageFile == null) p.UseImage = false;

                int same = s.FindPreset(p.Name);
                if (same >= 0)
                {
                    var e = s.Presets[same];
                    if (e.ToShareCode() == p.ToShareCode() && e.UseImage == p.UseImage) continue; // identica: pula
                    p.Name = UniqueName(s, p.Name + " (importada)");
                }
                s.Presets.Add(p);
                added++;
            }

            if (b.Profiles != null)
                foreach (var g in b.Profiles)
                {
                    if (g == null || string.IsNullOrWhiteSpace(g.Exe)) continue;
                    if (s.Profiles.Exists(x => x.Exe == g.Exe)) continue;
                    s.Profiles.Add(new GameProfile { Exe = GameProfile.Normalize(g.Exe), Preset = g.Preset });
                    profilesAdded++;
                }
            return added;
        }

        private static string UniqueName(AppSettings s, string name)
        {
            string n = name; int i = 2;
            while (s.FindPreset(n) >= 0) n = name + " " + i++;
            return n;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CrosshairFree
{
    /// <summary>Desenho de uma mira. Tudo em pixels fisicos da tela.</summary>
    [DataContract]
    public sealed class Crosshair
    {
        [DataMember] public string Name;

        // Linhas (cruz)
        [DataMember] public bool Lines;
        [DataMember] public int Length;
        [DataMember] public int Thickness;
        [DataMember] public int Gap;
        [DataMember] public bool TStyle;

        // Ponto central
        [DataMember] public bool Dot;
        [DataMember] public int DotSize;
        [DataMember] public bool DotRound;

        // Circulo
        [DataMember] public bool Circle;
        [DataMember] public int CircleRadius;
        [DataMember] public int CircleThickness;

        // Cor (ARGB) e opacidade geral (10-100)
        [DataMember] public int Color;
        [DataMember] public int Opacity;

        // Contorno
        [DataMember] public bool Outline;
        [DataMember] public int OutlineThickness;
        [DataMember] public int OutlineColor;

        // Imagem personalizada (PNG)
        [DataMember] public bool UseImage;
        [DataMember] public string ImageFile;
        [DataMember] public int ImageScale;

        public Crosshair() { SetDefaults(); }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext _) { SetDefaults(); }

        private void SetDefaults()
        {
            Name = "Nova mira";
            Lines = true; Length = 6; Thickness = 2; Gap = 0; TStyle = false;
            Dot = false; DotSize = 2; DotRound = false;
            Circle = false; CircleRadius = 10; CircleThickness = 1;
            Color = unchecked((int)0xFFFF0000); Opacity = 100;
            Outline = true; OutlineThickness = 1; OutlineColor = unchecked((int)0xFF000000);
            UseImage = false; ImageFile = null; ImageScale = 100;
        }

        public Crosshair Clone() { return (Crosshair)MemberwiseClone(); }

        // ---------- Codigo de compartilhamento ----------
        private const string Prefix = "CHF1-";

        public string ToShareCode()
        {
            var c = Clone();
            c.UseImage = false; c.ImageFile = null; // imagens ficam so no seu PC
            return Prefix + Convert.ToBase64String(Json.Serialize(c, false));
        }

        public static bool TryParseShareCode(string code, out Crosshair result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(code)) return false;
            code = code.Trim();
            if (!code.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                var bytes = Convert.FromBase64String(code.Substring(Prefix.Length));
                result = Json.Deserialize<Crosshair>(bytes);
                return result != null;
            }
            catch { return false; }
        }

        // ---------- Miras prontas ----------
        public static List<Crosshair> BuiltInPresets()
        {
            return new List<Crosshair>
            {
                new Crosshair { Name = "Clássica vermelha", Lines = true, Length = 6, Thickness = 2, Gap = 0,
                                Color = Argb(255, 255, 0, 0), Outline = true, OutlineThickness = 1 },
                new Crosshair { Name = "CS verde", Lines = true, Length = 5, Thickness = 1, Gap = 3,
                                Color = Argb(255, 0, 255, 0), Outline = true, OutlineThickness = 1 },
                new Crosshair { Name = "Ponto ciano", Lines = false, Dot = true, DotSize = 4, DotRound = true,
                                Color = Argb(255, 0, 255, 255), Outline = true, OutlineThickness = 1 },
                new Crosshair { Name = "T amarela", Lines = true, TStyle = true, Length = 6, Thickness = 2, Gap = 2,
                                Color = Argb(255, 255, 255, 0), Outline = true, OutlineThickness = 1 },
                new Crosshair { Name = "Círculo + ponto", Lines = false, Dot = true, DotSize = 2, Circle = true,
                                CircleRadius = 12, CircleThickness = 1, Color = Argb(255, 255, 255, 255),
                                Outline = true, OutlineThickness = 1 },
                new Crosshair { Name = "Fina branca", Lines = true, Length = 8, Thickness = 1, Gap = 4, Dot = true, DotSize = 1,
                                Color = Argb(255, 255, 255, 255), Outline = true, OutlineThickness = 1 },
                new Crosshair { Name = "Magenta", Lines = true, Length = 7, Thickness = 2, Gap = 3,
                                Color = Argb(255, 255, 0, 200), Outline = true, OutlineThickness = 1 },
            };
        }

        public static int Argb(int a, int r, int g, int b) { return unchecked((a << 24) | (r << 16) | (g << 8) | b); }
    }

    internal static class Json
    {
        public static byte[] Serialize<T>(T obj, bool indent)
        {
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, indent))
                {
                    ser.WriteObject(w, obj);
                    w.Flush();
                }
                return ms.ToArray();
            }
        }

        public static T Deserialize<T>(byte[] data)
        {
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(data))
                return (T)ser.ReadObject(ms);
        }
    }
}

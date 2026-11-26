using System;
using System.Collections.Generic;

namespace CrosshairFree
{
    /// <summary>Imagem ja escalada, ARGB nao pre-multiplicado.</summary>
    public sealed class ImageLayer
    {
        public int W, H;
        public int[] Argb;
    }

    public sealed class RenderResult
    {
        public int Size;      // largura = altura (sempre par)
        public int Center;    // pixel que deve cair no centro da tela
        public int[] Pixels;  // ARGB pre-multiplicado (formato do DIB 32bpp / Format32bppPArgb)
    }

    /// <summary>
    /// Desenha a mira pixel a pixel (sem GDI+), para ficar nitida e identica em qualquer PC.
    /// </summary>
    public static class Renderer
    {
        public static RenderResult Render(Crosshair c, int bloom, int bloomMax, ImageLayer img)
        {
            int t = Clamp(c.Thickness, 1, 50);
            int len = Clamp(c.Length, 0, 200);
            int gap = Clamp(c.Gap, 0, 200);
            int ds = Clamp(c.DotSize, 1, 50);
            int cr = Clamp(c.CircleRadius, 1, 300);
            int cw = Clamp(c.CircleThickness, 1, 30);
            int o = c.Outline ? Clamp(c.OutlineThickness, 1, 10) : 0;
            bloom = Math.Max(0, bloom);
            bloomMax = Math.Max(bloom, bloomMax);

            int e = 2;
            if (c.Lines) e = Math.Max(e, t / 2 + 1 + gap + bloomMax + len);
            if (c.Dot) e = Math.Max(e, ds / 2 + 1);
            if (c.Circle) e = Math.Max(e, cr + bloomMax + cw + 1);
            if (img != null) e = Math.Max(e, Math.Max(img.W, img.H) / 2 + 1);
            e += o + 3;
            int S = Math.Max(16, 2 * e);
            int ci = S / 2;

            // centro "real" (float) alinhado com a espessura das linhas
            int refT = c.Lines ? t : (c.Dot ? ds : 1);
            float cf = (ci - refT / 2) + refT / 2f;

            var fill = new float[S * S];
            var outl = new float[S * S];

            var rects = new List<int[]>();
            if (c.Lines && len > 0)
            {
                int st = ci - t / 2, en = st + t, g = gap + bloom;
                rects.Add(new[] { en + g, st, len, t });            // direita
                rects.Add(new[] { st - g - len, st, len, t });      // esquerda
                rects.Add(new[] { st, en + g, t, len });            // baixo
                if (!c.TStyle) rects.Add(new[] { st, st - g - len, t, len }); // cima
                if (g == 0) rects.Add(new[] { st, st, t, t });     // miolo quando nao ha espaco
            }
            if (c.Dot && !c.DotRound)
            {
                int sd = ci - ds / 2;
                rects.Add(new[] { sd, sd, ds, ds });
            }

            foreach (var r in rects)
            {
                Rect(fill, S, r[0], r[1], r[2], r[3]);
                if (o > 0) Rect(outl, S, r[0] - o, r[1] - o, r[2] + 2 * o, r[3] + 2 * o);
            }
            if (c.Dot && c.DotRound)
            {
                Disk(fill, S, cf, cf, ds / 2f);
                if (o > 0) Disk(outl, S, cf, cf, ds / 2f + o);
            }
            if (c.Circle)
            {
                float R = cr + bloom;
                Ring(fill, S, cf, cf, R, cw + 0.6f);
                if (o > 0) Ring(outl, S, cf, cf, R, cw + 2 * o + 0.6f);
            }

            // Composicao (pre-multiplicado, em float)
            var pa = new float[S * S]; var pr = new float[S * S]; var pg = new float[S * S]; var pb = new float[S * S];

            if (img != null && img.Argb != null)
            {
                int x0 = (int)Math.Round(cf - img.W / 2f), y0 = (int)Math.Round(cf - img.H / 2f);
                for (int y = 0; y < img.H; y++)
                {
                    int yy = y0 + y; if (yy < 0 || yy >= S) continue;
                    for (int x = 0; x < img.W; x++)
                    {
                        int xx = x0 + x; if (xx < 0 || xx >= S) continue;
                        Over(pa, pr, pg, pb, yy * S + xx, img.Argb[y * img.W + x], 1f);
                    }
                }
            }
            if (o > 0) for (int i = 0; i < S * S; i++) if (outl[i] > 0) Over(pa, pr, pg, pb, i, c.OutlineColor, outl[i]);
            for (int i = 0; i < S * S; i++) if (fill[i] > 0) Over(pa, pr, pg, pb, i, c.Color, fill[i]);

            var px = new int[S * S];
            for (int i = 0; i < px.Length; i++)
            {
                int A = To255(pa[i]); if (A == 0) continue;
                px[i] = unchecked((A << 24) | (To255(pr[i]) << 16) | (To255(pg[i]) << 8) | To255(pb[i]));
            }
            return new RenderResult { Size = S, Center = ci, Pixels = px };
        }

        /// <summary>Multiplica todos os canais (pre-multiplicados) por um fator 0..1 (opacidade).</summary>
        public static int[] WithOpacity(int[] src, float f)
        {
            if (f >= 0.999f) return src;
            var dst = new int[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                uint p = unchecked((uint)src[i]); if (p == 0) continue;
                int a = (int)(((p >> 24) & 255) * f + 0.5f), r = (int)(((p >> 16) & 255) * f + 0.5f);
                int g = (int)(((p >> 8) & 255) * f + 0.5f), b = (int)((p & 255) * f + 0.5f);
                dst[i] = unchecked((a << 24) | (r << 16) | (g << 8) | b);
            }
            return dst;
        }

        private static void Over(float[] pa, float[] pr, float[] pg, float[] pb, int i, int argb, float cov)
        {
            uint u = unchecked((uint)argb);
            float a = ((u >> 24) & 255) / 255f * cov; if (a <= 0) return;
            float r = ((u >> 16) & 255) / 255f, g = ((u >> 8) & 255) / 255f, b = (u & 255) / 255f;
            float k = 1 - a;
            pa[i] = a + pa[i] * k; pr[i] = r * a + pr[i] * k; pg[i] = g * a + pg[i] * k; pb[i] = b * a + pb[i] * k;
        }

        private static void Rect(float[] m, int S, int x, int y, int w, int h)
        {
            int x1 = Math.Min(S, x + w), y1 = Math.Min(S, y + h);
            for (int yy = Math.Max(0, y); yy < y1; yy++)
                for (int xx = Math.Max(0, x); xx < x1; xx++)
                    m[yy * S + xx] = 1f;
        }

        private static void Disk(float[] m, int S, float cx, float cy, float R)
        {
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float cov = Clamp01(R + 0.5f - (float)Math.Sqrt(dx * dx + dy * dy));
                    int i = y * S + x; if (cov > m[i]) m[i] = cov;
                }
        }

        private static void Ring(float[] m, int S, float cx, float cy, float R, float w)
        {
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    float cov = Clamp01(w / 2f + 0.5f - Math.Abs(d - R));
                    int i = y * S + x; if (cov > m[i]) m[i] = cov;
                }
        }

        private static int To255(float v) { int i = (int)(v * 255f + 0.5f); return i < 0 ? 0 : (i > 255 ? 255 : i); }
        private static float Clamp01(float v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}

// The picture of the ogre-faced spider's net on the victim's screen, painted in code: a dense sheet of silk stretched across the view like
// cloth (soft folds, a sagging edge), over and under a mesh of fine tangled threads with small gaps. No Unity types and old C# only, so the
// same file also makes the preview pictures outside the game.
using System;

namespace SpiderCocoon
{
    public static class OgreNetArt
    {
        // Straight-alpha RGBA, w*h*4 floats. murk = how solid the dim film behind the silk is (1 = nothing shows through).
        public static float[] Paint(int w, int h, float murk, int seed)
        {
            float[] px = new float[w * h * 4];
            for (int i = 0; i < px.Length; i += 4)
            {
                px[i] = 0.07f;
                px[i + 1] = 0.075f;
                px[i + 2] = 0.095f;
                px[i + 3] = murk;
            }
            Random r = new Random(seed);
            float u = h / 576f;   // sizes below are for a picture 576 high

            // the mesh behind the sheet: soft patches of felted silk, three sizes of irregular net, then long threads sweeping through it
            Haze(px, w, h, u, seed);
            Mesh(px, w, h, r, u, 8f * u, 0.42f * u, 0.36f, 0.62f);
            Mesh(px, w, h, r, u, 19f * u, 0.55f * u, 0.45f, 0.75f);
            Mesh(px, w, h, r, u, 52f * u, 0.85f * u, 0.48f, 0.92f);
            for (int i = 0; i < 520; i++)
                Thread(px, w, h, r, Rand(r, -0.1f, 1.1f) * w, Rand(r, -0.1f, 1.1f) * h, Rand(r, -3.2f, 3.2f), 14f * u,
                    r.Next(5, 18), 0.45f * u, Rand(r, 0.2f, 0.55f), 0.85f);
            // bundles of strands pulled the same way
            for (int k = 0; k < 26; k++)
            {
                float x = Rand(r, 0f, 1f) * w, y = Rand(r, 0f, 1f) * h, angle = Rand(r, -1.2f, 1.2f);
                for (int i = 0; i < 7; i++)
                    Thread(px, w, h, r, x + Rand(r, -30f, 30f) * u, y + Rand(r, -30f, 30f) * u, angle + Rand(r, -0.18f, 0.18f),
                        40f * u, r.Next(3, 9), 0.5f * u, Rand(r, 0.25f, 0.6f), 0.95f);
            }

            Cloth(px, w, h, r, u, seed);

            // hairs lying along the sheet, some lighter and some darker than it
            for (int i = 0; i < 2600; i++)
            {
                float t = Rand(r, -0.05f, 1.05f), v = Rand(r, 0.03f, 0.97f);
                float t2 = t + Rand(r, 0.01f, 0.06f), v2 = v + Rand(r, -0.04f, 0.04f);
                Stroke(px, w, h, t * w, Across(t, v, h), t2 * w, Across(t2, v2, h), 0.45f * u, Rand(r, 0.12f, 0.4f),
                    r.Next(3) == 0 ? 0.3f : Rand(r, 0.75f, 1f));
            }

            // loose threads running off both edges of the sheet into the mesh
            for (int i = 0; i < 420; i++)
            {
                float t = Rand(r, 0f, 1f);
                bool top = r.Next(2) == 0;
                float angle = (top ? -1f : 1f) * Rand(r, 0.3f, 2.8f);
                Thread(px, w, h, r, t * w, Across(t, top ? 0.02f : 0.98f, h), angle, 16f * u, r.Next(2, 8), 0.55f * u, Rand(r, 0.35f, 0.75f), 0.95f);
            }
            return px;
        }

        // height on screen of the point v (0 = top edge, 1 = bottom edge) across the sheet, t = 0..1 along it
        private static float Across(float t, float v, int h)
        {
            float sag = 4f * t * (1f - t);
            float top = 0.13f + 0.16f * sag - 0.04f * t, bottom = 0.82f - 0.22f * t + 0.09f * sag;
            return h * (top + (bottom - top) * v);
        }

        // the sheet itself: nearly solid cloth with folds that follow its sag, a fine grain and a lit upper edge
        private static void Cloth(float[] px, int w, int h, Random r, float u, int seed)
        {
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)w;
                float top = Across(t, 0f, h) + (Noise(x / (23f * u), 0.5f, seed) - 0.5f) * 9f * u;
                float bottom = Across(t, 1f, h) + (Noise(x / (31f * u), 7.5f, seed) - 0.5f) * 22f * u;
                int y0 = Math.Max(0, (int)top), y1 = Math.Min(h - 1, (int)bottom);
                for (int y = y0; y <= y1; y++)
                {
                    float v = (y - top) / (bottom - top);
                    // two long soft folds and finer creases that follow the sag, then the grain of the silk
                    float warp = Noise(t * 3f, v * 2f, seed);
                    float fold = (float)Math.Sin(v * 8f + 3f * warp) * 0.08f + (float)Math.Sin(v * 23f + 7f * warp) * 0.035f
                        + (Noise(t * 5f, v * 6f, seed + 1) - 0.5f) * 0.18f;
                    float grain = (Noise(x / (1.6f * u), y / (1.6f * u), seed + 2) - 0.5f) * 0.34f
                        + (Noise(x / (45f * u), y / (2.8f * u), seed + 3) - 0.5f) * 0.12f;
                    float rim = Math.Max(0f, 1f - (y - top) / (11f * u)) * 0.34f;
                    float light = 0.66f - 0.14f * v + fold + grain + rim;
                    // thinner towards the lower edge, and thin patches where the mesh behind shows
                    float a = 0.95f - 0.35f * Math.Max(0f, v - 0.72f) / 0.28f - Math.Max(0f, Noise(t * 11f, v * 7f, seed + 4) - 0.66f) * 0.9f;
                    a *= Math.Min(1f, Math.Min(y - top, bottom - y) / (3f * u) + 0.2f);
                    Lay(px, (y * w + x) * 4, a, light);
                }
            }
        }

        // thin clumps of felted silk behind the threads
        private static void Haze(float[] px, int w, int h, float u, int seed)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float n = Noise(x / (120f * u), y / (80f * u), seed + 5) * 0.65f + Noise(x / (26f * u), y / (20f * u), seed + 6) * 0.35f;
                    float speck = Noise(x / (2.5f * u), y / (2.5f * u), seed + 7);
                    Lay(px, (y * w + x) * 4, (n - 0.42f) * 1.3f * speck, 0.6f);
                }
        }

        // an irregular net: points shaken off a square grid, most neighbours joined by a slightly bent thread
        private static void Mesh(float[] px, int w, int h, Random r, float u, float cell, float half, float alpha, float light)
        {
            int cols = (int)(w / cell) + 3, rows = (int)(h / cell) + 3;
            float[] xs = new float[cols * rows], ys = new float[cols * rows];
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    xs[j * cols + i] = (i - 1 + Rand(r, -0.48f, 0.48f)) * cell;
                    ys[j * cols + i] = (j - 1 + Rand(r, -0.48f, 0.48f)) * cell;
                }
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < cols - 1; i++)
                {
                    int p = j * cols + i;
                    int[] to = { p + 1, p + cols, r.Next(2) == 0 ? p + cols + 1 : -1 };
                    foreach (int q in to)
                    {
                        if (q < 0 || r.Next(7) == 0) continue;
                        float mx = (xs[p] + xs[q]) * 0.5f + Rand(r, -0.2f, 0.2f) * cell;
                        float my = (ys[p] + ys[q]) * 0.5f + Rand(r, -0.1f, 0.3f) * cell;
                        float a = alpha * Rand(r, 0.6f, 1.4f), thick = half * Rand(r, 0.7f, 1.4f);
                        Stroke(px, w, h, xs[p], ys[p], mx, my, thick, a, light);
                        Stroke(px, w, h, mx, my, xs[q], ys[q], thick, a, light);
                    }
                }
        }

        // one wandering thread: short straight steps that drift off their heading
        private static void Thread(float[] px, int w, int h, Random r, float x, float y, float angle, float step, int steps, float half,
            float alpha, float light)
        {
            for (int i = 0; i < steps; i++)
            {
                angle += Rand(r, -0.35f, 0.35f);
                float nx = x + (float)Math.Cos(angle) * step, ny = y + (float)Math.Sin(angle) * step;
                Stroke(px, w, h, x, y, nx, ny, half, alpha, light);
                x = nx;
                y = ny;
            }
        }

        // smooth random values 0..1
        private static float Noise(float x, float y, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + seed * 1442695041;
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0xffff) / 65535f;
            }
        }

        private static float Rand(Random r, float a, float b) { return a + (b - a) * (float)r.NextDouble(); }

        private static float Clamp01(float value) { return Math.Max(0f, Math.Min(1f, value)); }

        // silk of the given opacity and brightness (greyish, a touch blue) laid over one pixel
        private static void Lay(float[] px, int i, float a, float light)
        {
            if (a <= 0f) return;
            a = Math.Min(1f, a);
            light = Clamp01(light);
            float under = px[i + 3], outA = a + under * (1f - a);
            px[i] = (0.91f * light * a + px[i] * under * (1f - a)) / outA;
            px[i + 1] = (0.94f * light * a + px[i + 1] * under * (1f - a)) / outA;
            px[i + 2] = (1.00f * light * a + px[i + 2] * under * (1f - a)) / outA;
            px[i + 3] = outA;
        }

        // a soft-edged line of silk, laid over what is there
        private static void Stroke(float[] px, int w, int h, float ax, float ay, float bx, float by, float half, float alpha, float light)
        {
            int x0 = Math.Max(0, (int)(Math.Min(ax, bx) - half - 1f)), x1 = Math.Min(w - 1, (int)(Math.Max(ax, bx) + half + 1f));
            int y0 = Math.Max(0, (int)(Math.Min(ay, by) - half - 1f)), y1 = Math.Min(h - 1, (int)(Math.Max(ay, by) + half + 1f));
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
            float reach = Math.Abs(dy) > 0.01f ? (half + 1.5f) * (float)Math.Sqrt(l2) / Math.Abs(dy) : 0f;
            for (int y = y0; y <= y1; y++)
            {
                // only the part of this row near the line (a long slanted thread has a huge bounding box)
                int from = x0, to = x1;
                if (reach > 0f)
                {
                    float xc = ax + dx * (y - ay) / dy;
                    from = Math.Max(x0, (int)(xc - reach));
                    to = Math.Min(x1, (int)(xc + reach) + 1);
                }
                for (int x = from; x <= to; x++)
                {
                    float t = l2 > 0f ? Clamp01(((x - ax) * dx + (y - ay) * dy) / l2) : 0f;
                    float ex = x - ax - dx * t, ey = y - ay - dy * t;
                    float c = half + 0.5f - (float)Math.Sqrt(ex * ex + ey * ey);
                    if (c <= 0f) continue;
                    Lay(px, (y * w + x) * 4, alpha * Math.Min(1f, c), light);
                }
            }
        }
    }
}

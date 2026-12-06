using System.Collections.Generic;
using UnityEngine;

// Tiny anti-aliased vector painter used to generate every sprite at runtime (no imported art).
// Coordinates are in pixels, origin bottom-left. Shapes are alpha-blended in call order.
public class Paint
{
    public readonly int W, H; readonly Color[] px;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    public static bool Has(string k) => cache.ContainsKey(k);
    public static Sprite Get(string k) => cache.TryGetValue(k, out var s) ? s : null;

    public Paint(int w, int h) { W = Mathf.Max(2, w); H = Mathf.Max(2, h); px = new Color[W * H]; }

    void Blend(int x, int y, Color c, float cov)
    {
        if (x < 0 || y < 0 || x >= W || y >= H || cov <= 0) return;
        float a = c.a * Mathf.Clamp01(cov); int i = y * W + x; var d = px[i];
        float oa = a + d.a * (1 - a); if (oa <= 0) return;
        px[i] = new Color((c.r * a + d.r * d.a * (1 - a)) / oa, (c.g * a + d.g * d.a * (1 - a)) / oa, (c.b * a + d.b * d.a * (1 - a)) / oa, oa);
    }
    delegate float Sdf(float x, float y);
    void Fill(float x0, float y0, float x1, float y1, Sdf f, Color c)
    {
        int ax = Mathf.Max(0, Mathf.FloorToInt(x0) - 1), ay = Mathf.Max(0, Mathf.FloorToInt(y0) - 1);
        int bx = Mathf.Min(W - 1, Mathf.CeilToInt(x1) + 1), by = Mathf.Min(H - 1, Mathf.CeilToInt(y1) + 1);
        for (int y = ay; y <= by; y++) for (int x = ax; x <= bx; x++) Blend(x, y, c, .5f - f(x + .5f, y + .5f));
    }
    // rounded rect (x,y = bottom-left)
    public Paint Rect(float x, float y, float w, float h, Color c, float r = 0)
    {
        r = Mathf.Min(r, Mathf.Min(w, h) / 2); float cx = x + w / 2, cy = y + h / 2;
        Fill(x, y, x + w, y + h, (px_, py_) =>
        {
            float qx = Mathf.Abs(px_ - cx) - (w / 2 - r), qy = Mathf.Abs(py_ - cy) - (h / 2 - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }, c); return this;
    }
    public Paint Circle(float cx, float cy, float r, Color c) { Fill(cx - r, cy - r, cx + r, cy + r, (x, y) => new Vector2(x - cx, y - cy).magnitude - r, c); return this; }
    public Paint Ellipse(float cx, float cy, float rx, float ry, Color c)
    {
        Fill(cx - rx, cy - ry, cx + rx, cy + ry, (x, y) => { float dx = (x - cx) / rx, dy = (y - cy) / ry; float k = Mathf.Sqrt(dx * dx + dy * dy); return (k - 1) * Mathf.Min(rx, ry); }, c); return this;
    }
    public Paint Line(float x0, float y0, float x1, float y1, float th, Color c)
    {
        var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); var ab = b - a; float l2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
        Fill(Mathf.Min(x0, x1) - th, Mathf.Min(y0, y1) - th, Mathf.Max(x0, x1) + th, Mathf.Max(y0, y1) + th, (x, y) =>
        { var p = new Vector2(x, y); float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2); return (p - (a + ab * t)).magnitude - th / 2; }, c); return this;
    }
    public Paint Poly(Color c, params float[] xy)
    {
        int n = xy.Length / 2; float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
        for (int i = 0; i < n; i++) { x0 = Mathf.Min(x0, xy[i * 2]); x1 = Mathf.Max(x1, xy[i * 2]); y0 = Mathf.Min(y0, xy[i * 2 + 1]); y1 = Mathf.Max(y1, xy[i * 2 + 1]); }
        Fill(x0, y0, x1, y1, (x, y) =>
        {
            float d = 1e9f; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = xy[i * 2], yi = xy[i * 2 + 1], xj = xy[j * 2], yj = xy[j * 2 + 1];
                if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi) + xi)) inside = !inside;
                var a = new Vector2(xj, yj); var ab = new Vector2(xi - xj, yi - yj); var p = new Vector2(x, y);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f)); d = Mathf.Min(d, (p - (a + ab * t)).magnitude);
            }
            return inside ? -d : d;
        }, c); return this;
    }
    // vertical gradient rect (no AA needed: used for backgrounds)
    public Paint VGrad(float x, float y, float w, float h, Color bottom, Color top)
    {
        for (int yy = Mathf.Max(0, (int)y); yy < Mathf.Min(H, (int)(y + h)); yy++)
        {
            var c = Color.Lerp(bottom, top, (yy - y) / Mathf.Max(1, h));
            for (int xx = Mathf.Max(0, (int)x); xx < Mathf.Min(W, (int)(x + w)); xx++) Blend(xx, yy, c, 1);
        } return this;
    }
    public Paint Dots(float x, float y, float w, float h, float step, float r, Color c, float offEvery = .5f)
    {
        int row = 0;
        for (float yy = y + step / 2; yy < y + h; yy += step, row++)
            for (float xx = x + step / 2 + (row % 2) * step * offEvery; xx < x + w; xx += step) Circle(xx, yy, r, c);
        return this;
    }

    // dark silhouette outline (dilate alpha) drawn underneath everything, for a cohesive cartoon look
    public Paint Outline(float width, Color c)
    {
        var src = (Color[])px.Clone(); int r = Mathf.CeilToInt(width);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float best = 0;
                for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++)
                    {
                        int sx = x + dx, sy = y + dy; if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
                        float a = src[sy * W + sx].a; if (a <= 0) continue;
                        float d = Mathf.Sqrt(dx * dx + dy * dy); best = Mathf.Max(best, a * Mathf.Clamp01(width + .5f - d));
                    }
                var s = src[y * W + x]; float oa = best * c.a;
                // put outline under source
                float na = s.a + oa * (1 - s.a);
                px[y * W + x] = na <= 0 ? Color.clear : new Color((s.r * s.a + c.r * oa * (1 - s.a)) / na, (s.g * s.a + c.g * oa * (1 - s.a)) / na, (s.b * s.a + c.b * oa * (1 - s.a)) / na, na);
            }
        return this;
    }

    public void Set(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }
    // Soft vertical light falloff on painted pixels: lighter top, darker base (keeps alpha).
    public Paint Shade(float top, float bottom)
    {
        for (int y = 0; y < H; y++)
        {
            float f = Mathf.Lerp(bottom, top, y / (float)Mathf.Max(1, H - 1));
            for (int x = 0; x < W; x++)
            {
                var c = px[y * W + x]; if (c.a <= 0) continue;
                var n = f >= 0 ? Color.Lerp(c, Color.white, f) : Color.Lerp(c, Color.black, -f); n.a = c.a; px[y * W + x] = n;
            }
        }
        return this;
    }
    public Sprite Done(string key, Vector2 pivot, float ppu, bool repeat = false, Vector4 border = default)
    {
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        t.SetPixels(px); t.Apply(false, true);
        var s = Sprite.Create(t, new Rect(0, 0, W, H), pivot, ppu, 0, SpriteMeshType.FullRect, border);
        s.name = key; cache[key] = s; return s;
    }

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
    public static Color A(Color c, float a) { c.a = a; return c; }
    public static Color Dk(Color c, float k = .25f) => Color.Lerp(c, Color.black, k);
    public static Color Lt(Color c, float k = .25f) => Color.Lerp(c, Color.white, k);
}

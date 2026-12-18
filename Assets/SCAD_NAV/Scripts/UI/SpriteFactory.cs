using System.Collections.Generic;
using UnityEngine;

namespace SCADNav.UI
{
    /// <summary>
    /// Generates the UI's vector-like primitives at runtime (rounded rectangles, circles, soft shadows,
    /// gradients, spinner arc) and loads icon/illustration sprites from Resources.
    /// All generated sprites use 100 px/unit so 9-slice borders map 1:1 to canvas units.
    /// </summary>
    public static class SpriteFactory
    {
        const float PPU = 100f;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>9-sliced rounded rectangle with the given corner radius (canvas units).</summary>
        public static Sprite RoundedRect(float radius)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 1, 256);
            string key = "rr" + r;
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            int size = r * 2 + 4;
            var tex = NewTexture(size, size);
            var px = new Color32[size * size];
            float c0 = r, c1 = size - r;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float dx = fx < c0 ? c0 - fx : (fx > c1 ? fx - c1 : 0f);
                    float dy = fy < c0 ? c0 - fy : (fy > c1 ? fy - c1 : 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU, 0,
                SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>9-sliced rounded outline (ring) with the given radius and stroke thickness.</summary>
        public static Sprite RoundedOutline(float radius, float thickness)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 2, 256);
            int t = Mathf.Clamp(Mathf.RoundToInt(thickness), 1, r);
            string key = "ro" + r + "_" + t;
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            int size = r * 2 + 4;
            var tex = NewTexture(size, size);
            var px = new Color32[size * size];
            float c0 = r, c1 = size - r;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float dx = fx < c0 ? c0 - fx : (fx > c1 ? fx - c1 : 0f);
                    float dy = fy < c0 ? c0 - fy : (fy > c1 ? fy - c1 : 0f);
                    // distance to the rounded boundary measured inward
                    float edge = (dx > 0f || dy > 0f) ? r - Mathf.Sqrt(dx * dx + dy * dy)
                                                      : Mathf.Min(Mathf.Min(fx, size - fx), Mathf.Min(fy, size - fy));
                    float outer = Mathf.Clamp01(edge + 0.5f);
                    float inner = Mathf.Clamp01(edge - t + 0.5f);
                    float a = Mathf.Clamp01(outer - inner);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU, 0,
                SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>Anti-aliased filled circle (use with Image.type = Simple).</summary>
        public static Sprite Circle()
        {
            const string key = "circle";
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            const int size = 128;
            var tex = NewTexture(size, size);
            var px = new Color32[size * size];
            float c = size / 2f, r = size / 2f - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>Soft radial glow (for markers / pulses).</summary>
        public static Sprite Glow()
        {
            const string key = "glow";
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            const int size = 128;
            var tex = NewTexture(size, size);
            var px = new Color32[size * size];
            float c = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>9-sliced blurred rounded rectangle used as a drop shadow.</summary>
        public static Sprite SoftShadow(float radius, float blur)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 1, 128);
            int b = Mathf.Clamp(Mathf.RoundToInt(blur), 2, 96);
            string key = "sh" + r + "_" + b;
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            int border = r + b;
            int size = border * 2 + 4;
            var tex = NewTexture(size, size);
            var px = new Color32[size * size];
            float c0 = border, c1 = size - border;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float dx = fx < c0 ? c0 - fx : (fx > c1 ? fx - c1 : 0f);
                    float dy = fy < c0 ? c0 - fy : (fy > c1 ? fy - c1 : 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;   // <0 inside the rounded rect
                    float a = 1f - Mathf.Clamp01((d + b) / (2f * b));
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU, 0,
                SpriteMeshType.FullRect, new Vector4(border + 1, border + 1, border + 1, border + 1));
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>Vertical gradient from top colour to bottom colour (stretch it over any rect).</summary>
        public static Sprite VerticalGradient(Color top, Color bottom)
        {
            string key = "vg" + ColorUtility.ToHtmlStringRGBA(top) + ColorUtility.ToHtmlStringRGBA(bottom);
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            const int h = 256;
            var tex = NewTexture(2, h);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[2 * h];
            for (int y = 0; y < h; y++)
            {
                var c = Color.Lerp(bottom, top, y / (float)(h - 1));
                px[y * 2] = c;
                px[y * 2 + 1] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), PPU);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>Open ring arc used by the loading spinner.</summary>
        public static Sprite SpinnerArc()
        {
            const string key = "spinner";
            Sprite s;
            if (Cache.TryGetValue(key, out s)) return s;
            const int size = 128;
            const float thickness = 12f;
            var tex = NewTexture(size, size);
            var px = new Color32[size * size];
            float c = size / 2f, r = size / 2f - 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(d - (r - thickness) + 0.5f);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;      // -180..180
                    float t = (ang + 180f) / 360f;                       // 0..1 around the circle
                    float fade = t < 0.25f ? 0f : (t - 0.25f) / 0.75f;   // quarter gap + tail fade
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(ring * fade * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>Material icon from Resources/Art/Icons (white glyph, tinted by the Image colour).</summary>
        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "place";
            // Keep icon names used by screens mapped to glyphs that are present in the
            // bundled pack; this avoids noisy missing-sprite warnings at runtime.
            switch (name)
            {
                case "translate": return Load("Art/Icons/ic_explore");
                case "flare": return Load("Art/Icons/ic_star");
                case "record_voice_over":
                case "volume_up": return Load("Art/Icons/ic_mic");
                case "face": return Load("Art/Icons/ic_person");
                case "directions_run": return Load("Art/Icons/ic_directions_walk");
            }
            return Load("Art/Icons/ic_" + name) ?? (name != "place" ? Load("Art/Icons/ic_place") : null);
        }

        /// <summary>Loads a sprite from Resources whether the texture was imported as Sprite or Default.</summary>
        public static Sprite Load(string resourcePath)
        {
            Sprite s;
            if (Cache.TryGetValue(resourcePath, out s)) return s;
            s = Resources.Load<Sprite>(resourcePath);
            if (s == null)
            {
                var tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                {
                    tex.wrapMode = TextureWrapMode.Clamp;
                    s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), PPU);
                    s.name = tex.name;
                }
            }
            if (s == null) Debug.LogWarning("[SCAD NAV] Missing sprite: Resources/" + resourcePath);
            Cache[resourcePath] = s;
            return s;
        }

        static Texture2D NewTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }
    }
}

using System.Collections.Generic;
using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// The look of every screen: dark stone plates with chipped corners, gold for the main action,
    /// a coloured edge on each button for its faction, and the Noto Kufi font of the printed cards.
    /// All textures are drawn in code, so the game ships no interface images.
    /// </summary>
    public static class UiSkin
    {
        public static readonly Color Bg = Hex(0x0b0910);
        public static readonly Color Ink = Hex(0xf3ede2);
        public static readonly Color Mute = Hex(0xa99fb6);
        public static readonly Color Gold = Hex(0xe8b34a);
        public static readonly Color Gold2 = Hex(0xffd98a);
        public static readonly Color GoldDark = Hex(0x8a5a17);
        public static readonly Color Line = Hex(0x2a2333);
        public static readonly Color PanelColor = Hex(0x15111c);
        public static readonly Color Magma = Hex(0xff6b14);
        public static readonly Color Tide = Hex(0x33bfff);
        public static readonly Color Volt = Hex(0xffe640);
        public static readonly Color Crystal = Hex(0xd9b3ff);
        public static readonly Color Gravity = Hex(0xa463ff);

        const int Cut = 12;     // Size of the chipped corners, in texture pixels.
        const int Bar = 5;      // Width of the coloured edge.
        const int Size = 48;

        public static GUIStyle Title, Heading, Label, Small, Muted, Center, CenterSmall, Panel9, Primary, Chip, ChipOn, Field, Pill, Banner;
        static readonly Dictionary<(Color, bool, bool), GUIStyle> _buttons = new Dictionary<(Color, bool, bool), GUIStyle>();
        static Texture2D _white, _vertical, _diamond, _circle, _hex, _rays, _vignette;
        static bool _arabic;

        public static Color FactionColor(Faction f) => f switch
        {
            Faction.Magma => Magma,
            Faction.Tide => Tide,
            Faction.Volt => Volt,
            Faction.Crystal => Crystal,
            Faction.Gravity => Gravity,
            _ => Gold,
        };

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        /// <summary>Builds the styles once, and again whenever the language (and so the text direction) changes.</summary>
        public static void Ensure()
        {
            if (Title != null && _arabic == Loc.IsArabic) return;
            _arabic = Loc.IsArabic;
            _buttons.Clear();
            var bold = Fonts.Default;
            var regular = Fonts.Regular;
            var side = _arabic ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            GUIStyle Text(Font f, int size, Color c, TextAnchor a, FontStyle s = FontStyle.Normal)
            {
                var st = new GUIStyle { font = f, fontSize = size, alignment = a, wordWrap = true, richText = true, fontStyle = s, clipping = TextClipping.Overflow };
                st.normal.textColor = c;
                return st;
            }

            Title = Text(bold, 52, Gold2, TextAnchor.MiddleCenter, FontStyle.Bold);
            Heading = Text(bold, 26, Ink, side, FontStyle.Bold);
            Label = Text(bold, 20, Ink, side);
            Small = Text(regular, 16, Mute, side);
            Muted = Text(regular, 18, Mute, side);
            Center = Text(bold, 21, Ink, TextAnchor.MiddleCenter);
            CenterSmall = Text(regular, 16, Mute, TextAnchor.MiddleCenter);

            Panel9 = new GUIStyle { border = new RectOffset(Cut + 2, Cut + 2, Cut + 2, Cut + 2) };
            Panel9.normal.background = Plate(WithAlpha(PanelColor, 0.94f), Line, Color.clear, false, false);

            Primary = ButtonStyle(Gold, true);
            Primary.normal.textColor = Hex(0x2a1606);
            Primary.hover.textColor = Primary.active.textColor = Primary.normal.textColor;

            Chip = new GUIStyle(Text(bold, 16, Mute, TextAnchor.MiddleCenter)) { border = new RectOffset(10, 10, 10, 10), padding = new RectOffset(8, 8, 4, 4) };
            Chip.normal.background = Rounded(WithAlpha(Color.black, 0.25f), Hex(0x5a4a66));
            Chip.hover.background = Chip.active.background = Chip.normal.background;
            ChipOn = new GUIStyle(Chip);
            ChipOn.normal.textColor = ChipOn.hover.textColor = ChipOn.active.textColor = Gold2;
            ChipOn.normal.background = ChipOn.hover.background = ChipOn.active.background = Rounded(WithAlpha(Gold, 0.22f), Gold);

            Field = new GUIStyle(Text(bold, 20, Ink, side)) { border = new RectOffset(Cut + 2, Cut + 2, Cut + 2, Cut + 2), padding = new RectOffset(14, 14, 6, 6) };
            Field.normal.background = Field.focused.background = Field.hover.background =
                Plate(WithAlpha(Color.black, 0.45f), Hex(0x4a3d55), Color.clear, false, false);
            Field.focused.textColor = Field.hover.textColor = Ink;

            Pill = new GUIStyle(Text(bold, 19, Ink, TextAnchor.MiddleCenter)) { border = new RectOffset(24, 24, 24, 24), padding = new RectOffset(20, 20, 6, 6) };
            Pill.normal.background = Rounded(WithAlpha(Color.black, 0.62f), WithAlpha(Gold, 0.35f), 24);

            Banner = new GUIStyle(Text(bold, 30, Hex(0x2a1606), TextAnchor.MiddleCenter, FontStyle.Bold)) { border = new RectOffset(22, 22, 4, 4) };
            Banner.normal.background = HexBanner();
        }

        /// <summary>A dark plate button with a coloured edge; the gold one is the main action of a screen.</summary>
        public static GUIStyle Button(Color accent, bool gold = false)
        {
            Ensure();
            var key = (accent, gold, _arabic);
            if (_buttons.TryGetValue(key, out var st)) return st;
            st = ButtonStyle(accent, gold);
            _buttons[key] = st;
            return st;
        }

        static GUIStyle ButtonStyle(Color accent, bool gold)
        {
            var st = new GUIStyle
            {
                font = Fonts.Default,
                fontSize = gold ? 24 : 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                richText = true,
                border = new RectOffset(Cut + Bar + 2, Cut + Bar + 2, Cut + 2, Cut + 2),
                padding = new RectOffset(18, 18, 6, 6),
            };
            Color fillTop = gold ? Hex(0xb9842a) : Hex(0x1d1726);
            Color fillBottom = gold ? Hex(0x6e4512) : Hex(0x120e18);
            Color edge = gold ? Gold2 : Hex(0x3a3046);
            st.normal.background = Plate(fillTop, edge, accent, _arabic, true, fillBottom);
            st.hover.background = st.normal.background;
            st.active.background = Plate(Color.Lerp(fillTop, accent, 0.35f), Gold2, accent, _arabic, true, Color.Lerp(fillBottom, accent, 0.25f));
            st.normal.textColor = st.hover.textColor = st.active.textColor = gold ? Hex(0xfff3d6) : Ink;
            return st;
        }

        // ------------------------------------------------------------------ drawing helpers

        public static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }

        /// <summary>A vertical gradient from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
        public static void Gradient(Rect r, Color top, Color bottom)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_vertical == null)
            {
                _vertical = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) _vertical.SetPixel(0, y, new Color(1, 1, 1, y / 63f));
                _vertical.Apply();
            }
            Fill(r, bottom);
            var old = GUI.color;
            GUI.color = top;
            GUI.DrawTexture(r, _vertical);
            GUI.color = old;
        }

        /// <summary>The dark backdrop of full-screen menus: near black with a warm glow from below.</summary>
        public static void Backdrop(Rect r, Color glow)
        {
            Fill(r, Bg);
            if (Event.current.type != EventType.Repaint) return;
            if (_vignette == null) _vignette = RadialTexture(128);
            var old = GUI.color;
            GUI.color = WithAlpha(glow, 0.35f);
            GUI.DrawTexture(new Rect(r.x - r.width * 0.3f, r.y + r.height * 0.25f, r.width * 1.6f, r.height * 0.9f), _vignette);
            GUI.color = old;
        }

        public static void Glow(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_vignette == null) _vignette = RadialTexture(128);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _vignette);
            GUI.color = old;
        }

        /// <summary>Victory rays, turning slowly around <paramref name="center"/>.</summary>
        public static void Rays(Vector2 center, float radius, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_rays == null) _rays = RaysTexture(256);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Time.time * 6f, center);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2), _rays);
            GUI.color = old;
            GUI.matrix = m;
        }

        public static void Panel(Rect r) => GUI.Box(r, GUIContent.none, Panel9);

        /// <summary>A life bar: track, coloured fill and the numbers on top, like "5450 / 8000".</summary>
        public static void LifeBar(Rect r, int life, int max, bool mine)
        {
            Fill(r, WithAlpha(Color.black, 0.6f));
            float k = Mathf.Clamp01(life / (float)Mathf.Max(1, max));
            var fill = new Rect(r.x, r.y, r.width * k, r.height);
            if (_arabic) fill.x = r.xMax - fill.width;
            Gradient(fill, mine ? Hex(0x7cf06a) : Hex(0xff7b6a), mine ? Hex(0x2f9e4a) : Hex(0xc2302a));
            Fill(new Rect(r.x, r.y, r.width, 1), WithAlpha(Color.white, 0.12f));
            var old = Small.normal.textColor;
            var st = new GUIStyle(CenterSmall) { fontSize = 15 };
            st.normal.textColor = Color.white;
            GUI.Label(r, $"{life} / {max}", st);
        }

        /// <summary>Energy shown as crystals: lit ones are energy left this turn, dim ones are spent.</summary>
        public static void Crystals(Rect r, int energy, int max, int cap)
        {
            if (_diamond == null) _diamond = DiamondTexture(32);
            float s = Mathf.Min(r.height, r.width / cap - 2);
            for (int i = 0; i < cap; i++)
            {
                float x = _arabic ? r.xMax - (i + 1) * (s + 2) : r.x + i * (s + 2);
                var c = i < energy ? Hex(0x7fe3ff) : i < max ? WithAlpha(Hex(0x7fe3ff), 0.25f) : WithAlpha(Color.white, 0.07f);
                if (Event.current.type == EventType.Repaint)
                {
                    var old = GUI.color;
                    GUI.color = c;
                    GUI.DrawTexture(new Rect(x, r.y + (r.height - s) / 2, s, s), _diamond);
                    GUI.color = old;
                }
            }
        }

        /// <summary>A hexagon badge with a letter, for the player avatars.</summary>
        public static void Badge(Rect r, string letter, Color c)
        {
            if (_hex == null) _hex = HexTexture(96);
            if (Event.current.type == EventType.Repaint)
            {
                var old = GUI.color;
                GUI.color = c;
                GUI.DrawTexture(r, _hex);
                GUI.color = old;
            }
            var st = new GUIStyle(Center) { fontSize = Mathf.RoundToInt(r.height * 0.42f), fontStyle = FontStyle.Bold };
            st.normal.textColor = Color.white;
            GUI.Label(r, letter, st);
        }

        /// <summary>A round button (the microphone): a glowing disc with a label.</summary>
        public static bool RoundButton(Rect r, string label, Color c, bool pulse)
        {
            if (_circle == null) _circle = CircleTexture(128);
            if (Event.current.type == EventType.Repaint)
            {
                float k = pulse ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f;
                Glow(new Rect(r.x - r.width * (0.35f + k * 0.2f), r.y - r.height * (0.35f + k * 0.2f), r.width * (1.7f + k * 0.4f), r.height * (1.7f + k * 0.4f)), WithAlpha(c, 0.45f));
                var old = GUI.color;
                GUI.color = Color.Lerp(c, Color.black, 0.35f);
                GUI.DrawTexture(r, _circle);
                GUI.color = c;
                GUI.DrawTexture(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), _circle);
                GUI.color = old;
            }
            var st = new GUIStyle(Center) { fontSize = 19, fontStyle = FontStyle.Bold };
            st.normal.textColor = Hex(0x2a1606);
            return GUI.Button(r, label, st);
        }

        public static Texture2D White => _white ? _white : _white = Texture2D.whiteTexture;

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ------------------------------------------------------------------ texture painting

        /// <summary>
        /// A plate with two chipped corners (top-left and bottom-right), a 1-pixel edge and, optionally,
        /// a coloured bar on the reading-start side (right in Arabic, left in English).
        /// </summary>
        static Texture2D Plate(Color fill, Color edge, Color accent, bool accentRight, bool withBar, Color? fillBottom = null)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[Size * Size];
            Color bottom = fillBottom ?? fill;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    // ty: 0 at the top row.
                    int ty = Size - 1 - y;
                    float cornerTL = (x + ty) - Cut;
                    float cornerBR = ((Size - 1 - x) + (Size - 1 - ty)) - Cut;
                    float inside = Mathf.Min(cornerTL / 1.414f, cornerBR / 1.414f);
                    float distEdge = Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(ty, Size - 1 - ty));
                    float d = Mathf.Min(inside, distEdge);
                    if (d < -0.5f) { px[y * Size + x] = Color.clear; continue; }
                    float alpha = Mathf.Clamp01(d + 0.5f);
                    var c = Color.Lerp(fill, bottom, ty / (float)(Size - 1));
                    if (d < 1.2f) c = Color.Lerp(edge, c, Mathf.Clamp01(d - 0.2f));
                    if (withBar && accent.a > 0)
                    {
                        int fromSide = accentRight ? Size - 1 - x : x;
                        if (fromSide < Bar && ty > 4 && ty < Size - 5) c = Color.Lerp(accent, Color.white, 0.15f);
                    }
                    c.a *= alpha;
                    px[y * Size + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Texture2D Rounded(Color fill, Color edge, int radius = 10)
        {
            int size = radius * 2 + 4;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = radius - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    if (d < -0.5f) { t.SetPixel(x, y, Color.clear); continue; }
                    var c = d < 1.5f ? edge : fill;
                    c.a *= Mathf.Clamp01(d + 0.5f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        /// <summary>The gold "دورك" banner: a stretched hexagon with a light top edge.</summary>
        static Texture2D HexBanner()
        {
            const int w = 64, h = 48;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fy = Mathf.Abs(y + 0.5f - h / 2f) / (h / 2f);
                    float slant = 20f * fy;
                    float d = Mathf.Min(x + 0.5f - slant, w - x - 0.5f - slant);
                    d = Mathf.Min(d, Mathf.Min(y + 0.5f, h - y - 0.5f));
                    if (d < -0.5f) { t.SetPixel(x, y, Color.clear); continue; }
                    var c = Color.Lerp(Hex(0xd99a32), Hex(0xffe3a0), y / (float)h);
                    c.a = Mathf.Clamp01(d + 0.5f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        static Texture2D RadialTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    t.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            t.Apply();
            return t;
        }

        static Texture2D RaysTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var v = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f);
                    float d = v.magnitude / (size / 2f);
                    float ang = Mathf.Atan2(v.y, v.x);
                    float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 9f)), 18f);
                    float a = ray * Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 4f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }

        static Texture2D DiamondTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - size / 2f) / (size * 0.36f), dy = Mathf.Abs(y + 0.5f - size / 2f) / (size * 0.5f);
                    float d = 1f - (dx + dy);
                    float a = Mathf.Clamp01(d * size * 0.3f);
                    float shade = x < size / 2 ? 1f : 0.78f;
                    t.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            t.Apply();
            return t;
        }

        static Texture2D CircleTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = size / 2f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                    float light = 0.75f + 0.25f * (y / (float)size);
                    t.SetPixel(x, y, new Color(light, light, light, Mathf.Clamp01(d)));
                }
            t.Apply();
            return t;
        }

        static Texture2D HexTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f - 1;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f);
                    // Pointy-top hexagon: distance to the nearest of its three edge directions.
                    float d = float.MaxValue;
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI / 3f;
                        d = Mathf.Min(d, r * 0.866f - Mathf.Abs(p.x * Mathf.Cos(a) + p.y * Mathf.Sin(a)));
                    }
                    float light = 0.7f + 0.3f * (y / (float)size);
                    t.SetPixel(x, y, new Color(light, light, light, Mathf.Clamp01(d)));
                }
            t.Apply();
            return t;
        }
    }
}

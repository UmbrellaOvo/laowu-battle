using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Creates solid-color block sprites at runtime so the project needs no art assets.</summary>
    public static class SpriteFactory
    {
        private static Sprite _square;
        private static Sprite _circle;
        private static Sprite _ring;
        private static Sprite _heart;

        /// <summary>1x1 world-unit white square sprite (center pivot).</summary>
        public static Sprite Square
        {
            get
            {
                if (_square == null) _square = Build(SquareTexture(8), 8f);
                return _square;
            }
        }

        /// <summary>1x1 world-unit white disc sprite (center pivot).</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle == null) _circle = Build(CircleTexture(32), 32f);
                return _circle;
            }
        }

        /// <summary>1x1 world-unit white ring sprite (center pivot).</summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring == null) _ring = Build(RingTexture(64), 64f);
                return _ring;
            }
        }

        /// <summary>Pixel-art heart sprite (white fill, tint via Image.color) for the HP display.</summary>
        public static Sprite Heart
        {
            get
            {
                if (_heart == null) _heart = Build(HeartTexture(16), 16f);
                return _heart;
            }
        }

        private static Texture2D HeartTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);
            string[] rows =
            {
                "  ##   ##  ",
                " #### #### ",
                "###########",
                "###########",
                "###########",
                " ######### ",
                "  #######  ",
                "   #####   ",
                "    ###    ",
                "     #     "
            };
            int w = 11;
            int h = rows.Length;
            int ox = (size - w) / 2;
            int oy = (size - h) / 2 + 1;
            for (int r = 0; r < h; r++)
            {
                string row = rows[r];
                int y = oy + (h - 1 - r);
                for (int x = 0; x < w; x++)
                {
                    if (row[x] == '#') pixels[y * size + ox + x] = new Color32(255, 255, 255, 255);
                }
            }
            tex.SetPixels32(pixels);
            return tex;
        }

        private static Sprite Build(Texture2D tex, float pixelsPerUnit)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        }

        private static Texture2D SquareTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            return tex;
        }

        private static Texture2D CircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float r = size * 0.5f - 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    bool inside = dx * dx + dy * dy <= r * r;
                    pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(pixels);
            return tex;
        }

        private static Texture2D RingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float outer = size * 0.5f - 1f;
            float inner = outer - size * 0.12f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float d2 = dx * dx + dy * dy;
                    bool on = d2 <= outer * outer && d2 >= inner * inner;
                    pixels[y * size + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(pixels);
            return tex;
        }
    }
}

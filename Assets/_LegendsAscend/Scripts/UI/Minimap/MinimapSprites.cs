using UnityEngine;

namespace LegendsAscend.UI
{
    /// <summary>Sprites procedurales del minimapa (círculo, anillo, flecha). Se crean una vez y se rehacen si Unity los destruyó.</summary>
    static class MinimapSprites
    {
        const int N = 256; // nítido también en el mapa grande (760 px)
        static Sprite circle, ring, ringThick, arrow;

        public static Sprite Circle => circle ? circle : (circle = Make("Minimap_Circle", (x, y) => Disc(x, y, 0.5f)));
        public static Sprite Ring => ring ? ring : (ring = Make("Minimap_Ring", (x, y) => Mathf.Min(Disc(x, y, 0.5f), 1f - Disc(x, y, 0.465f))));
        /// <summary>Aro grueso para iconos pequeños (portal, aviso de roca): el fino se pierde por debajo de ~30 px.</summary>
        public static Sprite RingThick => ringThick ? ringThick : (ringThick = Make("Minimap_RingThick", (x, y) => Mathf.Min(Disc(x, y, 0.5f), 1f - Disc(x, y, 0.34f))));
        public static Sprite Arrow => arrow ? arrow : (arrow = Make("Minimap_Arrow", Triangle));

        // x, y en [-0.5, 0.5]; devuelve cobertura 0..1 con borde suavizado de ~1 píxel
        static float Disc(float x, float y, float r) => Mathf.Clamp01((r - Mathf.Sqrt(x * x + y * y)) * N + 0.5f);

        static float Triangle(float x, float y)
        {
            // punta arriba (0, 0.46), base (±0.36, -0.42) con muesca central en (0, -0.22)
            float a = Edge(x, y, 0f, 0.46f, 0.36f, -0.42f), b = Edge(x, y, 0.36f, -0.42f, 0f, -0.22f);
            float c = Edge(x, y, 0f, -0.22f, -0.36f, -0.42f), d = Edge(x, y, -0.36f, -0.42f, 0f, 0.46f);
            float right = Mathf.Min(a, b), left = Mathf.Min(c, d);
            return x >= 0 ? right : left;
        }

        static float Edge(float x, float y, float ax, float ay, float bx, float by)
        {
            float ex = bx - ax, ey = by - ay, len = Mathf.Sqrt(ex * ex + ey * ey);
            float dist = ((x - ax) * ey - (y - ay) * ex) / len; // > 0 a la derecha del borde (sentido horario)
            return Mathf.Clamp01(dist * N + 0.5f);
        }

        static Sprite Make(string name, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float a = alpha((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
            s.name = name; s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}

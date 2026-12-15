using UnityEngine;

namespace TaxiDriver
{
    // Un solo atlas con margen de sangrado por rótulo. La ciudad usa la misma
    // tipografía de calle independientemente del idioma elegido para los controles.
    static class ShopSigns
    {
        const int Width = 512, Height = 96, Rows = 8;
        static readonly string[] names = { "CASA", "CAFE", "MERCADO", "FARMACIA", "OFICINAS", "COLEGIO", "PANADERIA" };
        static readonly Color32[] colors = {
            new Color32(57,72,79,255), new Color32(140,54,31,255), new Color32(33,86,74,255),
            new Color32(0,126,99,255), new Color32(39,61,94,255), new Color32(32,95,142,255), new Color32(139,68,21,255)
        };
        static readonly string[] letters = {
            "0e11111f111111", "", "0f10101010100f", "1e11111111111e", "1f10101e10101f",
            "1f10101e101010", "0e11101311110e", "", "0e04040404040e", "", "", "1010101010101f",
            "111b1515111111", "11191513111111", "0e11111111110e", "1e11111e101010", "",
            "1e11111e141211", "0f10100e01011e"
        };

        public static Material Create()
        {
            var pixels = new Color32[Width * Height * Rows];
            var ink = new Color32(255,248,223,255);
            for (int i = 0; i < names.Length; i++)
            {
                int row = i * Height;
                for (int k = row * Width; k < (row + Height) * Width; k++) pixels[k] = colors[i];
                var text = names[i];
                int x = (Width - (text.Length * 7 - 2) * 7) / 2;
                for (int l = 0; l < text.Length; l++)
                {
                    string glyph = letters[text[l] - 'A'];
                    for (int r = 0; r < 7; r++)
                    {
                        int bits = System.Convert.ToInt32(glyph.Substring(r * 2, 2), 16);
                        for (int c = 0; c < 5; c++)
                            if ((bits & (16 >> c)) != 0)
                                for (int y = 0; y < 7; y++)
                                    for (int u = 0; u < 7; u++)
                                        pixels[(row + 70 - r * 7 - y) * Width + x + (l * 7 + c) * 7 + u] = ink;
                    }
                }
                for (int u = 12; u < Width - 12; u++)
                    for (int y = 10; y < 13; y++) pixels[(row + y) * Width + u] = ink;
            }
            var atlas = new Texture2D(Width, Height * Rows, TextureFormat.RGBA32, true) { name = "Comercios", wrapMode = TextureWrapMode.Clamp };
            atlas.SetPixels32(pixels);
            atlas.Apply(true, true);
            return MaterialFactory.Lit(Color.white, 0.32f, 0f, atlas);
        }

        public static void Add(MeshBuilder mesh, Address place, Vector3 center, Vector3 outward)
        {
            var side = Vector3.Cross(outward, Vector3.up) * 2.48f;
            var up = Vector3.up * 0.405f;
            float row = (int)place.kind;
            mesh.Quad(center - side - up, center - side + up, center + side + up, center + side - up,
                new Vector2(0f, (row + 0.06f) / Rows), new Vector2(1f, (row + 0.94f) / Rows));
        }
    }
}

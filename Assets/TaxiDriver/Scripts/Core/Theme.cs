using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Colores y medidas del diseño aprobado (oscuro + amarillo taxi).</summary>
    public static class Theme
    {
        public static readonly Color Bg = Hex("#0E1116");
        public static readonly Color Surface = Hex("#181C24");
        public static readonly Color Surface2 = Hex("#222834");
        public static readonly Color Border = Hex("#2E3543");
        public static readonly Color Text = Hex("#F2F4F7");
        public static readonly Color TextDim = Hex("#A3ACBA");
        public static readonly Color TextMute = Hex("#7D8798");
        public static readonly Color Accent = Hex("#FFC93C");
        public static readonly Color AccentDark = Hex("#14161B");
        public static readonly Color AccentTint = Hex("#1F1C12");
        public static readonly Color Good = Hex("#34D399");
        public static readonly Color Bad = Hex("#FF7A59");
        public static readonly Color Warn = Hex("#FF9F5A");
        public static readonly Color Info = Hex("#5AA9FF");
        public static readonly Color HudBg = new Color(14 / 255f, 17 / 255f, 22 / 255f, 0.85f);

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}

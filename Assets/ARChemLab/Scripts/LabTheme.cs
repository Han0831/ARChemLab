using UnityEngine;

namespace ARChemLab
{
    // The app's colours: warm cream glass, butter highlights, orange actions, red for warnings and
    // blue for "correct". Text on the light panels is a dark warm brown rather than black.
    public static class LabTheme
    {
        public static readonly Color Cream = Hex("F6FFEA");
        public static readonly Color Butter = Hex("FFDE96");
        public static readonly Color Orange = Hex("FA855A");
        public static readonly Color Red = Hex("C93638");
        public static readonly Color Blue = Hex("62C4DA");

        public static readonly Color Ink = Hex("3B2B22");
        public static readonly Color Muted = Hex("8C7B6B");
        public static readonly Color Line = Hex("E4DDC6");
        public static readonly Color Card = Hex("FFFFFF");
        // Panels over the camera view: cream, slightly see-through.
        public static readonly Color Glass = new Color(Cream.r, Cream.g, Cream.b, 0.94f);
        // A soft cream-green well behind tabs and the home molecule.
        public static readonly Color Well = Hex("E7F2D3");
        // Disabled buttons.
        public static readonly Color Off = Hex("ECE7D8");
        // Readable on cream: a deeper orange for text, a deeper blue for "correct".
        public static readonly Color OrangeText = Hex("D9603A");
        public static readonly Color Good = Hex("2B93AC");

        // The same colours as rich-text tags.
        public const string InkTag = "<color=#3B2B22>";
        public const string MutedTag = "<color=#8C7B6B>";
        public const string OrangeTag = "<color=#D9603A>";
        public const string GoodTag = "<color=#2B93AC>";
        public const string RedTag = "<color=#C93638>";

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var colour);
            return colour;
        }

        public static Color Alpha(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);
    }
}

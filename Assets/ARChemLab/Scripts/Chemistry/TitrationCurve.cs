using UnityEngine;

namespace ARChemLab
{
    // Adding hydrochloric acid to sodium hydroxide solution, drop by drop, with phenolphthalein in the flask.
    public static class TitrationCurve
    {
        // The drop that just neutralises the base.
        public const int EndpointDrops = 12;
        // The dropper holds only a little more acid than needed: three drops past the endpoint, it is empty.
        public const int MaxOvershoot = 3;
        public const int DropperDrops = EndpointDrops + MaxOvershoot;

        // pH after a number of acid drops: strongly basic, falling slowly, 7 at the endpoint, then acidic.
        public static float PhAfter(int drops)
        {
            if (drops < EndpointDrops)
                return 7f + 6f * Mathf.Pow((EndpointDrops - drops) / (float)EndpointDrops, 0.35f);
            if (drops == EndpointDrops)
                return 7f;
            return 7f - 5f * Mathf.Pow(Mathf.Min(drops - EndpointDrops, 6) / 6f, 0.35f);
        }

        // How pink phenolphthalein is at a pH: full above about 11.5, colourless below 8.2.
        public static float PinkAt(float ph) => Mathf.Clamp01((ph - 8.2f) / 3.3f);
    }
}

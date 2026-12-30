using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace ARChemLab
{
    // The elephant-toothpaste foam as a crowd of round puffs: a cap billowing on the cylinder, tongues running
    // down the glass, a cushion at the bottom. Every large puff comes out of the opening and travels to its place, so the
    // bottom only grows by what runs down to it. The shape is the same every time. Positions are local to the rig.
    public sealed class FoamPuffs
    {
        // Seconds from the catalyst going in: the foam reaches the opening, and the last of it comes to rest.
        private const float Comes = 0.35f;
        public const float Rests = 7.05f;
        private const float CapLow = -22f, CapHigh = 152f;  // degrees from the top of the cap to under its edge

        // Soap bubbles that come to sit on the foam at the end: about where, how big, and when they appear.
        public static readonly (Vector3 place, float radius, float comes)[] Resting =
        {
            (FoamSet.Mouth + new Vector3(-0.019f, 0.028f, -0.012f), 0.0046f, 6.9f), (FoamSet.Mouth + new Vector3(-0.026f, 0.02f, -0.012f), 0.0028f, 7.2f),
            (FoamSet.Mouth + new Vector3(0.026f, 0.022f, -0.016f), 0.0038f, 6.7f), (FoamSet.Mouth + new Vector3(0.03f, -0.045f, -0.03f), 0.0033f, 6.6f),
            (new Vector3(0.03f, 0.028f, -0.046f), 0.0052f, 6.4f), (new Vector3(0.018f, 0.018f, -0.05f), 0.003f, 6.8f), (new Vector3(0.06f, 0.03f, -0.016f), 0.0042f, 7.05f),
        };

        private sealed class Puff
        {
            public Vector3 Place; public float Radius, Blue, Beat;
            // Cap puffs billow from the top of the cap outwards.
            public bool Core, Cap; public float Polar, Round, Away;
            // The others follow a way out of the opening. Those of the cushion reach their place early.
            public Vector3[] Way; public float[] Along; public float Length, Late, Pace = 1f; public bool Early, Drop;
            // Small ones sit on a larger one and roll along with it.
            public int On = -1; public Vector3 Offset;
            public bool Passing;                    // only there while the foam is moving
            public bool Extra;                      // not part of the shape the small puffs are set on
        }

        private readonly List<Puff> puffs = new List<Puff>();
        private readonly Vector3 mouth, cap;
        private float flowLength;
        private readonly float4[] placed;
        private readonly Quaternion[] turned;
        private readonly float[] ahead;

        public int Most => puffs.Count;

        // How far below the rim the cap reaches yet: it has to come over the edge first.
        public float Hang { get; private set; } = 1f;
        public Vector3 Top { get; private set; }

        public FoamPuffs(Vector3 mouth)
        {
            this.mouth = mouth;
            cap = mouth + new Vector3(0.001f, 0.011f, 0f);
            Shape();
            placed = new float4[puffs.Count];
            turned = new Quaternion[puffs.Count];
            ahead = new float[puffs.Count];
        }

        // ---- Shape ----------------------------------------------------------------------------------------

        private Vector3 Round(float degrees, float away, float y)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(mouth.x + Mathf.Cos(a) * away, y, mouth.z + Mathf.Sin(a) * away);
        }

        private Puff Add(Vector3 place, float radius)
        {
            var puff = new Puff { Place = place, Radius = radius, Beat = (puffs.Count + 1) * 2.4f };
            puffs.Add(puff);
            return puff;
        }

        private Puff AddCap(Vector3 place, float radius)
        {
            var puff = Add(place, radius);
            var from = place - cap;
            puff.Cap = true;
            puff.Away = from.magnitude;
            puff.Polar = Mathf.Atan2(new Vector2(from.x, from.z).magnitude, from.y) * Mathf.Rad2Deg;
            puff.Round = Mathf.Atan2(from.z, from.x);
            puff.Pace = 0.42f + 0.2f * Mathf.Repeat(puff.Beat * 0.37f, 1f);
            return puff;
        }

        // Up out of the opening, over the rim and down the glass at this angle.
        private List<Vector3> Over(float degrees, float away, float y)
        {
            var way = new List<Vector3> { mouth + Vector3.down * 0.016f, Round(degrees, 0.002f, mouth.y + 0.005f), Round(degrees, away * 0.6f, Mathf.Max(mouth.y + 0.014f, y)) };
            if (y < mouth.y + 0.002f)
            {
                way.Add(Round(degrees, away * 0.95f, mouth.y + 0.0095f));
                way.Add(Round(degrees, away, mouth.y + 0.001f));
            }
            way.Add(Round(degrees, away, y));
            return way;
        }

        // The way with its corners rounded off.
        private static void Lead(Puff puff, List<Vector3> way)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                var soft = new List<Vector3> { way[0] };
                for (int i = 0; i < way.Count - 1; i++)
                {
                    soft.Add(Vector3.Lerp(way[i], way[i + 1], 0.25f));
                    soft.Add(Vector3.Lerp(way[i], way[i + 1], 0.75f));
                }
                soft.Add(way[way.Count - 1]);
                way = soft;
            }
            puff.Way = way.ToArray();
            puff.Along = new float[way.Count];
            for (int i = 1; i < way.Count; i++) puff.Along[i] = puff.Along[i - 1] + Vector3.Distance(way[i - 1], way[i]);
            puff.Length = puff.Along[way.Count - 1];
        }

        private void Shape()
        {
            var random = new System.Random(12);
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
            // Puffs only seen on the way draw their own numbers, so that they leave the final shape as it is.
            var other = new System.Random(5);
            float Also(float a, float b) => a + (b - a) * (float)other.NextDouble();

            // The cap: a cloud that has swollen well past the rim.
            Add(cap, 0.0185f).Core = true;
            for (int i = 0; i < 8; i++) AddCap(Round(i * 45f + Next(-8f, 8f), 0.0165f, mouth.y + Next(0.001f, 0.006f)), Next(0.0088f, 0.0118f));
            for (int i = 0; i < 6; i++) AddCap(Round(i * 60f + 20f + Next(-8f, 8f), 0.0125f, mouth.y + Next(0.017f, 0.02f)), Next(0.0085f, 0.0112f));
            AddCap(mouth + new Vector3(-0.002f, 0.0275f, -0.002f), 0.0098f);
            AddCap(mouth + new Vector3(0.0085f, 0.0265f, 0.001f), 0.0075f);
            // More of them while the foam is coming; they have sunk back into the cap when it stops.
            for (int i = 0; i < 16; i++)
            {
                float polar = (6f + i * 8.6f) * Mathf.Deg2Rad, round = i * 137.5f * Mathf.Deg2Rad, away = Also(0.0135f, 0.0165f);
                var way = new Vector3(Mathf.Cos(round) * Mathf.Sin(polar), Mathf.Cos(polar), Mathf.Sin(round) * Mathf.Sin(polar));
                var puff = AddCap(cap + way * away, Also(0.0085f, 0.0108f));
                puff.Passing = puff.Extra = true;
            }

            // A broad run to the right, three puffs wide, reaches the bottom; two short ones have only started.
            void Run(float degrees, float end, float thick, float bend, float pace)
            {
                float y = mouth.y + 0.006f;
                for (int i = 0; y > end; i++)
                {
                    float t = Mathf.InverseLerp(mouth.y, end, y), r = thick * Next(0.86f, 1.16f);
                    float side = (i % 2 == 0 ? 1f : -1f) * Next(9f, 17f);
                    float angle = degrees + bend * t + side + 7f * Mathf.Sin(t * 5f + degrees), away = FoamSet.GlassRadius + r * Next(0.35f, 0.6f);
                    var puff = Add(Round(angle, away, y), r);
                    puff.Pace = pace;
                    Lead(puff, Over(angle, away, y));
                    y -= r * Next(0.62f, 0.8f);
                }
            }
            Run(-34f, 0.012f, 0.0112f, 4f, 1f);
            Run(-4f, 0.014f, 0.0128f, 4f, 1f);
            Run(28f, 0.016f, 0.011f, 8f, 1f);
            Run(-120f, 0.084f, 0.0082f, 0f, 0.5f);
            Run(130f, 0.07f, 0.009f, 0f, 0.62f);

            // The cushion: big puffs in the middle, smaller ones round the edge, two drops that got away. Each comes
            // down the part of the run nearest to it.
            var runs = new[] { -31f, -1f, 34f };
            var heap = new[] { new List<Puff>(), new List<Puff>(), new List<Puff>() };
            Puff Lay(float degrees, float away, float r, float lift)
            {
                var p = Round(degrees, away, 0f);
                p.y = FoamSet.FloorAt(p.x, p.z) + r * lift;
                var puff = Add(p, r);
                puff.Early = true;
                puff.Drop = r < 0.005f;
                int run = degrees < -20f ? 0 : degrees < 20f ? 1 : 2;
                heap[run].Add(puff);
                float down = runs[run] + Mathf.Clamp(degrees - runs[run], -10f, 10f), by = FoamSet.GlassRadius + 0.0055f;
                var way = Over(down, by, p.y + 0.012f);
                way.Add(Round(down, by + 0.004f, p.y + 0.001f));
                way.Add(p);
                Lead(puff, way);
                return puff;
            }
            Lay(-28f, 0.027f, 0.0155f, 0.75f); Lay(14f, 0.029f, 0.016f, 0.7f); Lay(52f, 0.028f, 0.014f, 0.6f); Lay(-62f, 0.0285f, 0.0118f, 0.55f);
            foreach (var (d, w, r) in new[] { (-84f, 0.032f, 0.0082f), (-66f, 0.0405f, 0.0088f), (-47f, 0.0425f, 0.0108f), (-27f, 0.0445f, 0.0112f), (-6f, 0.0465f, 0.0118f), (16f, 0.0455f, 0.0105f), (36f, 0.0445f, 0.0112f), (58f, 0.042f, 0.0098f), (80f, 0.036f, 0.0092f) })
                Lay(d, w, r, 0.42f);
            Lay(-101f, 0.039f, 0.0036f, 0.4f); Lay(-80f, 0.0465f, 0.0026f, 0.4f);

            // The edge of the cushion comes first, then its middle; puffs that end up inside it keep the stream whole.
            float[] start = { 0.005f, 0f, 0.01f };
            const float apart = 0.0072f;
            var count = new int[3];
            for (int run = 0; run < 3; run++)
            {
                heap[run].Sort((a, b) => a.Drop != b.Drop ? a.Drop.CompareTo(b.Drop) : b.Length.CompareTo(a.Length));
                count[run] = heap[run].Count;
                for (int i = 0; i < count[run]; i++)
                {
                    heap[run][i].Late = start[run] + i * apart;
                    flowLength = Mathf.Max(flowLength, heap[run][i].Late + heap[run][i].Length + 0.014f);
                }
            }
            for (int run = 0; run < 3; run++)
                for (float late = start[run] + count[run] * apart; late < flowLength - 0.13f; late += 0.0075f)
                {
                    var puff = Lay(runs[run] + Also(-12f, 12f), Also(0.024f, 0.033f), Also(0.0085f, 0.0105f), 0.45f);
                    puff.Late = late;
                    puff.Extra = true;
                }
            foreach (var puff in puffs) if (puff.Way != null && !puff.Early) puff.Late = flowLength - puff.Length / puff.Pace;

            // Smaller puffs budding from the large ones, so that the outline is a cloud and not a row of beads.
            int big = puffs.Count;
            var lasting = new List<int>();
            for (int i = 0; i < big; i++) if (!puffs[i].Extra) lasting.Add(i);
            for (int i = 0; i < 190; i++)
            {
                int on = lasting[random.Next(lasting.Count)];
                if (puffs[on].Radius < 0.0075f) continue;
                var way = new Vector3(Next(-1f, 1f), Next(-0.35f, 1f), Next(-1f, 1f)).normalized;
                var p = puffs[on].Place + way * puffs[on].Radius;
                float r = Next(0.0028f, 0.0062f);
                if (Buried(p, lasting) || p.y - FoamSet.FloorAt(p.x, p.z) < r * 0.3f) continue;
                var bud = Add(p - way * r * 0.35f, r);
                bud.On = on;
                bud.Offset = bud.Place - puffs[on].Place;
            }
            // Others roll along with what is on its way to the cushion and are gone once it lies there.
            for (int i = 0; i < big; i++)
                if (puffs[i].Early && !puffs[i].Drop)
                    for (int k = 0; k < 4; k++)
                    {
                        var way = new Vector3(Also(-1f, 1f), Also(-1f, 1f), Also(-1f, 1f)).normalized;
                        float r = Also(0.0034f, 0.0066f);
                        var offset = way * (puffs[i].Radius - r * 0.3f);
                        var bud = Add(puffs[i].Place + offset, r);
                        bud.On = i;
                        bud.Offset = offset;
                        bud.Passing = true;
                    }
            // Some whole puffs carry the colouring; neighbours share it more often than not.
            foreach (var puff in puffs)
            {
                float n = Mathf.PerlinNoise(puff.Place.x * 42f + 7.3f, puff.Place.y * 34f + puff.Place.z * 42f + 3.1f);
                puff.Blue = Ease(0.5f, 0.62f, n);
            }
        }

        // Inside the foam, or in the glass: no place for a small puff.
        private bool Buried(Vector3 p, List<int> among)
        {
            float best = 1f;
            foreach (int i in among) best = FoamBody.Join(best, Vector3.Distance(p, puffs[i].Place) - puffs[i].Radius);
            return FoamBody.Cut(best, p, mouth, 1f) < -0.0015f;
        }

        // ---- Motion ---------------------------------------------------------------------------------------

        private static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        private static Vector3 Travel(Puff puff, float s)
        {
            int i = System.Array.BinarySearch(puff.Along, s);
            if (i < 0) i = ~i;
            if (i == 0) return puff.Way[0];
            if (i >= puff.Way.Length) return puff.Way[puff.Way.Length - 1];
            return Vector3.Lerp(puff.Way[i - 1], puff.Way[i], Mathf.InverseLerp(puff.Along[i - 1], puff.Along[i], s));
        }

        // Where every puff is at this moment: place and size, and how much colouring it carries. Returns how many
        // there are to be seen.
        public int Pose(float t, Unity.Collections.NativeArray<float4> places, Unity.Collections.NativeArray<float> blue)
        {
            float u = Mathf.InverseLerp(Comes + 0.25f, 7f, t);
            float flow = flowLength * (1f - Mathf.Pow(1f - u, 1.75f)), left = flowLength - flow;
            float busy = Mathf.Pow(1f - u, 0.75f) * Ease(Comes, Comes + 0.4f, t);
            // The cap bursts out, shoots up and sinks back.
            float birth = Ease(Comes - 0.1f, Comes + 0.75f, t), since = Mathf.Max(0f, t - Comes);
            float tall = 1f + 0.75f * Mathf.Sin(Mathf.Min(since / 1.5f, 1f) * Mathf.PI) * Mathf.Exp(-since * 0.35f) + 0.05f * busy * Mathf.Sin(since * 4.3f);
            float wide = 1f / Mathf.Sqrt(Mathf.Lerp(1f, tall, 0.5f));
            Hang = birth >= 1f ? 1f : 0.026f * Ease(0.5f, 1f, birth) - 0.0006f;
            Top = mouth;
            int count = 0;
            for (int i = 0; i < puffs.Count; i++)
            {
                var puff = puffs[i];
                var p = puff.Place;
                float r = puff.Radius;
                turned[i] = Quaternion.identity;
                placed[i] = 0f;
                if (puff.On >= 0)
                {
                    var on = placed[puff.On];
                    float size = on.w / puffs[puff.On].Radius;
                    if (size <= 0f) continue;
                    p = (Vector3)on.xyz + turned[puff.On] * puff.Offset * size;
                    r *= size;
                    if (puff.Passing) r *= Ease(0.001f, 0.022f, ahead[puff.On]);
                }
                else if (puff.Core)
                {
                    p = Stretch(p, tall, wide, birth);
                    r *= Mathf.Lerp(0.5f, 1f, birth) * Mathf.Lerp(1f, wide, 0.5f);
                }
                else if (puff.Cap)
                {
                    // Round the cap from its top to its edge, then up again from inside.
                    float polar = CapLow + Mathf.Repeat(puff.Polar - CapLow - left * puff.Pace / 0.018f * Mathf.Rad2Deg, CapHigh - CapLow);
                    float size = Ease(CapLow, 8f, polar) * (1f - Ease(122f, CapHigh, polar));
                    float a = Mathf.Max(polar, 0f) * Mathf.Deg2Rad, flat = Mathf.Sin(a) * puff.Away;
                    p = cap + new Vector3(Mathf.Cos(puff.Round) * flat, Mathf.Cos(a) * puff.Away, Mathf.Sin(puff.Round) * flat) * Mathf.Lerp(0.75f, 1f, size);
                    if (puff.Passing) size *= Ease(0f, 0.045f, left);
                    p = Stretch(p, tall, wide, birth);
                    r *= size * Mathf.Lerp(0.5f, 1f, birth);
                }
                else
                {
                    float gone = (flow - puff.Late) * puff.Pace, s = gone;
                    if (puff.Early)
                    {
                        // Slows down softly as it gets to its place.
                        const float soft = 0.006f;
                        s = puff.Length - soft * Mathf.Log(1f + Mathf.Exp((puff.Length - gone) / soft));
                    }
                    if (s <= 0f) continue;
                    s = Mathf.Min(s, puff.Length);
                    ahead[i] = puff.Length - s;
                    p = Travel(puff, s);
                    if (puff.Early && !puff.Drop) r = Mathf.Lerp(Mathf.Clamp(r, 0.0108f, 0.0122f), r, Ease(puff.Length - 0.02f, puff.Length, s));
                    r *= Mathf.Lerp(0.5f, 1f, Ease(0f, 0.024f, s));
                    var outward = new Vector3(p.x - mouth.x, 0f, p.z - mouth.z).normalized;
                    turned[i] = Quaternion.AngleAxis(-ahead[i] / 0.011f * 0.32f * Mathf.Rad2Deg, Vector3.Cross(outward, Vector3.down));
                }
                r *= 1f + 0.045f * busy * Mathf.Sin(t * 5.2f + puff.Beat);
                placed[i] = new float4(p, r);
                if (r <= 0.0006f) continue;
                places[count] = placed[i];
                blue[count++] = puff.Blue;
                if (p.y + r > Top.y && new Vector2(p.x - mouth.x, p.z - mouth.z).magnitude < 0.02f) Top = p + Vector3.up * r;
            }
            return count;
        }

        private Vector3 Stretch(Vector3 p, float tall, float wide, float birth)
        {
            float h = p.y - mouth.y;
            p = new Vector3(mouth.x + (p.x - mouth.x) * wide, mouth.y + (h > 0f ? h * tall : h), mouth.z + (p.z - mouth.z) * wide);
            return Vector3.Lerp(mouth + Vector3.down * 0.014f, p, birth);
        }
    }
}

using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARChemLab
{
    // Draws the elephant-toothpaste foam: one smooth cartoon skin round all its puffs (FoamPuffs), the shadow it
    // lays on the table, and a few soap bubbles. The skin is found on a grid, then every point of it is moved onto
    // the true surface, so a coarse grid is enough. Positions are local to the rig.
    public sealed class FoamBody
    {
        // The grid the skin is found on.
        private const float Cell = 0.0016f;
        private static readonly int3 Size = new int3(84, 117, 81);
        private static readonly float3 Low = new float3(-0.0605f, -0.0125f, -0.0585f);
        private const float Band = 0.0035f;                 // how far outside the foam the distances are right
        private const int MostVertices = 30000;
        // A coarser one, with distances that are right farther out, for shade and shadow.
        private const float WideCell = 0.0032f, WideBand = 0.013f;
        private static readonly int3 WideSize = new int3(49, 68, 48);
        private static readonly float3 WideLow = new float3(-0.0765f, -0.0165f, -0.0745f);
        // Which puffs are near each part of the space.
        private const float Bin = 0.0064f;
        private static readonly int3 Bins = new int3(21, 29, 21);

        private const float Blend = 0.0021f;                // how softly puffs run into each other
        private static readonly float3 White = new float3(1f, 1f, 0.9657f), Blue = new float3(0.2738f, 0.7288f, 0.9657f);
        private static readonly float3 Sun = math.normalize(new float3(-0.5f, 0.78f, -0.38f));

        private const int ShadowSide = 72;
        private const float ShadowReach = 0.09f;

        public const string SkinMaterial = "FoamCream", ShadowMaterial = "FoamShadow", BubbleMaterial = "SoapBubble";
        // When the last bubble has burst nothing moves any more.
        public const float Duration = 10f;

        private readonly FoamPuffs crowd;
        private readonly Vector3 mouth;
        private readonly Mesh skin, shadow;
        private readonly GameObject body;
        private readonly Transform[] resting, floating;
        private int shownFrame = -1;

        private NativeArray<float4> puffs;                  // place and size
        private NativeArray<float> blue;
        private NativeArray<float> field, wide;
        private NativeArray<int2> touched;                  // in each row of the grid, the cells foam comes near
        private NativeArray<int> index, triangles, used;    // used: points, corners
        private NativeArray<int> binStart, binPuffs;
        private NativeArray<SkinVertex> vertices;
        private NativeArray<ShadowVertex> ground;
        private NativeArray<float4> rests;

        [StructLayout(LayoutKind.Sequential)]
        private struct SkinVertex { public float3 Position, Normal; public float4 Colour; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ShadowVertex { public float3 Position; public float4 Colour; }

        public bool Showing { get; private set; }

        // The top of the foam over the opening, for the splint and the steam.
        public Vector3 Top => Showing ? crowd.Top : mouth;

        public FoamBody(Transform parent, Mesh sphere, Vector3 mouth)
        {
            this.mouth = mouth;
            crowd = new FoamPuffs(mouth);
            const Allocator keep = Allocator.Persistent;
            puffs = new NativeArray<float4>(crowd.Most, keep);
            blue = new NativeArray<float>(crowd.Most, keep);
            field = new NativeArray<float>(Size.x * Size.y * Size.z, keep);
            wide = new NativeArray<float>(WideSize.x * WideSize.y * WideSize.z, keep);
            touched = new NativeArray<int2>(Size.y * Size.z, keep);
            index = new NativeArray<int>(field.Length, keep);
            vertices = new NativeArray<SkinVertex>(MostVertices, keep);
            triangles = new NativeArray<int>(MostVertices * 6, keep);
            used = new NativeArray<int>(2, keep);
            binStart = new NativeArray<int>(Bins.x * Bins.y * Bins.z + 1, keep);
            binPuffs = new NativeArray<int>(crowd.Most * 160, keep);
            ground = new NativeArray<ShadowVertex>(ShadowSide * ShadowSide, keep);
            rests = new NativeArray<float4>(FoamPuffs.Resting.Length, keep);

            skin = new Mesh { name = "Foam" };
            skin.MarkDynamic();
            skin.SetVertexBufferParams(MostVertices, new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Normal), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4));
            skin.SetIndexBufferParams(triangles.Length, IndexFormat.UInt32);
            skin.subMeshCount = 1;

            shadow = new Mesh { name = "Foam shadow" };
            shadow.MarkDynamic();
            shadow.SetVertexBufferParams(ground.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4));
            var tiles = new int[(ShadowSide - 1) * (ShadowSide - 1) * 6];
            int n = 0;
            for (int z = 0; z < ShadowSide - 1; z++)
                for (int x = 0; x < ShadowSide - 1; x++)
                {
                    int i = z * ShadowSide + x;
                    tiles[n++] = i; tiles[n++] = i + ShadowSide; tiles[n++] = i + 1;
                    tiles[n++] = i + 1; tiles[n++] = i + ShadowSide; tiles[n++] = i + ShadowSide + 1;
                }
            shadow.SetIndexBufferParams(tiles.Length, IndexFormat.UInt32);
            shadow.SetIndexBufferData(tiles, 0, 0, tiles.Length, Quiet);
            shadow.subMeshCount = 1;
            shadow.SetSubMesh(0, new SubMeshDescriptor(0, tiles.Length), Quiet);
            skin.bounds = shadow.bounds = new Bounds(new Vector3(0f, 0.08f, 0f), new Vector3(0.22f, 0.22f, 0.22f));

            body = LabMeshKit.Visual("Foam", parent, skin, Resources.Load<Material>(SkinMaterial));
            LabMeshKit.Visual("Foam shadow", body.transform, shadow, Resources.Load<Material>(ShadowMaterial));
            var clear = Resources.Load<Material>(BubbleMaterial);
            resting = Bubbles(FoamPuffs.Resting.Length);
            floating = Bubbles(5);
            Clear();

            Transform[] Bubbles(int count)
            {
                var made = new Transform[count];
                for (int i = 0; i < count; i++) made[i] = LabMeshKit.Visual("Soap bubble", body.transform, sphere, clear).transform;
                return made;
            }
        }

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        public void Destroy()
        {
            if (skin != null) Object.Destroy(skin);
            if (shadow != null) Object.Destroy(shadow);
            if (!puffs.IsCreated) return;
            puffs.Dispose(); blue.Dispose(); field.Dispose(); wide.Dispose(); touched.Dispose(); index.Dispose(); vertices.Dispose();
            triangles.Dispose(); used.Dispose(); binStart.Dispose(); binPuffs.Dispose(); ground.Dispose(); rests.Dispose();
        }

        public void Clear()
        {
            Showing = false;
            shownFrame = -1;
            body.SetActive(false);
        }

        // The foam as it is this many seconds after the catalyst went in.
        public void Show(float t)
        {
            // Thirty times a second is enough, and once the foam has come to rest its skin is left as it is.
            int frame = Mathf.FloorToInt(Mathf.Min(t, FoamPuffs.Rests) * 30f);
            if (frame != shownFrame)
            {
                shownFrame = frame;
                Draw(Mathf.Min(t, FoamPuffs.Rests));
            }
            Showing = true;
            body.SetActive(true);
            Float(t);
        }

        private void Draw(float t)
        {
            int count = crowd.Pose(t, puffs, blue);
            var place = new Place { Mouth = mouth, Hang = crowd.Hang };
            var sort = new SortJob { Puffs = puffs, Count = count, Start = binStart, List = binPuffs }.Schedule();
            var fill = new FillJob { Puffs = puffs, Count = count, Place = place, Field = field, Touched = touched }.Schedule(Size.z, 2);
            var far = new WideJob { Puffs = puffs, Count = count, Place = place, Wide = wide }.Schedule(WideSize.z, 2);
            var net = new SkinJob { Field = field, Touched = touched, Index = index, Vertices = vertices, Triangles = triangles, Used = used }.Schedule(fill);
            var dark = new ShadowJob { Wide = wide, Centre = mouth, Vertices = ground }.Schedule(ground.Length, 128, far);
            var near = new Crowd { Puffs = puffs, Blue = blue, Start = binStart, List = binPuffs, Place = place };
            JobHandle.CombineDependencies(net, sort, far).Complete();
            var finish = new FinishJob { Near = near, Wide = wide, Vertices = vertices }.Schedule(used[0], 128);
            if (t > FoamPuffs.Resting[4].comes - 0.1f)
            {
                for (int i = 0; i < rests.Length; i++) rests[i] = new float4(FoamPuffs.Resting[i].place, FoamPuffs.Resting[i].radius);
                new RestJob { Near = near, Wide = wide, Spots = rests }.Schedule(finish).Complete();
            }
            finish.Complete();
            dark.Complete();

            skin.SetVertexBufferData(vertices, 0, 0, used[0], 0, Quiet);
            skin.SetIndexBufferData(triangles, 0, 0, used[1], Quiet);
            skin.SetSubMesh(0, new SubMeshDescriptor(0, used[1]), Quiet);
            shadow.SetVertexBufferData(ground, 0, 0, ground.Length, 0, Quiet);
        }

        // Soap bubbles leave the cap one after the other, drift up and burst; a few more come to sit on the foam.
        private void Float(float t)
        {
            static float Swell(float age)
            {
                float a = age / 0.45f;
                return a <= 0f ? 0f : a >= 1f ? 1f : 1f - Mathf.Pow(1f - a, 3f) * Mathf.Cos(a * 5f);
            }
            void Put(Transform bubble, Vector3 p, float size)
            {
                bubble.gameObject.SetActive(size > 0f);
                bubble.localPosition = p;
                bubble.localScale = Vector3.one * size;
            }
            for (int i = 0; i < resting.Length; i++)
                Put(resting[i], (Vector3)rests[i].xyz, FoamPuffs.Resting[i].radius * 2f * Swell(t - FoamPuffs.Resting[i].comes));
            foreach (var bubble in floating) bubble.gameObject.SetActive(false);
            for (int i = 0; i < 11; i++)
            {
                float age = t - 0.95f - i * 0.62f, life = 1.7f + 0.5f * Mathf.Sin(i * 2.1f);
                if (age <= 0f || age > life) continue;
                float way = i * 2.4f, r = 0.0026f + 0.0022f * Mathf.Abs(Mathf.Sin(i * 1.3f));
                var p = mouth + new Vector3(Mathf.Cos(way) * (0.019f + age * 0.011f) + 0.0025f * Mathf.Sin(age * 3f + i), 0.02f + age * (0.017f + 0.004f * Mathf.Sin(i * 3.7f)), Mathf.Sin(way) * 0.014f - 0.006f);
                Put(floating[i % floating.Length], p, r * 2f * Swell(age) * (1f + 0.25f * Mathf.InverseLerp(life - 0.08f, life, age)));
            }
        }

        // ---- The surface ----------------------------------------------------------------------------------

        // Where foam can be: not in the glass, not below the table, and no farther under the rim than it has come.
        private struct Place { public float3 Mouth; public float Hang; }

        // The distance to two things run softly into one.
        public static float Join(float a, float b)
        {
            float h = math.max(Blend - math.abs(a - b), 0f) / Blend;
            return math.min(a, b) - h * h * Blend * 0.25f;
        }

        // Foam against the glass ends in a round edge, not in thin shreds.
        private static float Edge(float away, float below) =>
            0.0016f * math.saturate(1f - (away - FoamSet.GlassRadius) / 0.0028f) * math.saturate(below / 0.002f);

        public static float Cut(float d, float3 p, float3 mouth, float hang)
        {
            d += Edge(math.length(p.xz - mouth.xz), mouth.y - p.y);
            float glass = math.min(FoamSet.GlassRadius + 0.0003f - math.length(p.xz - mouth.xz), mouth.y - p.y);
            return math.max(math.max(d, glass), math.max(mouth.y - hang - p.y, FoamSet.FloorAt(p.x, p.z) - p.y));
        }

        // Distances from a grid, between its points.
        private static float Look(in NativeArray<float> wide, float3 p)
        {
            var g = (p - WideLow) / WideCell;
            if (math.any(g < 0f) || math.any(g > (float3)WideSize - 1.01f)) return WideBand;
            var i = (int3)g;
            var f = g - i;
            int a = (i.z * WideSize.y + i.y) * WideSize.x + i.x, up = WideSize.x, on = WideSize.x * WideSize.y;
            float low = math.lerp(math.lerp(wide[a], wide[a + 1], f.x), math.lerp(wide[a + up], wide[a + up + 1], f.x), f.y);
            a += on;
            float high = math.lerp(math.lerp(wide[a], wide[a + 1], f.x), math.lerp(wide[a + up], wide[a + up + 1], f.x), f.y);
            return math.lerp(low, high, f.z);
        }

        // How much of the sun gets to this place, with a soft border.
        private static float Lit(in NativeArray<float> wide, float3 p)
        {
            float lit = 1f, t = 0.004f;
            for (int i = 0; i < 24 && t < 0.16f && lit > 0.01f; i++)
            {
                float d = Look(wide, p + Sun * t);
                lit = math.min(lit, 9f * d / t + 0.12f);
                t += math.clamp(d, 0.002f, 0.012f);
            }
            return math.saturate(lit);
        }

        private struct Crowd
        {
            [ReadOnly] public NativeArray<float4> Puffs;
            [ReadOnly] public NativeArray<float> Blue;
            [ReadOnly] public NativeArray<int> Start, List;
            public Place Place;

            // The distance to the foam, the way out of it, and how blue it is here.
            public float At(float3 p, out float3 outward, out float tint)
            {
                float best = Band; float sum = 1e-6f, blue = 0f;
                outward = new float3(0f, 1f, 0f);
                var bin = (int3)((p - Low) / Bin);
                if (math.all(bin >= 0) && math.all(bin < Bins))
                {
                    int at = (bin.z * Bins.y + bin.y) * Bins.x + bin.x;
                    for (int k = Start[at]; k < Start[at + 1]; k++)
                    {
                        int i = List[k];
                        var puff = Puffs[i];
                        var from = p - puff.xyz;
                        float length = math.length(from), d = length - puff.w;
                        float much = math.exp(-d / 0.0011f);
                        sum += much; blue += much * Blue[i];
                        if (d > best + Blend) continue;
                        float h = math.max(Blend - math.abs(best - d), 0f) / Blend;
                        var way = from / math.max(length, 1e-6f);
                        outward = d < best ? math.lerp(way, outward, h * 0.5f) : math.lerp(outward, way, h * 0.5f);
                        best = math.min(best, d) - h * h * Blend * 0.25f;
                    }
                }
                tint = blue / sum;
                // The flat places where the foam lies against the glass and the table.
                var flat = p.xz - Place.Mouth.xz;
                float away = math.length(flat), side = FoamSet.GlassRadius + 0.0003f - away, over = Place.Mouth.y - p.y;
                best += Edge(away, over);
                float glass = math.min(side, over);
                if (glass > best) { best = glass; outward = side < over ? new float3(-flat.x, 0f, -flat.y) / math.max(away, 1e-6f) : new float3(0f, -1f, 0f); }
                float under = math.max(Place.Mouth.y - Place.Hang - p.y, FoamSet.FloorAt(p.x, p.z) - p.y);
                if (under > best) { best = under; outward = new float3(0f, -1f, 0f); }
                outward = math.normalizesafe(outward, new float3(0f, 1f, 0f));
                return best;
            }
        }

        // ---- Jobs -----------------------------------------------------------------------------------------

        [BurstCompile]
        private struct SortJob : IJob
        {
            [ReadOnly] public NativeArray<float4> Puffs;
            public int Count;
            public NativeArray<int> Start;
            [WriteOnly] public NativeArray<int> List;

            public void Execute()
            {
                // Count, then place: the puffs of each bin stay in order.
                for (int i = 0; i < Start.Length; i++) Start[i] = 0;
                for (int i = 0; i < Count; i++) Each(i, false);
                int sum = 0;
                for (int i = 0; i < Start.Length; i++) { int here = Start[i]; Start[i] = sum; sum += here; }
                for (int i = 0; i < Count; i++) Each(i, true);
                for (int i = Start.Length - 1; i > 0; i--) Start[i] = Start[i - 1];
                Start[0] = 0;
            }

            private void Each(int i, bool place)
            {
                var puff = Puffs[i];
                float reach = puff.w + Band + Blend;
                var from = math.max((int3)math.floor((puff.xyz - reach - Low) / Bin), 0);
                var to = math.min((int3)math.floor((puff.xyz + reach - Low) / Bin), Bins - 1);
                for (int z = from.z; z <= to.z; z++)
                    for (int y = from.y; y <= to.y; y++)
                        for (int x = from.x; x <= to.x; x++)
                        {
                            var corner = Low + new float3(x, y, z) * Bin;
                            if (math.distancesq(math.clamp(puff.xyz, corner, corner + Bin), puff.xyz) > reach * reach) continue;
                            int at = (z * Bins.y + y) * Bins.x + x;
                            if (place) { if (Start[at] < List.Length) List[Start[at]] = i; }
                            Start[at]++;
                        }
            }
        }

        // The distance to the foam at each place of one slice of the grid.
        [BurstCompile]
        private struct FillJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float4> Puffs;
            public int Count;
            public Place Place;
            [NativeDisableParallelForRestriction] public NativeArray<float> Field;
            [NativeDisableParallelForRestriction] public NativeArray<int2> Touched;

            public void Execute(int z)
            {
                int start = z * Size.x * Size.y;
                for (int i = start; i < start + Size.x * Size.y; i++) Field[i] = Band;
                for (int y = 0; y < Size.y; y++) Touched[z * Size.y + y] = new int2(Size.x, -1);
                float pz = Low.z + z * Cell;
                for (int i = 0; i < Count; i++)
                {
                    var puff = Puffs[i];
                    float reach = puff.w + Band, dz = pz - puff.z, left = reach * reach - dz * dz;
                    if (left <= 0f) continue;
                    float half = math.sqrt(left);
                    int y0 = math.max(0, (int)math.ceil((puff.y - half - Low.y) / Cell)), y1 = math.min(Size.y - 1, (int)math.floor((puff.y + half - Low.y) / Cell));
                    for (int y = y0; y <= y1; y++)
                    {
                        float dy = Low.y + y * Cell - puff.y, across = math.sqrt(math.max(0f, left - dy * dy)), square = dy * dy + dz * dz;
                        int x0 = math.max(0, (int)math.ceil((puff.x - across - Low.x) / Cell)), x1 = math.min(Size.x - 1, (int)math.floor((puff.x + across - Low.x) / Cell));
                        if (x1 < x0) continue;
                        var row = Touched[z * Size.y + y];
                        Touched[z * Size.y + y] = new int2(math.min(row.x, x0), math.max(row.y, x1));
                        int at = start + y * Size.x;
                        for (int x = x0; x <= x1; x++)
                        {
                            float dx = Low.x + x * Cell - puff.x;
                            Field[at + x] = Join(Field[at + x], math.sqrt(dx * dx + square) - puff.w);
                        }
                    }
                }
                for (int y = 0; y < Size.y; y++)
                {
                    var row = Touched[z * Size.y + y];
                    for (int x = row.x; x <= row.y; x++)
                    {
                        int at = start + y * Size.x + x;
                        if (Field[at] < 0f) Field[at] = Cut(Field[at], Low + new float3(x, y, z) * Cell, Place.Mouth, Place.Hang);
                    }
                }
            }
        }

        [BurstCompile]
        private struct WideJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float4> Puffs;
            public int Count;
            public Place Place;
            [NativeDisableParallelForRestriction] public NativeArray<float> Wide;

            public void Execute(int z)
            {
                int start = z * WideSize.x * WideSize.y;
                for (int i = start; i < start + WideSize.x * WideSize.y; i++) Wide[i] = WideBand;
                float pz = WideLow.z + z * WideCell;
                for (int i = 0; i < Count; i++)
                {
                    var puff = Puffs[i];
                    float reach = puff.w + WideBand, dz = pz - puff.z, left = reach * reach - dz * dz;
                    if (left <= 0f) continue;
                    float half = math.sqrt(left);
                    int x0 = math.max(0, (int)math.ceil((puff.x - half - WideLow.x) / WideCell)), x1 = math.min(WideSize.x - 1, (int)math.floor((puff.x + half - WideLow.x) / WideCell));
                    int y0 = math.max(0, (int)math.ceil((puff.y - half - WideLow.y) / WideCell)), y1 = math.min(WideSize.y - 1, (int)math.floor((puff.y + half - WideLow.y) / WideCell));
                    for (int y = y0; y <= y1; y++)
                    {
                        float dy = WideLow.y + y * WideCell - puff.y;
                        int at = start + y * WideSize.x;
                        for (int x = x0; x <= x1; x++)
                        {
                            float dx = WideLow.x + x * WideCell - puff.x;
                            Wide[at + x] = Join(Wide[at + x], math.sqrt(dx * dx + dy * dy + dz * dz) - puff.w);
                        }
                    }
                }
                for (int i = 0; i < WideSize.x * WideSize.y; i++)
                    Wide[start + i] = Cut(Wide[start + i], WideLow + new float3(i % WideSize.x, i / WideSize.x, z) * WideCell, Place.Mouth, Place.Hang);
            }
        }

        // The skin: one point in every cell of the grid that the surface passes through, joined to its neighbours.
        [BurstCompile]
        private struct SkinJob : IJob
        {
            [ReadOnly] public NativeArray<float> Field;
            [ReadOnly] public NativeArray<int2> Touched;
            public NativeArray<int> Index, Triangles, Used;
            public NativeArray<SkinVertex> Vertices;

            public void Execute()
            {
                int count = 0, corners = 0;
                int up = Size.x, on = Size.x * Size.y;
                for (int z = 0; z < Size.z - 1; z++)
                    for (int y = 0; y < Size.y - 1; y++)
                    {
                        int row = z * Size.y + y;
                        int2 a0 = Touched[row], a1 = Touched[row + 1], a2 = Touched[row + Size.y], a3 = Touched[row + Size.y + 1];
                        int from = math.max(0, math.min(math.min(a0.x, a1.x), math.min(a2.x, a3.x)) - 1), to = math.min(Size.x - 2, math.max(math.max(a0.y, a1.y), math.max(a2.y, a3.y)));
                        for (int x = from; x <= to; x++)
                        {
                            int at = row * Size.x + x;
                            float a = Field[at], b = Field[at + 1], c = Field[at + up], d = Field[at + up + 1];
                            float e = Field[at + on], f = Field[at + on + 1], g = Field[at + on + up], h = Field[at + on + up + 1];
                            float low = math.min(math.min(math.min(a, b), math.min(c, d)), math.min(math.min(e, f), math.min(g, h)));
                            float high = math.max(math.max(math.max(a, b), math.max(c, d)), math.max(math.max(e, f), math.max(g, h)));
                            if (low >= 0f || high < 0f || count >= Vertices.Length) { Index[at] = -1; continue; }
                            float3 sum = 0f; float cuts = 0f;
                            void Cross(float p, float q, float3 start, float3 end)
                            {
                                if (p < 0f == q < 0f) return;
                                sum += math.lerp(start, end, p / (p - q));
                                cuts++;
                            }
                            Cross(a, b, new float3(0, 0, 0), new float3(1, 0, 0)); Cross(c, d, new float3(0, 1, 0), new float3(1, 1, 0));
                            Cross(e, f, new float3(0, 0, 1), new float3(1, 0, 1)); Cross(g, h, new float3(0, 1, 1), new float3(1, 1, 1));
                            Cross(a, c, new float3(0, 0, 0), new float3(0, 1, 0)); Cross(b, d, new float3(1, 0, 0), new float3(1, 1, 0));
                            Cross(e, g, new float3(0, 0, 1), new float3(0, 1, 1)); Cross(f, h, new float3(1, 0, 1), new float3(1, 1, 1));
                            Cross(a, e, new float3(0, 0, 0), new float3(0, 0, 1)); Cross(b, f, new float3(1, 0, 0), new float3(1, 0, 1));
                            Cross(c, g, new float3(0, 1, 0), new float3(0, 1, 1)); Cross(d, h, new float3(1, 1, 0), new float3(1, 1, 1));
                            Index[at] = count;
                            Vertices[count++] = new SkinVertex { Position = Low + (new float3(x, y, z) + sum / math.max(1f, cuts)) * Cell };
                            if (x == 0 || y == 0 || z == 0) continue;
                            bool inside = a < 0f;
                            if (inside != b < 0f) Quad(at - up - on, at - on, at, at - up, inside, ref corners);
                            if (inside != c < 0f) Quad(at - 1 - on, at - 1, at, at - on, inside, ref corners);
                            if (inside != e < 0f) Quad(at - 1 - up, at - up, at, at - 1, inside, ref corners);
                        }
                    }
                Used[0] = count;
                Used[1] = corners;
            }

            private void Quad(int a, int b, int c, int d, bool turn, ref int corners)
            {
                int i = Index[a], j = Index[b], k = Index[c], l = Index[d];
                if (i < 0 || j < 0 || k < 0 || l < 0 || corners + 6 > Triangles.Length) return;
                if (!turn) (j, l) = (l, j);
                Triangles[corners++] = i; Triangles[corners++] = j; Triangles[corners++] = k;
                Triangles[corners++] = i; Triangles[corners++] = k; Triangles[corners++] = l;
            }
        }

        // Each point of the skin goes onto the true surface and gets its colour and light.
        [BurstCompile]
        private struct FinishJob : IJobParallelFor
        {
            public Crowd Near;
            [ReadOnly] public NativeArray<float> Wide;
            public NativeArray<SkinVertex> Vertices;

            public void Execute(int i)
            {
                var v = Vertices[i];
                float d = Near.At(v.Position, out var n, out float blue);
                v.Position -= n * math.clamp(d, -Cell * 0.5f, Cell * 0.5f);
                Near.At(v.Position, out v.Normal, out blue);
                n = v.Normal;
                // Foam close by keeps the light out.
                float hidden = math.saturate(1f - Near.At(v.Position + n * 0.002f, out _, out _) / 0.002f)
                    + math.saturate(1f - Look(Wide, v.Position + n * 0.005f) / 0.005f) + math.saturate(1f - Look(Wide, v.Position + n * 0.011f) / 0.011f);
                float open = math.saturate(1f - hidden * 0.36f) * math.lerp(0.3f, 1f, Lit(Wide, v.Position + n * 0.0015f));
                v.Colour = new float4(math.lerp(White, Blue, blue), open);
                Vertices[i] = v;
            }
        }

        [BurstCompile]
        private struct ShadowJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float> Wide;
            public float3 Centre;
            [WriteOnly] public NativeArray<ShadowVertex> Vertices;

            public void Execute(int i)
            {
                float2 at = new float2(i % ShadowSide, i / ShadowSide) / (ShadowSide - 1f) * 2f - 1f;
                float x = Centre.x + at.x * ShadowReach, z = Centre.z + at.y * ShadowReach;
                var p = new float3(x, FoamSet.FloorAt(x, z) + 0.0004f, z);
                float near = math.saturate(1f - Look(Wide, p + new float3(0f, 0.004f, 0f)) / 0.011f);
                // It ends before the edge of the table.
                float table = math.saturate((0.086f - x) / 0.004f) * math.saturate((0.086f - z) / 0.004f) * math.saturate((1f - math.cmax(math.abs(at))) * 20f);
                Vertices[i] = new ShadowVertex { Position = p, Colour = new float4(0f, 0f, 0f, table * math.saturate((1f - Lit(Wide, p)) * 0.6f + near * near * 0.45f)) };
            }
        }

        // Soap bubbles slide to the surface of the foam and sit on it.
        [BurstCompile]
        private struct RestJob : IJob
        {
            public Crowd Near;
            [ReadOnly] public NativeArray<float> Wide;
            public NativeArray<float4> Spots;

            public void Execute()
            {
                for (int i = 0; i < Spots.Length; i++)
                {
                    float3 p = Spots[i].xyz;
                    float r = Spots[i].w;
                    for (int k = 0; k < 10; k++)
                    {
                        float d = Near.At(p, out var n, out _);
                        if (d >= Band * 0.9f)
                        {
                            // Too far out for the fine distances.
                            const float e = WideCell;
                            d = Look(Wide, p);
                            n = math.normalizesafe(new float3(Look(Wide, p + new float3(e, 0f, 0f)) - Look(Wide, p - new float3(e, 0f, 0f)),
                                Look(Wide, p + new float3(0f, e, 0f)) - Look(Wide, p - new float3(0f, e, 0f)), Look(Wide, p + new float3(0f, 0f, e)) - Look(Wide, p - new float3(0f, 0f, e))));
                        }
                        p -= n * (d - r * 0.55f);
                    }
                    Spots[i] = new float4(p, r);
                }
            }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 17: the elephant-toothpaste foam is simulated here, once, and stored for the device to play back
    // (FoamBake). Every stored frame is checked: the drawn foam must not dip into the tray or bench, cut into
    // the glass, hang off the bench, pass through the catalyst beaker or the thermometer, or sink into itself.
    public static class Stage17Setup
    {
        private const string Folder = "Assets/ARChemLab/Resources";
        private const float FrameRate = 30f;
        private const float MaxSeconds = 14f;

        public struct Report
        {
            public int Frames, Points;
            public float Seconds, Peak;
            public float Floor, Glass, Edge, Posts, Self, Lens;
            public override string ToString() =>
                $"{Frames} frames, {Seconds:0.0} s, {Points} points, peak {Peak * 100f:0.0} cm | worst: floor {Floor * 1000f:0.0} mm, " +
                $"glass {Glass * 1000f:0.0} mm, bench edge {Edge * 1000f:0.0} mm, beaker/thermometer {Posts * 1000f:0.0} mm, " +
                $"foam-in-foam {Self:0.00} of touching, lens {Lens * 1000f:0.0} mm (negative = into it)";
        }

        [MenuItem("AR ChemLab/Stage 17/Bake Foam")]
        public static void BakeMenu() => Debug.Log("[AR ChemLab] Foam baked: " + Bake());

        public static Report Bake(System.Action<FoamRopeSim> tune = null)
        {
            var sim = FoamSet.CreateSimulation();
            tune?.Invoke(sim);
            var frames = new List<List<Vector3>>();
            int stepsPerFrame = Mathf.RoundToInt(1f / (FoamRopeSim.Step * FrameRate));
            for (int step = 0; sim.Time < MaxSeconds; step++)
            {
                sim.Tick();
                if (step % stepsPerFrame != 0) continue;
                frames.Add(new List<Vector3>(sim.Points));
                if (sim.Settled) break;
            }

            var report = Check(frames);
            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            string path = $"{Folder}/{FoamSet.BakeName}.asset";
            var bake = AssetDatabase.LoadAssetAtPath<FoamBake>(path);
            if (bake == null)
            {
                bake = ScriptableObject.CreateInstance<FoamBake>();
                AssetDatabase.CreateAsset(bake, path);
            }
            bake.Record(frames, FrameRate, FoamSet.Mouth.y);
            EditorUtility.SetDirty(bake);
            AssetDatabase.SaveAssets();
            return report;
        }

        // Two particle materials for the splint's flame: additive glow (fire, sparks) and alpha-blended smoke,
        // both on a soft round puff. They live in Resources so the build carries them and their shader variants.
        [MenuItem("AR ChemLab/Stage 17/Make Flame Materials")]
        public static void MakeFlameMaterials()
        {
            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            string texturePath = $"{Folder}/FlamePuff.png";
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - size * 0.5f + 0.5f, y - size * 0.5f + 0.5f).magnitude / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            var puff = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

            Particle(SplintFlame.GlowMaterial, puff, additive: true);
            Particle(SplintFlame.SmokeMaterial, puff, additive: false);
            AssetDatabase.SaveAssets();
        }

        private static void Particle(string name, Texture2D puff, bool additive)
        {
            string path = $"{Folder}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", puff);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
        }

        // Clearances of the drawn foam, frame by frame. Each figure is the worst over the whole bake.
        public static Report Check(List<List<Vector3>> frames)
        {
            var report = new Report
            {
                Frames = frames.Count, Seconds = frames.Count / FrameRate,
                Floor = 1f, Glass = 1f, Edge = 1f, Posts = 1f, Self = 9f, Lens = 1f,
            };
            var mouth = FoamSet.Mouth;
            var sim = FoamSet.CreateSimulation();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (var points in frames)
            {
                report.Points = Mathf.Max(report.Points, points.Count);
                FoamRope.Build(points, mouth, vertices, normals, uvs, triangles);
                foreach (var v in vertices)
                {
                    report.Peak = Mathf.Max(report.Peak, v.y);
                    report.Floor = Mathf.Min(report.Floor, v.y - FoamSet.FloorAt(v.x, v.z));
                    // The glass wall: between its inside and outside, below the rim.
                    float fromAxis = new Vector2(v.x - mouth.x, v.z - mouth.z).magnitude;
                    if (v.y > FoamSet.CylinderBase.y && v.y < mouth.y - 0.001f && fromAxis > FoamSet.InnerRadius + 0.0004f)
                        report.Glass = Mathf.Min(report.Glass, fromAxis - FoamSet.GlassRadius);
                    var b = sim.Bounds;
                    report.Edge = Mathf.Min(report.Edge, Mathf.Min(Mathf.Min(v.x - b.xMin, b.xMax - v.x), Mathf.Min(v.z - b.yMin, b.yMax - v.z)));
                    foreach (var post in sim.Posts)
                        report.Posts = Mathf.Min(report.Posts, new Vector2(v.x - post.x, v.z - post.z).magnitude - post.y);
                    report.Lens = Mathf.Min(report.Lens, Vector3.Distance(v, FoamSet.LensCentre) - MagnifiedView.Radius);
                }
                // Foam sinking into foam: centre distance as a share of the two radii (1 = just touching).
                for (int i = 1; i < points.Count; i++)
                {
                    float ri = FoamRopeSim.RadiusAt(i, points.Count, points[i].y, mouth.y);
                    for (int j = i + 8; j < points.Count; j++)
                    {
                        float rj = FoamRopeSim.RadiusAt(j, points.Count, points[j].y, mouth.y);
                        report.Self = Mathf.Min(report.Self, Vector3.Distance(points[i], points[j]) / (ri + rj));
                    }
                }
            }
            return report;
        }
    }
}

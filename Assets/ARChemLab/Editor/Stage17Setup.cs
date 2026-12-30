using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARChemLab.Editor
{
    // Stage 17: the elephant-toothpaste foam's skin and the splint's flame materials, kept in Resources so the
    // build carries them and their shader variants.
    public static class Stage17Setup
    {
        private const string Folder = "Assets/ARChemLab/Resources";

        // The cartoon foam's skin, its shadow and its soap bubbles.
        [MenuItem("AR ChemLab/Stage 17/Make Foam Materials")]
        public static void MakeFoamMaterials()
        {
            foreach (var (name, shader) in new[] { (FoamBody.SkinMaterial, "AR ChemLab/Foam Cream"), (FoamBody.ShadowMaterial, "AR ChemLab/Foam Shadow"), (FoamBody.BubbleMaterial, "AR ChemLab/Soap Bubble") })
            {
                string path = $"{Folder}/{name}.mat";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(new Material(Shader.Find(shader)), path);
            }
            AssetDatabase.SaveAssets();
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
    }
}

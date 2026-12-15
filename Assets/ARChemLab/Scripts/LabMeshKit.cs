using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // Meshes and materials shared by every atom and molecule on the bench, built once at startup.
    public sealed class LabMeshKit
    {
        public Mesh Sphere { get; }
        public Mesh Cylinder { get; }
        public Mesh Quad { get; }
        public Material ShadowMaterial { get; }
        public Material GlowMaterial { get; }
        public Material BondMaterial { get; }
        public Material FlashMaterial { get; }
        public TMP_FontAsset Font { get; }
        private readonly Texture2D softDisc;

        public LabMeshKit(Material shadowSource, Material glowSource, Material bondMaterial, TMP_FontAsset font)
        {
            Sphere = PrimitiveMesh(PrimitiveType.Sphere);
            Cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
            Quad = FlatQuad();
            softDisc = SoftDisc();
            ShadowMaterial = new Material(shadowSource);
            ShadowMaterial.SetTexture("_BaseMap", softDisc);
            GlowMaterial = new Material(glowSource);
            GlowMaterial.SetTexture("_BaseMap", softDisc);
            FlashMaterial = new Material(GlowMaterial);
            FlashMaterial.SetColor("_BaseColor", new Color(1f, 0.82f, 0.45f, 0.95f));
            BondMaterial = bondMaterial;
            Font = font;
        }

        public static GameObject Visual(string name, Transform parent, Mesh mesh, Material material)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = part.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return part;
        }

        public void Dispose()
        {
            Object.Destroy(Quad);
            Object.Destroy(softDisc);
            Object.Destroy(ShadowMaterial);
            Object.Destroy(GlowMaterial);
            Object.Destroy(FlashMaterial);
        }

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var primitive = GameObject.CreatePrimitive(type);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            // Destroy does nothing outside Play Mode, which would leave a 1 m primitive in the scene.
            if (Application.isPlaying) Object.Destroy(primitive);
            else Object.DestroyImmediate(primitive);
            return mesh;
        }

        // A unit quad in the XZ plane (normal +Y), half-size 1.
        private static Mesh FlatQuad()
        {
            var mesh = new Mesh { name = "Lab soft quad" };
            mesh.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Radial gradient so shadows and glows fade softly at the edge.
        private static Texture2D SoftDisc()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - size * 0.5f + 0.5f, y - size * 0.5f + 0.5f).magnitude / (size * 0.5f);
                float alpha = Mathf.Clamp01(1f - d);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}

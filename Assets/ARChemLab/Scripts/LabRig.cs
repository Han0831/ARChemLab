using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // Shared building blocks for the apparatus on the bench (balance, flask, magnified view): tinted material
    // copies, procedural meshes and world-space labels, all cleaned up with the rig.
    public abstract class LabRig : MonoBehaviour
    {
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> materials = new List<Material>();
        private static Mesh cube, sphere, cylinder;

        protected static Mesh Cube => cube != null ? cube : cube = PrimitiveMesh(PrimitiveType.Cube);
        protected static Mesh Sphere => sphere != null ? sphere : sphere = PrimitiveMesh(PrimitiveType.Sphere);
        protected static Mesh Cylinder => cylinder != null ? cylinder : cylinder = PrimitiveMesh(PrimitiveType.Cylinder);

        // A copy of a material in another colour, owned by this rig.
        protected Material Tinted(Material source, Color colour)
        {
            var material = new Material(source);
            material.SetColor("_BaseColor", colour);
            materials.Add(material);
            return material;
        }

        protected TMP_Text Text(Transform parent, TMP_FontAsset font, float size, Color colour, Vector2 box)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.font = font;
            label.fontSize = size;
            label.color = colour;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(43, 31, 24, 255);
            label.rectTransform.sizeDelta = box;
            return label;
        }

        protected GameObject Part(string name, Transform parent, LabMeshes.Builder builder, Material material)
        {
            var mesh = builder.ToMesh(name);
            meshes.Add(mesh);
            return LabMeshKit.Visual(name, parent, mesh, material);
        }

        protected static GameObject Visual(string name, Transform parent, Mesh mesh, Material material)
            => LabMeshKit.Visual(name, parent, mesh, material);

        // A reagent beaker that swings in, tips and pours into a vessel.
        protected Pourer BuildPourer(Material glass, Material liquid)
        {
            var source = new GameObject("Reagent beaker").transform;
            source.SetParent(transform, false);
            Part("Reagent glass", source, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(0.016f, 0f), new Vector2(0.016f, 0.04f), new Vector2(0.018f, 0.042f),
            }), glass);
            Part("Reagent", source, new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up * 0.026f, 0.0148f), 0.026f), liquid);
            var stream = Visual("Stream", transform, Cylinder, liquid).transform;
            return new Pourer(source, stream);
        }

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var primitive = GameObject.CreatePrimitive(type);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Destroy(primitive);
            else DestroyImmediate(primitive);
            return mesh;
        }

        protected virtual void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (mesh != null) Destroy(mesh);
            foreach (var material in materials)
                if (material != null) Destroy(material);
        }
    }

    // The pour: the reagent beaker swings in beside the vessel, tips so its lip hangs over the opening, pours
    // while the vessel's level rises from 0 to 1, then swings away.
    public sealed class Pourer
    {
        private const float Seconds = 2.2f;
        // The lip of the tipped beaker relative to its base pivot (tipped 105 degrees toward +X).
        private static readonly Vector3 LipOffset = Quaternion.Euler(0f, 0f, -105f) * new Vector3(0f, 0.042f, 0f);
        private readonly Transform source, stream;
        private float pour = -1f;

        public float Level { get; private set; }
        public bool Pouring => pour >= 0f;

        public Pourer(Transform source, Transform stream)
        {
            this.source = source;
            this.stream = stream;
            Reset();
        }

        public void Begin() => pour = 0f;

        public void Reset(float level = 0f)
        {
            pour = -1f;
            Level = level;
            source.gameObject.SetActive(false);
            stream.gameObject.SetActive(false);
        }

        // lip: where the beaker's lip should hang (local to the rig); surface: liquid height for a level.
        public void Animate(float dt, Vector3 lip, Func<float, float> surface)
        {
            if (pour < 0f) return;
            pour = Mathf.Min(pour + dt / Seconds, 1f);
            float tilt = pour < 0.2f ? pour / 0.2f : pour > 0.85f ? (1f - pour) / 0.15f : 1f;
            bool flowing = pour > 0.2f && pour < 0.85f;
            source.gameObject.SetActive(pour < 1f);
            var pivot = lip - LipOffset;
            source.localPosition = pivot + new Vector3(-0.03f, 0f, 0f) * (1f - tilt);
            source.localRotation = Quaternion.Euler(0f, 0f, -105f * tilt);
            var mouth = source.localPosition + source.localRotation * new Vector3(0f, 0.042f, 0f);
            Level = Mathf.Clamp01((pour - 0.2f) / 0.62f);
            stream.gameObject.SetActive(flowing);
            float top = mouth.y, bottom = surface(Level);
            stream.localPosition = new Vector3(mouth.x, (top + bottom) * 0.5f, mouth.z);
            stream.localScale = new Vector3(0.0035f, Mathf.Max(0.001f, (top - bottom) * 0.5f), 0.0035f);
            if (pour >= 1f)
                Reset(1f);
        }
    }
}

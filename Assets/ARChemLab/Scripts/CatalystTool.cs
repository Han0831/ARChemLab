using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The catalyst from the conditions library: a small beaker of catalyst solution (potassium iodide, KI).
    // It docks beside the reaction vessel like every tool; tapping it lifts it over the measuring cylinder
    // and pours it all in at once, then sets the empty beaker back. Beside any other vessel it only tips a
    // little, because there is nothing there for it to speed up.
    public sealed class CatalystTool : ConditionToolObject
    {
        private const float Radius = 0.013f;
        private const float Height = 0.03f;
        private const float PourSeconds = 1.6f;
        // The rim on the side it pours from, in the beaker's own space.
        private static readonly Vector3 Lip = new Vector3(-Radius, Height, 0f);

        private LabBench bench;
        private Transform beaker, contents, stream;
        private Material liquid;
        private Collider control;
        private TMP_Text hint;
        private readonly List<Material> owned = new List<Material>();
        private bool ready, placed, empty;
        private float pour = -1f, reject;
        private Vector3 target;

        public override Collider Control => control;

        public static CatalystTool Create(ConditionDefinition condition, LabBench bench, Material glass, Material liquidSource,
            TMP_FontAsset font)
        {
            var tool = new GameObject("Catalyst beaker").AddComponent<CatalystTool>();
            tool.Condition = condition;
            tool.bench = bench;
            tool.transform.SetParent(bench.ToolParent, false);
            tool.beaker = new GameObject("Beaker").transform;
            tool.beaker.SetParent(tool.transform, false);

            var glassMesh = new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(Radius, 0f), new Vector2(Radius, Height), new Vector2(Radius + 0.0015f, Height + 0.0015f),
            }).ToMesh("Catalyst glass");
            tool.Owned(glassMesh);
            LabMeshKit.Visual("Catalyst glass", tool.beaker, glassMesh, glass);
            tool.liquid = tool.Owned(liquidSource, new Color(0.95f, 0.93f, 0.8f, 0.6f));
            var fill = new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up * Height * 0.6f, Radius * 0.94f), Height * 0.6f).ToMesh("Catalyst solution");
            tool.Owned(fill);
            tool.contents = LabMeshKit.Visual("Catalyst solution", tool.beaker, fill, tool.liquid).transform;

            // "KI" on the glass, facing the learner.
            var label = Label("KI", font, 0.1f, LabTheme.Butter);
            label.transform.SetParent(tool.beaker, false);
            label.transform.localPosition = new Vector3(0f, Height * 0.62f, -Radius - 0.0012f);

            tool.stream = LabMeshKit.Visual("Catalyst stream", tool.transform, PrimitiveMesh(), tool.liquid).transform;
            tool.stream.gameObject.SetActive(false);

            var hit = new GameObject("Beaker target", typeof(SphereCollider));
            hit.transform.SetParent(tool.beaker, false);
            hit.transform.localPosition = Vector3.up * Height * 0.5f;
            ((SphereCollider)hit.GetComponent<Collider>()).radius = 0.024f;
            tool.control = hit.GetComponent<Collider>();

            tool.hint = Label((string.IsNullOrEmpty(condition.toolHint) ? "Tap to pour" : condition.toolHint) + "\n<size=140%>▼</size>",
                font, 0.09f, LabTheme.Orange);
            tool.hint.transform.SetParent(tool.transform, false);
            tool.hint.gameObject.SetActive(false);
            return tool;
        }

        public override void Carry(Vector3 benchLocal)
        {
            IsDocked = false;
            target = benchLocal + Vector3.up * 0.02f;
            if (!placed) transform.localPosition = target;
            placed = true;
            gameObject.SetActive(true);
        }

        public override void Dock()
        {
            IsDocked = true;
            target = LabBench.ToolDock;
            LabAudio.Play(LabSound.Snap);
        }

        public override void SetReady(bool value) => ready = value;

        public override void Operate()
        {
            ready = false;
            pour = 0f;
            LabAudio.Play(LabSound.Click);
        }

        public override void Reject() => reject = 1f;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, 1f - Mathf.Exp(-18f * dt));
            reject = Mathf.MoveTowards(reject, 0f, dt * 1.4f);
            transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(reject * 40f) * 14f * reject, 0f);
            AnimatePour(dt);
            bool prompting = ready && pour < 0f && !empty;
            hint.gameObject.SetActive(prompting);
            float pulse = prompting ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f;
            liquid.SetColor("_BaseColor", Color.Lerp(new Color(0.95f, 0.93f, 0.8f, 0.6f), new Color(1f, 0.85f, 0.55f, 0.85f), pulse));
            contents.gameObject.SetActive(!empty);
        }

        // Lifted over the cylinder, tipped so the rim hangs over the opening, emptied in one go, set back.
        private void AnimatePour(float dt)
        {
            if (pour < 0f)
            {
                beaker.localPosition = Vector3.zero;
                beaker.localRotation = Quaternion.identity;
                return;
            }
            pour = Mathf.Min(1f, pour + dt / PourSeconds);
            bool cylinder = bench.Vessel == VesselKind.Cylinder && bench.Foam != null;
            float tilt = pour < 0.3f ? pour / 0.3f : pour > 0.8f ? (1f - pour) / 0.2f : 1f;
            float eased = Mathf.SmoothStep(0f, 1f, tilt);
            if (cylinder)
            {
                // Everything here is in the tool's parent space (the bench's visual).
                var mouth = bench.Foam.transform.localPosition + FoamSet.Mouth;
                var rotation = Quaternion.Euler(0f, 0f, 110f * eased);
                var pivot = mouth + Vector3.up * 0.012f - rotation * Lip;
                var dockAt = transform.localPosition;
                var worldPivot = Vector3.Lerp(dockAt, pivot, eased);
                beaker.localPosition = Quaternion.Inverse(transform.localRotation) * (worldPivot - dockAt);
                beaker.localRotation = Quaternion.Inverse(transform.localRotation) * rotation;
                bool flowing = pour > 0.3f && pour < 0.75f;
                stream.gameObject.SetActive(flowing);
                if (flowing)
                {
                    var lip = transform.InverseTransformPoint(transform.parent.TransformPoint(pivot + rotation * Lip));
                    var into = transform.InverseTransformPoint(transform.parent.TransformPoint(mouth + Vector3.down * 0.03f));
                    stream.localPosition = (lip + into) * 0.5f;
                    stream.localRotation = Quaternion.FromToRotation(Vector3.up, lip - into);
                    stream.localScale = new Vector3(0.003f, Vector3.Distance(lip, into) * 0.5f, 0.003f);
                }
                if (pour > 0.6f) empty = true;
            }
            else
            {
                // Nothing to pour into: a small tip, and back.
                beaker.localRotation = Quaternion.Euler(0f, 0f, 25f * Mathf.Sin(pour * Mathf.PI));
            }
            if (pour >= 1f)
            {
                pour = -1f;
                stream.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || !hint.gameObject.activeSelf) return;
            hint.transform.position = transform.position + bench.transform.up * (0.055f + Mathf.Sin(Time.time * 3f) * 0.004f);
            hint.transform.rotation = Quaternion.LookRotation(hint.transform.position - cam.transform.position, cam.transform.up);
        }

        private static TMP_Text Label(string value, TMP_FontAsset font, float size, Color color)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(43, 31, 24, 255);
            label.rectTransform.sizeDelta = new Vector2(0.16f, 0.03f);
            label.text = value;
            return label;
        }

        private static Mesh cylinderMesh;
        private static Mesh PrimitiveMesh()
        {
            if (cylinderMesh != null) return cylinderMesh;
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinderMesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Destroy(primitive);
            return cylinderMesh;
        }

        private readonly List<Mesh> meshes = new List<Mesh>();
        private void Owned(Mesh mesh) => meshes.Add(mesh);

        private Material Owned(Material source, Color color)
        {
            var material = new Material(source);
            material.SetColor("_BaseColor", color);
            owned.Add(material);
            return material;
        }

        private void OnDestroy()
        {
            foreach (var material in owned)
                if (material != null) Destroy(material);
            foreach (var mesh in meshes)
                if (mesh != null) Destroy(mesh);
        }
    }
}

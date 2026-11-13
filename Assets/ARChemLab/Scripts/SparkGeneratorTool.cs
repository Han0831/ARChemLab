using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The ignition tool: a small spark generator with a red button. Docked beside the bell jar, two wires
    // (red and blue) run to the terminals on the jar's base, which feed the electrodes inside. Pressing the
    // button sends a spark across the electrode gap. Short callouts name the parts when it connects.
    public sealed class SparkGeneratorTool : ConditionToolObject
    {
        private const float CalloutSeconds = 6f;
        private static readonly Vector3 BodySize = new Vector3(0.042f, 0.022f, 0.032f);

        private LabBench bench;
        private Transform body;
        private Transform button;
        private Material buttonMaterial;
        private Color buttonColor;
        private Collider control;
        private TMP_Text hint;
        private LineRenderer[] wires;
        private readonly List<Material> owned = new List<Material>();
        private readonly List<(Transform label, LineRenderer leader, System.Func<Vector3> anchor, Vector3 offset)> callouts =
            new List<(Transform, LineRenderer, System.Func<Vector3>, Vector3)>();
        private bool ready;
        private float press;
        private float wireGrow;
        private float calloutTimer;
        private Vector3 target;
        private bool placed;
        private Quaternion dockRotation = Quaternion.identity;

        public override Collider Control => control;

        public static SparkGeneratorTool Create(ConditionDefinition condition, LabBench bench, Material bodyMaterial,
            Material buttonSource, Material wireSource, TMP_FontAsset font)
        {
            var tool = new GameObject("Spark generator").AddComponent<SparkGeneratorTool>();
            tool.Condition = condition;
            tool.bench = bench;
            tool.transform.SetParent(bench.ToolParent, false);

            tool.body = Primitive(PrimitiveType.Cube, "Body", tool.transform, bodyMaterial).transform;
            tool.body.localScale = BodySize;
            tool.body.localPosition = Vector3.up * BodySize.y * 0.5f;
            tool.buttonMaterial = new Material(buttonSource);
            tool.owned.Add(tool.buttonMaterial);
            tool.buttonColor = buttonSource.GetColor("_BaseColor");
            tool.button = Primitive(PrimitiveType.Cylinder, "Button", tool.transform, tool.buttonMaterial).transform;
            // Faceplate text on top of the box.
            var face = tool.Text("SPARK", font, 0.06f, new Color(0.85f, 0.88f, 0.9f));
            face.transform.SetParent(tool.transform, false);
            face.transform.localPosition = new Vector3(0.008f, BodySize.y + 0.0005f, -0.009f);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Output terminals on the side facing the jar.
            foreach (var (z, color) in new[] { (-0.006f, new Color(0.9f, 0.2f, 0.17f)), (0.006f, new Color(0.25f, 0.5f, 0.95f)) })
            {
                var post = Primitive(PrimitiveType.Sphere, "Terminal", tool.transform, tool.Owned(wireSource, color)).transform;
                post.localScale = Vector3.one * 0.005f;
                post.localPosition = new Vector3(-BodySize.x * 0.5f, BodySize.y * 0.45f, z);
            }

            var target = new GameObject("Button target", typeof(SphereCollider));
            target.transform.SetParent(tool.transform, false);
            target.transform.localPosition = Vector3.up * BodySize.y;
            ((SphereCollider)target.GetComponent<Collider>()).radius = 0.024f;
            tool.control = target.GetComponent<Collider>();

            tool.wires = new[] { tool.Wire(wireSource, new Color(0.9f, 0.2f, 0.17f)), tool.Wire(wireSource, new Color(0.25f, 0.5f, 0.95f)) };

            tool.hint = tool.Text("Press to spark\n<size=140%>▼</size>", font, 0.09f, new Color(1f, 0.6f, 0.32f));
            tool.hint.transform.SetParent(tool.transform, false);
            tool.hint.gameObject.SetActive(false);

            // Each label sits off to its own side (bench-local offsets) so none overlap.
            tool.AddCallout("Spark generator", font, () => tool.transform.position + tool.bench.transform.up * BodySize.y, new Vector3(0.03f, 0.045f, -0.01f));
            tool.AddCallout("Wires carry the current", font, () => tool.WireMidpoint(), new Vector3(-0.045f, 0.035f, -0.03f));
            tool.AddCallout("Electrodes: the spark jumps the gap", font, () => tool.bench.transform.TransformPoint(LabBench.SparkGap), new Vector3(-0.09f, 0.03f, 0f));
            tool.Animate(0f);
            return tool;
        }

        public override void Carry(Vector3 benchLocal)
        {
            IsDocked = false;
            target = benchLocal + Vector3.up * 0.02f; // lifted while carried
            if (!placed)
                transform.localPosition = target; // first appears right under the finger
            placed = true;
            gameObject.SetActive(true);
        }

        public override void Dock()
        {
            IsDocked = true;
            target = LabBench.ToolDock;
            // Turn so the terminals face the jar.
            var toJar = LabBench.ReactionZoneCentre - LabBench.ToolDock;
            dockRotation = Quaternion.LookRotation(new Vector3(toJar.x, 0f, toJar.z)) * Quaternion.Euler(0f, 90f, 0f);
            wireGrow = 0f;
            calloutTimer = CalloutSeconds;
            LabAudio.Play(LabSound.Snap);
        }

        public override void SetReady(bool value) => ready = value;

        public override void Operate()
        {
            press = 1f;
            ready = false;
            calloutTimer = 0f;
            LabAudio.Play(LabSound.Click);
        }

        private void Update() => Animate(Time.unscaledDeltaTime);

        private void Animate(float dt)
        {
            transform.localPosition = dt <= 0f ? target : Vector3.Lerp(transform.localPosition, target, 1f - Mathf.Exp(-18f * dt));
            var rotation = IsDocked ? dockRotation : Quaternion.identity;
            transform.localRotation = dt <= 0f ? rotation : Quaternion.Slerp(transform.localRotation, rotation, 1f - Mathf.Exp(-12f * dt));
            // Annotations first, then the call to act: the press prompt waits until the callouts have faded.
            bool prompting = ready && calloutTimer <= 0f;
            press = Mathf.MoveTowards(press, 0f, dt * 4f);
            float pulse = prompting ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f;
            float width = 0.014f * (1f + 0.15f * pulse);
            button.localScale = new Vector3(width, 0.002f, width);
            button.localPosition = new Vector3(-0.006f, BodySize.y + 0.002f - 0.0022f * press, 0.004f);
            var dim = Color.Lerp(buttonColor, new Color(0.3f, 0.3f, 0.32f), 0.55f);
            buttonMaterial.SetColor("_BaseColor", prompting ? Color.Lerp(buttonColor, new Color(1f, 0.6f, 0.5f), pulse) : press > 0f || ready ? buttonColor : dim);
            hint.gameObject.SetActive(prompting);

            wireGrow = IsDocked ? Mathf.MoveTowards(wireGrow, 1f, dt * 2f) : 0f;
            for (int i = 0; i < wires.Length; i++)
            {
                wires[i].enabled = IsDocked;
                if (IsDocked) LayWire(wires[i], i);
            }
            calloutTimer = Mathf.Max(0f, calloutTimer - dt);
        }

        // A sagging curve from the generator's terminal to the jar's terminal, drawn out as it connects.
        private void LayWire(LineRenderer wire, int index)
        {
            var from = new Vector3(-BodySize.x * 0.5f, BodySize.y * 0.45f, index == 0 ? -0.006f : 0.006f);
            var to = transform.InverseTransformPoint(bench.transform.TransformPoint(index == 0 ? LabBench.TerminalRed : LabBench.TerminalBlue));
            for (int p = 0; p < wire.positionCount; p++)
            {
                float t = (float)p / (wire.positionCount - 1) * wireGrow;
                var point = Vector3.Lerp(from, to, t);
                point.y += Mathf.Sin(t * Mathf.PI) * 0.006f - t * (1f - t) * 0.012f;
                wire.SetPosition(p, point);
            }
        }

        private Vector3 WireMidpoint() => wires[0].transform.TransformPoint(wires[0].GetPosition(wires[0].positionCount / 2));

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var up = bench.transform.up;
            if (hint.gameObject.activeSelf)
            {
                hint.transform.position = transform.position + up * (0.05f + Mathf.Sin(Time.time * 3f) * 0.004f);
                hint.transform.rotation = Quaternion.LookRotation(hint.transform.position - cam.transform.position, cam.transform.up);
            }
            // Callouts fade in once wired up, then fade away so they never clutter the view.
            float alpha = IsDocked ? Mathf.Clamp01(Mathf.Min(wireGrow * 2f - 1f, calloutTimer)) : 0f;
            for (int i = 0; i < callouts.Count; i++)
            {
                var (label, leader, anchor, offset) = callouts[i];
                bool show = alpha > 0.01f;
                label.gameObject.SetActive(show);
                leader.enabled = show;
                if (!show) continue;
                var start = anchor();
                var end = start + bench.transform.TransformVector(offset);
                label.position = end + up * 0.006f;
                label.rotation = Quaternion.LookRotation(label.position - cam.transform.position, cam.transform.up);
                label.GetComponent<TMP_Text>().alpha = alpha;
                leader.SetPosition(0, start);
                leader.SetPosition(1, end);
                var color = new Color(0.82f, 0.88f, 0.9f, alpha);
                leader.startColor = leader.endColor = color;
            }
        }

        private void AddCallout(string text, TMP_FontAsset font, System.Func<Vector3> anchor, Vector3 offset)
        {
            var label = Text(text, font, 0.075f, new Color(0.85f, 0.92f, 0.95f));
            label.transform.SetParent(transform, false);
            label.gameObject.SetActive(false);
            var leader = new GameObject("Leader", typeof(LineRenderer)).GetComponent<LineRenderer>();
            leader.transform.SetParent(transform, false);
            leader.useWorldSpace = true;
            leader.positionCount = 2;
            leader.widthMultiplier = 0.0007f;
            leader.material = Owned(wires[0].sharedMaterial, Color.white);
            leader.enabled = false;
            callouts.Add((label.transform, leader, anchor, offset));
        }

        private LineRenderer Wire(Material source, Color color)
        {
            var wire = new GameObject("Wire", typeof(LineRenderer)).GetComponent<LineRenderer>();
            wire.transform.SetParent(transform, false);
            wire.useWorldSpace = false;
            wire.positionCount = 16;
            wire.widthMultiplier = 0.0026f;
            wire.material = Owned(source, color);
            wire.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wire.enabled = false;
            return wire;
        }

        private Material Owned(Material source, Color color)
        {
            var material = new Material(source);
            material.SetColor("_BaseColor", color);
            owned.Add(material);
            return material;
        }

        private TMP_Text Text(string value, TMP_FontAsset font, float size, Color color)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(10, 20, 26, 255);
            label.rectTransform.sizeDelta = new Vector2(0.16f, 0.03f);
            label.text = value;
            return label;
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var meshRenderer = go.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private void OnDestroy()
        {
            foreach (var material in owned)
                if (material != null) Destroy(material);
        }
    }
}

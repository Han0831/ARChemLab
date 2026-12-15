using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // A bonded molecule as a ball-and-stick model floating just above the bench, with a soft gas glow
    // and its formula on top. Built from a MoleculeDefinition, so H2, O2 and later H2O share this code.
    public sealed class Molecule : MonoBehaviour, ILabPiece
    {
        private const float StickRadius = 0.0032f;
        private const float GrowSeconds = 0.35f;

        private Transform model;
        private Transform glow;
        private Transform shadow;
        private TMP_Text label;
        private readonly List<Transform> sticks = new List<Transform>();
        private readonly List<float> stickLengths = new List<float>();
        private float grow;
        private float lift;
        private bool dragging;
        private float hover;
        private float phase;
        private float flight = 1f;
        private Vector3 flightStart;
        private Quaternion startRotation;
        private Quaternion jarRotation;
        private const float FlightSeconds = 0.75f;
        private const float FlightArc = 0.14f; // clears the bell jar's dome
        private Vector3? labelOffset;
        private float jarScale = 0.85f;
        private bool hideLabel;

        public MoleculeDefinition Definition { get; private set; }
        public IReadOnlyList<Atom> Atoms { get; private set; }
        public Vector3 RestPosition { get; private set; }
        public float Footprint { get; private set; }
        // Inside the bell jar: no longer draggable, drifting like a gas in a closed container.
        public bool InJar { get; private set; }
        // Shaking with energy just before its bonds break.
        public bool Shaking { get; set; }

        public static Molecule Create(MoleculeDefinition definition, Transform bench, Atom[] atoms, Vector3 restPosition,
            float yawDegrees, LabMeshKit kit, float joinSpeed = 16f, float growDelay = 0f)
        {
            var molecule = new GameObject(definition.moleculeName).AddComponent<Molecule>();
            molecule.Definition = definition;
            molecule.Atoms = atoms;
            molecule.transform.SetParent(bench, false);
            molecule.transform.localRotation = Quaternion.Euler(0, yawDegrees, 0);
            molecule.phase = Random.value * 10f;

            float maxRadius = 0f, extent = 0f;
            for (int i = 0; i < atoms.Length; i++)
            {
                maxRadius = Mathf.Max(maxRadius, atoms[i].Radius);
                extent = Mathf.Max(extent, definition.positions[i].magnitude + atoms[i].Radius);
            }
            molecule.hover = maxRadius + 0.012f;
            molecule.Footprint = extent;

            molecule.model = new GameObject("Model").transform;
            molecule.model.SetParent(molecule.transform, false);
            molecule.MoveTo(restPosition);
            molecule.model.localPosition = Vector3.up * molecule.hover;
            for (int i = 0; i < atoms.Length; i++)
                atoms[i].JoinMolecule(molecule.model, definition.positions[i], joinSpeed);
            // Bonds can wait until the atoms have travelled into place.
            molecule.grow = -growDelay / GrowSeconds;

            foreach (var bond in definition.bonds)
            {
                var a = definition.positions[bond.x];
                var b = definition.positions[bond.y];
                var stick = LabMeshKit.Visual("Bond", molecule.model, kit.Cylinder, kit.BondMaterial).transform;
                stick.localPosition = (a + b) * 0.5f;
                stick.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                molecule.sticks.Add(stick);
                molecule.stickLengths.Add(Vector3.Distance(a, b));
            }

            if (definition.isGas)
                molecule.glow = LabMeshKit.Visual("Gas glow", molecule.model, kit.Quad, kit.GlowMaterial).transform;
            molecule.shadow = LabMeshKit.Visual("Contact shadow", molecule.transform, kit.Quad, kit.ShadowMaterial).transform;
            molecule.shadow.localPosition = Vector3.up * 0.0005f;

            molecule.label = new GameObject("Formula", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            molecule.label.transform.SetParent(molecule.transform, false);
            molecule.label.font = kit.Font;
            molecule.label.fontSize = 0.13f;
            molecule.label.fontStyle = FontStyles.Bold;
            molecule.label.alignment = TextAlignmentOptions.Center;
            molecule.label.color = LabTheme.Butter;
            molecule.label.outlineWidth = 0.2f;
            molecule.label.outlineColor = new Color32(43, 31, 24, 255);
            molecule.label.rectTransform.sizeDelta = new Vector2(0.08f, 0.02f);
            molecule.label.text = definition.formula;
            molecule.Animate();
            return molecule;
        }

        public void MoveTo(Vector3 restPosition)
        {
            RestPosition = restPosition;
            transform.localPosition = restPosition;
        }

        public void SetDragging(bool value) => dragging = value;

        // Fly over the glass and settle at a slot inside the bell jar (bench-local, on the jar base).
        public void EnterJar(Vector3 slot, float height, float yawDegrees)
        {
            InJar = true;
            dragging = false;
            flightStart = transform.localPosition;
            startRotation = transform.localRotation;
            jarRotation = Quaternion.Euler(0, yawDegrees, 0);
            RestPosition = slot;
            hover = height;
            flight = 0f;
            shadow.gameObject.SetActive(false);
        }

        // A product formed inside the jar: placed directly, with its formula shown beside the jar
        // (bench-local offset from the molecule) so labels never collide with the glass or each other.
        public void PlaceInJar(Vector3 slot, float height, float yawDegrees, Vector3 sideLabelOffset, float scale = 0.85f, bool showLabel = true)
        {
            InJar = true;
            hideLabel = !showLabel;
            jarScale = scale;
            RestPosition = slot;
            flightStart = slot;
            startRotation = jarRotation = Quaternion.Euler(0, yawDegrees, 0);
            hover = height;
            flight = 1f;
            labelOffset = sideLabelOffset;
            shadow.gameObject.SetActive(false);
        }

        private void Update() => Animate();

        private void Animate()
        {
            float dt = Time.unscaledDeltaTime;
            grow = Mathf.MoveTowards(grow, 1f, dt / GrowSeconds);
            float g = Mathf.Clamp01(grow);
            lift = Mathf.MoveTowards(lift, dragging ? 1f : 0f, dt * 8f);
            // Gas molecules drift gently; a bump in scale marks the moment the bond forms.
            float bob = Definition.isGas ? Mathf.Sin(Time.time * 2.2f + phase) * 0.0025f : 0f;
            var drift = Vector3.zero;
            if (InJar)
            {
                flight = Mathf.MoveTowards(flight, 1f, dt / FlightSeconds);
                float t = Mathf.SmoothStep(0f, 1f, flight);
                transform.localPosition = Vector3.Lerp(flightStart, RestPosition, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * FlightArc);
                transform.localRotation = Quaternion.Slerp(startRotation, jarRotation, t);
                // Gas molecules wander a little inside the closed jar.
                drift = new Vector3(Mathf.Sin(Time.time * 0.9f + phase), 0, Mathf.Cos(Time.time * 0.7f + phase * 1.3f)) * 0.004f * t;
            }
            if (Shaking)
                drift += Random.insideUnitSphere * 0.0025f;
            model.localPosition = Vector3.up * (hover + bob + 0.012f * lift) + drift;
            float scaleNow = InJar ? Mathf.Lerp(1f, jarScale, flight) : 1f;
            model.localScale = Vector3.one * scaleNow * (1f + 0.25f * Mathf.Sin(g * Mathf.PI) * (1f - g) + 0.1f * lift);
            for (int i = 0; i < sticks.Count; i++)
                sticks[i].localScale = new Vector3(StickRadius * 2f, stickLengths[i] * 0.5f * g, StickRadius * 2f);
            float extent = Footprint;
            shadow.localScale = new Vector3(extent * 1.1f, 1f, extent * 0.55f) * (1f + lift * 0.3f);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var up = transform.parent.up;
            // Inside the jar the formula labels would collide; the jar's own counter names them instead.
            if (labelOffset.HasValue)
            {
                label.alpha = hideLabel ? 0f : Mathf.Clamp01(grow);
                label.transform.position = model.position + transform.parent.TransformVector(labelOffset.Value);
            }
            else
            {
                label.alpha = InJar ? 1f - flight : 1f;
                label.transform.position = model.position + up * (Footprint * 0.6f + 0.016f);
            }
            label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position, cam.transform.up);
            if (glow != null)
            {
                glow.rotation = Quaternion.FromToRotation(Vector3.up, cam.transform.position - glow.position);
                float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 3f + phase);
                glow.localScale = Vector3.one * (Footprint + 0.012f) * pulse;
            }
        }
    }
}

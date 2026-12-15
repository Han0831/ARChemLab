using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The vessel for splitting water: a glass trough of water with two test tubes standing upside down in it,
    // one over each electrode (left: negative, right: positive). Water is poured in from a beaker; with
    // current flowing, bubbles rise from both electrodes and gas collects at the top of each tube, pushing the
    // water down - twice as much at the negative electrode. Positions are local to the cell's base centre.
    public sealed class ElectrolysisCell : MonoBehaviour
    {
        public const float TroughRadius = 0.055f;
        public const float TroughHeight = 0.05f;
        public const float WaterDepth = 0.042f;
        public const float TubeRadius = 0.02f;
        public const float TubeBottom = 0.012f;
        public const float TubeTop = 0.1f;
        public const float ElectrodeTop = 0.028f;
        // Molecules fit inside the tubes at this scale.
        public const float MoleculeScale = 0.5f;
        public static readonly Vector3 NegativeTube = new Vector3(-0.026f, 0f, 0.01f);
        public static readonly Vector3 PositiveTube = new Vector3(0.026f, 0f, 0.01f);
        private const float PourSeconds = 2.2f;
        private const float MaxGas = 0.062f;

        private Transform waterBody;
        private Transform[] tubeWater;
        private Transform beaker;
        private Transform stream;
        private TMP_Text[] tubeLabels;
        private readonly List<(Transform bubble, int tube, float speed)> bubbles = new List<(Transform, int, float)>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private float pour = -1f;
        private float level;
        private float[] gas = new float[2];
        private float[] gasTarget = new float[2];
        private float gasSpeed;
        private bool bubbling;

        public Transform Electrodes { get; private set; }
        public bool Filled => level >= 1f;
        public bool GasCollected => gasSpeed > 0f && Mathf.Approximately(gas[0], gasTarget[0]) && Mathf.Approximately(gas[1], gasTarget[1]);
        // Inside the gas pocket at the top of a tube (cell-local), where a gas molecule ends up.
        public static Vector3 GasPocket(bool negative, float depth) =>
            (negative ? NegativeTube : PositiveTube) + Vector3.up * (TubeTop - 0.014f - depth);

        public void Build(Material glass, Material water, Material metal, Material bubble, TMP_FontAsset font)
        {
            var cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
            var sphere = PrimitiveMesh(PrimitiveType.Sphere);

            Part("Trough", new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(TroughRadius, 0f), new Vector2(TroughRadius, TroughHeight),
                new Vector2(TroughRadius + 0.002f, TroughHeight + 0.002f),
            }), glass);
            // Unit-height water volumes, scaled to the current level.
            waterBody = Part("Water", new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up, TroughRadius - 0.0015f), 1f), water).transform;
            tubeWater = new Transform[2];
            tubeLabels = new TMP_Text[2];
            for (int i = 0; i < 2; i++)
            {
                var centre = i == 0 ? NegativeTube : PositiveTube;
                var tube = Part("Collecting tube", new LabMeshes.Builder().Lathe(centre, TubeProfile()), glass).transform;
                tubeWater[i] = Part("Tube water", new LabMeshes.Builder().Prism(LabMeshes.Circle(centre + Vector3.up, TubeRadius - 0.0012f), 1f), water).transform;
                tubeLabels[i] = Label(font, i == 0 ? "−" : "+");
            }

            // Straight electrodes under the tubes; like the spark electrodes, they only rise once a tool is wired up.
            Electrodes = new GameObject("Electrolysis electrodes").transform;
            Electrodes.SetParent(transform, false);
            foreach (var centre in new[] { NegativeTube, PositiveTube })
            {
                var rod = Visual("Electrode", Electrodes, cylinder, metal).transform;
                rod.localPosition = new Vector3(centre.x, ElectrodeTop * 0.5f, centre.z);
                rod.localScale = new Vector3(0.004f, ElectrodeTop * 0.5f, 0.004f);
            }
            Electrodes.localScale = new Vector3(1f, 0f, 1f);
            Electrodes.gameObject.SetActive(false);

            for (int i = 0; i < 24; i++)
            {
                int tube = i % 3 == 2 ? 1 : 0; // two bubbles at the negative electrode for every one at the positive
                var b = Visual("Bubble", transform, sphere, bubble).transform;
                b.gameObject.SetActive(false);
                bubbles.Add((b, tube, 0.025f + (i * 0.37f % 1f) * 0.02f));
            }

            // The beaker that pours water in, and its stream.
            beaker = new GameObject("Beaker").transform;
            beaker.SetParent(transform, false);
            Part("Beaker glass", new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(0.02f, 0f), new Vector2(0.02f, 0.05f), new Vector2(0.022f, 0.052f),
            }), glass).transform.SetParent(beaker, false);
            var beakerWater = Part("Beaker water", new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up * 0.03f, 0.0185f), 0.03f), water).transform;
            beakerWater.SetParent(beaker, false);
            beaker.gameObject.SetActive(false);
            stream = Visual("Stream", transform, cylinder, water).transform;
            stream.gameObject.SetActive(false);
            ResetCell();
        }

        public void PlayPour() => pour = 0f;

        // Current on: bubbles at both electrodes; gas fills each tube up to its share (fractions of a tube).
        public void StartElectrolysis(float negativeShare, float positiveShare, float seconds)
        {
            gasTarget[0] = MaxGas * negativeShare;
            gasTarget[1] = MaxGas * positiveShare;
            gasSpeed = Mathf.Max(gasTarget[0], gasTarget[1]) / seconds;
            bubbling = true;
        }

        public void ShowGasLabels(string negative, string positive)
        {
            tubeLabels[0].text = "−  " + negative;
            tubeLabels[1].text = "+  " + positive;
        }

        public void ResetCell()
        {
            pour = -1f;
            level = 0f;
            gas = new float[2];
            gasTarget = new float[2];
            gasSpeed = 0f;
            bubbling = false;
            tubeLabels[0].text = "−";
            tubeLabels[1].text = "+";
            foreach (var (bubble, _, _) in bubbles)
                bubble.gameObject.SetActive(false);
            beaker.gameObject.SetActive(false);
            stream.gameObject.SetActive(false);
            Layout();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (pour >= 0f)
                AnimatePour(dt);
            for (int i = 0; i < 2; i++)
                gas[i] = Mathf.MoveTowards(gas[i], gasTarget[i], gasSpeed * dt);
            if (bubbling && GasCollected)
                bubbling = false;
            AnimateBubbles(dt);
            Layout();
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            for (int i = 0; i < 2; i++)
            {
                var label = tubeLabels[i];
                label.gameObject.SetActive(Electrodes.gameObject.activeSelf);
                label.transform.position = transform.TransformPoint((i == 0 ? NegativeTube : PositiveTube) + Vector3.up * (TubeTop + 0.016f));
                label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position, cam.transform.up);
            }
        }

        // Beaker swings in over the trough, tips, pours while the water rises, then leaves.
        private void AnimatePour(float dt)
        {
            pour = Mathf.Min(pour + dt / PourSeconds, 1f);
            float tilt = pour < 0.2f ? pour / 0.2f : pour > 0.85f ? (1f - pour) / 0.15f : 1f;
            bool flowing = pour > 0.2f && pour < 0.85f;
            beaker.gameObject.SetActive(pour < 1f);
            // The beaker's base sits left of the trough; tipped, its mouth hangs over the front of the
            // trough, clear of the test tubes.
            var pivot = new Vector3(-0.05f, TroughHeight + 0.045f, -0.032f);
            beaker.localPosition = pivot + new Vector3(-0.03f, 0f, 0f) * (1f - tilt);
            beaker.localRotation = Quaternion.Euler(0f, 0f, -105f * tilt);
            var mouth = beaker.localPosition + beaker.localRotation * new Vector3(0f, 0.052f, 0f);
            level = Mathf.Clamp01((pour - 0.2f) / 0.62f);
            stream.gameObject.SetActive(flowing);
            float top = mouth.y, bottom = WaterDepth * level;
            stream.localPosition = new Vector3(mouth.x, (top + bottom) * 0.5f, mouth.z);
            stream.localScale = new Vector3(0.004f, Mathf.Max(0.001f, (top - bottom) * 0.5f), 0.004f);
            if (pour >= 1f)
            {
                pour = -1f;
                level = 1f;
                beaker.gameObject.SetActive(false);
                stream.gameObject.SetActive(false);
            }
        }

        private void AnimateBubbles(float dt)
        {
            for (int i = 0; i < bubbles.Count; i++)
            {
                var (bubble, tube, speed) = bubbles[i];
                bool active = bubbling && Filled;
                if (!active)
                {
                    bubble.gameObject.SetActive(false);
                    continue;
                }
                var centre = tube == 0 ? NegativeTube : PositiveTube;
                float surface = TubeTop - gas[tube] - 0.002f;
                var p = bubble.localPosition;
                if (!bubble.gameObject.activeSelf || p.y >= surface)
                {
                    // Start again at the electrode tip, a little to one side.
                    float a = Random.value * Mathf.PI * 2f;
                    p = centre + new Vector3(Mathf.Cos(a) * 0.003f, ElectrodeTop - Random.value * 0.01f, Mathf.Sin(a) * 0.003f);
                    bubble.gameObject.SetActive(true);
                }
                p.y += speed * dt;
                p.x += Mathf.Sin(Time.time * 9f + i) * 0.0004f;
                bubble.localPosition = p;
                bubble.localScale = Vector3.one * (0.002f + (i % 4) * 0.0006f);
            }
        }

        // Water in the trough follows the pour; inside each tube the water stands to the top, minus its gas.
        private void Layout()
        {
            waterBody.localScale = new Vector3(1f, Mathf.Max(0.0001f, WaterDepth * level), 1f);
            waterBody.gameObject.SetActive(level > 0f);
            for (int i = 0; i < 2; i++)
            {
                float top = Mathf.Lerp(TubeBottom, TubeTop - 0.004f - gas[i], level);
                tubeWater[i].localPosition = Vector3.up * TubeBottom;
                tubeWater[i].localScale = new Vector3(1f, Mathf.Max(0.0001f, top - TubeBottom), 1f);
                tubeWater[i].gameObject.SetActive(level > 0f);
            }
        }

        // A test tube upside down: open at the bottom, closed and rounded at the top.
        private static List<Vector2> TubeProfile()
        {
            var profile = new List<Vector2> { new Vector2(TubeRadius, TubeBottom), new Vector2(TubeRadius, TubeTop - TubeRadius) };
            for (int i = 1; i <= 6; i++)
            {
                float angle = i / 6f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(TubeRadius * Mathf.Cos(angle), TubeTop - TubeRadius + TubeRadius * Mathf.Sin(angle)));
            }
            return profile;
        }

        private TMP_Text Label(TMP_FontAsset font, string text)
        {
            var label = new GameObject("Tube label", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(transform, false);
            label.font = font;
            label.fontSize = 0.11f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = LabTheme.Cream;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(43, 31, 24, 255);
            label.rectTransform.sizeDelta = new Vector2(0.08f, 0.02f);
            label.text = text;
            label.gameObject.SetActive(false);
            return label;
        }

        private GameObject Part(string name, LabMeshes.Builder builder, Material material)
        {
            var mesh = builder.ToMesh(name);
            meshes.Add(mesh);
            return Visual(name, transform, mesh, material);
        }

        private static GameObject Visual(string name, Transform parent, Mesh mesh, Material material)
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

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var primitive = GameObject.CreatePrimitive(type);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(primitive);
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (mesh != null) Destroy(mesh);
        }
    }
}

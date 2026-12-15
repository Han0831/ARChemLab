using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // Weighing a reaction: an electronic balance with a beaker on its pan. Copper sulfate solution is poured
    // into the beaker, an iron nail is laid beside it, the mass is recorded, and the nail goes into the
    // solution. In time-lapse, copper coats the nail and the blue fades to pale green while the reading never
    // changes. A magnified circle beside the beaker shows a simplified particle model of the nail's surface:
    // iron atoms leave as Fe2+ ions and Cu2+ ions settle in their place as copper atoms.
    // Positions are local to the rig's base centre (the reaction zone).
    public sealed class MassBalance : LabRig
    {
        // Grams: beaker, the solution poured in, and the nail. Together 104.87 g.
        public const float BeakerMass = 61.25f, SolutionMass = 40.00f, NailMass = 3.62f;
        // Minutes of real reaction shown per second of animation.
        public const int TimeLapse = 60;
        private const float BodyWidth = 0.11f, BodyDepth = 0.09f, BodyHeight = 0.022f;
        private const float PanTop = BodyHeight + 0.003f;
        private const float BeakerRadius = 0.022f, BeakerHeight = 0.05f, SolutionDepth = 0.03f;
        private const float NailLength = 0.0365f, CoatedLength = 0.026f;
        private static readonly Vector3 BeakerCentre = new Vector3(-0.014f, PanTop, 0.008f);
        private static readonly Vector3 NailRestTip = new Vector3(0.031f, PanTop + 0.0024f, -0.022f);
        private static readonly Vector3 NailInTip = BeakerCentre + new Vector3(0.007f, 0.002f, 0.002f);
        private static readonly Vector3 LensCentre = new Vector3(-0.1f, 0.112f, 0.004f);
        private static readonly Quaternion Lying = Quaternion.Euler(90f, 0f, 0f);
        private static readonly Quaternion Leaning = Quaternion.Euler(0f, 0f, -12f);
        private static readonly Color Blue = new Color(0.05f, 0.38f, 1f, 0.7f);
        private static readonly Color Teal = new Color(0.2f, 0.66f, 0.78f, 0.5f);
        private static readonly Color PaleGreen = new Color(0.5f, 0.9f, 0.55f, 0.36f);
        private static readonly Color Steel = new Color(0.6f, 0.63f, 0.66f);
        private static readonly Color CopperColour = new Color(0.6f, 0.22f, 0.08f);
        private static readonly Color IonBlue = new Color(0.25f, 0.5f, 1f);
        private static readonly Color IonGreen = new Color(0.55f, 0.88f, 0.58f);
        private static readonly Color Sulfate = new Color(0.93f, 0.8f, 0.25f);

        private enum NailState { Hidden, Landing, OnPan, Held, Returning, Dropping, In }

        private TMP_Text display;
        private Material displayMaterial;
        private Transform solution;
        private Material solutionMaterial;
        private Pourer pourer;
        private Transform nail;
        private Material coatMaterial;
        private readonly List<Transform> bumps = new List<Transform>();
        private TMP_Text clock;
        private MagnifiedView lens;
        private readonly List<MagnifiedView.Particle> particles = new List<MagnifiedView.Particle>();

        private float Level => pourer.Level;
        private NailState nailState;
        private float nailTimer;
        private Vector3 fromTip, toTip;
        private Quaternion fromRotation, toRotation;
        private float reaction = -1f;
        private float reactionSeconds = 10f;
        private float shownReading;
        private float settle;
        private float recordFlash;

        // Surface atoms that are swapped, in order, and the Cu2+ ion that takes each one's place.
        private static readonly int[] SwapSpots = { 1, 3, 0, 4 };
        private const float SwapStart = 0.08f, SwapStep = 0.21f, SwapLength = 0.16f;
        private int surfaceCount, ionStart;

        public bool Filled => Level >= 1f;
        public bool NailOnPan => nailState == NailState.OnPan;
        // Where the nail hangs while held, as a world point the same on every phone.
        public bool NailHeld => nailState == NailState.Held;
        public Vector3 NailPoint => nail.position;
        public bool NailIn => nailState == NailState.In;
        public bool NailOverBeaker
        {
            get
            {
                var tip = nail.localPosition;
                return nailState == NailState.Held && new Vector2(tip.x - BeakerCentre.x, tip.z - BeakerCentre.z).magnitude < BeakerRadius + 0.006f;
            }
        }
        public bool ReactionDone => reaction >= 1f;
        // What the balance weighs now, in grams (the nail counts while it rests on the pan or in the beaker).
        public float Reading => BeakerMass + SolutionMass * Level + (NailWeighed ? NailMass : 0f);

        // Lifted by the learner, the nail is off the pan and the reading drops; set down again, it counts.
        private bool NailWeighed => nailState switch
        {
            NailState.OnPan or NailState.In => true,
            NailState.Landing or NailState.Returning => nailTimer > 0.95f,
            NailState.Dropping => nailTimer > 0.6f,
            _ => false,
        };

        public bool IsNail(Collider hit) => hit != null && nail != null && hit.transform == nail;

        public void Build(Material glass, Material liquid, Material metal, Material glow, TMP_FontAsset font)
        {
            var cube = Cube;
            var sphere = Sphere;

            // The balance: a pale body, a steel pan, and a display tilted up toward the learner.
            var body = Visual("Balance body", transform, cube, Tinted(metal, new Color(0.72f, 0.75f, 0.78f))).transform;
            body.localPosition = new Vector3(0f, BodyHeight * 0.5f, 0f);
            body.localScale = new Vector3(BodyWidth, BodyHeight, BodyDepth);
            var pan = Visual("Balance pan", transform, cube, Tinted(metal, new Color(0.55f, 0.59f, 0.62f))).transform;
            pan.localPosition = new Vector3(0f, BodyHeight + 0.0015f, 0.004f);
            pan.localScale = new Vector3(0.096f, 0.003f, 0.072f);
            var displayHolder = new GameObject("Display").transform;
            displayHolder.SetParent(transform, false);
            // Flush with the body's front face, below the pan, so it never hides the beaker.
            displayHolder.localPosition = new Vector3(0f, BodyHeight * 0.5f, -BodyDepth * 0.5f - 0.0006f);
            displayMaterial = Tinted(metal, new Color(0.03f, 0.05f, 0.06f));
            var screen = Visual("Display panel", displayHolder, cube, displayMaterial).transform;
            screen.localScale = new Vector3(0.072f, 0.017f, 0.0012f);
            display = Text(displayHolder, font, 0.135f, new Color(0.45f, 1f, 0.66f), new Vector2(0.066f, 0.017f));
            display.transform.localPosition = new Vector3(0f, -0.0005f, -0.0008f);
            display.alignment = TextAlignmentOptions.Right;
            display.fontStyle = FontStyles.Bold;
            display.outlineWidth = 0f;

            // The beaker on the pan and the solution inside it (a unit-height volume scaled to the level).
            Part("Beaker", transform, new LabMeshes.Builder().Lathe(BeakerCentre, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(BeakerRadius, 0f), new Vector2(BeakerRadius, BeakerHeight),
                new Vector2(BeakerRadius + 0.002f, BeakerHeight + 0.002f),
            }), glass);
            solutionMaterial = Tinted(liquid, Blue);
            solution = Part("Solution", transform, new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up, BeakerRadius - 0.0015f), 1f), solutionMaterial).transform;
            solution.localPosition = BeakerCentre;

            // The reagent beaker that pours the solution in.
            pourer = BuildPourer(glass, Tinted(liquid, Blue));

            BuildNail(metal, sphere);

            // "TIME-LAPSE x60  04:30" above the beaker while the reaction runs.
            clock = Text(transform, font, 0.075f, Color.white, new Vector2(0.16f, 0.04f));
            clock.name = "Time-lapse clock";
            clock.fontStyle = FontStyles.Bold;
            clock.lineSpacing = 30f;
            clock.gameObject.SetActive(false);

            BuildLens(liquid, metal, glow, font);
            ResetRig();
        }

        private void BuildNail(Material metal, Mesh sphere)
        {
            // Built along +Y from the tip; the part that dips into the solution can be coated with copper.
            nail = new GameObject("Iron nail", typeof(BoxCollider)).transform;
            nail.SetParent(transform, false);
            var collider = nail.GetComponent<BoxCollider>();
            collider.center = new Vector3(0f, NailLength * 0.5f, 0f);
            collider.size = new Vector3(0.014f, NailLength + 0.008f, 0.014f);
            coatMaterial = Tinted(metal, Steel);
            Part("Nail tip and shank", nail, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0f, 0f), new Vector2(0.0018f, 0.005f), new Vector2(0.0018f, CoatedLength),
            }, 20), coatMaterial);
            Part("Nail shank and head", nail, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.0018f, CoatedLength), new Vector2(0.0018f, 0.034f), new Vector2(0.0042f, 0.034f),
                new Vector2(0.0042f, NailLength), new Vector2(0f, NailLength),
            }, 20), Tinted(metal, Steel));
            // Grains of copper that build up on the coated part.
            var copper = Tinted(metal, CopperColour * 0.85f);
            var random = new System.Random(3);
            for (int i = 0; i < 22; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float y = 0.004f + (float)random.NextDouble() * (CoatedLength - 0.006f);
                var grain = Visual("Copper grain", nail, sphere, copper).transform;
                grain.localPosition = new Vector3(Mathf.Cos(angle) * 0.0019f, y, Mathf.Sin(angle) * 0.0019f);
                grain.gameObject.SetActive(false);
                bumps.Add(grain);
            }
        }

        // The magnified circle beside the beaker, looking at the nail's surface in the solution.
        private void BuildLens(Material liquid, Material metal, Material glow, TMP_FontAsset font)
        {
            lens = MagnifiedView.Create(transform, LensCentre, liquid, metal, glow, font, "AT THE NAIL'S SURFACE",
                "<color=#4A82FF>●</color> Cu<sup>2+</sup>   <color=#B85A2E>●</color> Cu   <color=#9CA3A8>●</color> Fe   " +
                "<color=#8EE095>●</color> Fe<sup>2+</sup>   <color=#EDCB40>●</color> SO<sub>4</sub><sup>2−</sup>");
            lens.AddBand(-0.014f, new Color(0.45f, 0.5f, 0.55f, 0.35f));
            lens.AddSideLabels("NAIL", "SOLUTION");
            lens.PointAt(nail, new Vector3(0f, 0.014f, 0f));
            // Iron atoms at the nail's surface: a front row the learner watches, and a row behind it.
            foreach (float y in new[] { -0.016f, -0.008f, 0f, 0.008f, 0.016f })
                particles.Add(lens.Add(new Vector2(-0.017f, y), Steel, 0.0084f, true));
            foreach (float y in new[] { -0.012f, -0.004f, 0.004f, 0.012f })
                particles.Add(lens.Add(new Vector2(-0.0255f, y), Steel, 0.0084f, true));
            surfaceCount = particles.Count;
            // Cu2+ ions and sulfate ions moving about in the solution.
            ionStart = particles.Count;
            foreach (var home in new[] { new Vector2(0.004f, 0.016f), new Vector2(0.018f, 0.004f), new Vector2(0.002f, -0.012f), new Vector2(0.016f, -0.02f) })
                particles.Add(lens.Add(home, IonBlue, 0.0072f));
            foreach (var home in new[] { new Vector2(0.012f, 0.022f), new Vector2(0.025f, -0.006f), new Vector2(0.008f, 0.0f), new Vector2(0.004f, -0.026f) })
                particles.Add(lens.Add(home, Sulfate, 0.009f));
        }

        // ---- What the lab asks of the balance ----------------------------------------------------------

        public void PlayPour() => pourer.Begin();

        // The nail drops onto the pan beside the beaker.
        public void PlaceNail()
        {
            nail.gameObject.SetActive(true);
            Move(NailState.Landing, NailRestTip + Vector3.up * 0.03f, Lying, NailRestTip, Lying);
        }

        // Picked up by the learner: the nail hangs upright above the bench, tip under the finger.
        public void HoldNail(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint);
            nailState = NailState.Held;
            nail.localPosition = new Vector3(local.x, PanTop + BeakerHeight + 0.012f, local.z);
            nail.localRotation = Quaternion.Slerp(nail.localRotation, Quaternion.identity, 0.35f);
        }

        public void ReturnNail() => Move(NailState.Returning, nail.localPosition, nail.localRotation, NailRestTip, Lying);

        // The nail is lowered into the solution and leans against the beaker.
        public void DropNail() => Move(NailState.Dropping, nail.localPosition, nail.localRotation, NailInTip, Leaning);

        // Time-lapse reaction: copper coats the nail, the blue fades, the lens shows the particles swap.
        public void StartReaction(float seconds)
        {
            reactionSeconds = seconds;
            reaction = 0f;
            clock.gameObject.SetActive(true);
            lens.Show();
        }

        // The display blinks once when the learner records the reading.
        public void FlashDisplay() => recordFlash = 1f;

        public void ResetRig()
        {
            pourer.Reset();
            reaction = -1f;
            settle = 0f;
            recordFlash = 0f;
            shownReading = BeakerMass;
            nailState = NailState.Hidden;
            nail.gameObject.SetActive(false);
            nail.localPosition = NailRestTip;
            nail.localRotation = Lying;
            coatMaterial.SetColor("_BaseColor", Steel);
            solutionMaterial.SetColor("_BaseColor", Blue);
            foreach (var grain in bumps)
                grain.gameObject.SetActive(false);
            clock.gameObject.SetActive(false);
            lens.Hide();
            for (int i = 0; i < particles.Count; i++)
            {
                var p = particles[i];
                p.Colour = i < surfaceCount ? Steel : i < ionStart + 4 ? IonBlue : Sulfate;
                p.Size = i < surfaceCount ? 0.0084f : i < ionStart + 4 ? 0.0072f : 0.009f;
                p.Fixed = i < surfaceCount;
                p.Home = p.Start;
                MagnifiedView.Place(p, p.Home);
                lens.Paint(p);
            }
            Layout();
            display.text = $"{BeakerMass:0.00} g";
        }

        // ---- Animation ------------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            pourer.Animate(dt, BeakerCentre + new Vector3(-0.0064f, BeakerHeight + 0.019f, -0.004f),
                l => BeakerCentre.y + SolutionDepth * l);
            AnimateNail(dt);
            if (reaction >= 0f && reaction < 1f)
                reaction = Mathf.Min(1f, reaction + dt / reactionSeconds);
            if (reaction >= 0f)
                AnimateReaction(dt);
            UpdateDisplay(dt);
            Layout();
        }

        private void LateUpdate()
        {
            clock.transform.localPosition = BeakerCentre + Vector3.up * (BeakerHeight + 0.03f);
            var cam = Camera.main;
            if (cam != null && clock.gameObject.activeSelf)
                clock.transform.rotation = Quaternion.LookRotation(clock.transform.position - cam.transform.position, cam.transform.up);
        }

        private void Move(NailState state, Vector3 tipFrom, Quaternion rotationFrom, Vector3 tipTo, Quaternion rotationTo)
        {
            nailState = state;
            nailTimer = 0f;
            fromTip = tipFrom; fromRotation = rotationFrom;
            toTip = tipTo; toRotation = rotationTo;
            nail.localPosition = tipFrom;
            nail.localRotation = rotationFrom;
        }

        private void AnimateNail(float dt)
        {
            if (nailState != NailState.Landing && nailState != NailState.Returning && nailState != NailState.Dropping)
                return;
            float seconds = nailState == NailState.Dropping ? 1.1f : 0.4f;
            nailTimer = Mathf.Min(1f, nailTimer + dt / seconds);
            if (nailState == NailState.Dropping)
            {
                // Up and over the rim, upright, then down into the solution.
                var above = BeakerCentre + new Vector3(0.007f, BeakerHeight + 0.012f, 0.002f);
                if (nailTimer < 0.45f)
                {
                    float t = Mathf.SmoothStep(0f, 1f, nailTimer / 0.45f);
                    nail.localPosition = Vector3.Lerp(fromTip, above, t);
                    nail.localRotation = Quaternion.Slerp(fromRotation, Quaternion.identity, t);
                }
                else
                {
                    float t = Mathf.SmoothStep(0f, 1f, (nailTimer - 0.45f) / 0.55f);
                    nail.localPosition = Vector3.Lerp(above, toTip, t);
                    nail.localRotation = Quaternion.Slerp(Quaternion.identity, toRotation, t);
                }
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, nailTimer);
                nail.localPosition = Vector3.Lerp(fromTip, toTip, t);
                nail.localRotation = Quaternion.Slerp(fromRotation, toRotation, t);
            }
            if (nailTimer >= 1f)
            {
                bool wasDropping = nailState == NailState.Dropping;
                nailState = wasDropping ? NailState.In : NailState.OnPan;
            }
        }

        private void AnimateReaction(float dt)
        {
            float p = reaction;
            // Copper shows on the nail within the first minutes; the colour fades more slowly.
            float coat = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.55f));
            coatMaterial.SetColor("_BaseColor", Color.Lerp(Steel, CopperColour, coat));
            for (int i = 0; i < bumps.Count; i++)
            {
                float start = 0.05f + 0.5f * i / bumps.Count;
                float t = Mathf.Clamp01((p - start) / 0.2f);
                bumps[i].gameObject.SetActive(t > 0f);
                bumps[i].localScale = Vector3.one * 0.0021f * Mathf.SmoothStep(0f, 1f, t);
            }
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.15f) / 0.75f));
            solutionMaterial.SetColor("_BaseColor", fade < 0.5f ? Color.Lerp(Blue, Teal, fade * 2f) : Color.Lerp(Teal, PaleGreen, fade * 2f - 1f));

            float minutes = p * reactionSeconds;
            int whole = Mathf.FloorToInt(minutes), secondsPart = Mathf.FloorToInt((minutes - whole) * 60f);
            clock.text = $"<size=70%><color=#D8C9B4>TIME-LAPSE ×{TimeLapse}</color></size>\n<size=130%>{whole:00}:{secondsPart:00}</size>";

            AnimateParticles(p);
        }

        // Each swap: one surface Fe atom leaves as a (smaller) pale-green Fe2+ ion, and one blue Cu2+ ion
        // settles into its place and becomes a copper atom. Everything else jiggles gently in the solution.
        private void AnimateParticles(float p)
        {
            lens.DriftAll();
            for (int k = 0; k < SwapSpots.Length; k++)
            {
                float t = Mathf.Clamp01((p - (SwapStart + SwapStep * k)) / SwapLength);
                if (t <= 0f) continue;
                float s = Mathf.SmoothStep(0f, 1f, t);
                var iron = particles[SwapSpots[k]];
                var ion = particles[ionStart + k];
                var spot = new Vector3(-0.017f, SurfaceY(SwapSpots[k]), -0.003f);
                // Fe -> Fe2+: leaves the surface for the solution, shrinking a little as it loses two electrons.
                if (iron.Fixed)
                {
                    var away = FeHomes[k];
                    iron.Body.localPosition = Vector3.Lerp(spot, new Vector3(away.x, away.y, -0.003f), s);
                    iron.Colour = Color.Lerp(Steel, IonGreen, s);
                    iron.Size = Mathf.Lerp(0.0084f, 0.0072f, s);
                    lens.Paint(iron);
                    if (t >= 1f)
                    {
                        iron.Fixed = false;
                        iron.Home = away;
                    }
                }
                // Cu2+ -> Cu: drifts onto the empty spot, gains two electrons and stays as a copper atom.
                if (!ion.Fixed)
                {
                    ion.Body.localPosition = Vector3.Lerp(ion.Body.localPosition, spot, s);
                    ion.Colour = Color.Lerp(IonBlue, CopperColour, s);
                    ion.Size = Mathf.Lerp(0.0072f, 0.0084f, s);
                    lens.Paint(ion);
                    if (t >= 1f)
                    {
                        ion.Fixed = true;
                        ion.Body.localPosition = spot;
                    }
                }
            }
        }

        // Where each Fe2+ ion settles in the solution.
        private static readonly Vector2[] FeHomes =
        {
            new Vector2(0.022f, 0.014f), new Vector2(0.026f, 0.002f), new Vector2(0.013f, -0.007f), new Vector2(0.022f, -0.017f),
        };

        private static float SurfaceY(int index) => -0.016f + 0.008f * index;

        private void UpdateDisplay(float dt)
        {
            float target = Reading;
            if (Mathf.Abs(target - shownReading) > 0.004f)
                settle = 0.45f;
            shownReading = target;
            settle = Mathf.Max(0f, settle - dt);
            // A fresh load makes the last digits flicker briefly before the reading settles, as on a real balance.
            float shown = settle > 0f ? target + Random.Range(-0.03f, 0.03f) * (settle / 0.45f) : target;
            display.text = $"{shown:0.00} g";
            recordFlash = Mathf.MoveTowards(recordFlash, 0f, dt * 1.8f);
            float blink = recordFlash > 0f ? Mathf.Abs(Mathf.Sin(recordFlash * Mathf.PI * 3f)) : 0f;
            display.color = Color.Lerp(new Color(0.45f, 1f, 0.66f), Color.white, blink);
            displayMaterial.SetColor("_BaseColor", Color.Lerp(new Color(0.03f, 0.05f, 0.06f), new Color(0.1f, 0.3f, 0.2f), blink));
        }

        private void Layout()
        {
            solution.localScale = new Vector3(1f, Mathf.Max(0.0001f, SolutionDepth * Level), 1f);
            solution.gameObject.SetActive(Level > 0f);
        }
    }
}

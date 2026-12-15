using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // Elephant toothpaste: a tall measuring cylinder standing in a tray, with a thermometer probe in it.
    // Hydrogen peroxide is poured in and breaks down so slowly that only a few tiny bubbles rise. Dish soap
    // with a little colouring goes in next. When the catalyst (potassium iodide solution) is poured in, the
    // oxygen comes all at once: the soap traps it, and one thick, striped rope of foam is squeezed out of the
    // cylinder like toothpaste, shoots up, bends over and coils into the tray, steaming, while the thermometer climbs. Without soap the
    // gas just fizzes away. A glowing splint held to the foam bursts back into flame: the gas is oxygen.
    // A magnified circle shows H2O2 becoming H2O and O2 while the I- catalyst comes out unchanged.
    // Positions are local to the rig's base centre (the reaction zone).
    public sealed class FoamSet : LabRig
    {
        public const float StartTemperature = 22f;
        public const float PeakTemperature = 68f;
        private const float FillHeight = 0.032f;
        public const float InnerRadius = 0.0108f;
        private const float WallTop = 0.1f;
        public static readonly Vector3 CylinderBase = new Vector3(0f, 0.003f, 0.006f);
        private static readonly Vector3 LiquidBase = CylinderBase + new Vector3(0f, 0.005f, 0f);
        // The cylinder's opening, where foam comes out and reagents go in.
        public static readonly Vector3 Mouth = CylinderBase + new Vector3(0f, WallTop + 0.002f, 0f);
        public static readonly Vector3 MeterCentre = new Vector3(-0.092f, 0.013f, 0.016f);
        private static readonly Vector3 SensorTip = MeterCentre + new Vector3(0.026f, 0.004f, 0f);
        // On the glass facing the thermometer, at the liquid.
        private static readonly Vector3 AimDot = CylinderBase + new Vector3(-0.0134f, 0.024f, 0f);
        public static readonly Vector3 LensCentre = new Vector3(-0.105f, 0.125f, 0.004f);
        private const float TrayRadius = 0.054f;
        public const float GlassRadius = 0.0132f;
        // Seconds between the catalyst going in and the foam reaching the opening.
        private const float PushDelay = 0.3f;
        private static readonly Color Clear = new Color(0.85f, 0.93f, 0.97f, 0.28f);
        private static readonly Color Coloured = new Color(0.98f, 0.52f, 0.35f, 0.62f);
        private static readonly Color Oxygen = new Color(0.95f, 0.3f, 0.25f);
        private static readonly Color Iodide = new Color(0.65f, 0.45f, 0.95f);

        private Pourer pourer;
        private Transform liquid;
        private Material liquidMaterial;
        private Transform innerFoam;
        private TMP_Text meter;
        private LineRenderer cable;
        private Transform aimDot;
        private MagnifiedView lens;

        // Soap bottle: comes in from the left, tips over the opening, squeezes, and leaves.
        private Transform soapBottle, soapStream;
        private float soap = -1f;

        // Rising bubbles in the liquid: a few before the catalyst, a storm once it is in.
        private readonly List<Transform> bubbles = new List<Transform>();
        private readonly float[] bubbleAge = new float[36];
        private float bubbleRate = 0.7f, bubbleClock;

        // The foam: one continuous rope, a spray of flecks at the first burst, and the glass's jolt.
        private FoamRope rope;
        // The foam's motion, simulated and checked in the editor (AR ChemLab > Stage 17 > Bake Foam).
        public const string BakeName = "FoamBake";
        private FoamBake bake;
        private readonly List<Vector3> pose = new List<Vector3>();
        private int shownFrame = -1;
        private Material foamMaterial;
        private Texture2D foamTexture, steamTexture;
        private Transform cylinder;
        private float erupt = -1f;
        private bool withSoap;
        private bool sprayed;
        private sealed class Fleck
        {
            public Transform Body;
            public Vector3 Velocity;
            public bool Landed;
        }
        private readonly List<Fleck> flecks = new List<Fleck>();
        private static Mesh quad;

        private readonly List<(Transform body, Material material)> steam = new List<(Transform, Material)>();
        private float steamClock;

        // Glowing splint: comes in over the foam; its glowing tip bursts into flame in oxygen.
        private Transform splint, ember;
        private SplintFlame flame;
        private Material emberMaterial;
        private float splintTimer = -1f;

        // Lens: four H2O2 molecules (O-O, an H on each O) and the iodide ion that helps them break down.
        private sealed class Peroxide
        {
            public MagnifiedView.Particle A, B;
            public MeshRenderer HydrogenOnB, SecondHydrogenOnA;
        }
        private readonly List<Peroxide> peroxide = new List<Peroxide>();
        private MagnifiedView.Particle iodide;
        private float lensClock = -1f;

        public bool Filled => pourer.Level >= 1f;
        public bool SoapIn { get; private set; }
        public bool SoapDone => SoapIn && soap < 0f;
        public float Temperature { get; private set; } = StartTemperature;
        public bool Erupting => erupt >= 0f;
        public bool SplintLit { get; private set; }

        public void Build(Material glass, Material liquidSource, Material metal, Material glow, TMP_FontAsset font)
        {
            Part("Tray", transform, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(TrayRadius - 0.004f, 0f), new Vector2(TrayRadius, 0.006f), new Vector2(TrayRadius + 0.0015f, 0.0065f),
            }), Tinted(metal, new Color(0.93f, 0.9f, 0.84f)));

            cylinder = new GameObject("Measuring cylinder").transform;
            cylinder.SetParent(transform, false);
            cylinder.localPosition = CylinderBase;
            Part("Cylinder glass", cylinder, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(0.021f, 0f), new Vector2(0.021f, 0.004f), new Vector2(0.0118f, 0.005f),
                new Vector2(0.0118f, WallTop), new Vector2(0.0132f, WallTop + 0.002f),
            }), glass);
            // Graduation lines on the glass.
            var marks = Tinted(glow, new Color(1f, 1f, 1f, 0.32f));
            for (int i = 1; i <= 8; i++)
            {
                float y = 0.005f + i * 0.0105f;
                var arc = new List<Vector3>();
                for (int k = 0; k <= 8; k++)
                {
                    float a = Mathf.Lerp(-2.2f, -0.95f, k / 8f);
                    arc.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.0121f + Vector3.up * y);
                }
                var line = new LabMeshes.Builder().Strip(arc, arc.ConvertAll(p => p + Vector3.up * (i % 2 == 0 ? 0.0007f : 0.0005f)));
                Part("Graduation", cylinder, line, marks);
            }

            liquidMaterial = Tinted(liquidSource, Clear);
            liquid = Part("Solution", transform, new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up * FillHeight, InnerRadius), FillHeight), liquidMaterial).transform;
            liquid.localPosition = LiquidBase;

            foamTexture = FoamTexture();
            foamMaterial = Tinted(metal, Color.white);
            foamMaterial.SetTexture("_BaseMap", foamTexture);
            // Wet foam: not metal at all, with a soft sheen.
            if (foamMaterial.HasProperty("_Metallic")) foamMaterial.SetFloat("_Metallic", 0f);
            if (foamMaterial.HasProperty("_Smoothness")) foamMaterial.SetFloat("_Smoothness", 0.22f);
            // Foam scatters light through itself, so it never looks as dark as a solid surface: lift the
            // albedo past 1 rather than use emission, whose shader variant may be stripped from the build.
            foamMaterial.SetColor("_BaseColor", new Color(1.32f, 1.3f, 1.24f, 1f));
            innerFoam = Part("Foam inside", transform, new LabMeshes.Builder().Prism(LabMeshes.Circle(Vector3.up, InnerRadius * 0.98f), 1f), foamMaterial).transform;
            innerFoam.localPosition = LiquidBase;
            rope = new FoamRope(transform, foamMaterial, Mouth);
            bake = Resources.Load<FoamBake>(BakeName);

            var bubbleMaterial = Tinted(liquidSource, new Color(1f, 1f, 1f, 0.7f));
            for (int i = 0; i < bubbleAge.Length; i++)
            {
                var bubble = Visual("Bubble", transform, Sphere, bubbleMaterial).transform;
                bubble.gameObject.SetActive(false);
                bubbles.Add(bubble);
            }
            var fleckMaterial = Tinted(metal, new Color(1f, 0.93f, 0.78f));
            for (int i = 0; i < 28; i++)
            {
                var fleck = Visual("Foam fleck", transform, Sphere, fleckMaterial).transform;
                fleck.gameObject.SetActive(false);
                flecks.Add(new Fleck { Body = fleck });
            }
            // Soft, round puffs of steam that always face the learner.
            steamTexture = SteamTexture();
            for (int i = 0; i < 8; i++)
            {
                var material = Tinted(liquidSource, new Color(1f, 1f, 1f, 0f));
                material.SetTexture("_BaseMap", steamTexture);
                var puff = Visual("Steam", transform, Quad, material).transform;
                puff.gameObject.SetActive(false);
                steam.Add((puff, material));
            }

            BuildMeter(metal, glow, font);
            BuildSoapBottle(glass, liquidSource);
            BuildSplint(metal, glow);
            pourer = BuildPourer(glass, Tinted(liquidSource, Clear));
            BuildLens(liquidSource, metal, glow, font);
            ResetRig();
        }

        // An infrared thermometer standing to the side, its red aiming dot on the glass at the liquid. Nothing
        // reaches into the cylinder, so nothing stands in the foam's way.
        private void BuildMeter(Material metal, Material glow, TMP_FontAsset font)
        {
            var box = Visual("Thermometer", transform, Cube, Tinted(metal, new Color(0.22f, 0.26f, 0.3f))).transform;
            box.localPosition = MeterCentre;
            box.localScale = new Vector3(0.05f, 0.026f, 0.03f);
            var screen = Visual("Thermometer screen", transform, Cube, Tinted(metal, new Color(0.03f, 0.05f, 0.06f))).transform;
            screen.localPosition = MeterCentre + new Vector3(0f, 0.002f, -0.0156f);
            screen.localScale = new Vector3(0.044f, 0.016f, 0.0012f);
            meter = Text(transform, font, 0.075f, new Color(0.45f, 1f, 0.66f), new Vector2(0.044f, 0.016f));
            meter.name = "Temperature reading";
            meter.fontStyle = FontStyles.Bold;
            meter.outlineWidth = 0f;
            meter.transform.localPosition = MeterCentre + new Vector3(0f, 0.0015f, -0.0164f);
            var caption = Text(transform, font, 0.035f, LabTheme.Cream, new Vector2(0.044f, 0.006f));
            caption.text = "IR THERMOMETER";
            caption.fontStyle = FontStyles.Bold;
            caption.outlineWidth = 0f;
            caption.transform.localPosition = MeterCentre + new Vector3(0f, -0.0095f, -0.0158f);
            // The sensor window, on the side facing the cylinder, aimed at the dot.
            var sensor = Visual("Thermometer sensor", transform, Cylinder, Tinted(metal, new Color(0.12f, 0.13f, 0.15f))).transform;
            var aim = (AimDot - SensorTip).normalized;
            sensor.localPosition = SensorTip - aim * 0.004f;
            sensor.localRotation = Quaternion.FromToRotation(Vector3.up, aim);
            sensor.localScale = new Vector3(0.008f, 0.004f, 0.008f);
            var red = Tinted(glow, new Color(1f, 0.16f, 0.12f, 1f));
            aimDot = Visual("Aiming dot", transform, Sphere, red).transform;
            aimDot.localPosition = AimDot;
            aimDot.localScale = Vector3.one * 0.0022f;
            cable = new GameObject("Aiming beam", typeof(LineRenderer)).GetComponent<LineRenderer>();
            cable.transform.SetParent(transform, false);
            cable.useWorldSpace = false;
            cable.positionCount = 2;
            cable.SetPosition(0, SensorTip);
            cable.SetPosition(1, AimDot);
            cable.widthMultiplier = 0.0007f;
            cable.material = red;
            cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A small squeeze bottle of dish soap with a coloured cap.
        private void BuildSoapBottle(Material glass, Material liquidSource)
        {
            soapBottle = new GameObject("Soap bottle").transform;
            soapBottle.SetParent(transform, false);
            var body = Visual("Soap", soapBottle, Cylinder, Tinted(liquidSource, new Color(0.98f, 0.55f, 0.36f, 0.92f))).transform;
            body.localPosition = new Vector3(0f, 0.016f, 0f);
            body.localScale = new Vector3(0.016f, 0.016f, 0.016f);
            var cap = Visual("Soap cap", soapBottle, Cylinder, Tinted(liquidSource, new Color(0.98f, 0.96f, 0.9f, 1f))).transform;
            cap.localPosition = new Vector3(0f, 0.035f, 0f);
            cap.localScale = new Vector3(0.007f, 0.004f, 0.007f);
            soapStream = Visual("Soap stream", transform, Cylinder, Tinted(liquidSource, new Color(0.98f, 0.55f, 0.36f, 0.9f))).transform;
        }

        // A thin wooden splint with a glowing tip, and the flame it bursts into.
        private void BuildSplint(Material metal, Material glow)
        {
            splint = new GameObject("Splint").transform;
            splint.SetParent(transform, false);
            var stick = Visual("Wood", splint, Cylinder, Tinted(metal, new Color(0.78f, 0.6f, 0.4f))).transform;
            stick.localPosition = new Vector3(0f, 0.035f, 0f);
            stick.localScale = new Vector3(0.0028f, 0.035f, 0.0028f);
            var charred = Visual("Charred tip", splint, Cylinder, Tinted(metal, new Color(0.15f, 0.11f, 0.08f))).transform;
            charred.localPosition = new Vector3(0f, 0.002f, 0f);
            charred.localScale = new Vector3(0.0031f, 0.003f, 0.0031f);
            emberMaterial = Tinted(glow, new Color(1f, 0.45f, 0.15f, 1f));
            ember = Visual("Ember", splint, Sphere, emberMaterial).transform;
            ember.localScale = Vector3.one * 0.0042f;
            flame = SplintFlame.Create(splint);
        }

        private void BuildLens(Material liquidSource, Material metal, Material glow, TMP_FontAsset font)
        {
            lens = MagnifiedView.Create(transform, LensCentre, liquidSource, metal, glow, font, "INSIDE THE CYLINDER",
                "<color=#F2493F>●</color><color=#FFFFFF>●</color><color=#F2493F>●</color><color=#FFFFFF>●</color> H<sub>2</sub>O<sub>2</sub>   " +
                "<color=#F2493F>●●</color> O<sub>2</sub>   <color=#A673F2>●</color> I<sup>−</sup> catalyst");
            lens.PointAt(transform, LiquidBase + new Vector3(0f, 0.016f, -0.011f));
            var homes = new[] { new Vector2(-0.019f, 0.012f), new Vector2(-0.006f, -0.006f), new Vector2(0.008f, 0.016f), new Vector2(0.016f, -0.012f) };
            foreach (var home in homes)
            {
                var a = lens.Add(home, Oxygen, 0.0084f);
                var b = lens.Add(home + new Vector2(0.0082f, 0f), Oxygen, 0.0084f);
                lens.Attach(a, new Vector2(-0.38f, 0.42f), Color.white, 0.6f);
                var second = lens.Attach(a, new Vector2(-0.42f, -0.36f), Color.white, 0.6f);
                var onB = lens.Attach(b, new Vector2(0.38f, -0.42f), Color.white, 0.6f);
                peroxide.Add(new Peroxide { A = a, B = b, HydrogenOnB = onB, SecondHydrogenOnA = second });
            }
            iodide = lens.Add(new Vector2(-0.004f, -0.024f), Iodide, 0.0098f);
        }

        // ---- What the lab asks of the cylinder ------------------------------------------------------------

        public void PlayPour() => pourer.Begin();

        public void AddSoap()
        {
            SoapIn = true;
            soap = 0f;
        }

        public void ShowLens() => lens.Show();

        // The catalyst is in: foam bursts out (with soap) or the liquid just fizzes (without).
        public void Erupt(bool soapIn)
        {
            withSoap = soapIn;
            erupt = 0f;
            sprayed = false;
            lensClock = 0f;
            bubbleRate = 40f;
            if (soapIn) LabAudio.Play(LabSound.Whoosh);
            else LabAudio.Play(LabSound.Crackle, 0.6f);
        }

        // A glowing splint is brought to the foam (or the fizzing surface).
        public void TestWithSplint()
        {
            splintTimer = 0f;
            SplintLit = false;
            splint.gameObject.SetActive(true);
        }

        public void ResetRig()
        {
            pourer.Reset();
            SoapIn = false;
            soap = -1f;
            soapBottle.gameObject.SetActive(false);
            soapStream.gameObject.SetActive(false);
            erupt = -1f;
            withSoap = false;
            bubbleRate = 0.7f;
            Temperature = StartTemperature;
            liquidMaterial.SetColor("_BaseColor", Clear);
            innerFoam.gameObject.SetActive(false);
            rope.Clear();
            shownFrame = -1;
            foreach (var fleck in flecks) fleck.Body.gameObject.SetActive(false);
            cylinder.localPosition = CylinderBase;
            for (int i = 0; i < bubbles.Count; i++)
            {
                bubbles[i].gameObject.SetActive(false);
                bubbleAge[i] = -1f;
            }
            foreach (var (body, _) in steam) body.gameObject.SetActive(false);
            splintTimer = -1f;
            SplintLit = false;
            flame.Stop();
            splint.gameObject.SetActive(false);
            lens.Hide();
            lensClock = -1f;
            foreach (var p in peroxide)
            {
                p.A.Fixed = p.B.Fixed = false;
                p.A.Home = p.A.Start;
                p.B.Home = p.B.Start;
                p.A.Body.gameObject.SetActive(true);
                p.B.Body.gameObject.SetActive(true);
                p.HydrogenOnB.gameObject.SetActive(true);
                p.SecondHydrogenOnA.gameObject.SetActive(false);
                MagnifiedView.Place(p.A, p.A.Home);
                MagnifiedView.Place(p.B, p.B.Home);
            }
            iodide.Fixed = false;
            iodide.Home = iodide.Start;
            MagnifiedView.Place(iodide, iodide.Home);
            Layout();
        }

        // ---- Animation ------------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            pourer.Animate(dt, Mouth + new Vector3(-0.002f, 0.012f, 0f), l => LiquidBase.y + FillHeight * l);
            AnimateSoap(dt);
            AnimateBubbles(dt);
            if (erupt >= 0f)
            {
                erupt += dt;
                // The reaction gives out heat: the reading climbs fast, then levels off.
                float target = StartTemperature + (PeakTemperature - StartTemperature) * (1f - Mathf.Exp(-erupt / 1.6f));
                Temperature = Mathf.MoveTowards(Temperature, target, dt * 30f);
                bubbleRate = Mathf.Lerp(40f, withSoap ? 0f : 6f, Mathf.Clamp01(erupt / 7f));
            }
            AnimateFoam(dt);
            AnimateSteam(dt);
            AnimateSplint(dt);
            UpdateMeter();
            if (lens.gameObject.activeSelf)
                AnimateLens(dt);
            Layout();
        }

        private void LateUpdate()
        {
            // The aiming beam is only seen until the foam comes out (it would end on the foam).
            cable.enabled = !(withSoap && erupt >= PushDelay);
            var cam = Camera.main;
            if (cam != null)
                foreach (var (body, _) in steam)
                    if (body.gameObject.activeSelf)
                        body.rotation = Quaternion.LookRotation(body.position - cam.transform.position, cam.transform.up);
        }

        private void UpdateMeter()
        {
            if (pourer.Level < 1f)
            {
                meter.text = "--.- °C";
                meter.color = new Color(0.45f, 1f, 0.66f);
                return;
            }
            meter.text = $"{Temperature:0.0} °C";
            meter.color = Temperature > 40f ? new Color(1f, 0.62f, 0.35f) : new Color(0.45f, 1f, 0.66f);
        }

        private void AnimateSoap(float dt)
        {
            if (soap < 0f) return;
            soap += dt / 2f;
            // In (0-0.25), tip and squeeze (0.25-0.75), away (0.75-1).
            float inOut = soap < 0.25f ? soap / 0.25f : soap > 0.75f ? (1f - soap) / 0.25f : 1f;
            float tip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inOut * 1.3f));
            soapBottle.gameObject.SetActive(soap < 1f);
            var nozzleOffset = Quaternion.Euler(0f, 0f, -125f * tip) * new Vector3(0f, 0.038f, 0f);
            var nozzleTarget = Mouth + new Vector3(-0.002f, 0.014f, 0f);
            soapBottle.localPosition = nozzleTarget - nozzleOffset + new Vector3(-0.05f, 0.01f, 0f) * (1f - Mathf.SmoothStep(0f, 1f, inOut));
            soapBottle.localRotation = Quaternion.Euler(0f, 0f, -125f * tip);
            var nozzle = soapBottle.localPosition + soapBottle.localRotation * new Vector3(0f, 0.038f, 0f);
            bool flowing = soap > 0.32f && soap < 0.72f;
            soapStream.gameObject.SetActive(flowing);
            float surface = LiquidBase.y + FillHeight;
            soapStream.localPosition = new Vector3(nozzle.x, (nozzle.y + surface) * 0.5f, nozzle.z);
            soapStream.localScale = new Vector3(0.0022f, Mathf.Max(0.001f, (nozzle.y - surface) * 0.5f), 0.0022f);
            // The colour spreads through the liquid as it goes in.
            float colour = Mathf.Clamp01((soap - 0.35f) / 0.5f);
            liquidMaterial.SetColor("_BaseColor", Color.Lerp(Clear, Coloured, colour));
            if (soap >= 1f)
            {
                soap = -1f;
                soapBottle.gameObject.SetActive(false);
                soapStream.gameObject.SetActive(false);
            }
        }

        private void AnimateBubbles(float dt)
        {
            if (pourer.Level < 1f) return;
            bubbleClock += dt * bubbleRate;
            float surface = LiquidBase.y + FillHeight * (innerFoam.gameObject.activeSelf ? 0.6f : 1f);
            for (int i = 0; i < bubbles.Count; i++)
            {
                if (bubbleAge[i] < 0f)
                {
                    if (bubbleClock < 1f) continue;
                    bubbleClock -= 1f;
                    bubbleAge[i] = 0f;
                    float a = Random.value * Mathf.PI * 2f, r = Random.value * InnerRadius * 0.75f;
                    bubbles[i].localPosition = LiquidBase + new Vector3(Mathf.Cos(a) * r, 0.002f, Mathf.Sin(a) * r);
                    bubbles[i].localScale = Vector3.one * (bubbleRate > 5f ? Random.Range(0.0018f, 0.003f) : Random.Range(0.0008f, 0.0014f));
                    bubbles[i].gameObject.SetActive(true);
                    continue;
                }
                bubbleAge[i] += dt;
                var p = bubbles[i].localPosition;
                p.y += dt * (bubbleRate > 5f ? 0.06f : 0.012f);
                p.x += Mathf.Cos((bubbleAge[i] + i) * 9f) * dt * 0.008f;
                bubbles[i].localPosition = p;
                if (p.y >= surface)
                {
                    bubbleAge[i] = -1f;
                    bubbles[i].gameObject.SetActive(false);
                }
            }
            bubbleClock = Mathf.Min(bubbleClock, 3f);
        }

        // The foam rope: pushed out fast at first, the push dying away over a few seconds. The glass jolts as it
        // starts, and flecks of foam spray out with the first burst. Afterwards the heap slowly swells and slumps.
        private void AnimateFoam(float dt)
        {
            if (erupt < 0f || !withSoap)
            {
                innerFoam.gameObject.SetActive(false);
                return;
            }
            innerFoam.gameObject.SetActive(true);
            float fillUp = Mathf.Clamp01(erupt / 0.3f);
            innerFoam.localScale = new Vector3(1f, Mathf.Lerp(FillHeight, Mouth.y - LiquidBase.y, fillUp), 1f);

            // Play the baked foam back. Once it has come to rest the mesh is left as it is.
            float t = erupt - PushDelay;
            if (bake != null && t >= 0f)
            {
                int frame = Mathf.Min(Mathf.FloorToInt(t * bake.frameRate * 2f), Mathf.CeilToInt(bake.Duration * bake.frameRate * 2f));
                if (frame != shownFrame)
                {
                    shownFrame = frame;
                    bake.Sample(t, pose);
                    rope.Show(pose);
                }
            }

            float jolt = erupt < PushDelay ? 0f : Mathf.Clamp01(1f - (erupt - PushDelay) / 0.8f);
            cylinder.localPosition = CylinderBase + new Vector3(Mathf.Sin(erupt * 95f), 0f, Mathf.Cos(erupt * 81f)) * 0.0011f * jolt;

            if (!sprayed && erupt >= PushDelay)
            {
                sprayed = true;
                foreach (var fleck in flecks)
                {
                    float angle = Random.value * Mathf.PI * 2f;
                    fleck.Velocity = Vector3.up * Random.Range(0.4f, 0.95f) + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(0.03f, 0.12f);
                    fleck.Body.localPosition = Mouth + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.006f;
                    fleck.Body.localScale = Vector3.one * Random.Range(0.002f, 0.0045f);
                    fleck.Landed = false;
                    fleck.Body.gameObject.SetActive(true);
                }
            }
            foreach (var fleck in flecks)
            {
                if (!fleck.Body.gameObject.activeSelf) continue;
                // Landed flecks soak away within a couple of seconds.
                if (fleck.Landed)
                {
                    fleck.Body.localScale = Vector3.MoveTowards(fleck.Body.localScale, Vector3.zero, dt * 0.002f);
                    if (fleck.Body.localScale.x <= 0f) fleck.Body.gameObject.SetActive(false);
                    continue;
                }
                fleck.Velocity += Vector3.down * 4.5f * dt;
                var p = fleck.Body.localPosition + fleck.Velocity * dt;
                float floor = FloorAt(p.x, p.z);
                if (p.y < floor + 0.001f && fleck.Velocity.y < 0f)
                {
                    p.y = floor + 0.001f;
                    fleck.Landed = true;
                }
                fleck.Body.localPosition = p;
            }
        }

        private void AnimateSteam(float dt)
        {
            bool hot = erupt >= 0f && Temperature > 45f && erupt < 16f;
            if (hot) steamClock += dt * 2.2f;
            var source = rope.Count > 0 ? rope.Top : Mouth;
            float top = Mathf.Max(Mouth.y, source.y) + 0.01f;
            foreach (var (body, material) in steam)
            {
                if (!body.gameObject.activeSelf)
                {
                    if (!hot || steamClock < 1f) continue;
                    steamClock -= 1f;
                    body.localPosition = new Vector3(source.x + Random.Range(-0.01f, 0.01f), top, source.z + Random.Range(-0.008f, 0.008f));
                    body.localScale = Vector3.one * 0.014f;
                    body.gameObject.SetActive(true);
                    continue;
                }
                var p = body.localPosition;
                p.y += dt * 0.025f;
                body.localPosition = p;
                float life = Mathf.Clamp01((p.y - top) / 0.05f);
                body.localScale = Vector3.one * Mathf.Lerp(0.014f, 0.05f, life);
                material.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.45f * Mathf.Sin(life * Mathf.PI)));
                if (life >= 1f) body.gameObject.SetActive(false);
            }
            steamClock = Mathf.Min(steamClock, 2f);
        }

        // In over the foam (or the surface), a moment glowing dull orange, then a bright flame.
        private void AnimateSplint(float dt)
        {
            if (splintTimer < 0f) return;
            splintTimer += dt;
            float tip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(splintTimer / 0.8f));
            var target = (withSoap ? FoamTop() : Mouth + Vector3.down * 0.004f) + new Vector3(0.004f, 0.004f, -0.002f);
            var away = target + new Vector3(0.07f, 0.06f, -0.03f);
            var tilt = Quaternion.Euler(0f, 0f, -40f) * Quaternion.Euler(-12f, 0f, 0f);
            splint.localRotation = tilt;
            splint.localPosition = Vector3.Lerp(away, target, tip);
            bool lit = splintTimer > 1.4f;
            if (lit && !SplintLit)
            {
                SplintLit = true;
                LabAudio.Play(LabSound.Crackle, 0.5f);
            }
            float glow = 0.6f + 0.4f * Mathf.Sin(Time.time * 5f);
            // The charred tip glows; once burning, it sits small and bright inside the flame.
            emberMaterial.SetColor("_BaseColor", lit ? new Color(1f, 0.6f, 0.25f, 1f) : new Color(1f, 0.35f + 0.15f * glow, 0.1f, 1f));
            ember.localScale = Vector3.one * (lit ? 0.0032f : 0.0038f + 0.0006f * glow);
            flame.SetLit(lit, Mathf.Clamp01((splintTimer - 1.4f) / 0.4f));
        }

        // The top of the foam, where the splint goes.
        private Vector3 FoamTop() => (rope.Count > 0 ? rope.Top : Mouth) + Vector3.up * 0.014f;

        // The circle: before the catalyst the molecules just drift. Then the iodide ion visits one pair of
        // H2O2 molecules after the other: each pair becomes two H2O and one O2, which floats up and away.
        // The iodide ion comes out exactly as it went in.
        private void AnimateLens(float dt)
        {
            lens.DriftAll();
            if (lensClock < 0f) return;
            lensClock += dt;
            for (int pair = 0; pair < 2; pair++)
            {
                float start = 0.4f + pair * 2.2f;
                var first = peroxide[pair * 2];
                var second = peroxide[pair * 2 + 1];
                var meet = Meet(pair);
                float visit = Mathf.Clamp01((lensClock - start) / 0.8f);
                if (lensClock >= start && lensClock < start + 1.6f)
                {
                    iodide.Fixed = true;
                    MagnifiedView.Place(iodide, Vector2.Lerp(pair == 0 ? iodide.Start : Meet(0), meet, Mathf.SmoothStep(0f, 1f, visit)));
                }
                if (lensClock < start + 0.8f) continue;
                // Each molecule's second O hands its H to the first O, which is now water.
                foreach (var p in new[] { first, second })
                {
                    p.HydrogenOnB.gameObject.SetActive(false);
                    p.SecondHydrogenOnA.gameObject.SetActive(true);
                }
                // The two freed O atoms pair up as O2 and rise out of the circle.
                float rise = Mathf.Clamp01((lensClock - start - 0.8f) / 1.6f);
                var o2 = Vector2.Lerp((first.B.Start + second.B.Start) * 0.5f, new Vector2(meet.x, 0.034f), Mathf.SmoothStep(0f, 1f, rise));
                first.B.Fixed = second.B.Fixed = true;
                MagnifiedView.Place(first.B, o2 + new Vector2(-0.0042f, 0f));
                MagnifiedView.Place(second.B, o2 + new Vector2(0.0042f, 0f));
                bool gone = rise >= 1f;
                first.B.Body.gameObject.SetActive(!gone);
                second.B.Body.gameObject.SetActive(!gone);
            }
            // Back where it started: the catalyst is not used up.
            if (lensClock > 4.6f)
            {
                float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((lensClock - 4.6f) / 0.8f));
                MagnifiedView.Place(iodide, Vector2.Lerp(Meet(1), iodide.Start, back));
                if (back >= 1f) iodide.Fixed = false;
            }
        }

        // Where the iodide ion meets a pair of H2O2 molecules.
        private Vector2 Meet(int pair) => (peroxide[pair * 2].B.Start + peroxide[pair * 2 + 1].A.Start) * 0.5f + new Vector2(0f, -0.008f);

        private static Mesh Quad
        {
            get
            {
                if (quad != null) return quad;
                var primitive = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad = primitive.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Destroy(primitive); else DestroyImmediate(primitive);
                return quad;
            }
        }

        // Foam: pale iodine-yellow, streaked lengthwise with the orange colouring that ran down the glass,
        // and covered in small bubbles. Tiles in both directions.
        // The foam's physics for this set, for the editor bake: the opening, the glass, the tray and bench,
        // the bench's edges, and what stands on the bench (the catalyst beaker at its dock, the thermometer).
        public static FoamRopeSim CreateSimulation()
        {
            var sim = new FoamRopeSim(Mouth, GlassRadius, CylinderBase.y, FloorAt);
            var zone = LabBench.ReactionZoneCentre;
            sim.Bounds = new Rect(-LabBench.Width * 0.5f - zone.x, -LabBench.Depth * 0.5f - zone.z, LabBench.Width, LabBench.Depth);
            sim.Posts.Add(new Vector3(LabBench.ToolDock.x - zone.x, 0.016f, LabBench.ToolDock.z - zone.z));
            sim.Posts.Add(new Vector3(MeterCentre.x, 0.03f, MeterCentre.z));
            return sim;
        }

        // What lies under a point of the set, following the tray's profile: its floor, the sloping wall up to the
        // rim, the round stand the tray sits on (the bell jar's base), then the bench top.
        public static float FloorAt(float x, float z)
        {
            float d = new Vector2(x, z).magnitude;
            float wallFoot = TrayRadius - 0.004f;
            if (d < wallFoot) return 0.0015f;
            if (d < TrayRadius) return Mathf.Lerp(0.0015f, 0.006f, (d - wallFoot) / 0.004f);
            if (d < TrayRadius + 0.0015f) return 0.0065f;
            // The drops off the rim and off the stand, eased into slopes: never below the real surface, and
            // without a sudden step for the foam to bounce on.
            float stand = LabBench.JarRadius + 0.006f;
            if (d < TrayRadius + 0.0075f) return Mathf.Lerp(0.0065f, 0f, (d - TrayRadius - 0.0015f) / 0.006f);
            if (d < stand) return 0f;
            if (d < stand + 0.006f) return Mathf.Lerp(0f, -LabBench.JarBaseHeight, (d - stand) / 0.006f);
            return -LabBench.JarBaseHeight;
        }

        private static Texture2D FoamTexture()
        {
            const int size = 256;
            var pixels = new Color[size * size];
            var random = new System.Random(5);
            // Matte and smooth, like the real thing: pale cream, faintly yellow from the iodine, with soft
            // lengthwise shading where the colouring ran.
            var cream = new Color(1f, 0.98f, 0.9f);
            var yellow = new Color(1f, 0.9f, 0.62f);
            var peach = new Color(1f, 0.84f, 0.68f);
            var bands = new[] { (0.12f, 0.16f, yellow), (0.45f, 0.1f, peach), (0.74f, 0.14f, yellow) };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    var colour = cream;
                    foreach (var (centre, width, tint) in bands)
                    {
                        // Streaks wander a little along the rope.
                        float c = centre + 0.025f * Mathf.Sin(v * Mathf.PI * 4f + centre * 9f);
                        float d = Mathf.Abs(Mathf.Repeat(u - c + 0.5f, 1f) - 0.5f);
                        float k = 1f - Mathf.SmoothStep(width * 0.5f, width, d);
                        colour = Color.Lerp(colour, tint, k * 0.55f);
                    }
                    float grain = 0.975f + 0.025f * Mathf.PerlinNoise(u * 24f, v * 24f);
                    pixels[y * size + x] = colour * grain;
                }
            // Bubbles: a bright centre and a darker rim, wrapped around the edges.
            for (int n = 0; n < 1400; n++)
            {
                int cx = random.Next(size), cy = random.Next(size);
                float radius = 1f + (float)random.NextDouble() * (random.NextDouble() < 0.08 ? 3f : 1.6f);
                int reach = Mathf.CeilToInt(radius + 1f);
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > radius + 0.8f) continue;
                        int px = (cx + dx + size) % size, py = (cy + dy + size) % size;
                        float shade = d > radius - 0.9f ? 0.95f : 1.015f + 0.015f * (1f - d / radius);
                        pixels[py * size + px] *= shade;
                    }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Foam", wrapMode = TextureWrapMode.Repeat };
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = 1f;
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D SteamTexture()
        {
            const int size = 64;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - size * 0.5f + 0.5f, y - size * 0.5f + 0.5f).magnitude / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (0.7f + 0.3f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f)));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Steam", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            rope?.Destroy();
            if (foamTexture != null) Destroy(foamTexture);
            if (steamTexture != null) Destroy(steamTexture);
        }

        private void Layout()
        {
            bool foamFilled = innerFoam.gameObject.activeSelf && erupt > 0.35f;
            liquid.localScale = new Vector3(1f, Mathf.Max(0.0001f, pourer.Level * (foamFilled ? 0.6f : 1f)), 1f);
            liquid.gameObject.SetActive(pourer.Level > 0f);
        }
    }
}

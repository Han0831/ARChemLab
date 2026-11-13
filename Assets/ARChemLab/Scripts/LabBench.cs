using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The virtual lab bench: a frosted glass platform pinned to the locked tabletop spot.
    // Left half is the BUILD zone (atoms combine into molecules), right half the REACTION zone (bell jar).
    // Local frame: origin on the real table, +Y up, +Z away from the user, long side along X.
    public sealed class LabBench : MonoBehaviour
    {
        public const float Width = 0.36f;
        public const float Depth = 0.22f;
        public const float Thickness = 0.012f;
        private const float Corner = 0.028f;
        private const float ZoneRadius = 0.068f;
        public const float JarRadius = 0.055f;
        public const float JarBaseHeight = 0.006f;
        // Inside height of the bell jar above its base (walls plus dome).
        public const float JarInteriorHeight = 0.105f;
        private const float AppearSeconds = 0.55f;
        public static readonly Vector3 BuildZoneCentre = new Vector3(-0.088f, Thickness, 0.022f);
        public static readonly Vector3 ReactionZoneCentre = new Vector3(0.092f, Thickness, 0.022f);

        [SerializeField] private Material glass;
        [SerializeField] private Material glow;
        [SerializeField] private Material zoneFill;
        [SerializeField] private Material jarGlass;
        [SerializeField] private Material jarBase;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Material droplet;
        [SerializeField] private Material metal;

        private Transform visual;
        private TMP_Text buildProgress;
        private TMP_Text reactionProgress;
        private Transform jarRim;
        private Material jarRimMaterial;
        private Transform bellJar;
        private TMP_Text jarHint;
        private string jarHintText;
        private bool draggingMolecule;
        private bool hoveringJar;
        private float jarLift;
        private float loadTimer;
        private float progressPop;
        private const float JarLiftHeight = 0.028f;
        private const int DropletCount = 34;
        private const float CondenseSeconds = 2.4f;
        private Material jarGlassMaterial;
        private Color jarGlassColor;
        private readonly List<Transform> droplets = new List<Transform>();
        private readonly List<float> dropletSizes = new List<float>();
        private float condense = -1f;
        // Where condition tools snap in, beside the jar, and the jar's two terminals that feed the electrodes.
        // The dock sits front-right of the jar, so the wires run in plain view toward the learner.
        public static readonly Vector3 ToolDock = new Vector3(0.155f, Thickness, -0.07f);
        public static readonly Vector3 TerminalRed = ReactionZoneCentre + new Vector3(0.0378f, JarBaseHeight + 0.003f, -0.0445f);
        public static readonly Vector3 TerminalBlue = ReactionZoneCentre + new Vector3(0.0278f, JarBaseHeight + 0.003f, -0.0513f);
        private static readonly Vector3 ElectrodeTipLeft = new Vector3(-0.004f, 0.042f, 0.03f);
        private static readonly Vector3 ElectrodeTipRight = new Vector3(0.004f, 0.042f, 0.03f);
        public static readonly Vector3 SparkGap = ReactionZoneCentre + Vector3.up * JarBaseHeight + (ElectrodeTipLeft + ElectrodeTipRight) * 0.5f;
        private LineRenderer spark;
        private float sparkTimer;
        private float heat = -1f;
        private float jolt;
        private TMP_Text conditionTag;
        private Transform electrodes;
        private readonly List<(Material material, Color wired)> ports = new List<(Material, Color)>();
        private static readonly Color PortGrey = new Color(0.45f, 0.48f, 0.5f);
        private bool connected;
        private float connectDelay;
        private float electrodeRise;
        private const float ElectrodeRiseSeconds = 0.6f;
        // Electrodes are fully up inside the jar, ready to spark.
        public bool ElectrodesReady => electrodeRise >= 1f;
        // Tools from the conditions library stand on the bench under this.
        public Transform ToolParent => visual;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private float appear;

        // True once the bench has finished appearing on the table.
        public bool IsReady => isActiveAndEnabled && visual != null && visual.gameObject.activeSelf && appear >= 1f;
        public Vector3 BuildZone => transform.TransformPoint(BuildZoneCentre);
        public Vector3 ReactionZone => transform.TransformPoint(ReactionZoneCentre);

        private void Awake()
        {
            Build();
            gameObject.SetActive(false);
        }

        // Pin the bench to the locked surface; it grows out of the focus ring.
        public void Place(Transform surface)
        {
            transform.SetParent(surface, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            appear = 0f;
            visual.gameObject.SetActive(true);
            gameObject.SetActive(true);
            Animate();
        }

        // Detach before the anchor is destroyed so the bench survives a re-placement.
        public void Remove()
        {
            transform.SetParent(null, false);
            gameObject.SetActive(false);
        }

        // Hide while ARKit has lost tracking; the placement itself is kept.
        public void SetVisible(bool visible) => visual.gameObject.SetActive(visible);

        // e.g. "H<sub>2</sub>  1/2      O<sub>2</sub>  0/1", built from the chosen experiment.
        public void SetBuildProgress(string text) => buildProgress.text = text;

        // The jar counter pops when it changes, so the learner sees each molecule counted.
        public void SetReactionProgress(string text)
        {
            if (reactionProgress.text != text && reactionProgress.text.Length > 0 && appear >= 1f)
                progressPop = 1f;
            reactionProgress.text = text;
        }

        // Guides the learner to the bell jar. hint: e.g. "Drop H<sub>2</sub> / O<sub>2</sub> here", or null when
        // nothing is waiting. While a molecule is dragged the rim breathes faster; over the jar, the jar lifts.
        public void SetJarGuide(string hint, bool dragging, bool hovering)
        {
            jarHintText = hint;
            draggingMolecule = dragging;
            hoveringJar = hovering;
        }

        // A molecule is flying in: lift the jar, then set it back down.
        public void PlayJarLoad() => loadTimer = 0.8f;

        // A tool's wires plug into the base: the ports take its colours and, after the wires reach them,
        // the electrodes rise into the jar. Disconnecting lowers them back into the base.
        public void ConnectTool(bool on, float delay = 0.5f)
        {
            connected = on;
            connectDelay = on ? delay : 0f;
            foreach (var (material, wired) in ports)
                material.SetColor("_BaseColor", PortGrey);
        }

        // A spark jumps the electrode gap inside the jar, crackling.
        public void PlaySpark()
        {
            sparkTimer = 0.5f;
            LabAudio.Play(LabSound.Crackle);
        }

        // The mixture goes off: the jar jumps with the pop and glows warm as the reaction releases heat.
        public void PlayIgnition()
        {
            heat = 0f;
            jolt = 1f;
        }

        // "Condition: ignite" over the jar while its tool is connected, with a one-line note.
        public void ShowConditionTag(string condition, string note)
        {
            conditionTag.text = $"Condition: {condition}\n<size=58%><color=#D6E2E6>{note}</color></size>";
            conditionTag.gameObject.SetActive(true);
        }

        public void HideConditionTag() => conditionTag.gameObject.SetActive(false);

        // Hot water vapour fogs the glass, then condenses into droplets on the cooler inside wall.
        public void PlayCondensation() => condense = 0f;

        // Clear glass and no droplets, ready for another run.
        public void ResetReaction()
        {
            condense = -1f;
            heat = -1f;
            jolt = 0f;
            sparkTimer = 0f;
            HideConditionTag();
            ConnectTool(false);
            foreach (var drop in droplets)
                drop.gameObject.SetActive(false);
            if (jarGlassMaterial != null)
                jarGlassMaterial.SetColor("_BaseColor", jarGlassColor);
        }

        private void Update() => Animate();

        private void Animate()
        {
            float dt = Time.unscaledDeltaTime;
            appear = Mathf.MoveTowards(appear, 1f, dt / AppearSeconds);
            float eased = 1f - Mathf.Pow(1f - appear, 3f);
            visual.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, eased);
            if (bellJar == null) return;

            loadTimer = Mathf.Max(0f, loadTimer - dt);
            float liftTarget = hoveringJar || loadTimer > 0.2f ? JarLiftHeight : 0f;
            jarLift = Mathf.MoveTowards(jarLift, liftTarget, dt * 0.18f);
            jolt = Mathf.MoveTowards(jolt, 0f, dt * 2.5f);
            bellJar.localPosition = Vector3.up * (jarLift + 0.006f * Mathf.Sin(jolt * Mathf.PI * 3f) * jolt);

            // Rim: steady when idle, slow breathing when molecules wait, fast while dragging, white when hovering.
            bool waiting = !string.IsNullOrEmpty(jarHintText);
            float speed = draggingMolecule ? 9f : waiting ? 3f : 0f;
            float pulse = speed > 0f ? 0.5f + 0.5f * Mathf.Sin(Time.time * speed) : 0f;
            float swell = hoveringJar ? 1.1f : 1f + 0.05f * pulse;
            jarRim.localScale = new Vector3(swell, 1f, swell);
            var rimColor = hoveringJar ? Color.white : Color.Lerp(glow.GetColor("_BaseColor"), Color.white, 0.6f * pulse);
            jarRimMaterial.SetColor("_BaseColor", rimColor);

            jarHint.gameObject.SetActive(waiting && !hoveringJar);
            string hintText = waiting ? jarHintText + "\n<size=140%>\u25BC</size>" : null;
            if (waiting && jarHint.text != hintText)
                jarHint.text = hintText;

            if (heat >= 0f)
                AnimateHeat(dt);
            if (condense >= 0f)
                AnimateCondensation(dt);
            AnimateElectrodes(dt);
            AnimateSpark(dt);

            progressPop = Mathf.MoveTowards(progressPop, 0f, dt * 2.5f);
            reactionProgress.transform.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(progressPop * Mathf.PI));
            reactionProgress.color = Color.Lerp(new Color(0.75f, 0.84f, 0.86f), new Color(0.51f, 0.92f, 0.77f), progressPop);
        }

        private void AnimateElectrodes(float dt)
        {
            if (electrodes == null) return;
            if (connected && connectDelay > 0f)
            {
                connectDelay -= dt;
                if (connectDelay <= 0f)
                    foreach (var (material, wired) in ports)
                        material.SetColor("_BaseColor", wired);
                return;
            }
            electrodeRise = Mathf.MoveTowards(electrodeRise, connected ? 1f : 0f, dt / ElectrodeRiseSeconds);
            electrodes.gameObject.SetActive(electrodeRise > 0f);
            electrodes.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, electrodeRise), 1f);
        }

        private void AnimateSpark(float dt)
        {
            if (spark == null) return;
            sparkTimer = Mathf.Max(0f, sparkTimer - dt);
            spark.enabled = sparkTimer > 0f;
            if (!spark.enabled) return;
            // A fresh jagged path every frame reads as a crackling spark.
            var a = ReactionZoneCentre + Vector3.up * JarBaseHeight + ElectrodeTipLeft;
            var b = ReactionZoneCentre + Vector3.up * JarBaseHeight + ElectrodeTipRight;
            for (int i = 0; i < spark.positionCount; i++)
            {
                float t = (float)i / (spark.positionCount - 1);
                var jitter = (i == 0 || i == spark.positionCount - 1) ? Vector3.zero : Random.insideUnitSphere * 0.0025f;
                spark.SetPosition(i, Vector3.Lerp(a, b, t) + jitter);
            }
            spark.widthMultiplier = 0.0014f + Random.value * 0.0012f;
        }

        // A warm orange glow that floods the jar at the pop and fades over a couple of seconds: heat released.
        private void AnimateHeat(float dt)
        {
            heat = Mathf.Min(heat + dt / 2.2f, 1f);
            float glowAmount = heat < 0.12f ? heat / 0.12f : 1f - (heat - 0.12f) / 0.88f;
            jarGlassMaterial.SetColor("_BaseColor", Color.Lerp(jarGlassColor, new Color(1f, 0.58f, 0.28f, 0.38f), glowAmount));
            if (heat >= 1f)
            {
                heat = -1f;
                jarGlassMaterial.SetColor("_BaseColor", jarGlassColor);
            }
        }

        private void BuildIgniter(Vector3 baseTop)
        {
            if (metal == null) return;
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var cylinderMesh = cylinder.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(cylinder);
            // The electrodes belong to the spark generator, not the jar: they stay retracted inside the base
            // and only rise into the jar once the generator is connected. They bend toward each other,
            // leaving a small spark gap.
            electrodes = new GameObject("Electrodes").transform;
            electrodes.SetParent(visual, false);
            electrodes.localPosition = baseTop;
            foreach (var tip in new[] { ElectrodeTipLeft, ElectrodeTipRight })
            {
                var foot = new Vector3(tip.x * 2.5f, 0f, tip.z);
                Rod("Electrode", foot, new Vector3(foot.x, tip.y, tip.z), cylinderMesh);
                Rod("Electrode tip", new Vector3(foot.x, tip.y, tip.z), tip, cylinderMesh);
            }
            electrodes.localScale = new Vector3(1f, 0f, 1f);
            electrodes.gameObject.SetActive(false);
            // Two plain grey ports on the base: a general connection point any tool's wires can use.
            // They take the wire colours only once something is plugged in.
            foreach (var (terminal, color) in new[] { (TerminalRed, new Color(0.9f, 0.2f, 0.17f)), (TerminalBlue, new Color(0.25f, 0.5f, 0.95f)) })
            {
                var post = new GameObject("Terminal", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                post.SetParent(visual, false);
                post.localPosition = terminal;
                post.localScale = new Vector3(0.005f, 0.003f, 0.005f);
                post.GetComponent<MeshFilter>().sharedMesh = cylinderMesh;
                var terminalMaterial = new Material(glow);
                terminalMaterial.SetColor("_BaseColor", PortGrey);
                ownedMaterials.Add(terminalMaterial);
                post.GetComponent<MeshRenderer>().sharedMaterial = terminalMaterial;
                ports.Add((terminalMaterial, color));
            }

            spark = new GameObject("Spark", typeof(LineRenderer)).GetComponent<LineRenderer>();
            spark.transform.SetParent(visual, false);
            spark.useWorldSpace = false;
            spark.positionCount = 7;
            spark.material = new Material(glow);
            spark.material.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f));
            spark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spark.enabled = false;

            conditionTag = Label("", ReactionZoneCentre + Vector3.up * 0.2f, 0.095f, new Color(1f, 0.6f, 0.32f), FontStyles.Bold);
            conditionTag.name = "Condition tag";
            conditionTag.rectTransform.sizeDelta = new Vector2(0.17f, 0.05f);
            conditionTag.textWrappingMode = TextWrappingModes.Normal;
            conditionTag.characterSpacing = 0f;
            conditionTag.outlineWidth = 0.2f;
            conditionTag.outlineColor = new Color32(10, 20, 26, 255);
            conditionTag.gameObject.SetActive(false);
        }

        private void Rod(string name, Vector3 from, Vector3 to, Mesh cylinderMesh)
        {
            var rod = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            rod.SetParent(electrodes, false); // fixed to the base: it stays put when the jar lifts
            rod.localPosition = (from + to) * 0.5f;
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            rod.localScale = new Vector3(0.0018f, Vector3.Distance(from, to) * 0.5f, 0.0018f);
            rod.GetComponent<MeshFilter>().sharedMesh = cylinderMesh;
            var meshRenderer = rod.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = metal;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void AnimateCondensation(float dt)
        {
            condense = Mathf.Min(condense + dt / CondenseSeconds, 1f);
            // Fog rises quickly, then thins as the vapour turns into droplets.
            float fog = condense < 0.35f ? condense / 0.35f : Mathf.Lerp(1f, 0.35f, (condense - 0.35f) / 0.65f);
            var fogged = Color.Lerp(jarGlassColor, new Color(0.92f, 0.97f, 1f, 0.42f), fog);
            jarGlassMaterial.SetColor("_BaseColor", fogged);
            for (int i = 0; i < droplets.Count; i++)
            {
                // Each droplet starts a little later than the last and swells into place.
                float start = 0.3f + 0.5f * i / droplets.Count;
                float t = Mathf.Clamp01((condense - start) / 0.25f);
                droplets[i].gameObject.SetActive(t > 0f);
                droplets[i].localScale = Vector3.one * dropletSizes[i] * Mathf.SmoothStep(0f, 1f, t);
            }
        }

        // Droplets sit just inside the glass, on the walls and the dome, all round the jar.
        private void BuildDroplets(Vector3 baseTop)
        {
            if (droplet == null) return;
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var sphereMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(sphere);
            var random = new System.Random(7);
            for (int i = 0; i < DropletCount; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float h = 0.008f + (float)random.NextDouble() * 0.095f;
                float r = h < 0.058f ? JarRadius : Mathf.Sqrt(Mathf.Max(0f, JarRadius * JarRadius - (h - 0.058f) * (h - 0.058f)));
                var drop = new GameObject("Droplet", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                drop.SetParent(bellJar, false);
                drop.localPosition = baseTop + new Vector3(Mathf.Cos(angle) * r * 0.96f, h, Mathf.Sin(angle) * r * 0.96f);
                drop.GetComponent<MeshFilter>().sharedMesh = sphereMesh;
                var meshRenderer = drop.GetComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = droplet;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                drop.gameObject.SetActive(false);
                droplets.Add(drop);
                dropletSizes.Add(0.003f + (float)random.NextDouble() * 0.004f);
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (conditionTag != null && conditionTag.gameObject.activeSelf)
            {
                conditionTag.transform.position = transform.TransformPoint(ReactionZoneCentre + Vector3.up * (JarBaseHeight + jarLift + 0.165f));
                conditionTag.transform.rotation = Quaternion.LookRotation(conditionTag.transform.position - cam.transform.position, cam.transform.up);
            }
            if (jarHint == null || !jarHint.gameObject.activeSelf) return;
            float bob = Mathf.Sin(Time.time * 3f) * 0.004f;
            jarHint.transform.position = transform.TransformPoint(ReactionZoneCentre + Vector3.up * (JarBaseHeight + 0.158f + bob));
            jarHint.transform.rotation = Quaternion.LookRotation(jarHint.transform.position - cam.transform.position, cam.transform.up);
        }

        public void Build()
        {
            if (visual != null)
                return;
            visual = new GameObject("Bench visual").transform;
            visual.SetParent(transform, false);

            var slab = new LabMeshes.Builder().Prism(LabMeshes.RoundedRect(Width, Depth, Corner, Thickness), Thickness);
            Part("Glass slab", slab, glass);
            var edge = LabMeshes.RoundedRect(Width, Depth, Corner, Thickness + 0.0008f, -0.004f);
            Part("Edge glow", new LabMeshes.Builder().Ribbon(edge, Vector3.up * Thickness, 0.0025f), glow);

            // BUILD zone: a soft pad with a ring where atoms appear and combine.
            var buildTop = BuildZoneCentre + Vector3.up * 0.0004f;
            Part("Build zone pad", new LabMeshes.Builder().Fan(buildTop, LabMeshes.Circle(buildTop, ZoneRadius)), zoneFill);
            var buildRing = BuildZoneCentre + Vector3.up * 0.0009f;
            Part("Build zone ring", new LabMeshes.Builder().Ribbon(LabMeshes.Circle(buildRing, ZoneRadius), buildRing, 0.002f), glow);

            // REACTION zone: a dark base with a glowing rim under a glass bell jar.
            var baseTop = ReactionZoneCentre + Vector3.up * JarBaseHeight;
            Part("Jar base", new LabMeshes.Builder().Prism(LabMeshes.Circle(baseTop, JarRadius + 0.006f), JarBaseHeight), jarBase);
            var rim = baseTop + Vector3.up * 0.0006f;
            // Built around its own centre so it can swell when highlighted.
            jarRimMaterial = new Material(glow);
            jarRim = Part("Jar rim", new LabMeshes.Builder().Ribbon(LabMeshes.Circle(Vector3.zero, JarRadius), Vector3.zero, 0.0018f), jarRimMaterial).transform;
            jarRim.localPosition = rim;
            // The jar sits in its own holder so it can lift like a lid when molecules go in.
            bellJar = new GameObject("Bell jar holder").transform;
            bellJar.SetParent(visual, false);
            jarGlassMaterial = new Material(jarGlass);
            jarGlassColor = jarGlass.GetColor("_BaseColor");
            Part("Bell jar", new LabMeshes.Builder().Lathe(baseTop, BellJarProfile()), jarGlassMaterial).transform.SetParent(bellJar, false);
            BuildDroplets(baseTop);
            BuildIgniter(baseTop);

            float labelY = Thickness + 0.001f;
            Label("BUILD", new Vector3(BuildZoneCentre.x, labelY, -0.067f), 0.12f, new Color(0.51f, 0.92f, 0.77f), FontStyles.Bold);
            buildProgress = Label("Combine atoms here", new Vector3(BuildZoneCentre.x, labelY, -0.085f), 0.085f, new Color(0.75f, 0.84f, 0.86f), FontStyles.Normal);
            Label("REACTION", new Vector3(ReactionZoneCentre.x, labelY, -0.067f), 0.12f, new Color(0.51f, 0.92f, 0.77f), FontStyles.Bold);
            reactionProgress = Label("Reactants go in here", new Vector3(ReactionZoneCentre.x, labelY, -0.085f), 0.085f, new Color(0.75f, 0.84f, 0.86f), FontStyles.Normal);
            jarHint = Label("", ReactionZoneCentre + Vector3.up * 0.15f, 0.1f, new Color(0.51f, 0.92f, 0.77f), FontStyles.Bold);
            jarHint.name = "Jar hint";
            jarHint.rectTransform.sizeDelta = new Vector2(0.2f, 0.04f);
            jarHint.outlineWidth = 0.2f;
            jarHint.outlineColor = new Color32(10, 20, 26, 255);
            jarHint.gameObject.SetActive(false);
        }

        private static List<Vector2> BellJarProfile()
        {
            const float wall = 0.058f;
            var profile = new List<Vector2> { new Vector2(JarRadius, 0f), new Vector2(JarRadius, wall) };
            for (int i = 1; i <= 10; i++)
            {
                float angle = i / 10f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(JarRadius * Mathf.Cos(angle), wall + JarRadius * Mathf.Sin(angle)));
            }
            // Knob on top.
            float knob = wall + JarRadius;
            profile.Add(new Vector2(0.006f, knob));
            profile.Add(new Vector2(0.009f, knob + 0.006f));
            profile.Add(new Vector2(0.007f, knob + 0.012f));
            profile.Add(new Vector2(0f, knob + 0.014f));
            return profile;
        }

        private GameObject Part(string partName, LabMeshes.Builder builder, Material material)
        {
            var part = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(visual, false);
            var mesh = builder.ToMesh(partName);
            meshes.Add(mesh);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = part.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return part;
        }

        // Text lying flat on the bench, readable from the user's side.
        private TMP_Text Label(string text, Vector3 position, float size, Color color, FontStyles style)
        {
            var label = new GameObject("Label " + text, typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(visual, false);
            label.transform.localPosition = position;
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            label.rectTransform.sizeDelta = new Vector2(0.16f, 0.02f);
            label.font = font;
            label.fontSize = size;
            label.fontStyle = style;
            label.characterSpacing = style == FontStyles.Bold ? 8f : 0f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.text = text;
            return label;
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes)
                if (mesh != null) Destroy(mesh);
            if (jarRimMaterial != null) Destroy(jarRimMaterial);
            if (jarGlassMaterial != null) Destroy(jarGlassMaterial);
            if (spark != null) Destroy(spark.material);
            foreach (var material in ownedMaterials)
                if (material != null) Destroy(material);
        }
    }
}

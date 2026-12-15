using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // Neutralisation: a conical flask on a white tile, a dropper above it and a pH meter beside it. Sodium
    // hydroxide solution is poured in, two drops of phenolphthalein turn it pink, then hydrochloric acid goes
    // in drop by drop. The flask swirls itself after each drop; the pink fades from about the eighth drop
    // and is gone at the twelfth (pH 7). More drops make it acidic: the colour cannot show that, the meter can.
    // A magnified circle shows H+ meeting OH- to make water while Na+ and Cl- stay dissolved.
    // Positions are local to the rig's base centre (the reaction zone).
    public sealed class TitrationSet : LabRig
    {
        private const float FillHeight = 0.02f;
        private static readonly Vector3 FlaskBase = new Vector3(-0.012f, 0.002f, 0.006f);
        private static readonly Vector3 DropperTip = FlaskBase + new Vector3(0f, 0.082f, 0f);
        private static readonly Vector3 DropperAway = new Vector3(-0.06f, 0.05f, 0f);
        private static readonly Vector3 MeterCentre = new Vector3(0.052f, 0.013f, -0.012f);
        private static readonly Vector3 ProbeBottom = FlaskBase + new Vector3(0.005f, 0.007f, 0f);
        private static readonly Vector3 ProbeTop = FlaskBase + new Vector3(0.0065f, 0.094f, 0f);
        private static readonly Vector3 LensCentre = new Vector3(-0.1f, 0.112f, 0.004f);
        private static readonly Color Clear = new Color(0.85f, 0.93f, 0.97f, 0.28f);
        private static readonly Color Pink = new Color(1f, 0.18f, 0.6f, 0.74f);
        private static readonly Color Sodium = new Color(0.65f, 0.45f, 0.95f);
        private static readonly Color Oxygen = new Color(0.95f, 0.3f, 0.25f);
        private static readonly Color Chloride = new Color(0.45f, 0.85f, 0.35f);

        private Pourer pourer;
        private Transform holder;
        private Transform liquid;
        private Material liquidMaterial;
        private Transform dropper;
        private Material bulbMaterial;
        private Transform bulb;
        private Material tubeLiquid;
        private TMP_Text meter;
        private LineRenderer cable;
        private MagnifiedView lens;
        private readonly List<(Transform drop, Transform ripple, Material rippleMaterial)> pool = new List<(Transform, Transform, Material)>();
        private readonly List<FallingDrop> falling = new List<FallingDrop>();

        private sealed class FallingDrop
        {
            public int Slot;
            public float Age;
            public bool Acid;
            public float RippleAge = -1f;
        }

        // Dropper: Away (not shown), coming in, ready above the flask, or leaving.
        private enum DropperState { Away, Arriving, Ready, Leaving }
        private DropperState dropperState;
        private float dropperTimer;
        private float squeeze;
        private int indicatorDrops = -1;
        private float indicatorTimer;
        private float pink;
        private float shownPh = float.NaN;
        private float swirl;

        // Lens: OH- ions (each with a hidden second H that turns it into water), Na+ ions, and the H+ and
        // Cl- that each few drops of acid bring in.
        private readonly List<MagnifiedView.Particle> hydroxide = new List<MagnifiedView.Particle>();
        private readonly List<MeshRenderer> secondHydrogen = new List<MeshRenderer>();
        private readonly List<MagnifiedView.Particle> protons = new List<MagnifiedView.Particle>();
        private readonly List<MagnifiedView.Particle> chlorides = new List<MagnifiedView.Particle>();
        private readonly float[] spawned = new float[7];
        private static readonly Vector2[] ChlorideHomes =
        {
            new Vector2(0.018f, 0.02f), new Vector2(-0.016f, 0.02f), new Vector2(0.024f, -0.004f), new Vector2(-0.024f, 0.004f),
            new Vector2(0.01f, -0.024f), new Vector2(-0.004f, 0.026f), new Vector2(0.026f, 0.01f),
        };
        private static readonly Vector2[] FreeProtonHomes = { new Vector2(-0.008f, 0.014f), new Vector2(0.012f, -0.004f), new Vector2(-0.01f, -0.016f) };

        public bool Filled => pourer.Level >= 1f;
        public bool DropperReady => dropperState == DropperState.Ready && indicatorDrops < 0;
        public bool IndicatorDone { get; private set; }
        // The indicator is in and its dropper has gone, so the acid dropper may come.
        public bool IndicatorFinished => IndicatorDone && indicatorDrops < 0 && dropperState == DropperState.Away;
        // Acid drops that have reached the solution.
        public int Landed { get; private set; }

        public bool IsDropper(Collider hit) => hit != null && dropper != null && hit.transform == dropper;

        public void Build(Material glass, Material liquidSource, Material metal, Material glow, TMP_FontAsset font)
        {
            var tile = Visual("White tile", transform, Cube, Tinted(metal, new Color(0.95f, 0.95f, 0.93f))).transform;
            tile.localPosition = new Vector3(FlaskBase.x, 0.001f, FlaskBase.z);
            tile.localScale = new Vector3(0.07f, 0.002f, 0.07f);

            // Flask, liquid and probe share a holder so they swirl together.
            holder = new GameObject("Flask").transform;
            holder.SetParent(transform, false);
            holder.localPosition = FlaskBase;
            Part("Conical flask", holder, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(0.029f, 0f), new Vector2(0.031f, 0.003f), new Vector2(0.0095f, 0.052f),
                new Vector2(0.0095f, 0.068f), new Vector2(0.0115f, 0.07f),
            }), glass);
            liquidMaterial = Tinted(liquidSource, Clear);
            liquid = Part("Solution", holder, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.001f, 0f), new Vector2(0.0285f, 0f), new Vector2(0.0297f, 0.003f),
                new Vector2(Mathf.Lerp(0.0297f, 0.0093f, (FillHeight - 0.003f) / 0.049f), FillHeight), new Vector2(0.001f, FillHeight),
            }), liquidMaterial).transform;
            var probe = Visual("pH probe", holder, Cylinder, Tinted(metal, new Color(0.16f, 0.18f, 0.2f))).transform;
            probe.localPosition = (ProbeBottom + ProbeTop) * 0.5f - FlaskBase;
            probe.localRotation = Quaternion.FromToRotation(Vector3.up, ProbeTop - ProbeBottom);
            probe.localScale = new Vector3(0.0036f, Vector3.Distance(ProbeTop, ProbeBottom) * 0.5f, 0.0036f);
            var probeBulb = Visual("pH probe bulb", holder, Sphere, Tinted(liquidSource, new Color(0.8f, 0.9f, 0.95f, 0.6f))).transform;
            probeBulb.localPosition = ProbeBottom - FlaskBase;
            probeBulb.localScale = Vector3.one * 0.005f;

            BuildMeter(metal, liquidSource, font);
            BuildDropper(glass, liquidSource);
            for (int i = 0; i < 4; i++)
            {
                var drop = Visual("Drop", transform, Sphere, Tinted(liquidSource, new Color(0.88f, 0.95f, 1f, 0.75f))).transform;
                drop.localScale = Vector3.one * 0.0034f;
                drop.gameObject.SetActive(false);
                var rippleMaterial = Tinted(glow, new Color(1f, 1f, 1f, 0.8f));
                var ripple = Part("Ripple", transform, new LabMeshes.Builder().Ribbon(LabMeshes.Circle(Vector3.zero, 1f), Vector3.zero, 0.14f), rippleMaterial).transform;
                ripple.gameObject.SetActive(false);
                pool.Add((drop, ripple, rippleMaterial));
            }
            pourer = BuildPourer(glass, Tinted(liquidSource, Clear));
            BuildLens(liquidSource, metal, glow, font);
            ResetRig();
        }

        private void BuildMeter(Material metal, Material liquidSource, TMP_FontAsset font)
        {
            var box = Visual("pH meter", transform, Cube, Tinted(metal, new Color(0.22f, 0.26f, 0.3f))).transform;
            box.localPosition = MeterCentre;
            box.localScale = new Vector3(0.05f, 0.026f, 0.03f);
            var screen = Visual("pH meter screen", transform, Cube, Tinted(metal, new Color(0.03f, 0.05f, 0.06f))).transform;
            screen.localPosition = MeterCentre + new Vector3(0f, 0.002f, -0.0156f);
            screen.localScale = new Vector3(0.044f, 0.016f, 0.0012f);
            meter = Text(transform, font, 0.075f, new Color(0.45f, 1f, 0.66f), new Vector2(0.044f, 0.016f));
            meter.name = "pH reading";
            meter.fontStyle = FontStyles.Bold;
            meter.outlineWidth = 0f;
            meter.transform.localPosition = MeterCentre + new Vector3(0f, 0.0015f, -0.0164f);
            var caption = Text(transform, font, 0.035f, LabTheme.Cream, new Vector2(0.04f, 0.006f));
            caption.text = "pH METER";
            caption.fontStyle = FontStyles.Bold;
            caption.outlineWidth = 0f;
            caption.transform.localPosition = MeterCentre + new Vector3(0f, -0.0095f, -0.0158f);
            cable = new GameObject("pH cable", typeof(LineRenderer)).GetComponent<LineRenderer>();
            cable.transform.SetParent(transform, false);
            cable.useWorldSpace = true;
            cable.positionCount = 12;
            cable.widthMultiplier = 0.0016f;
            cable.material = Tinted(liquidSource, new Color(0.09f, 0.1f, 0.12f, 1f));
            cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A glass dropper with a rubber bulb, built from its tip upward.
        private void BuildDropper(Material glass, Material liquidSource)
        {
            dropper = new GameObject("Dropper", typeof(BoxCollider)).transform;
            dropper.SetParent(transform, false);
            var collider = dropper.GetComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.032f, 0f);
            collider.size = new Vector3(0.03f, 0.07f, 0.03f);
            Part("Dropper glass", dropper, new LabMeshes.Builder().Lathe(Vector3.zero, new List<Vector2>
            {
                new Vector2(0.0007f, 0f), new Vector2(0.0022f, 0.006f), new Vector2(0.0022f, 0.044f),
            }, 16), glass);
            tubeLiquid = Tinted(liquidSource, new Color(0.88f, 0.95f, 1f, 0.55f));
            var inside = Visual("Dropper liquid", dropper, Cylinder, tubeLiquid).transform;
            inside.localPosition = new Vector3(0f, 0.016f, 0f);
            inside.localScale = new Vector3(0.0032f, 0.011f, 0.0032f);
            bulbMaterial = Tinted(liquidSource, new Color(0.85f, 0.2f, 0.15f, 1f));
            bulb = Visual("Dropper bulb", dropper, Sphere, bulbMaterial).transform;
            bulb.localPosition = new Vector3(0f, 0.052f, 0f);
        }

        private void BuildLens(Material liquidSource, Material metal, Material glow, TMP_FontAsset font)
        {
            lens = MagnifiedView.Create(transform, LensCentre, liquidSource, metal, glow, font, "INSIDE THE FLASK",
                "<color=#A673F2>●</color> Na<sup>+</sup>   <color=#F2493F>●</color> OH<sup>−</sup>   <color=#FFFFFF>●</color> H<sup>+</sup>   " +
                "<color=#73D957>●</color> Cl<sup>−</sup>   <color=#F2493F>●</color><color=#FFFFFF>●●</color> H<sub>2</sub>O");
            lens.PointAt(holder, new Vector3(0f, 0.01f, 0f));
            foreach (var home in new[] { new Vector2(-0.02f, 0.012f), new Vector2(0.006f, 0.022f), new Vector2(0.02f, -0.014f), new Vector2(-0.012f, -0.022f) })
                lens.Add(home, Sodium, 0.0076f);
            foreach (var home in new[] { new Vector2(-0.006f, 0.006f), new Vector2(0.016f, 0.01f), new Vector2(-0.02f, -0.006f), new Vector2(0.004f, -0.012f) })
            {
                var ion = lens.Add(home, Oxygen, 0.0084f);
                lens.Attach(ion, new Vector2(0.42f, 0.3f), Color.white, 0.6f);
                secondHydrogen.Add(lens.Attach(ion, new Vector2(-0.42f, 0.3f), Color.white, 0.6f));
                hydroxide.Add(ion);
            }
            for (int i = 0; i < spawned.Length; i++)
            {
                protons.Add(lens.Add(Vector2.zero, Color.white, 0.005f, true));
                chlorides.Add(lens.Add(ChlorideHomes[i], Chloride, 0.009f, true));
            }
        }

        // ---- What the lab asks of the flask ---------------------------------------------------------------

        public void PlayPour() => pourer.Begin();

        // A dropper with a black bulb brings two drops of phenolphthalein, then leaves.
        public void AddIndicator()
        {
            indicatorDrops = 0;
            indicatorTimer = 0f;
            bulbMaterial.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.14f, 1f));
            tubeLiquid.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.95f, 0.55f));
            Arrive();
        }

        // The acid dropper (red bulb) comes in and stays over the flask.
        public void ShowDropper()
        {
            bulbMaterial.SetColor("_BaseColor", new Color(0.85f, 0.2f, 0.15f, 1f));
            tubeLiquid.SetColor("_BaseColor", new Color(0.88f, 0.95f, 1f, 0.55f));
            Arrive();
        }

        // The acid dropper is empty: it is taken away.
        public void RemoveDropper()
        {
            if (dropperState == DropperState.Away || dropperState == DropperState.Leaving) return;
            dropperState = DropperState.Leaving;
            dropperTimer = 0f;
        }

        // One squeeze of the bulb: one drop of acid falls into the flask.
        public void Drip() => Release(true);

        // The magnified view opens once the base is in the flask.
        public void ShowLens() => lens.Show();

        public void ResetRig()
        {
            pourer.Reset();
            dropperState = DropperState.Away;
            dropper.gameObject.SetActive(false);
            indicatorDrops = -1;
            IndicatorDone = false;
            Landed = 0;
            pink = 0f;
            shownPh = float.NaN;
            swirl = 0f;
            falling.Clear();
            foreach (var (drop, ripple, _) in pool)
            {
                drop.gameObject.SetActive(false);
                ripple.gameObject.SetActive(false);
            }
            liquidMaterial.SetColor("_BaseColor", Clear);
            lens.Hide();
            for (int i = 0; i < spawned.Length; i++)
            {
                spawned[i] = -1f;
                protons[i].Body.gameObject.SetActive(false);
                chlorides[i].Body.gameObject.SetActive(false);
            }
            foreach (var h in secondHydrogen)
                h.gameObject.SetActive(false);
            foreach (var ion in hydroxide)
            {
                ion.Home = ion.Start;
                MagnifiedView.Place(ion, ion.Home);
            }
            Layout();
        }

        // ---- Animation ------------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            pourer.Animate(dt, FlaskBase + new Vector3(-0.0055f, 0.084f, -0.004f), l => FlaskBase.y + FillHeight * l);
            AnimateDropper(dt);
            AnimateDrops(dt);
            float ph = CurrentPh();
            float targetPink = IndicatorDone && !float.IsNaN(ph) ? TitrationCurve.PinkAt(ph) : 0f;
            pink = Mathf.MoveTowards(pink, targetPink, dt * 1.2f);
            liquidMaterial.SetColor("_BaseColor", Color.Lerp(Clear, Pink, pink));
            UpdateMeter(dt, ph);
            swirl = Mathf.MoveTowards(swirl, 0f, dt * 0.7f);
            float wobble = 5f * swirl;
            holder.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 9f) * wobble, 0f, Mathf.Cos(Time.time * 9f) * wobble);
            if (lens.gameObject.activeSelf)
                AnimateLens();
            Layout();
        }

        private void LateUpdate()
        {
            // The cable droops from the probe's top to the back of the meter.
            var a = holder.TransformPoint(ProbeTop - FlaskBase);
            var b = transform.TransformPoint(MeterCentre + new Vector3(-0.012f, 0.012f, 0.008f));
            var sag = (a + b) * 0.5f + transform.up * 0.03f;
            for (int i = 0; i < cable.positionCount; i++)
            {
                float t = i / (cable.positionCount - 1f);
                cable.SetPosition(i, Vector3.Lerp(Vector3.Lerp(a, sag, t), Vector3.Lerp(sag, b, t), t));
            }
        }

        private float CurrentPh() => pourer.Level <= 0f ? float.NaN : TitrationCurve.PhAfter(Landed);

        private void UpdateMeter(float dt, float ph)
        {
            if (float.IsNaN(ph) || pourer.Level < 1f)
            {
                meter.text = "pH --.-";
                meter.color = new Color(0.45f, 1f, 0.66f);
                shownPh = float.NaN;
                return;
            }
            // The reading slides to its new value, as a real probe settles.
            shownPh = float.IsNaN(shownPh) ? ph : Mathf.MoveTowards(shownPh, ph, dt * 6f);
            meter.text = $"pH {shownPh:0.0}";
            meter.color = shownPh > 7.5f ? new Color(0.78f, 0.62f, 1f) : shownPh < 6.5f ? new Color(1f, 0.62f, 0.35f) : new Color(0.45f, 1f, 0.66f);
        }

        private void Arrive()
        {
            dropper.gameObject.SetActive(true);
            dropperState = DropperState.Arriving;
            dropperTimer = 0f;
        }

        private void AnimateDropper(float dt)
        {
            if (dropperState == DropperState.Away) return;
            if (dropperState == DropperState.Arriving || dropperState == DropperState.Leaving)
            {
                dropperTimer = Mathf.Min(1f, dropperTimer + dt / 0.5f);
                if (dropperTimer >= 1f)
                {
                    dropperState = dropperState == DropperState.Arriving ? DropperState.Ready : DropperState.Away;
                    if (dropperState == DropperState.Away) dropper.gameObject.SetActive(false);
                }
            }
            float t = Mathf.SmoothStep(0f, 1f, dropperTimer);
            float away = dropperState == DropperState.Arriving ? 1f - t : dropperState == DropperState.Leaving ? t : 0f;
            dropper.localPosition = DropperTip + DropperAway * away;
            dropper.localRotation = Quaternion.Euler(0f, 0f, 30f * away);
            squeeze = Mathf.MoveTowards(squeeze, 0f, dt * 6f);
            bulb.localScale = new Vector3(0.011f * (1f - 0.25f * squeeze), 0.017f * (1f + 0.12f * squeeze), 0.011f * (1f - 0.25f * squeeze));

            // The indicator dropper drips twice, then leaves.
            if (indicatorDrops >= 0 && dropperState == DropperState.Ready)
            {
                indicatorTimer += dt;
                if (indicatorDrops < 2 && indicatorTimer > 0.35f + 0.45f * indicatorDrops)
                {
                    indicatorDrops++;
                    Release(false);
                }
                if (indicatorDrops >= 2 && indicatorTimer > 1.5f)
                {
                    indicatorDrops = -1;
                    dropperState = DropperState.Leaving;
                    dropperTimer = 0f;
                }
            }
        }

        private void Release(bool acid)
        {
            squeeze = 1f;
            for (int slot = 0; slot < pool.Count; slot++)
            {
                bool busy = false;
                foreach (var f in falling)
                    if (f.Slot == slot) busy = true;
                if (busy) continue;
                falling.Add(new FallingDrop { Slot = slot, Acid = acid });
                pool[slot].drop.gameObject.SetActive(true);
                return;
            }
            // Every slot is busy (very fast dripping): count the drop at once.
            Land(acid);
        }

        private void AnimateDrops(float dt)
        {
            float surface = FlaskBase.y + FillHeight * Fill();
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i];
                var (drop, ripple, rippleMaterial) = pool[f.Slot];
                if (f.RippleAge < 0f)
                {
                    f.Age += dt;
                    float t = Mathf.Clamp01(f.Age / 0.32f);
                    drop.localPosition = new Vector3(DropperTip.x, Mathf.Lerp(DropperTip.y, surface, t * t), DropperTip.z);
                    if (t >= 1f)
                    {
                        drop.gameObject.SetActive(false);
                        f.RippleAge = 0f;
                        ripple.gameObject.SetActive(true);
                        Land(f.Acid);
                    }
                    continue;
                }
                f.RippleAge += dt;
                float r = Mathf.Clamp01(f.RippleAge / 0.6f);
                ripple.localPosition = new Vector3(FlaskBase.x, surface + 0.0005f, FlaskBase.z);
                ripple.localScale = new Vector3(0.003f + 0.016f * r, 1f, 0.003f + 0.016f * r);
                rippleMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.7f * (1f - r)));
                if (r >= 1f)
                {
                    ripple.gameObject.SetActive(false);
                    falling.RemoveAt(i);
                }
            }
        }

        private void Land(bool acid)
        {
            swirl = 1f;
            if (!acid)
            {
                if (indicatorDrops >= 2 || indicatorDrops < 0) IndicatorDone = true;
                return;
            }
            Landed++;
            int pairs = Landed <= TitrationCurve.EndpointDrops ? Landed / 3 : 4 + (Landed - TitrationCurve.EndpointDrops + 1) / 2;
            for (int k = 0; k < Mathf.Min(pairs, spawned.Length); k++)
                if (spawned[k] < 0f)
                    Spawn(k);
        }

        // A drop's worth of acid arrives in the lens: H+ and Cl- enter from the top.
        private void Spawn(int k)
        {
            spawned[k] = Time.time;
            var entry = new Vector2(-0.012f + 0.006f * k, 0.03f);
            var proton = protons[k];
            proton.Fixed = true;
            proton.Body.gameObject.SetActive(true);
            MagnifiedView.Place(proton, entry);
            var chloride = chlorides[k];
            chloride.Fixed = true;
            chloride.Home = ChlorideHomes[k];
            chloride.Body.gameObject.SetActive(true);
            MagnifiedView.Place(chloride, entry + new Vector2(0.007f, 0f));
        }

        // H+ seeks an OH- and the two become one water molecule; past the endpoint, spare H+ stay free.
        private void AnimateLens()
        {
            lens.DriftAll();
            for (int k = 0; k < spawned.Length; k++)
            {
                if (spawned[k] < 0f) continue;
                float age = Time.time - spawned[k];
                var chloride = chlorides[k];
                if (chloride.Fixed)
                {
                    float c = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 1f));
                    MagnifiedView.Place(chloride, Vector2.Lerp(new Vector2(-0.005f + 0.006f * k, 0.03f), chloride.Home, c));
                    if (c >= 1f) chloride.Fixed = false;
                }
                var proton = protons[k];
                if (!proton.Fixed || !proton.Body.gameObject.activeSelf) continue;
                var entry = new Vector2(-0.012f + 0.006f * k, 0.03f);
                float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 1.2f));
                if (k < hydroxide.Count)
                {
                    // Into the empty H slot of the OH- ion: now it is H2O.
                    var ion = hydroxide[k];
                    var slot = MagnifiedView.PositionOf(ion) + new Vector2(-0.42f, 0.3f) * ion.Size;
                    MagnifiedView.Place(proton, Vector2.Lerp(entry, slot, s));
                    if (s >= 1f)
                    {
                        proton.Body.gameObject.SetActive(false);
                        secondHydrogen[k].gameObject.SetActive(true);
                    }
                }
                else
                {
                    proton.Home = FreeProtonHomes[k - hydroxide.Count];
                    MagnifiedView.Place(proton, Vector2.Lerp(entry, proton.Home, s));
                    if (s >= 1f) proton.Fixed = false;
                }
            }
        }

        // The level rises a little with every drop added.
        private float Fill() => pourer.Level * (1f + 0.012f * Mathf.Min(Landed, 20));

        private void Layout()
        {
            float fill = Fill();
            liquid.localScale = new Vector3(1f, Mathf.Max(0.0001f, fill), 1f);
            liquid.gameObject.SetActive(fill > 0f);
        }
    }
}

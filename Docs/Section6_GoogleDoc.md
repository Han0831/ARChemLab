# **6.0 Experiment 02 – Electrolysis of Water（2H₂O → 2H₂ + O₂）**

This experiment reverses Experiment 01: instead of combining hydrogen and oxygen to make water, the learner splits water into hydrogen and oxygen using electricity. It introduces a new vessel (the electrolysis cell), a new supply mode (pouring a liquid instead of building from atoms), and a new condition tool (the power supply instead of the spark generator).

## **6.1 Electrolysis Cell & Pour**

**The electrolysis cell:**

When the learner chooses Experiment 02, the bench's `SetVessel()` method hides the bell jar and shows the electrolysis cell. The cell (`ElectrolysisCell.cs`) is a glass trough with two inverted test tubes standing in it, one over each electrode — the negative electrode on the left, the positive on the right. Like every other object in the app, it is built entirely from procedural meshes:

- **Trough:** a lathe profile (radius 5.5 cm, height 5 cm) filled with water up to 4.2 cm.
- **Collecting tubes:** two inverted test tubes (radius 2 cm, bottom 1.2 cm, top 10 cm) with a rounded dome at the closed end, generated from a quarter-circle profile (`TubeProfile()`).
- **Electrodes:** two straight metal rods that rise from the base under each tube once a condition tool is connected.

*[Screenshot: ElectrolysisCell.cs, lines 16–22]*

public const float TroughRadius = 0.055f;
public const float TroughHeight = 0.05f;
public const float WaterDepth = 0.042f;
public const float TubeRadius = 0.02f;
public static readonly Vector3 NegativeTube = new Vector3(-0.026f, 0f, 0.01f);
public static readonly Vector3 PositiveTube = new Vector3(0.026f, 0f, 0.01f);

Each tube has a floating label showing "−" or "+" respectively. After gas is collected, the labels update to show the gas name (e.g. "− H₂", "+ O₂").

*[Figure 6.1a – Electrolysis cell on the bench: trough, two inverted tubes, electrode labels]*

**Pouring water:**

Unlike Experiment 01 (where the learner builds H₂ and O₂ from individual atoms), Experiment 02 uses `ReactantSupply.PourLiquid`. The learner selects water from the Substances shelf and taps "Pour water." A procedural beaker swings in from the left side of the trough, tilts 105°, and a stream of water flows in over 2.2 seconds:

*[Screenshot: ElectrolysisCell.cs, lines 33–41 — AnimatePour method]*

private void AnimatePour(float dt)
{
    pour = Mathf.Min(pour + dt / PourSeconds, 1f);
    float tilt = pour < 0.2f ? pour / 0.2f : pour > 0.85f ? (1f - pour) / 0.15f : 1f;
    var pivot = new Vector3(-0.05f, TroughHeight + 0.045f, -0.032f);
    beaker.localPosition = pivot + new Vector3(-0.03f, 0f, 0f) * (1f - tilt);
    beaker.localRotation = Quaternion.Euler(0f, 0f, -105f * tilt);
    level = Mathf.Clamp01((pour - 0.2f) / 0.62f);
}

The water level in the trough rises as the beaker tips. Inside the two test tubes, the water also rises to match (through `Layout()`). The pour animation has three phases: the beaker swings in (0–20%), the water flows (20–85%), and the beaker swings back out (85–100%).

Once the trough is full, two small H₂O molecule models appear floating inside the trough to represent the water — at half scale (`MoleculeScale = 0.5f`) so they fit in the visible area. The app then enters the same "observe first" pause as Experiment 01: nothing happens for 3.5 seconds, then the feedback says the reaction needs electricity.

**Connecting the power supply:**

The learner opens the Conditions tray, drags the power supply card over the bench, and drops it near the reaction zone. The tool snaps into the dock (within `SnapDistance = 7 cm`), and the electrodes rise from the base of each tube. The electrode rise animation is the same mechanism as Experiment 01's spark generator: `bench.ConnectTool(true)` triggers it.

*[Screenshot: LabConditions.cs, lines 151–157 — Dock method]*

private void Dock(ConditionToolObject tool)
{
    tool.Dock();
    ActiveTool = tool;
    bench.ConnectTool(true);
    bench.ShowConditionTag(tool.Condition.arrowLabel, tool.Condition.note);
    ...
}

If the learner connects the wrong tool (the spark generator instead of the power supply), the same scaffolded feedback from Experiment 01 applies: first try gives a nudge, second try names the correct tool.

*[Figure 6.1b – Power supply docked beside the cell, electrodes visible under the tubes]*


## **6.2 Gas Collection & 2:1 Ratio**

**Bubble animation:**

When the learner presses the power supply button, `StartElectrolysis()` begins the gas collection. Bubbles rise from both electrodes — 24 small spheres cycling between the electrode tips and the water surface inside each tube. The distribution is deliberate: two bubbles rise at the negative electrode for every one at the positive:

*[Screenshot: ElectrolysisCell.cs, lines 65–69 — bubble distribution loop]*

for (int i = 0; i < 24; i++)
{
    int tube = i % 3 == 2 ? 1 : 0; // two at negative for every one at positive
    bubbles.Add((b, tube, 0.025f + (i * 0.37f % 1f) * 0.02f));
}

This 2:1 distribution mirrors the real chemistry: electrolysis produces twice as much hydrogen (at the negative electrode) as oxygen (at the positive electrode), because water is H₂O — two hydrogen atoms for every one oxygen.

**Gas displacing water:**

As bubbles reach the top of each tube, the gas pocket grows and the water level inside the tube drops. The gas volume in each tube is tracked separately (`gas[0]` for negative, `gas[1]` for positive) and animated smoothly toward its target:

*[Screenshot: ElectrolysisCell.cs, lines 79–85 — StartElectrolysis method]*

public void StartElectrolysis(float negativeShare, float positiveShare, float seconds)
{
    gasTarget[0] = MaxGas * negativeShare;
    gasTarget[1] = MaxGas * positiveShare;
    gasSpeed = Mathf.Max(gasTarget[0], gasTarget[1]) / seconds;
    bubbling = true;
}

The targets are passed in from `ReactionSequence` as fractions of the tube: 0.9 at the negative (90% full of hydrogen) and 0.45 at the positive (45% full of oxygen). This makes the 2:1 ratio clearly visible — the hydrogen tube is about twice as full as the oxygen tube.

**Product molecules and labels:**

As the gas collects, the reaction animation (shared with Experiment 01's `ReactionSequence`) breaks the two H₂O molecules apart and rearranges the atoms into 2 × H₂ and 1 × O₂. The product molecules appear inside the gas pockets at the top of each tube using `GasPocket()`:

*[Screenshot: ElectrolysisCell.cs, lines 95–96 — GasPocket method]*

public static Vector3 GasPocket(bool negative, float depth) =>
    (negative ? NegativeTube : PositiveTube) + Vector3.up * (TubeTop - 0.014f - depth);

Once the gas is fully collected (`GasCollected` returns true), the tube labels update from "−" / "+" to "− H₂" / "+ O₂", and the observation "Gas collects in both tubes — twice as much at the negative electrode" appears.

*[Figure 6.2 – Gas collection complete: left tube nearly full (H₂), right tube half full (O₂), labels showing "− H₂" and "+ O₂"]*


## **6.3 Design Insight**

This experiment was our first test of whether the data-driven architecture from Phase 3 actually works as promised. We did not write any new reaction logic for electrolysis — the same `ReactionSequence` coroutine that handles Experiment 01's combustion also handles Experiment 02's electrolysis, because it reads everything from the `ExperimentDefinition` data:

- Experiment 01 has `vessel = BellJar`, `supply = BuildFromAtoms`, and reactants 2H₂ + O₂. The sequence uses the bell jar path: spark, flash, pop.
- Experiment 02 has `vessel = ElectrolysisCell`, `supply = PourLiquid`, and reactants 2H₂O. The sequence uses the cell path: current, bubbles, gas collection.

The branching point is a single `bool cell = Experiment.vessel == VesselKind.ElectrolysisCell` in `ReactionSequence`. Everything else — breaking bonds, scattering atoms, finding new partners, building product molecules — is the same code, operating on different data.

What makes this educationally interesting is that the shared code embodies a real chemistry insight: **electrolysis and combustion are the same reaction running in opposite directions.** Combustion takes 2H₂ + O₂ and produces 2H₂O; electrolysis takes 2H₂O and produces 2H₂ + O₂. In both cases, the app shows bonds breaking and the same atoms finding new partners. A student who runs both experiments back to back sees this symmetry directly — the same six atoms (4 H, 2 O) rearrange both ways — which is a deeper insight than either experiment provides alone.

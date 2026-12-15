# 7. Experiment 03 – Iron Displaces Copper (Fe + CuSO₄ → FeSO₄ + Cu)

This experiment introduces two new ideas: a reaction that needs no condition (it starts the moment the iron touches the solution), and the law of conservation of mass — the total mass does not change even though one metal replaces another. It uses a new vessel, the electronic balance with a beaker (`VesselKind.Balance`), and a new interaction: drag the iron nail off the pan and drop it into the solution.

## 7.1 Balance, Nail & Pour

**The electronic balance:**

When the learner chooses Experiment 03, the bench shows the mass balance (`MassBalance.cs`) instead of a bell jar or electrolysis cell. The balance is an electronic scale with a pale body (11 × 2.2 × 9 cm), a steel pan on top, a glass beaker sitting on the pan, and a digital display on the front face. All of this is procedural:

*[Screenshot: MassBalance.cs, lines 16–24]*

```csharp
public const float BeakerMass = 61.25f, SolutionMass = 40.00f, NailMass = 3.62f;
public const int TimeLapse = 60;
private const float BodyWidth = 0.11f, BodyDepth = 0.09f, BodyHeight = 0.022f;
private const float PanTop = BodyHeight + 0.003f;
private const float BeakerRadius = 0.022f, BeakerHeight = 0.05f, SolutionDepth = 0.03f;
private static readonly Vector3 BeakerCentre = new Vector3(-0.014f, PanTop, 0.008f);
private static readonly Vector3 NailRestTip = new Vector3(0.031f, PanTop + 0.0024f, -0.022f);
private static readonly Vector3 NailInTip = BeakerCentre + new Vector3(0.007f, 0.002f, 0.002f);
```

The display sits flush with the body's front face, below the pan. Its green-on-black text mimics a real lab balance, showing the reading in grams with two decimal places. The display even flickers briefly when a new weight is added, simulating the settling behaviour of a real electronic balance:

*[Screenshot: MassBalance.cs, lines 416–428 — UpdateDisplay method]*

```csharp
private void UpdateDisplay(float dt)
{
    float target = Reading;
    if (Mathf.Abs(target - shownReading) > 0.004f)
        settle = 0.45f;
    shownReading = target;
    settle = Mathf.Max(0f, settle - dt);
    float shown = settle > 0f ? target + Random.Range(-0.03f, 0.03f) * (settle / 0.45f) : target;
    display.text = $"{shown:0.00} g";
    recordFlash = Mathf.MoveTowards(recordFlash, 0f, dt * 1.8f);
    float blink = recordFlash > 0f ? Mathf.Abs(Mathf.Sin(recordFlash * Mathf.PI * 3f)) : 0f;
    display.color = Color.Lerp(new Color(0.45f, 1f, 0.66f), Color.white, blink);
}
```

The reading is computed from the components on the pan — beaker, solution, and nail — each with a realistic gram value that adds up to 104.87 g:

*[Screenshot: MassBalance.cs, line 84]*

```csharp
public float Reading => BeakerMass + SolutionMass * Level + (NailWeighed ? NailMass : 0f);
```

When the learner lifts the nail off the pan to drop it in, `NailWeighed` returns false and the display drops by 3.62 g. This teaches that the balance weighs only what is on the pan — a practical lab skill.

**The workflow:**

The learner follows a guided sequence: (1) place the iron nail on the pan, (2) pour the copper sulfate solution into the beaker, (3) record the mass before the reaction, (4) drag the nail into the solution.

*[Screenshot: LabAtoms.cs, lines 71–78 — Balance state properties]*

```csharp
public bool UsesBalance => Experiment != null && Experiment.vessel == VesselKind.Balance;
public bool PieceOnPan { get; private set; }
public bool SolutionIn { get; private set; }
public bool MassRecorded { get; private set; }
public float MassBefore { get; private set; }
public float MassAfter { get; private set; }
public bool CanRecordMass => UsesBalance && Phase == LabPhase.Building && PieceOnPan && SolutionIn && !MassRecorded && bench.Balance.NailOnPan;
public bool CanDropPiece => UsesBalance && Phase == LabPhase.Building && MassRecorded && !AllInJar;
```

Each step is gated by the previous one: the learner cannot record the mass until both the nail and the solution are on the pan, and cannot drop the nail in until the mass is recorded. This enforces the proper experimental method: always measure *before* the reaction so you have a reading to compare with.

**Pouring the copper sulfate solution:**

The solution pours from a tilting beaker into the beaker on the balance, using the same `Pourer` class as Experiment 02's water pour. The solution is bright blue (`Color(0.05f, 0.38f, 1f, 0.7f)`) — the colour of copper(II) sulfate — and fills to a depth of 3 cm. When the solution is in, the feedback explains the colour:

> "The solution is blue because of the copper ions in it, Cu²⁺."

**Placing the nail:**

The nail is built as a lathe profile — a pointed tip, a straight shank (1.8 mm radius), and a wider head — with a box collider for touch detection. When placed, it drops onto the pan with a landing animation beside the beaker:

*[Screenshot: MassBalance.cs, lines 148–165 — BuildNail method]*

```csharp
private void BuildNail(Material metal, Mesh sphere)
{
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
```

The nail's colour is `Steel` — a neutral grey (`Color(0.6f, 0.63f, 0.66f)`). Twenty-two copper grains are pre-built on the coated section, hidden until the reaction starts. This avoids instantiating objects mid-animation and keeps the framerate smooth.

*[Figure 7.1a – Balance with beaker and nail on the pan, display reading 104.87 g]*

**Dragging the nail into the solution:**

Recording the mass is a single tap. After that, the learner picks up the nail by touching it, drags it over the beaker, and releases. The drag interaction (`UpdateNailDrag` in `LabAtoms.cs`) uses a raycast to detect the nail's collider, lifts the nail upright above the bench, and tracks the finger:

*[Screenshot: LabAtoms.cs, lines 646–694 — UpdateNailDrag method]*

```csharp
private void UpdateNailDrag()
{
    ...
    if (draggingNail)
    {
        if (!touch.press.isPressed)
        {
            draggingNail = false;
            if (balance.NailOverBeaker)
                Message?.Invoke(DropPiece());
            else
            {
                balance.ReturnNail();
                Message?.Invoke("Drop the nail right over the beaker.");
            }
            return;
        }
        if (TryHitBench(ray, out var local))
            balance.HoldNail(bench.transform.TransformPoint(local));
        return;
    }
```

If the nail is released away from the beaker, it returns to the pan with a smooth animation and the feedback says "Drop the nail right over the beaker." If it is released over the beaker, `DropPiece()` starts the reaction — no condition tool is needed.

*[Figure 7.1b – The learner dragging the nail toward the beaker, nail upright under the finger]*

---

## 7.2 Displacement Time-Lapse

**No condition needed:**

Experiment 03's `ExperimentDefinition` has `requiredCondition = null`, so `NeedsNoCondition` returns true. The reaction starts the instant the nail enters the solution — there is no Conditions tray, no waiting for a tool, and no "observe first" pause. The feedback explains why: "No condition is needed: iron reacts with copper sulfate at room temperature."

**The BalanceReaction coroutine:**

The displacement runs as a 10-second time-lapse at ×60 speed (each second represents one minute of real time). The coroutine in `LabAtoms.cs` orchestrates what the learner sees:

*[Screenshot: LabAtoms.cs, lines 697–736 — BalanceReaction coroutine]*

```csharp
private IEnumerator BalanceReaction()
{
    Phase = LabPhase.Reacting;
    AllInJar = true;
    draggingNail = false;
    var balance = bench.Balance;
    balance.DropNail();
    ...
    balance.StartReaction(seconds);
    yield return new WaitForSecondsRealtime(3f);
    Observe(ObservationMoment.ProductsForm);
    Message?.Invoke("A red-brown layer builds up on the nail: copper. Iron atoms leave the surface and copper takes their place.");
    yield return new WaitForSecondsRealtime(3.5f);
    Observe(ObservationMoment.ColourChange);
    Message?.Invoke("The blue fades to pale green: Cu²⁺ ions leave the solution as copper, and Fe²⁺ ions take their place.");
    ...
    MassAfter = balance.Reading;
    Observe(ObservationMoment.MassChecked);
    Message?.Invoke($"The balance still reads {MassAfter:0.00} g: the total mass did not change.");
    ...
    Phase = LabPhase.Done;
    Reacted?.Invoke();
}
```

Three observations appear at timed intervals:
1. **3 seconds in** – "A red-brown layer builds up on the nail: copper."
2. **6.5 seconds in** – "The blue fades to pale green: Cu²⁺ ions leave the solution."
3. **At the end** – "The balance still reads 104.87 g: the total mass did not change."

**Colour animations:**

`AnimateReaction()` in `MassBalance.cs` drives two parallel colour transitions. The nail's coating fades from steel grey to copper-brown, and 22 small copper grains appear progressively on its surface. The solution colour shifts through three stages — Blue → Teal → Pale Green — matching the real chemistry as Cu²⁺ ions (blue) are replaced by Fe²⁺ ions (pale green):

*[Screenshot: MassBalance.cs, lines 341–355 — AnimateReaction method]*

```csharp
private void AnimateReaction(float dt)
{
    float p = reaction;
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
```

The copper coating finishes in the first 55% of the animation, while the solution colour keeps fading until 90% — this staggering matches reality, where you see copper on the nail before the solution noticeably changes.

A "TIME-LAPSE ×60" clock hovers above the beaker, counting minutes and seconds:

```csharp
clock.text = $"<size=70%><color=#9AB0BA>TIME-LAPSE ×{TimeLapse}</color></size>\n<size=130%>{whole:00}:{secondsPart:00}</size>";
```

**The magnified particle view:**

Beside the beaker, a magnified circle (`MagnifiedView`) shows what happens at the nail's surface at the particle level. It is a dark disc with a mint-green ring, labelled "AT THE NAIL'S SURFACE," with a leader line pointing at the nail in the solution.

The view shows two kinds of particles:
- **Surface atoms:** 9 iron atoms (grey spheres) arranged in two rows at the nail's surface (left side of the disc).
- **Solution ions:** 4 Cu²⁺ ions (blue spheres) and 4 SO₄²⁻ ions (yellow spheres) drifting in the solution (right side).

*[Screenshot: MassBalance.cs, lines 63–66 — SwapSpots array]*

```csharp
private static readonly int[] SwapSpots = { 1, 3, 0, 4 };
private const float SwapStart = 0.08f, SwapStep = 0.21f, SwapLength = 0.16f;
```

During the reaction, four iron atoms leave the surface one by one (turning from grey to pale green as they become Fe²⁺ ions) and four Cu²⁺ ions take their places (turning from blue to copper-brown as they gain electrons):

*[Screenshot: MassBalance.cs, lines 366–404 — AnimateParticles method]*

```csharp
private void AnimateParticles(float p)
{
    lens.DriftAll();
    for (int k = 0; k < SwapSpots.Length; k++)
    {
        float t = Mathf.Clamp01((p - (SwapStart + SwapStep * k)) / SwapLength);
        ...
        // Fe -> Fe2+: leaves the surface for the solution, shrinking a little as it loses two electrons.
        if (iron.Fixed)
        {
            iron.Body.localPosition = Vector3.Lerp(spot, new Vector3(away.x, away.y, -0.003f), s);
            iron.Colour = Color.Lerp(Steel, IonGreen, s);
            iron.Size = Mathf.Lerp(0.0084f, 0.0072f, s);
            ...
        }
        // Cu2+ -> Cu: drifts onto the empty spot, gains two electrons and stays as a copper atom.
        if (!ion.Fixed)
        {
            ion.Body.localPosition = Vector3.Lerp(ion.Body.localPosition, spot, s);
            ion.Colour = Color.Lerp(IonBlue, CopperColour, s);
            ion.Size = Mathf.Lerp(0.0072f, 0.0084f, s);
            ...
        }
    }
}
```

Each swap is staggered by 0.21 of the total animation, so the learner sees one swap at a time. The size change is deliberate: ions are smaller (0.0072) than neutral atoms (0.0084), encoding the idea that an ion has lost or gained electrons. The sulfate ions drift in place throughout — they are spectator ions that do not participate in the reaction.

The legend at the bottom of the lens reads: "● Cu²⁺  ● Cu  ● Fe  ● Fe²⁺  ● SO₄²⁻", with each symbol in its matching colour.

**The punchline — mass is conserved:**

After the animation completes, the balance reading is checked again. It is still 104.87 g. The learner sees the same number, even though the nail is now coated in copper and the solution has changed colour. This is the core teaching point: **in a chemical reaction, atoms rearrange but nothing is created or destroyed, so the total mass stays the same.** The observation panel records this explicitly.

*[Figure 7.2 – Time-lapse in progress: copper-coated nail in green solution, magnified view showing Fe leaving and Cu arriving, balance reading unchanged]*

---

## 7.3 Design Insight

This experiment was our first vessel that uses **no condition at all.** In Experiments 01 and 02, the learner must connect a tool (spark generator or power supply) and press its button. In Experiment 03, the reaction starts the moment the nail enters the solution — `NeedsNoCondition` returns true because the `ExperimentDefinition` has no `requiredCondition`.

This forced us to build a different interaction flow. Where earlier experiments use the "observe first → connect condition → operate" sequence, Experiment 03 replaces it with "place → pour → record → drag and drop." The data-driven architecture handled this naturally: the same `LabAtoms` class checks `UsesBalance` and runs the balance workflow instead of the bell-jar workflow, without touching the `ReactionSequence` coroutine at all.

The magnified particle view was the most educationally ambitious feature we built. A textbook can show a diagram of iron atoms leaving and copper ions arriving, but it is static — the student cannot see the exchange happen in time. Our animated lens shows each swap in sequence: an iron atom shrinks and drifts away as Fe²⁺, and a Cu²⁺ ion drifts in and grows into a copper atom. The colour and size changes are not decoration — they encode real chemistry (ion vs. atom, electron transfer), and the student absorbs them without needing to read a separate explanation.

The balance reading is the other key teaching tool. We deliberately show the display all through the reaction, never hide it, and never change the number. The student sees the nail turn brown, the solution turn green, and yet the mass stays at 104.87 g. This is conservation of mass made concrete: the same atoms are still there, they have just swapped partners. It is a much more convincing demonstration than a textbook statement that "mass is conserved in chemical reactions," because the student watches it not change while everything else visibly transforms.

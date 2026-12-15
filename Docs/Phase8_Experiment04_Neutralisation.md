# 8. Experiment 04 – Acid-Base Neutralisation (HCl + NaOH → NaCl + H₂O)

This is the app's most complex experiment. It introduces three new interaction mechanics — adding an indicator, filling a dropper, and titrating drop by drop — and uses a new vessel, the conical flask with a pH meter (`VesselKind.Flask`). Unlike the previous experiments, the learner controls the reaction's progress directly: each tap adds one drop of acid, and they must stop at exactly the right moment.

## 8.1 Flask, Indicator & Dropper

**The conical flask:**

When the learner chooses Experiment 04, the bench shows the titration set (`TitrationSet.cs`): a conical (Erlenmeyer) flask sitting on a white tile, with a pH probe standing in it and a pH meter beside it. All procedural:

*[Screenshot: TitrationSet.cs, lines 15–22]*

```csharp
private const float FillHeight = 0.02f;
private static readonly Vector3 FlaskBase = new Vector3(-0.012f, 0.002f, 0.006f);
private static readonly Vector3 DropperTip = FlaskBase + new Vector3(0f, 0.082f, 0f);
private static readonly Vector3 DropperAway = new Vector3(-0.06f, 0.05f, 0f);
private static readonly Vector3 MeterCentre = new Vector3(0.052f, 0.013f, -0.012f);
private static readonly Vector3 ProbeBottom = FlaskBase + new Vector3(0.005f, 0.007f, 0f);
private static readonly Vector3 ProbeTop = FlaskBase + new Vector3(0.0065f, 0.094f, 0f);
```

The flask is a lathe profile that narrows from a wide base (radius 2.9 cm) to a narrow neck (radius 0.95 cm), matching the shape of a real Erlenmeyer flask. The white tile underneath is a standard chemistry practice — it makes colour changes easier to see.

The pH meter is a dark box (5 × 2.6 × 3 cm) with a green-on-black display showing "pH --.-" before the solution is poured. A thin cable droops from the probe to the meter using a 12-point `LineRenderer` that simulates gravity:

*[Screenshot: TitrationSet.cs, lines 296–305 — LateUpdate cable droop]*

```csharp
private void LateUpdate()
{
    var a = holder.TransformPoint(ProbeTop - FlaskBase);
    var b = transform.TransformPoint(MeterCentre + new Vector3(-0.012f, 0.012f, 0.008f));
    var sag = (a + b) * 0.5f + transform.up * 0.03f;
    for (int i = 0; i < cable.positionCount; i++)
    {
        float t = i / (cable.positionCount - 1f);
        cable.SetPosition(i, Vector3.Lerp(Vector3.Lerp(a, sag, t), Vector3.Lerp(sag, b, t), t));
    }
}
```

**Pouring the base:**

The learner selects sodium hydroxide solution from the Substances shelf and taps "Pour." The solution pours from a tilting beaker into the flask. When full, the feedback introduces the challenge:

> "The sodium hydroxide solution looks just like water: you cannot see that it is a base. The pH meter can (pH 13), and an indicator can show it by colour."

This sets up the purpose of the indicator: the solution is invisible, so the learner needs a tool to detect when the base is used up.

**Adding the indicator (phenolphthalein):**

The learner selects phenolphthalein from the Substances shelf and taps "Add indicator." A dropper with a black bulb swings in from the left, releases two drops, and swings back out:

*[Screenshot: LabAtoms.cs, lines 751–777 — AddIndicator and IndicatorColour]*

```csharp
private string AddIndicator()
{
    var name = Experiment.indicator.moleculeName.ToLowerInvariant();
    if (!UsesFlask || Phase != LabPhase.Building)
        return $"The {name} is not used here.";
    if (!BaseIn)
        return $"Pour the {Experiment.supplyName} into the flask first.";
    if (IndicatorIn)
        return $"The {name} is already in: two drops are enough.";
    IndicatorIn = true;
    bench.Titration.AddIndicator();
    StartCoroutine(IndicatorColour(name));
    return $"Two drops of {name}...";
}
```

The indicator is gated: the learner cannot add it before pouring the base. This enforces the proper sequence — you need something in the flask before you can test its pH with an indicator.

The two drops fall from the dropper tip, hit the solution surface with a ripple animation, and the solution turns pink (`Color(1f, 0.18f, 0.6f, 0.74f)`). The feedback explains:

> "Pink! Phenolphthalein turns pink in a base and stays colourless in an acid or a neutral solution. pH 13.0: strongly basic."

The indicator dropper is built differently from the acid dropper — it has a black bulb instead of a red one, and uses a pale liquid colour instead of blue. After the two drops, it automatically swings back out:

*[Screenshot: TitrationSet.cs, lines 349–366 — indicator dropper auto-drip]*

```csharp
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
```

**Filling the acid dropper:**

The learner selects hydrochloric acid and taps "Fill the dropper." The gating is strict: base must be in, indicator must be in, and the indicator dropper must have finished and left:

*[Screenshot: LabAtoms.cs, lines 779–795 — FillDropper]*

```csharp
private string FillDropper()
{
    var acid = Experiment.dropwise.moleculeName.ToLowerInvariant();
    if (!UsesFlask || Phase != LabPhase.Building)
        return $"The {acid} is not used here.";
    if (!BaseIn)
        return $"Pour the {Experiment.supplyName} into the flask first.";
    if (!IndicatorIn)
        return $"Add the {Experiment.indicator.moleculeName.ToLowerInvariant()} first, so the colour can tell you when to stop.";
    if (DropperFilled)
        return $"The dropper already holds {acid}.";
    if (!bench.Titration.IndicatorFinished)
        return "Wait for the indicator to finish dropping in.";
    DropperFilled = true;
    bench.Titration.ShowDropper();
    return $"The dropper holds {acid}. Tap Add a drop, or hold it for a steady drip. Watch the colour.";
}
```

The acid dropper has a red rubber bulb and swings in from the left to hover above the flask mouth. It stays in place — unlike the indicator dropper — because the learner will use it repeatedly.

*[Figure 8.1a – Flask on white tile: pink solution, pH probe in it, pH meter reading 13.0, acid dropper hovering above]*

---

## 8.2 Titration & pH

**Drop-by-drop interaction:**

Each tap on "Add a drop" (or a tap directly on the dropper's bulb) adds one drop of acid. The bulb squeezes visibly — it compresses 25% horizontally and stretches 12% vertically — and a drop falls from the tip:

*[Screenshot: TitrationSet.cs, lines 368–383 — Release method]*

```csharp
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
    Land(acid);
}
```

The drop falls as a small sphere from the dropper tip to the liquid surface over 0.32 seconds, following a quadratic curve (`t * t`) for a natural acceleration. When it hits the surface, it disappears and a ripple ring expands outward over 0.6 seconds. The flask swirls after each drop — a gentle wobble (5° oscillation) that decays over about 1.4 seconds — just as a chemist swirls the flask to mix each drop.

Holding the bulb for more than 0.4 seconds starts a steady drip, one drop every 0.28 seconds. This lets the learner add drops quickly at the start and slow down near the endpoint.

**The titration curve:**

The pH is calculated by `TitrationCurve.cs`, a pure-math class with no dependencies:

*[Screenshot: TitrationCurve.cs, lines 7–26]*

```csharp
public static class TitrationCurve
{
    public const int EndpointDrops = 12;
    public const int MaxOvershoot = 3;
    public const int DropperDrops = EndpointDrops + MaxOvershoot;

    public static float PhAfter(int drops)
    {
        if (drops < EndpointDrops)
            return 7f + 6f * Mathf.Pow((EndpointDrops - drops) / (float)EndpointDrops, 0.35f);
        if (drops == EndpointDrops)
            return 7f;
        return 7f - 5f * Mathf.Pow(Mathf.Min(drops - EndpointDrops, 6) / 6f, 0.35f);
    }

    public static float PinkAt(float ph) => Mathf.Clamp01((ph - 8.2f) / 3.3f);
}
```

The curve models a real strong-acid–strong-base titration: the pH starts high (13), drops slowly at first, then plunges steeply near pH 7 (the endpoint), and continues falling into acidic territory if the learner overshoots. The endpoint is at exactly 12 drops. The dropper holds only 15 drops (12 + 3 overshoot), so the learner cannot add acid indefinitely.

The pink colour fades as pH drops. `PinkAt()` maps pH to a 0–1 pink intensity: fully pink above pH 11.5, fully colourless below 8.2. This matches real phenolphthalein's colour-change range.

**What the learner sees at each stage:**

The feedback for each drop tells a progressive story:

*[Screenshot: LabAtoms.cs, lines 798–842 — AddDropNow method]*

```csharp
if (Drops == TitrationCurve.EndpointDrops)
{
    Observe(ObservationMoment.Endpoint);
    text = "Colourless! pH 7.0: neutral. The acid has just used up all the base. Stop here and tap Finish.";
}
else if (DropperEmpty)
{
    text = $"The dropper is empty: {OvershootDrops} drops too many, pH {ph:0.0}. The colour could not warn you, " +
        "but the pH meter did. Tap Finish, then Try again...";
}
else if (Overshot)
    text = $"Too far: pH {ph:0.0}, now acidic. The indicator stays colourless in acid, so the colour cannot " +
        "warn you; the pH meter can. Near the end, add one drop at a time.";
else if (TitrationCurve.PinkAt(ph) < 0.92f)
{
    text = $"Drop {Drops}. pH {ph:0.0}. The pink is fading: most of the OH⁻ is used up. One drop at a time now.";
}
else if (Drops == 1)
    text = $"Drop 1. pH {ph:0.0}. H⁺ from the acid meets OH⁻ from the base, and they form water.";
else
    text = $"Drop {Drops}. pH {ph:0.0}: still basic, still pink.";
```

- **Drops 1–8:** "Still basic, still pink." The pH drops slowly.
- **Around drop 9:** "The pink is fading: most of the OH⁻ is used up. One drop at a time now."
- **Drop 12:** "Colourless! pH 7.0: neutral." This is the endpoint — the learner should tap Finish.
- **Drops 13–15 (overshoot):** "Too far: pH X.X, now acidic. The indicator stays colourless in acid, so the colour cannot warn you; the pH meter can."

This teaches a critical titration skill: the colour warns you as you approach the endpoint, but once you pass it, only the pH meter can tell you. Near the end, go slowly.

**The particle view:**

A magnified circle labelled "INSIDE THE FLASK" shows what happens at the particle level. It starts with four Na⁺ ions (purple) and four OH⁻ ions (red oxygen with a white hydrogen attached). As acid drops land, H⁺ ions (white) and Cl⁻ ions (green) enter the lens from the top. Each H⁺ drifts toward an OH⁻ and combines with it to form water (a second hydrogen appears on the ion):

*[Screenshot: TitrationSet.cs, lines 450–488 — AnimateLens method]*

```csharp
private void AnimateLens()
{
    lens.DriftAll();
    for (int k = 0; k < spawned.Length; k++)
    {
        ...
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
            // Past the endpoint, spare H+ stay free in the solution.
            proton.Home = FreeProtonHomes[k - hydroxide.Count];
            MagnifiedView.Place(proton, Vector2.Lerp(entry, proton.Home, s));
            if (s >= 1f) proton.Fixed = false;
        }
    }
}
```

When all four OH⁻ have been converted to water, any further H⁺ ions stay free in the solution — they drift rather than attach. This shows why overshooting makes the solution acidic: the extra H⁺ has no partner to neutralise it. Meanwhile, the Na⁺ and Cl⁻ ions drift gently throughout — they are spectator ions, the dissolved salt (NaCl) that remains after neutralisation.

**Finishing the titration:**

The learner taps "Finish." If the solution is still pink (some base remains), the button is refused: "Not yet: the solution is still pink, so some base is left." Once the pink is gone (pH ≤ 8.2), the finish is allowed:

*[Screenshot: LabAtoms.cs, lines 893–904 — FinishSequence coroutine]*

```csharp
private IEnumerator FinishSequence()
{
    Phase = LabPhase.Reacting;
    AllInJar = true;
    Message?.Invoke((Overshot
        ? $"Overshot by {OvershootDrops} drops: the extra acid leaves the solution acidic. "
        : "Exactly neutral. ") +
        "H⁺ + OH⁻ → H₂O, while Na⁺ and Cl⁻ stay dissolved as salt water.");
    yield return new WaitForSecondsRealtime(3.5f);
    Phase = LabPhase.Done;
    Reacted?.Invoke();
}
```

The final message tells the learner the chemical summary: H⁺ meets OH⁻ to form water, while Na⁺ and Cl⁻ stay dissolved. If they overshot, it says by how many drops.

*[Figure 8.2 – Titration endpoint: colourless flask, pH 7.0 on the meter, magnified view showing all OH⁻ converted to H₂O, Na⁺ and Cl⁻ drifting]*

---

## 8.3 Design Insight

This experiment was the most technically challenging of the four, because it is the only one where **the learner drives the reaction's progress directly.** In Experiments 01–03, the learner sets up the reactants and applies a condition, and the reaction runs by itself. In Experiment 04, every drop is a decision: add more acid, or stop?

The design challenge was to give the learner enough information to make that decision without giving away the answer. We solved it with two overlapping signals:

1. **The colour** fades gradually from pink to colourless. It tells the learner "you are getting close" (the pink fades around drop 9), but not "you are there" — because phenolphthalein is colourless in both neutral and acidic solutions, the colour disappears and stays gone whether the learner stops at pH 7 or at pH 3.

2. **The pH meter** gives an exact number. It tells the learner exactly where they are, but requires them to know that 7.0 is neutral — a fact the colour signal teaches without numbers. The two signals together are more powerful than either alone.

The hold-to-drip interaction was a deliberate pedagogical choice. We could have added all the acid at once (a "pour" button), but that would skip the experience of approaching the endpoint. By making the learner add drops one at a time, they feel the pH changing — slowly at first, then sharply. This matches the shape of a real titration curve (nearly flat → steep cliff → flat again), and the learner discovers that shape through their own pace rather than reading it from a graph.

We also deliberately let the learner overshoot. The dropper holds three extra drops past the endpoint. If they add too many, the feedback says "Too far" and the pH meter confirms it, but the solution stays colourless — the indicator cannot help them any more. This teaches one of the most important practical lessons in titration: **the endpoint is a one-shot decision, and once you pass it, you cannot tell from the colour alone.** The "Try again" button lets them redo the experiment and stop at exactly 12 drops, which most students do on the second try.

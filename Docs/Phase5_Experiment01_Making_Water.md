# 5. Experiment 01 – Making Water (2H₂ + O₂ → 2H₂O)

This is the app's first and most complete experiment. It walks the learner through the full sequence: add atoms to the BUILD zone, bond matching atoms into molecules, place the molecules in the bell jar, apply the ignition condition, and watch the reaction produce water. Every interaction mechanic in this experiment — drag-to-bond, jar loading, condition tools, reaction animation — is reused by the later experiments, so we describe them in full here.

## 5.1 Adding Atoms & Drag-to-Bond

**Adding atoms to the bench:**

Each atom is a small lit sphere with a floating chemical symbol and a contact shadow, all generated procedurally (`Atom.cs`). When the user taps "+ Add hydrogen atom," the atom appears in the BUILD zone with a bounce animation — an ease-out bounce curve over 0.45 seconds that makes it feel like it dropped onto the table:

```csharp
private static float EaseOutBounce(float t)
{
    const float n = 7.5625f, d = 2.75f;
    if (t < 1f / d) return n * t * t;
    if (t < 2f / d) return n * (t -= 1.5f / d) * t + 0.75f;
    if (t < 2.5f / d) return n * (t -= 2.25f / d) * t + 0.9375f;
    return n * (t -= 2.625f / d) * t + 0.984375f;
}
```

The atom's collider is set to 0.75 × the sphere's radius — slightly larger than the visual ball — so it is easy to grab with a finger on a phone screen. The symbol billboard-faces the camera at all times (`LateUpdate`), so the user can always read "H" or "O" regardless of the viewing angle.

New atoms are placed using a spiral search (`TryFindFreeSpot` in `LabAtoms.cs`): starting at the BUILD zone centre and expanding outward in concentric rings (starting radius 4.2 cm, step 2.1 cm), each candidate is checked against all existing pieces. This keeps the bench tidy without the user having to place atoms manually. The system also enforces the balanced equation: once 4 hydrogen atoms are added for 2H₂ + O₂, tapping "Add" again shows "4 H atoms is enough: 2H₂ + O₂ needs exactly 4."

*[Figure 5.1a – BUILD zone with four H atoms and two O atoms, each showing its symbol and shadow]*

**Drag-to-bond interaction:**

The user drags one atom toward another by touch. While dragging, the atom lifts 1.2 cm and scales up 15%, giving a "picked up" feel. When released near another free atom (within `BondReach = 2.2 cm`), the system checks whether the pair matches a reactant:

```csharp
Atom partner = null, mismatch = null;
float best = float.MaxValue, bestMismatch = float.MaxValue;
foreach (var other in atoms)
{
    if (other == atom || other.Molecule != null) continue;
    float distance = Flat(other.RestPosition - atom.RestPosition).magnitude;
    if (distance >= atom.Radius + other.Radius + BondReach) continue;
    bool fits = ChemistryRules.MatchPair(Experiment, atom.Element, other.Element) != null;
    if (fits && distance < best) { best = distance; partner = other; }
    if (!fits && distance < bestMismatch) { bestMismatch = distance; mismatch = other; }
}
```

The search prefers the nearest *valid* partner, so a crowded bench never blames the learner for a neighbour they did not aim at.

**Successful bond:** If H is dropped near another H, `Molecule.Create()` builds a ball-and-stick model — the two atoms slide into their bond positions (`MoleculeDefinition.positions[]`), cylindrical bond sticks grow between them over 0.35 seconds, and a formula label ("H₂") appears above. Gas molecules also get a soft glow halo.

**Wrong pair:** If H is dropped near O, the atoms bounce apart (3 cm gap) and the feedback explains:

> "H + O is not a reactant here. This experiment starts from 2H₂ + O₂: pair matching atoms first."

This teaches the student that in this reaction, identical atoms bond first (H + H, O + O) — the concept of diatomic molecules.

*[Figure 5.1b – An H₂ molecule after bonding: ball-and-stick model with formula label and gas glow]*

---

## 5.2 Bell Jar & Reaction Animation

**Loading molecules into the jar:**

Once a molecule is built, the user drags it over the REACTION zone. If it is over the bell jar, it flies in along a parabolic arc (0.75 seconds, clearing the dome by 14 cm), and the jar's progress counter updates. Single atoms dropped on the jar are rejected with a teaching message:

> "Single atoms do not go in. Bond two H atoms into H₂ first."

Molecules fill the jar so the learner sees each one clearly: low left, middle right, high centre (where the dome is widest). The jar guide label ("Drop H₂ / O₂ here ▼") bobs above the jar while built molecules still wait on the bench, and the jar rim pulses gently.

```csharp
public void EnterJar(Vector3 slot, float height, float yawDegrees)
{
    InJar = true;
    flightStart = transform.localPosition;
    RestPosition = slot;
    hover = height;
    flight = 0f;
    shadow.gameObject.SetActive(false);
}
```

**The "observe first" pause:**

Once all reactants are in the jar (2 × H₂ + 1 × O₂), the app does not immediately let the user ignite. Instead, it waits 3.5 seconds and shows:

> "2H₂ + O₂ are mixed in the jar, yet nothing happens: at room temperature they do not react. A reaction needs its condition. Here: ignite."

This deliberate pause teaches that mixing alone is not enough — the concept of activation energy. Only after this observation period does the button change to "Add the condition: ignite."

**Wrong condition feedback:**

The user must drag a condition tool (from the Conditions tray) next to the jar. If they connect the wrong tool — say, the power supply instead of the spark generator — they can still press the button. The tool operates, but the system shows "No reaction" and explains why:

```csharp
private IEnumerator WrongCondition()
{
    rejecting = true;
    var tool = conditions.ActiveTool;
    tool.Operate();
    yield return new WaitForSecondsRealtime(0.35f);
    LabAudio.Play(LabSound.Error);
    tool.Reject();
    bench.ShowNoReaction();
    // First miss: a nudge. Second: the exact answer.
    string next = WrongTries >= 2
        ? $" Open Conditions and drag the {required.toolName} next to the reaction vessel."
        : " Look above the arrow in the equation: which condition does this reaction need?";
    Message?.Invoke($"No reaction. {Experiment.WrongConditionNote(tool.Condition)}{next}");
}
```

The first wrong try gives a nudge ("Look above the arrow in the equation"); the second gives the direct answer ("drag the Spark Generator"). This scaffolding lets the student figure it out themselves first, but does not leave them stuck.

*[Figure 5.2a – Bell jar with 2 × H₂ and 1 × O₂ inside, jar guide hidden, button showing "Add the condition: ignite"]*

**Reaction animation (`ReactionSequence`):**

Once the correct condition tool is docked and operated:

1. **Ignition:** A spark jumps the electrode gap. A loud pop sound plays, the phone vibrates (haptic feedback), and a bright flash appears at the centre of the jar.

2. **Bonds break:** The reactant molecules shake, then burst apart. For one moment all six atoms (4 H, 2 O) are free, drifting inside the jar. The feedback says: "The bonds break. For a moment the atoms are free."

3. **Atoms rearrange:** The same atoms find new partners. Each product molecule (H₂O) is assembled from the nearest available atoms: `TakeNearest()` picks the closest hydrogen and oxygen to each product slot. The new bonds grow, and the formula labels change from H₂/O₂ to H₂O.

4. **Observations:** Water vapour condenses on the bell jar glass (fog effect, then droplets). The observation panel shows "Water droplets form on the glass" at the right moment.

```csharp
// Bonds break: the atoms burst apart and are free for a moment.
scatter = new GameObject("Free atoms").transform;
foreach (var molecule in jarMolecules)
    foreach (var atom in molecule.Atoms)
        atom.JoinMolecule(scatter, spread, 9f);

// The same atoms find new partners: build every product.
for (int type = 0; type < Experiment.products.Length; type++)
{
    var product = Experiment.products[type];
    for (int n = 0; n < product.count; n++)
    {
        var parts = new Atom[definition.atoms.Length];
        for (int k = 0; k < parts.Length; k++)
            parts[k] = TakeNearest(free, definition.atoms[k], target);
        var formed = Molecule.Create(definition, bench.transform, parts, slot, yaw, kit);
    }
}
```

The key teaching point is that **the same atoms appear before and after** — the reaction does not destroy or create atoms, it rearranges them. This is the law of conservation of mass made visible.

*[Figure 5.2b – Reaction animation mid-way: free atoms drifting inside the jar before forming H₂O]*

---

## 5.3 Challenge: "Add" Button Silent Failure

**Symptom:**
During testing, tapping "+ Add hydrogen atom" sometimes did nothing — no atom appeared, no error message. This happened specifically in the first second after the surface was locked, while the bench's grow animation was still playing.

**Analysis:**
We traced the issue to `LabAtoms.Add()`. The first check is:

```csharp
if (bench == null || !bench.IsReady || Experiment == null)
    return "Lock a tabletop first to place the lab.";
```

The bench's grow animation (0.55 seconds) sets `IsReady = true` only after the animation completes. But the UI panel (containing the Add button) becomes interactive as soon as the surface locks — before the animation finishes. So there was a ~0.5 second window where the button was visible and tappable, but the bench silently rejected every add request because the returned message ("Lock a tabletop first") was swallowed — the feedback line was not updating because the tab had not been selected yet.

**Solution:**
We made the button state track `bench.IsReady` explicitly. In `ElementSelectionUI.Update()`, the button dims to slate and shows "Lock a tabletop first to place the lab" until `IsReady` becomes true:

```csharp
if (!labReady)
    feedback.text = shownFor == null ? "Choose an experiment, then lock a tabletop."
        : "Lock a tabletop first to place the lab.";
```

The `labReady` flag is checked every frame and drives the button colour and label. Once the bench grow animation completes, the button lights up to the element's accent colour and shows "+ Add hydrogen atom." This eliminated the silent failure.

**Conclusion:**
In AR apps, there is always a delay between the user's action (locking a surface) and the scene being fully ready (animations, anchors, physics setup). The lesson is that every interactive element must track the actual readiness state of its 3D dependency, not just whether it exists. A button that looks active but silently fails is worse than one that is visibly disabled with a reason.

---

## 5.4 Design Insight

This experiment demonstrated that **physical interaction metaphors can reinforce chemical concepts**, even when the metaphor is not literally accurate.

In reality, atoms do not sit on a table waiting to be pushed together by hand. But the drag-to-bond interaction does something a textbook diagram cannot: it makes the student the agent of the reaction. When they drag H toward O and the atoms bounce apart, the feedback says "pair matching atoms first" — the student physically experiences that this combination does not work. When they then drag H toward H and the bond forms with a satisfying snap, they have learned through action that H₂ is a diatomic molecule.

We deliberately let the user try wrong combinations rather than preventing them. The wrong-pair bounce and the wrong-condition "No reaction" both follow the same principle of **productive failure**: attempting a wrong answer and understanding *why* it is wrong leads to deeper learning than never encountering the wrong answer at all. The bounce-apart animation makes the failure feel lightweight — a gentle "no, try this" rather than a punishing error — which keeps the student willing to experiment.

The same principle applies to the "observe first" pause: by making the student wait 3.5 seconds and see that nothing happens at room temperature, we give them the same experience a real chemist has in a lab — the mixture just sits there until you supply the activation energy. A textbook can state "this reaction requires ignition"; our app lets the student discover it by watching and waiting.

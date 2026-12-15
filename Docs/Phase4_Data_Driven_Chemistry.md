# 4. Phase 3 – Data-Driven Chemistry System

## 4.1 Design Decision: Choose Experiment First

Before we wrote any chemistry logic, we had to decide the app's overall flow. Two options seemed natural:

1. **Scan first, choose later.** The user locks a tabletop, sees the lab bench, then picks an experiment from a menu on the bench.
2. **Choose first, scan later.** The user picks an experiment from a full-screen list, then aims the phone at a table.

We chose option 2. The reason is that each experiment has different equipment: Experiment 01 (making water) uses a bell jar, Experiment 02 (electrolysis) uses an electrolysis cell with collecting tubes, Experiment 03 (iron + copper sulfate) uses an electronic balance, and Experiment 04 (neutralisation) uses a conical flask with a dropper. If we scanned first, the bench would need to show a default vessel and then swap it out when the user picks an experiment — an awkward jump. By choosing first, the bench spawns with the correct vessel already in place.

This is handled by `ExperimentFlow.cs`, which pauses the surface scanner on startup and only unpauses it when an experiment is chosen:

```csharp
private void Awake()
{
    chooser.SetActive(true);
    scanner.Paused = true;
}

public void Choose(ExperimentDefinition experiment)
{
    if (!experiment.playable)
    {
        chooserNote.text = $"Experiment {experiment.number}, {experiment.title}, is coming soon.";
        return;
    }
    Current = experiment;
    eyebrow.text = $"EXPERIMENT {experiment.number}   /   {experiment.title.ToUpperInvariant()}";
    equationView.Set(experiment);
    atoms.SetExperiment(experiment);
    chooser.SetActive(false);
    scanner.Paused = false;
}
```

The `playable` flag lets us show upcoming experiments in the list (greyed out with a "coming soon" note) without having to implement them yet. This was useful during development — we could see the full scope of the app while only the first experiment was functional.

*[Figure 4.1 – Experiment chooser screen showing four experiments, with Experiment 01 highlighted]*

---

## 4.2 ScriptableObject Structure

The core design principle of our chemistry system is: **a new experiment needs new data, not new code.** We achieved this by encoding all chemistry knowledge in Unity ScriptableObjects — asset files that designers can edit in the Inspector — and writing one set of rules that reads from them.

**The data hierarchy:**

We defined four ScriptableObject types, each representing one concept from chemistry:

| ScriptableObject | What it represents | Key fields |
|---|---|---|
| `ElementDefinition` | A chemical element (H, O, Fe, Cu…) | symbol, elementName, atomicNumber, atomicMass, accent colour, atomRadius |
| `MoleculeDefinition` | A substance (H₂, O₂, H₂O, CuSO₄…) | formula, moleculeName, state (solid/liquid/gas), atoms[], molarMass |
| `ConditionDefinition` | A reaction condition (ignite, electricity, heat…) | displayName, arrowLabel, toolName, actionPrompt |
| `ExperimentDefinition` | A complete experiment | reactants[], products[], requiredCondition, vessel, supply, observations[] |

The key idea is that **lower-level objects know nothing about experiments.** An `ElementDefinition` for hydrogen just says "H, atomic number 1, mass 1.008 u" — it does not know that hydrogen is used in the water experiment. The `ExperimentDefinition` is the only place where chemistry knowledge lives: it declares "this experiment needs 2H₂ + O₂, produces 2H₂O, requires ignition, uses a bell jar."

```csharp
[Serializable]
public struct MoleculeAmount
{
    public MoleculeDefinition molecule;
    public int count;
}

public sealed class ExperimentDefinition : ScriptableObject
{
    public MoleculeAmount[] reactants;
    public MoleculeAmount[] products;
    public ConditionDefinition requiredCondition;
    public VesselKind vessel;
    public ReactantSupply supply;
    // ...
}
```

We use a `MoleculeAmount` struct that pairs a molecule reference with a count (e.g. H₂ × 2, O₂ × 1). This directly mirrors how balanced equations are written: `2H₂ + O₂ → 2H₂O`. The coefficients in the balanced equation become the `count` fields. This means we can display the equation, count atoms, and check progress all from the same data.

*[Figure 4.2a – Unity Inspector showing ExperimentDefinition asset for Experiment 01: reactants, products, vessel, condition fields]*

**ChemistryRules — deriving answers from data:**

Rather than hard-coding experiment-specific logic ("if experiment is water, need 4 hydrogen atoms"), we wrote a single static class, `ChemistryRules`, that derives every answer from the experiment's data:

```csharp
public static int RequiredAtoms(ExperimentDefinition experiment, ElementDefinition element)
{
    int total = 0;
    foreach (var reactant in experiment.reactants)
        total += reactant.count * reactant.molecule.CountOf(element);
    return total;
}
```

For the water experiment, calling `RequiredAtoms(makingWater, hydrogen)` walks the reactant list: H₂ appears twice (count = 2), and each H₂ contains 2 hydrogen atoms, so 2 × 2 = 4. The same function works identically for all four experiments — no switch statements, no experiment IDs, just arithmetic on the data.

Not all experiments work the same way. Experiment 01 builds molecules from individual atoms. Experiment 03 pours a ready-made solution (copper sulfate) onto a solid piece (an iron nail). The `ReactantSupply` enum and the `solidPiece` field handle this in one expression:

```csharp
public static bool IsNeeded(ExperimentDefinition experiment, ElementDefinition element)
    => experiment != null && element != null && (experiment.solidPiece == element
        || (experiment.supply == ReactantSupply.BuildFromAtoms && RequiredAtoms(experiment, element) > 0));
```

When an experiment uses `PourLiquid` supply, individual element atoms are not needed (you do not build copper sulfate atom by atom). But if the experiment has a `solidPiece` (the iron nail), that element is still needed from the shelf. This single boolean expression handles all current and future experiment types without branching on experiment identity.

**Testing the chemistry logic:**

We wrote eight unit tests in `ChemistryRulesTests.cs` that verify the rules against two experiments: making water (Experiment 01) and iron displacement (Experiment 03). The test names read like chemistry statements:

| Test name | What it checks |
|-----------|---------------|
| `AtomsNeededComeFromTheBalancedEquation` | 2H₂ + O₂ needs 4 H and 2 O |
| `OnlyReactantPairsBond` | H+H → H₂ works; H+O → null (not a reactant here) |
| `AtomsAreConservedAcrossTheReaction` | Every element has the same count before and after |
| `ResultTableShowsEveryAtomConserved` | The displayed table says "equal" for every row |
| `LibraryHighlightsOnlyWhatThisExperimentStartsFrom` | H₂O is a product, not a starting material |
| `WeighingExperimentNeedsTheNailAndTheSolution` | Fe and CuSO₄ are both needed; O is not |
| `NeutralisationIsPinkUntilTheEndpointThenNeutralThenAcidic` | pH drops from 13 to 7 at the endpoint |
| `FormulaAndProgressReadLikeAnEquation` | Display string is "2H₂ + O₂" with coefficient 1 omitted |

For example, `AtomsAreConservedAcrossTheReaction` is the law of conservation of mass stated as a test. If this test ever fails, it means our data violates a fundamental chemistry law:

```csharp
[Test]
public void AtomsAreConservedAcrossTheReaction()
{
    foreach (var element in new[] { hydrogen, oxygen })
    {
        int before = ChemistryRules.RequiredAtoms(makingWater, element);
        int after = 0;
        foreach (var product in makingWater.products)
            after += product.count * product.molecule.CountOf(element);
        Assert.That(after, Is.EqualTo(before), element.symbol);
    }
}
```

All tests run in the Unity Editor without a device — they create temporary ScriptableObjects in memory and destroy them after each test.

*[Figure 4.2b – Unity Test Runner: 8 ChemistryRules tests passing]*

---

## 4.3 Experiment Chooser: The Reagent Shelf

Once the user picks an experiment and locks a tabletop, they see the lab bench — but they also need a way to select chemicals. We built this as a **reagent shelf** (`ElementSelectionUI.cs`): a scrollable tray of cards at the bottom of the screen, divided into two tabs — **Elements** (individual atoms like H, O, Fe) and **Substances** (molecules like H₂O, CuSO₄, NaOH).

**Chemical Library as the shelf order:**

All items come from a single `ChemicalLibrary` asset — the same fixed list for every experiment:

```csharp
public sealed class ChemicalLibrary : ScriptableObject
{
    public ElementDefinition[] elements;
    public MoleculeDefinition[] substances;
}
```

This mirrors how a real chemistry lab works: the bottles on the reagent shelf do not rearrange themselves depending on what experiment you are doing. You learn to find chemicals by their position, and over time you stop reading labels because you know where things are. We wanted the same spatial familiarity in the app.

**NEEDED tags and dimming:**

When an experiment is active, `ChemistryRules.IsNeeded()` decides which cards are relevant. Needed items appear at full brightness with a mint-green "NEEDED" tag; everything else dims to 38% opacity. The tab headers also update to show how many items are needed (e.g. "02 NEEDED" instead of "08 ITEMS"):

```csharp
private void RefreshNeeded()
{
    foreach (var card in cards)
    {
        bool needed = IsNeeded(card.Item);
        card.Group.alpha = needed || shownFor == null ? 1f : 0.38f;
        card.Needed.SetActive(needed);
    }
}
```

The dimmed cards are still tappable. If the user taps a dimmed card, the feedback area explains *why* it is not needed — and the explanation teaches chemistry:

```csharp
private string WhyNot(ScriptableObject item)
{
    if (item is ElementDefinition e)
    {
        if (shownFor.supply == ReactantSupply.PourLiquid && ChemistryRules.RequiredAtoms(shownFor, e) > 0)
            return $"This experiment starts from {shownFor.supplyName}: pour it in rather than building it atom by atom.";
        return $"{e.elementName} is not part of {reactants}, so it stays on the shelf.";
    }
    if (item is MoleculeDefinition m)
    {
        if (ChemistryRules.IsProduct(shownFor, m))
            return $"{m.moleculeName} is what this reaction makes, not what it starts from.";
        return $"{m.moleculeName} is not a reactant here.";
    }
}
```

For example, in Experiment 01 (making water), tapping the water card shows: "Water (H₂O) is what this reaction makes, not what it starts from. Build 2H₂ + O₂ first." This turns a UI dead-end into a teaching moment.

*[Figure 4.3a – Elements shelf with H and O tagged NEEDED, Na dimmed; detail panel showing hydrogen info]*

**Select → Details → Action flow:**

Tapping a card fills the detail panel (large symbol, element name, atomic number, description) and updates the main action button. The button text changes depending on context:

- **"+ Add hydrogen atom"** — when the bench is ready and this element is needed
- **"Not in this reaction"** — when the item is dimmed
- **"+ Pour copper sulfate"** — for a substance in a pour-type experiment
- **"+ Add 2 drops of phenolphthalein"** — for an indicator in a titration
- **"Add the condition: ignite"** — once all reactants are in the jar

This progressive button is the main interaction driver: the user always looks at one button to know what to do next. Early on it says "add atoms"; once all molecules are built and placed in the jar, it switches to "add the condition"; and once the condition tool is connected, it becomes "start the reaction." The state machine behind this lives in `ElementSelectionUI.Update()`, which checks the current lab phase and atom counts every frame and picks the appropriate `ButtonMode`.

*[Figure 4.3b – Action button showing "Add the condition: ignite" after all molecules are placed in the bell jar]*

---

## 4.4 Design Insight

This phase taught us something we did not expect: **the data model is a teaching tool, not just a code architecture.**

When we designed the ScriptableObject hierarchy, we were thinking about code maintainability — we wanted to avoid rewriting logic for each new experiment. But the structure we arrived at (elements → molecules → experiments) turned out to mirror how chemistry itself is organised: atoms combine into molecules, molecules participate in reactions, and reactions have conditions and observations. A student looking at our `ExperimentDefinition` asset in the Unity Inspector would see the same information they see in a textbook's reaction summary: the balanced equation, the vessel, the condition, and the observations.

This was not a coincidence — it happened because we forced ourselves to describe the chemistry purely as data, with no shortcuts. When we first wrote `ChemistryRules.RequiredAtoms()`, we could have hard-coded "4 hydrogen" for the water experiment. Instead, we made it walk the balanced equation (count × atoms per molecule), which is exactly how a student would count atoms by hand. The code implements the same reasoning the student is learning. If we had taken shortcuts, the code would still work, but the connection between the software and the subject would be lost.

The reagent shelf follows the same philosophy. Rather than showing only the needed chemicals and hiding the rest (which would make the UI simpler), we show the full shelf and explain *why* each dimmed item is not relevant. A student who taps water during the water-making experiment learns that H₂O is a *product*, not a *reactant* — a distinction that textbooks spend paragraphs explaining. The UI constraint ("why can't I use this?") becomes a teaching interaction.

# 9. UI Refinement

The AR lab runs on a phone screen where most of the view is the camera feed. Every UI element floats over that feed, so it must be legible on any background — a bright desk, a dark floor, a patterned tablecloth — without hiding the 3D chemistry. This section covers how the app's interface was designed, built, and refined across the team.

## 9.1 Design Process & Colour System

**From wireframes to high-fidelity screens:**

Our UI went through three stages. Joel designed the user flow as hand-drawn wireframe sketches, mapping out the screens a learner would move through: Home → Choose Reaction → the AR lab → Results. These wireframes established the structure — a scrollable card carousel for choosing experiments, a back button at the top-left corner, and the main action button at the bottom.

*[Figure 9.1a – Joel's wireframe sketches: the Choose Reaction screen with scrollable experiment cards and a "REACTION NAME" button]*

Ken Yee then translated these wireframes into high-fidelity UI mockups, defining the layout, typography, and colour palette. His design established the app's visual identity: warm cream backgrounds, butter-yellow highlights, and orange action buttons — a palette he described as "warm colour, quiet glass."

*[Figure 9.1b – Ken Yee's high-fidelity mockup: six screens (Home, Choose Reaction, Players, Solo Results, Multiplayer Results, Previous Scores) with the colour palette]*

The five-colour palette became the foundation of the entire app:

*[Screenshot: LabTheme.cs, lines 9–13]*

```csharp
public static readonly Color Cream = Hex("F6FFEA");
public static readonly Color Butter = Hex("FFDE96");
public static readonly Color Orange = Hex("FA855A");
public static readonly Color Red = Hex("C93638");
public static readonly Color Blue = Hex("62C4DA");
```

Each colour has a specific role:
- **Cream (#F6FFEA):** background for all pages and panels; with 94% opacity for the glass panels over the camera view.
- **Butter (#FFDE96):** selected cards, the highlighted tab, and the score pill.
- **Orange (#FA855A):** primary action buttons ("Play solo", "Start reaction", "+ Add hydrogen atom"), card outlines, and the conditions pulse.
- **Red (#C93638):** warnings and the wrong-condition flash.
- **Blue (#62C4DA):** correct/confirmed states, the "Finish" titration button, and observation tick marks.

The theme also defines text colours derived from these: `Ink (#3B2B22)` is a dark warm brown instead of black (easier on the eyes against cream), and `Muted (#8C7B6B)` for secondary text. These are used throughout the app as rich-text tags for inline coloured text in feedback messages.

**Building the screens in code:**

The screens (Home, Choose Reaction, Players, Results, Previous Scores) are built entirely at runtime in `AppScreens.cs` — no Unity prefabs, no scene layout. Every button, card, label, and input field is instantiated from code using a small set of building-block methods:

*[Screenshot: AppScreens.cs, lines 520–536 — Pill method (the rounded button builder)]*

```csharp
internal Button Pill(Transform parent, string name, string text, float x, float y, float width, float height, bool primary, bool fromBottom)
{
    var image = Box(parent, name, x, y, width, height, primary ? LabTheme.Orange : LabTheme.Card);
    if (fromBottom) Bottom(image.rectTransform, x, y, width, height);
    Round(image, height / 2f);
    if (!primary) Border(image);
    image.raycastTarget = true;
    var button = image.gameObject.AddComponent<Button>();
    ...
    var label = Text(image.transform, "Label", text, 0, 0, width, height, Mathf.Min(40f, height * 0.36f), primary ? Color.white : LabTheme.Ink, FontStyles.Bold);
    label.alignment = TextAlignmentOptions.Center;
    return button;
}
```

Primary buttons are orange with white text; secondary buttons are white with a thin warm-grey border. The `Round()` method adapts the shared 24-pixel rounded sprite to any corner radius by adjusting `pixelsPerUnitMultiplier`.

The layout uses a 1080-unit column centred on the screen, with elements positioned from the top (title, content) or bottom (action buttons). This keeps the main button within thumb reach on any phone size.

**The experiment carousel:**

The Choose Reaction screen uses a custom carousel (`Carousel` inner class in `AppScreens.cs`): swipeable cards, one per experiment, with the focused card large and butter-yellow and its neighbours peeking in at smaller scale. Each card shows the product molecule formula in a disc badge, the experiment title, and the balanced equation in a rounded pill:

*[Screenshot: AppScreens.cs, lines 711–726 — Carousel Layout method]*

```csharp
private void Layout(bool snap)
{
    float target = index - drag;
    position = snap ? target : Mathf.Lerp(position, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
    for (int i = 0; i < cards.Count; i++)
    {
        float offset = i - position;
        float near = Mathf.Clamp01(1f - Mathf.Abs(offset));
        float scale = Mathf.Lerp(0.62f, 1f, near);
        ...
        fill.color = Color.Lerp(LabTheme.Card, LabTheme.Butter, near);
        border.color = Color.Lerp(LabTheme.Line, LabTheme.Orange, near);
        group.alpha = Mathf.Abs(offset) > 1.6f ? 0f : Mathf.Lerp(0.7f, 1f, near);
    }
}
```

The focused card scales to 100% and turns butter; side cards scale to 62% and turn white. The movement uses an exponential-decay lerp (`1 - e^(-14·dt)`) for a smooth settle without overshooting.

## 9.2 Tray Tabs, Equation & Observations

**The tray tabs:**

During the experiment, the bottom tray holds three libraries — Elements, Substances, and Conditions — switched by tapping the tab labels. A "butter pill" highlight slides behind the active tab:

*[Figure 9.2a – Ken Yee's AR view mockup: the tray showing Elements (H, C, O cards) and Conditions (Heat, Electricity, Light cards)]*

*[Screenshot: TrayTabs.cs, lines 7–11]*

```csharp
public enum TrayTab { Elements, Substances, Conditions }

// The bottom tray holds three separate libraries, one visible at a time: Elements and Substances
// (what reacts) and Conditions (what makes it react). A green dot marks a library that holds
// something the current experiment needs.
```

A green dot appears on tabs whose library holds something the current experiment needs. When the reaction is waiting for a condition and no tool is connected, the Conditions tab pulses orange — a breathing animation that draws the learner's eye:

*[Screenshot: TrayTabs.cs, lines 98–109 — Conditions tab pulse]*

```csharp
private void Update()
{
    bool hint = atoms != null && atoms.NeedsCondition && (!atoms.ToolReady || atoms.WrongTries > 0);
    if (Current == TrayTab.Conditions || !hint)
    {
        if (Current != TrayTab.Conditions) conditionsTab.color = Inactive;
        return;
    }
    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
    conditionsTab.color = Color.Lerp(Inactive, LabTheme.OrangeText, pulse);
}
```

Each element card in the tray is built at runtime: a rounded outline, a white fill, the atomic number in the top-left corner, the symbol large in the centre, and the element name below. Cards that the current experiment needs stay at full opacity; others dim to 38%. The selected card's outline turns orange and its fill turns butter:

*[Screenshot: ElementSelectionUI.cs, lines 397–406 — HighlightSelected]*

```csharp
private void HighlightSelected()
{
    foreach (var card in cards)
    {
        bool on = card.Item == selected;
        card.Outline.color = on ? LabTheme.Orange : LabTheme.Line;
        if (card.Outline.transform.childCount > 0 && card.Outline.transform.GetChild(0).TryGetComponent<Image>(out var fill))
            fill.color = on ? LabTheme.Butter : LabTheme.Card;
    }
}
```

When a library has more than four items, the shelf becomes a horizontally scrollable row that shows "a little over four cards, so the next one peeks in and says there is more."

**The main action button:**

A single button at the bottom of the tray serves every phase of the experiment. Its label and colour change with the lab's state:

*[Screenshot: ElementSelectionUI.cs, lines 73 — ButtonMode enum]*

```csharp
private enum ButtonMode { Add, Observe, NeedCondition, Ignite, Reacting, RecordMass, DropIn, Titrate, DropperEmpty }
```

- **Add** (orange): "+ Add hydrogen atom" or "+ Pour copper sulfate solution"
- **Observe** (grey): "Watch the reaction vessel..." during the 3.5-second pause
- **NeedCondition** (grey): "Add the condition: ignite" — links to the Conditions tab
- **Ignite** (orange): "Switch on the power supply" — the connected tool's prompt
- **RecordMass** (orange): "Record mass" for the balance experiment
- **Titrate** (orange): "+ Add a drop (hold for more)" for neutralisation
- **DropperEmpty** (grey): "Dropper empty" when the acid runs out

For Experiment 04, a blue "Finish" button appears beside the main button once the endpoint is reached, sharing the row (the main button narrows to 60% width). This is built dynamically:

*[Screenshot: ElementSelectionUI.cs, lines 120–138 — UpdateFinishButton]*

```csharp
private void UpdateFinishButton()
{
    bool show = atoms != null && atoms.CanFinish;
    if (show == finishShown) return;
    finishShown = show;
    var main = addBackground.rectTransform;
    finishBackground.gameObject.SetActive(show);
    const float gap = 16f;
    float mainWidth = show ? mainSize.x * 0.6f - gap * 0.5f : mainSize.x;
    main.sizeDelta = new Vector2(mainWidth, mainSize.y);
    ...
}
```

**The equation view:**

The header bar shows the balanced equation in textbook format: reactants on the left, an arrow with the condition written above it, and products on the right. This is laid out dynamically by `EquationView.cs`, which measures each piece of text and positions the arrow and condition label to fit:

*[Screenshot: EquationView.cs, lines 73–103 — Apply method]*

```csharp
private void Apply()
{
    ...
    label.text = left;
    float leftWidth = label.GetPreferredValues(left).x;
    ...
    float arrowWidth = Mathf.Max(conditionWidth + size * 0.5f, size * 1.6f);
    ...
    conditionLabel.fontSize = size * 0.52f;
    conditionLabel.rectTransform.anchoredPosition = new Vector2(0f, axis + size * 0.12f + size * 0.6f);
    ...
    rightLabel.rectTransform.anchoredPosition = new Vector2(leftWidth + gap + arrowWidth + gap, 0f);
}
```

When the right condition tool is connected, the condition label turns from orange to teal (the "correct" colour). When the wrong tool is tried, the label flashes red three times (`FlashCondition()`), drawing the learner's eye to the condition they need.

**Observations and result card:**

During the reaction, an observations panel (`ObservationsUI.cs`) shows a checklist of expected observations. Each item starts as a hollow dot (○) in muted brown, and fills to a solid teal dot (●) the moment that observation actually happens:

*[Screenshot: ObservationsUI.cs, lines 59–72 — Build method]*

```csharp
private string Build()
{
    var experiment = atoms.Experiment;
    if (experiment == null) return "";
    var text = new System.Text.StringBuilder();
    for (int i = 0; i < experiment.observations.Length; i++)
    {
        bool done = i < seen.Length && seen[i];
        if (i > 0) text.Append("     ");
        text.Append(done ? "<color=#2B93AC>● " : "<color=#8C7B6B>○ ")
            .Append(experiment.observations[i].text).Append("</color>");
    }
    return text.ToString();
}
```

For example, Experiment 01's observations might read: "● Loud pop     ● Flash and heat     ○ Condensation" — meaning the first two have happened and the third has not yet.

After the reaction completes, the **result card** (`ReactionResultUI.cs`) covers the tray with a summary:

*[Screenshot: ReactionResultUI.cs, lines 37–55 — Show method]*

```csharp
private void Show()
{
    var experiment = atoms.Experiment;
    caption.text = $"EXPERIMENT {experiment.number}   /   REACTION COMPLETE";
    equationView.Set(experiment);
    conditionTag.text = none ? "NO CONDITION NEEDED" : "CONDITION:  " + experiment.condition.ToUpperInvariant();
    table.text = ChemistryRules.AtomTable(experiment);
    ...
    conclusion.text = atoms.ResultNote + (none
        ? "No condition needed: it runs at room temperature. The same atoms are there before and after, " +
          "only rearranged, so the total mass stays the same."
        : $"Without the condition ({condition}) nothing happens. The same atoms, in the same numbers, " +
          "are there before and after: they only change partners, so the equation is balanced.");
}
```

The result card shows: the balanced equation again (now with the condition marked as met), a before/after atom count table (proving conservation of atoms), the completed observations, and a conclusion paragraph. The key teaching message — "the same atoms, in the same numbers, are there before and after: they only change partners" — is the same for every experiment, reinforcing the core concept.

**The step guide:**

A step bar (`StepGuide.cs`) runs under the experiment header, showing "STEP 3 / 9  Drag one H atom onto another H atom." The step is computed from the lab's state every frame, so it always matches what the learner has actually done. When the step refers to a button or card, that element gets a glowing frame and a bouncing arrow. After 6 seconds of inactivity, a ghost fingertip taps the target as a hint:

*[Screenshot: StepGuide.cs, lines 7–12]*

```csharp
// "What do I do next?" for every experiment. A step bar under the experiment brief names the one action to
// take ("STEP 3 / 9  Drag one H atom onto another H atom"). When that action is on a button, card or tab,
// it gets a glowing frame and a bouncing arrow, and after a few seconds without a touch a ghost fingertip
// taps it.
```

---

## 9.3 Design Insight

The UI went through a deliberate team process: Joel's wireframe sketches established the flow (what screens exist and how the learner moves between them), Ken Yee's high-fidelity mockups established the visual language (colours, spacing, card shapes), and the code translated both into a fully procedural interface.

Building every screen in code rather than in Unity's scene editor was a deliberate architectural choice. It means the entire UI is defined by `LabTheme` constants and layout arithmetic — changing the orange from #FA855A to something else updates every button, outline, and highlight in the app, because they all reference `LabTheme.Orange`. This made it easy to iterate on Ken Yee's colour palette without touching dozens of prefab assets.

The most important design decision was the **single action button** that changes role with the experiment's phase. Early prototypes had separate buttons for "Add atom," "Pour," "Ignite," and so on, which cluttered the bottom of the screen and confused learners about which button to press next. The single button, combined with the step guide, reduces the interface to one question: "What do I do now?" The button answers it with its label ("+ Add hydrogen atom," "Record mass," "Add a drop"), and the step bar answers it with context ("STEP 5 / 9  Tap Record mass"). The learner never has to search for the right button — there is only one, and it always says what it does.

The colour system deserves mention too. Five colours seem limiting, but they cover every state the app needs: orange means "tap this," butter means "this is selected," blue means "correct" or "done," red means "wrong," and cream means "background." The learner never has to learn what a colour means — it is consistent throughout, so by the second experiment they already know that an orange button is the next action and a butter card is the one they picked.

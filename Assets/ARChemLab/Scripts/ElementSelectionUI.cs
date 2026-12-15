using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab
{
    // Separate Elements and Substances shelves share one details area and action button.
    // The chosen experiment never reorders it; it only lights up what it needs (with a NEEDED tag) and dims
    // the rest. Selecting a card fills the details area; the main button then adds that atom, pours that
    // substance, or explains why it is not part of this reaction. Later in the experiment the same button
    // becomes the condition prompt ("Switch on the power supply", ...).
    public sealed class ElementSelectionUI : MonoBehaviour
    {
        [SerializeField] private ChemicalLibrary library;
        [SerializeField] private RectTransform elementsGrid;
        [SerializeField] private RectTransform substancesGrid;
        [SerializeField] private Sprite rounded;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Image symbolDisc;
        [SerializeField] private TMP_Text symbol;
        [SerializeField] private TMP_Text elementName;
        [SerializeField] private TMP_Text facts;
        [SerializeField] private TMP_Text description;
        [SerializeField] private TMP_Text addLabel;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private Image addBackground;
        [SerializeField] private LabBench bench;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private TrayTabs tabs;

        // Design size of one card; four per row scales it up about 1.5x without changing its shape.
        private const int CardsPerRow = 4;
        private const float CardWidth = 150f, CardHeight = 112f, Gap = 16f;
        private static readonly Color Mint = LabTheme.Orange;
        private static readonly Color Slate = LabTheme.Off;
        private static readonly Color IgniteColor = LabTheme.Orange;

        private sealed class Card
        {
            public ScriptableObject Item;
            public Image Outline;
            public CanvasGroup Group;
            public GameObject Needed;
        }

        private readonly List<Card> cards = new List<Card>();
        private ScriptableObject selected;
        private HoldDetector hold;
        private float lastRepeat;
        // Finish shares the main button's row once a titration may end; the main button narrows to make room.
        private Image finishBackground;
        private Vector2 mainPosition, mainSize;
        public RectTransform FinishButton => finishBackground != null ? finishBackground.rectTransform : null;
        // Shelves with more cards than fit scroll sideways; a card asked for is slid into view.
        private readonly Dictionary<RectTransform, ScrollRect> scrollers = new Dictionary<RectTransform, ScrollRect>();
        private ScriptableObject revealed;
        private ScrollRect revealScroller;
        private float revealTarget = float.NaN;

        // For the step guide: what is selected, where the main button is, and where each card sits.
        public ScriptableObject Selected => selected;
        public RectTransform MainButton => addBackground.rectTransform;
        public RectTransform CardRect(ScriptableObject item)
        {
            foreach (var card in cards)
                if (card.Item == item) return card.Outline.rectTransform;
            return null;
        }
        private ExperimentDefinition shownFor;
        private bool labReady;
        private enum ButtonMode { Add, Observe, NeedCondition, Ignite, Reacting, RecordMass, DropIn, Titrate, DropperEmpty, TestGas }
        private ButtonMode mode;
        // At a shared table, a watcher's main button says who is operating; Ask sits beside it.
        private SharedLab shared;
        private bool showingAsk;
        private Image askBackground;
        private TMP_Text askLabel;
        private Image sideShown;
        private string lastAsk;

        private void Start()
        {
            if (atoms != null)
            {
                atoms.Message += ShowMessage;
                atoms.ExperimentChanged += OnExperimentStarted;
            }
            if (tabs != null)
                tabs.Changed += OnTabChanged;
            shared = FindFirstObjectByType<SharedLab>();
            BuildFinishButton();
            BuildAskButton();
            hold = addBackground.GetComponent<HoldDetector>() ?? addBackground.gameObject.AddComponent<HoldDetector>();
            BuildCards();
            OnExperimentStarted(atoms != null ? atoms.Experiment : null);
        }

        // A copy of the main button, with its own click: Finish (ends a titration).
        private void BuildFinishButton()
        {
            var main = addBackground.rectTransform;
            mainPosition = main.anchoredPosition;
            mainSize = main.sizeDelta;
            var copy = Instantiate(addBackground.gameObject, main.parent);
            copy.name = "Finish button";
            copy.transform.SetSiblingIndex(main.GetSiblingIndex() + 1);
            finishBackground = copy.GetComponent<Image>();
            finishBackground.color = LabTheme.Blue;
            var button = copy.GetComponent<Button>();
            if (button != null)
            {
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(Finish);
            }
            var label = copy.GetComponentInChildren<TMP_Text>();
            label.text = "Finish";
            label.color = Color.white;
            copy.SetActive(false);
        }

        private void Finish()
        {
            if (atoms != null)
                feedback.text = atoms.FinishTitration();
        }

        private void BuildAskButton()
        {
            var copy = Instantiate(finishBackground.gameObject, addBackground.rectTransform.parent);
            copy.name = "Ask button";
            copy.transform.SetSiblingIndex(finishBackground.transform.GetSiblingIndex() + 1);
            askBackground = copy.GetComponent<Image>();
            var button = copy.GetComponent<Button>();
            if (button != null)
            {
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => shared?.AskForControl());
            }
            askLabel = copy.GetComponentInChildren<TMP_Text>();
            copy.SetActive(false);
        }

        // Finish, or Ask while watching, appears beside the main button; the main button keeps 60%.
        private void UpdateFinishButton()
        {
            Image show = showingAsk ? askBackground : atoms != null && atoms.CanFinish ? finishBackground : null;
            if (show == sideShown) return;
            if (sideShown != null) sideShown.gameObject.SetActive(false);
            sideShown = show;
            var main = addBackground.rectTransform;
            const float gap = 16f;
            float mainWidth = show != null ? mainSize.x * 0.6f - gap * 0.5f : mainSize.x;
            main.sizeDelta = new Vector2(mainWidth, mainSize.y);
            addLabel.rectTransform.sizeDelta = new Vector2(mainWidth, addLabel.rectTransform.sizeDelta.y);
            if (show == null) return;
            show.gameObject.SetActive(true);
            var side = show.rectTransform;
            side.anchoredPosition = mainPosition + new Vector2(mainWidth + gap, 0f);
            side.sizeDelta = new Vector2(mainSize.x - mainWidth - gap, mainSize.y);
            var label = show.GetComponentInChildren<TMP_Text>();
            label.rectTransform.sizeDelta = new Vector2(side.sizeDelta.x, label.rectTransform.sizeDelta.y);
        }

        private void OnDestroy()
        {
            if (atoms != null)
            {
                atoms.Message -= ShowMessage;
                atoms.ExperimentChanged -= OnExperimentStarted;
            }
            if (tabs != null)
                tabs.Changed -= OnTabChanged;
        }

        // Opening a library selects something in it: what this experiment needs there, else its first card.
        private void OnTabChanged(TrayTab tab)
        {
            revealed = null;
            if (tab == TrayTab.Conditions || cards.Count == 0 || InTab(selected, tab))
                return;
            ScriptableObject first = null;
            foreach (var card in cards)
            {
                if (!InTab(card.Item, tab)) continue;
                if (IsNeeded(card.Item)) { first = card.Item; break; }
                if (first == null) first = card.Item;
            }
            Select(first, false);
        }

        private static bool InTab(ScriptableObject item, TrayTab tab)
            => (tab == TrayTab.Elements && item is ElementDefinition) || (tab == TrayTab.Substances && item is MoleculeDefinition);

        private void OnExperimentStarted(ExperimentDefinition experiment)
        {
            revealed = null;
            RefreshNeeded();
            var first = FirstNeeded();
            if (tabs != null)
                tabs.Show(first is MoleculeDefinition ? TrayTab.Substances : TrayTab.Elements);
            Select(first, false);
        }

        private void ShowMessage(string text) => feedback.text = text;

        private void Update()
        {
            AnimateReveal();
            string ask = shared != null ? shared.AskPrompt : null;
            if (ask != null)
            {
                bool waiting = ask.StartsWith("Asked");
                showingAsk = true;
                UpdateFinishButton();
                addLabel.text = $"{shared.Operator} is operating";
                addLabel.color = LabTheme.Muted;
                addBackground.color = Slate;
                askLabel.text = ask;
                askLabel.color = waiting ? LabTheme.Muted : Color.white;
                askBackground.color = waiting ? Slate : LabTheme.Orange;
                // Only on a change, so messages that arrive meanwhile (a declined request) stay readable.
                if (waiting && ask != lastAsk) feedback.text = $"Waiting for {shared.Operator} to hand over.";
                else if (lastAsk == null) feedback.text = "";
                lastAsk = ask;
                return;
            }
            if (showingAsk)
            {
                // Back to acting: the usual button and hint come back on this frame.
                showingAsk = false;
                lastAsk = null;
                mode = (ButtonMode)(-1);
                labReady = !labReady; // counts as a change below, so the selected card's hint is shown again
                feedback.text = "";
            }
            UpdateFinishButton();
            // Holding the button while titrating: a steady drip, about four drops a second.
            if (mode == ButtonMode.Titrate && hold != null && hold.Held && Time.unscaledTime - hold.Since > 0.4f
                && Time.unscaledTime - lastRepeat > 0.28f)
            {
                lastRepeat = Time.unscaledTime;
                hold.Repeated = true;
                feedback.text = atoms.AddDrop();
            }
            var experiment = atoms != null ? atoms.Experiment : null;
            bool ready = bench != null && bench.IsReady;
            var next = atoms == null || atoms.Phase == LabPhase.Building
                ? (atoms != null && atoms.CanTitrate && atoms.DropperEmpty ? ButtonMode.DropperEmpty
                    : atoms != null && atoms.CanTitrate ? ButtonMode.Titrate
                    : atoms != null && atoms.CanRecordMass ? ButtonMode.RecordMass
                    : atoms != null && atoms.CanDropPiece ? ButtonMode.DropIn
                    : atoms == null || !atoms.AllInJar ? ButtonMode.Add
                    // Dish soap can still go in after the peroxide, while it is the selected card.
                    : atoms.CanAddSoap && selected != null && selected == experiment?.additive ? ButtonMode.Add
                    : atoms.ToolReady ? ButtonMode.Ignite
                    : atoms.NeedsCondition ? ButtonMode.NeedCondition : ButtonMode.Observe)
                : atoms.CanTestGas ? ButtonMode.TestGas : ButtonMode.Reacting;
            if (ready == labReady && next == mode)
                return;
            bool readyChanged = ready != labReady;
            labReady = ready;
            mode = next;
            if (mode == ButtonMode.Add)
            {
                if (readyChanged) Select(selected, false);
                else ApplyAddButton();
                return;
            }
            bool weigh = mode == ButtonMode.RecordMass || mode == ButtonMode.DropIn || mode == ButtonMode.Titrate || mode == ButtonMode.TestGas;
            if (weigh)
            {
                addLabel.text = mode == ButtonMode.RecordMass ? "Record mass"
                    : mode == ButtonMode.TestGas ? "Test the gas: glowing splint"
                    : mode == ButtonMode.Titrate ? "+   Add a drop   (hold for more)"
                    : $"Drop the {experiment.solidName} in";
                addLabel.color = Color.white;
                addBackground.color = Mint;
                return;
            }
            if (mode == ButtonMode.DropperEmpty)
            {
                addLabel.text = "Dropper empty";
                addLabel.color = LabTheme.Muted;
                addBackground.color = Slate;
                return;
            }
            bool ignite = mode == ButtonMode.Ignite || mode == ButtonMode.NeedCondition;
            string condition = experiment != null ? experiment.condition.ToLowerInvariant() : "ignite";
            // The button names whatever tool is connected, right or wrong: trying it is part of the lesson.
            var connected = atoms.ToolCondition;
            addLabel.text = mode == ButtonMode.Ignite ? (connected != null && !string.IsNullOrEmpty(connected.actionPrompt) ? connected.actionPrompt : "Start the reaction")
                : mode == ButtonMode.NeedCondition ? "Add the condition: " + condition
                : mode == ButtonMode.Observe ? "Watch the reaction vessel..." : "Reacting...";
            addLabel.color = ignite ? Color.white : LabTheme.Muted;
            addBackground.color = ignite ? IgniteColor : Slate;
        }

        // ---- Cards -------------------------------------------------------------------------------------

        private void BuildCards()
        {
            if (library == null) return;
            // A shelf with more than four cards becomes one sideways-scrolling row. Every shelf then shows a
            // little over four cards, so the next one peeks in and says "there is more".
            bool scrolling = library.elements.Length > CardsPerRow || library.substances.Length > CardsPerRow;
            float perRow = scrolling ? CardsPerRow + 0.3f : CardsPerRow;
            var elementsRow = Shelf(elementsGrid, library.elements.Length, perRow);
            var substancesRow = Shelf(substancesGrid, library.substances.Length, perRow);
            for (int i = 0; i < library.elements.Length; i++)
            {
                var e = library.elements[i];
                AddCard(elementsRow, elementsGrid, perRow, i, e, e.atomicNumber.ToString(), e.symbol, e.elementName, e.accent);
            }
            for (int i = 0; i < library.substances.Length; i++)
            {
                var s = library.substances[i];
                AddCard(substancesRow, substancesGrid, perRow, i, s, "", s.formula, s.moleculeName, s.accent);
            }
        }

        // The cards' parent: the grid itself, or a sideways-scrolling row inside it when they do not fit.
        private RectTransform Shelf(RectTransform grid, int count, float perRow)
        {
            if (count <= CardsPerRow)
                return grid;
            float scale = CardScale(grid, perRow);
            var row = new GameObject("Row", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(grid, false);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = Vector2.zero;
            row.sizeDelta = new Vector2(count * (CardWidth * scale + Gap) - Gap, grid.rect.height);
            if (grid.GetComponent<RectMask2D>() == null) grid.gameObject.AddComponent<RectMask2D>();
            var scroller = grid.GetComponent<ScrollRect>() ?? grid.gameObject.AddComponent<ScrollRect>();
            scroller.content = row;
            scroller.viewport = grid;
            scroller.horizontal = true;
            scroller.vertical = false;
            scroller.movementType = ScrollRect.MovementType.Elastic;
            scroller.scrollSensitivity = 0f;
            scrollers[row] = scroller;
            return row;
        }

        private static float CardScale(RectTransform grid, float perRow)
            => (grid.rect.width - (perRow - 1f) * Gap) / perRow / CardWidth;

        // Slides a card fully into view if its shelf scrolls (only once per item, so it never fights the finger).
        public void RevealCard(ScriptableObject item)
        {
            if (item == revealed) return;
            foreach (var card in cards)
            {
                if (card.Item != item) continue;
                var row = card.Outline.rectTransform.parent as RectTransform;
                if (row == null || !scrollers.TryGetValue(row, out var scroller)) return;
                revealed = item;
                var rect = card.Outline.rectTransform;
                float width = rect.sizeDelta.x * rect.localScale.x;
                float left = rect.anchoredPosition.x, right = left + width;
                float view = ((RectTransform)scroller.viewport).rect.width;
                float offset = -row.anchoredPosition.x;
                float target = offset;
                if (left < offset) target = left;
                else if (right > offset + view) target = right - view;
                target = Mathf.Clamp(target, 0f, Mathf.Max(0f, row.sizeDelta.x - view));
                if (Mathf.Abs(target - offset) < 1f) return;
                revealScroller = scroller;
                revealTarget = target;
                return;
            }
        }

        private void AnimateReveal()
        {
            if (revealScroller == null || float.IsNaN(revealTarget)) return;
            var row = revealScroller.content;
            float x = Mathf.Lerp(row.anchoredPosition.x, -revealTarget, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            row.anchoredPosition = new Vector2(x, row.anchoredPosition.y);
            revealScroller.velocity = Vector2.zero;
            if (Mathf.Abs(x + revealTarget) < 0.5f)
            {
                row.anchoredPosition = new Vector2(-revealTarget, row.anchoredPosition.y);
                revealTarget = float.NaN;
            }
        }

        private void AddCard(RectTransform parent, RectTransform grid, float perRow, int index, ScriptableObject item, string corner, string big, string name, Color accent)
        {
            // Each card is laid out at its design size and then scaled as a whole, so fewer, larger cards per
            // row keep the same proportions (text, margins and border all grow together; nothing stretches).
            float scale = CardScale(grid, perRow);
            bool oneRow = parent != grid;
            int column = oneRow ? index : index % CardsPerRow, line = oneRow ? 0 : index / CardsPerRow;
            float x = column * (CardWidth * scale + Gap), y = line * (CardHeight * scale + Gap);
            var outline = Rect<Image>("Card " + name, parent, x, y, CardWidth, CardHeight);
            outline.rectTransform.localScale = Vector3.one * scale;
            outline.sprite = rounded; outline.type = Image.Type.Sliced; outline.color = Slate;
            var fill = Rect<Image>("Fill", outline.transform, 3, 3, CardWidth - 6, CardHeight - 6);
            fill.sprite = rounded; fill.type = Image.Type.Sliced; fill.color = LabTheme.Card;
            Text(fill.transform, corner, 10, 6, 80, 24, 19, LabTheme.Muted, FontStyles.Bold);
            var formula = Text(fill.transform, big, 7, 30, CardWidth - 20, 46, 40, LabTheme.Ink, FontStyles.Bold);
            formula.alignment = TextAlignmentOptions.Center;
            formula.enableAutoSizing = true;
            formula.fontSizeMin = 16;
            formula.fontSizeMax = 40;
            var subtitle = Text(fill.transform, name, 7, 76, CardWidth - 20, 26, 20, LabTheme.Muted, FontStyles.Normal);
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 13;
            subtitle.fontSizeMax = 20;
            subtitle.overflowMode = TextOverflowModes.Ellipsis;
            var needed = Text(fill.transform, "NEEDED", 54, 6, 84, 24, 16, LabTheme.OrangeText, FontStyles.Bold);
            needed.alignment = TextAlignmentOptions.TopRight;
            var button = outline.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => Select(item, true));
            cards.Add(new Card { Item = item, Outline = outline, Group = outline.gameObject.AddComponent<CanvasGroup>(), Needed = needed.gameObject });
        }

        private void RefreshNeeded()
        {
            shownFor = atoms != null ? atoms.Experiment : null;
            int elements = 0, substances = 0, neededElements = 0, neededSubstances = 0;
            foreach (var card in cards)
            {
                bool needed = IsNeeded(card.Item);
                bool element = card.Item is ElementDefinition;
                if (element) elements++; else substances++;
                if (needed && element) neededElements++;
                if (needed && !element) neededSubstances++;
                card.Group.alpha = needed || shownFor == null ? 1f : 0.38f;
                card.Needed.SetActive(needed);
            }
            if (tabs != null)
                tabs.SetChemicalsCounts(
                    shownFor == null ? $"{elements:00}  ITEMS" : $"{neededElements:00}  NEEDED", neededElements > 0,
                    shownFor == null ? $"{substances:00}  ITEMS" : $"{neededSubstances:00}  NEEDED", neededSubstances > 0);
            HighlightSelected();
        }

        private bool IsNeeded(ScriptableObject item) => item switch
        {
            ElementDefinition e => ChemistryRules.IsNeeded(shownFor, e),
            MoleculeDefinition m => ChemistryRules.IsNeeded(shownFor, m),
            _ => false,
        };

        private ScriptableObject FirstNeeded()
        {
            foreach (var card in cards)
                if (IsNeeded(card.Item)) return card.Item;
            return cards.Count > 0 ? cards[0].Item : null;
        }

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

        // ---- Selection and details ---------------------------------------------------------------------

        private void Select(ScriptableObject item, bool byLearner)
        {
            if (item == null) return;
            selected = item;
            RevealCard(item);
            HighlightSelected();
            var accent = Accent(item);
            symbolDisc.color = Color.Lerp(LabTheme.Butter, accent, 0.25f);
            symbol.color = LabTheme.Ink;
            if (item is ElementDefinition e)
            {
                symbol.text = e.symbol;
                symbol.enableAutoSizing = false;
                symbol.fontSize = 62;
                elementName.text = e.elementName;
                facts.text = $"ATOMIC NO. {e.atomicNumber}    /    {e.atomicMass} u";
                description.text = e.description;
            }
            else if (item is MoleculeDefinition m)
            {
                symbol.text = m.formula;
                // Long formulas (C20H14O4) shrink to fit the disc.
                symbol.enableAutoSizing = true;
                symbol.fontSizeMin = 14;
                symbol.fontSizeMax = 40;
                elementName.text = m.moleculeName;
                // A mixture (dish soap) has no formula mass.
                facts.text = string.IsNullOrEmpty(m.molarMass) ? $"MIXTURE    /    {m.state.ToString().ToUpperInvariant()}"
                    : $"{m.formula}    /    {m.molarMass} u    /    {m.state.ToString().ToUpperInvariant()}";
                description.text = m.fact;
            }
            if (mode != ButtonMode.Add)
            {
                if (byLearner && !IsNeeded(item)) feedback.text = WhyNot(item);
                return;
            }
            ApplyAddButton();
            if (byLearner && !IsNeeded(item))
                feedback.text = WhyNot(item);
            else if (!labReady)
                feedback.text = shownFor == null ? "Choose an experiment, then lock a tabletop." : "Lock a tabletop first to place the lab.";
            else
                feedback.text = IsNeeded(item) ? HowToUse(item) : WhyNot(item);
        }

        private void ApplyAddButton()
        {
            bool needed = selected != null && IsNeeded(selected);
            if (selected is MoleculeDefinition m)
                addLabel.text = !needed ? "Not in this reaction"
                    : m == shownFor?.indicator ? "+   Add 2 drops of " + m.moleculeName.ToLowerInvariant()
                    : m == shownFor?.dropwise ? "+   Fill the dropper"
                    : m == shownFor?.additive ? "+   Add " + m.moleculeName.ToLowerInvariant()
                    : "+   Pour " + m.moleculeName.ToLowerInvariant();
            else if (selected is ElementDefinition e)
                addLabel.text = !needed ? "Not in this reaction"
                    : shownFor != null && shownFor.solidPiece == e ? "+   Add " + shownFor.solidName
                    : "+   Add " + e.elementName.ToLowerInvariant() + " atom";
            bool active = labReady && needed;
            addLabel.color = active ? Color.white : LabTheme.Muted;
            addBackground.color = active ? LabTheme.Orange : Slate;
        }

        private string HowToUse(ScriptableObject item) => item switch
        {
            ElementDefinition e when shownFor != null && shownFor.solidPiece == e
                => $"{e.elementName} selected. Tap Add to lay an {shownFor.solidName} on the balance pan.",
            ElementDefinition e => $"{e.elementName} selected. Tap Add to place an {e.symbol} atom in the BUILD zone.",
            MoleculeDefinition m when m == shownFor?.indicator
                => $"{m.moleculeName} selected: an indicator. Tap Add for two drops; its colour shows acid or base.",
            MoleculeDefinition m when m == shownFor?.additive
                => $"{m.moleculeName} selected. It does not react, but it changes what you will see. Tap Add.",
            MoleculeDefinition m when m == shownFor?.dropwise
                => $"{m.moleculeName} selected. Tap Fill the dropper, then add it drop by drop.",
            MoleculeDefinition m => $"{m.moleculeName} selected. Tap Pour to pour it into the reaction vessel.",
            _ => "",
        };

        // Why a dimmed item is not part of this experiment, said so it teaches something.
        private string WhyNot(ScriptableObject item)
        {
            if (shownFor == null) return "Choose an experiment to see which chemicals it needs.";
            string reactants = ChemistryRules.Formula(shownFor.reactants);
            if (item is ElementDefinition e)
            {
                if (shownFor.supply == ReactantSupply.PourLiquid && ChemistryRules.RequiredAtoms(shownFor, e) > 0)
                    return $"This experiment starts from {shownFor.supplyName}: pour it in rather than building it atom by atom.";
                return $"{e.elementName} is not part of {reactants}, so it stays on the shelf.";
            }
            if (item is MoleculeDefinition m)
            {
                if (ChemistryRules.IsProduct(shownFor, m))
                    return $"{m.moleculeName} ({m.formula}) is what this reaction makes, not what it starts from. Build {reactants} first.";
                return $"{m.moleculeName} ({m.formula}) is not a reactant here. This experiment starts from {reactants}.";
            }
            return "";
        }

        public void RequestAtom()
        {
            if (shared != null && shared.AskPrompt != null)
                return; // watching: the main button only says who is operating
            if (atoms == null)
            {
                feedback.text = "Lock a tabletop first to place the lab.";
                return;
            }
            if (mode == ButtonMode.Titrate)
            {
                // The release after a hold is not one more drop.
                if (hold != null && hold.Repeated)
                    hold.Repeated = false;
                else
                    feedback.text = atoms.AddDrop();
            }
            else if (mode == ButtonMode.RecordMass)
                feedback.text = atoms.RecordMass();
            else if (mode == ButtonMode.TestGas)
                feedback.text = atoms.TestGas();
            else if (mode == ButtonMode.DropIn)
                feedback.text = atoms.DropPiece();
            else if (mode == ButtonMode.Ignite)
                atoms.OperateTool();
            else if (mode == ButtonMode.NeedCondition && tabs != null)
                tabs.ShowConditions();
            else if (mode == ButtonMode.Observe)
                feedback.text = "Watch first: does anything happen without a condition?";
            else if (mode == ButtonMode.Add)
            {
                if (selected == null || !IsNeeded(selected))
                    feedback.text = WhyNot(selected);
                else if (selected is ElementDefinition e)
                    feedback.text = atoms.Add(e);
                else if (selected is MoleculeDefinition substance)
                    feedback.text = atoms.UseSubstance(substance);
            }
        }

        private static Color Accent(ScriptableObject item) => item switch
        {
            ElementDefinition e => e.accent,
            MoleculeDefinition m => m.accent,
            _ => Color.white,
        };

        // ---- Small UI helpers (top-left anchored, like the rest of the tray) ----------------------------

        private static T Rect<T>(string name, Transform parent, float x, float y, float width, float height) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            var graphic = go.GetComponent<T>();
            graphic.raycastTarget = typeof(T) == typeof(Image);
            return graphic;
        }

        private TMP_Text Text(Transform parent, string value, float x, float y, float width, float height, float size, Color color, FontStyles style)
        {
            var label = Rect<TextMeshProUGUI>("Label", parent, x, y, width, height);
            label.font = font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }
    }
}

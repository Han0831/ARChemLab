using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab
{
    public sealed class ElementSelectionUI : MonoBehaviour
    {
        [SerializeField] private ElementDefinition hydrogen;
        [SerializeField] private ElementDefinition oxygen;
        [SerializeField] private Image hydrogenOutline;
        [SerializeField] private Image oxygenOutline;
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
        private bool labReady;
        // The main button is "Add atom" while building, then "Ignite" once every reactant is in the jar.
        private enum ButtonMode { Add, Observe, NeedCondition, Ignite, Reacting }
        private ButtonMode mode;
        private static readonly Color IgniteColor = new Color(1f, 0.6f, 0.32f);
        public ElementDefinition SelectedElement { get; private set; }

        private void Start()
        {
            if (atoms != null)
                atoms.Message += ShowMessage;
            SelectHydrogen();
        }

        private void OnDestroy()
        {
            if (atoms != null)
                atoms.Message -= ShowMessage;
        }

        private void ShowMessage(string text) => feedback.text = text;

        // The add button only works once the lab bench stands on the table.
        private void Update()
        {
            bool ready = bench != null && bench.IsReady;
            var next = atoms == null || atoms.Phase == LabPhase.Building
                ? (atoms == null || !atoms.AllInJar ? ButtonMode.Add
                    : atoms.IgniterReady ? ButtonMode.Ignite
                    : atoms.NeedsCondition ? ButtonMode.NeedCondition : ButtonMode.Observe)
                : ButtonMode.Reacting;
            if (ready == labReady && next == mode)
                return;
            bool modeChanged = next != mode;
            labReady = ready;
            mode = next;
            if (mode == ButtonMode.Add)
            {
                if (!modeChanged)
                    Select(SelectedElement);
                else
                    ApplyAddButton(SelectedElement);
                return;
            }
            bool ignite = mode == ButtonMode.Ignite || mode == ButtonMode.NeedCondition;
            string condition = atoms.Experiment != null ? atoms.Experiment.condition.ToLowerInvariant() : "ignite";
            addLabel.text = mode == ButtonMode.Ignite ? "Press the spark generator button"
                : mode == ButtonMode.NeedCondition ? "Add the condition: " + condition
                : mode == ButtonMode.Observe ? "Watch the jar..." : "Reacting...";
            addLabel.color = ignite ? new Color(0.2f, 0.07f, 0.02f) : new Color(0.55f, 0.63f, 0.66f);
            addBackground.color = ignite ? IgniteColor : new Color(0.2f, 0.28f, 0.33f);
        }
        public void SelectHydrogen() => Select(hydrogen);
        public void SelectOxygen() => Select(oxygen);

        private void Select(ElementDefinition element)
        {
            SelectedElement = element;
            hydrogenOutline.color = element == hydrogen ? hydrogen.accent : new Color(0.2f, 0.28f, 0.33f);
            oxygenOutline.color = element == oxygen ? oxygen.accent : new Color(0.2f, 0.28f, 0.33f);
            symbolDisc.color = new Color(element.accent.r, element.accent.g, element.accent.b, 0.12f);
            symbol.text = element.symbol;
            symbol.color = element.accent;
            elementName.text = element.elementName;
            facts.text = "ATOMIC NO. " + element.atomicNumber + "    /    " + element.atomicMass + " u";
            description.text = element.description;
            if (mode != ButtonMode.Add)
                return;
            ApplyAddButton(element);
            feedback.text = labReady
                ? element.elementName + " selected. Tap Add to place an " + element.symbol + " atom in the BUILD zone."
                : "Lock a tabletop first to place the lab.";
        }

        private void ApplyAddButton(ElementDefinition element)
        {
            addLabel.text = "+   Add " + element.elementName.ToLowerInvariant() + " atom";
            addLabel.color = labReady ? new Color(0.025f, 0.07f, 0.09f) : new Color(0.55f, 0.63f, 0.66f);
            addBackground.color = labReady ? element.accent : new Color(0.2f, 0.28f, 0.33f);
        }

        public void RequestAtom()
        {
            if (atoms == null)
            {
                feedback.text = "Lock a tabletop first to place the lab.";
                return;
            }
            if (mode == ButtonMode.Ignite)
                atoms.React();
            else if (mode == ButtonMode.NeedCondition && tabs != null)
                tabs.ShowConditions();
            else if (mode == ButtonMode.Observe)
                feedback.text = "Watch the jar first: does anything happen without a spark?";
            else if (mode == ButtonMode.Add)
                feedback.text = atoms.Add(SelectedElement);
        }
    }
}

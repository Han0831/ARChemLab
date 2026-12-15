using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // After the reaction: the balanced equation and a before/after atom count, the heart of the lesson
    // (atoms are conserved; they only change partners). Covers the element tray until the learner moves on.
    public sealed class ReactionResultUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text caption;
        [SerializeField] private EquationView equationView;
        [SerializeField] private TMP_Text conditionTag;
        [SerializeField] private TMP_Text table;
        [SerializeField] private TMP_Text conclusion;
        [SerializeField] private TMP_Text observed;
        [SerializeField] private ObservationsUI observations;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private ExperimentFlow flow;

        private void Awake() => panel.SetActive(false);
        private void OnEnable()
        {
            atoms.Reacted += Show;
            atoms.Cleared += Hide;
        }

        private void OnDisable()
        {
            atoms.Reacted -= Show;
            atoms.Cleared -= Hide;
        }

        // Also closes when another learner at a shared table starts over.
        private void Hide() => panel.SetActive(false);

        private void Show()
        {
            var experiment = atoms.Experiment;
            caption.text = $"EXPERIMENT {experiment.number}   /   REACTION COMPLETE";
            equationView.Set(experiment);
            string condition = experiment.condition.ToLowerInvariant();
            bool none = experiment.NeedsNoCondition;
            conditionTag.text = none ? "NO CONDITION NEEDED" : "CONDITION:  " + experiment.condition.ToUpperInvariant();
            table.text = ChemistryRules.AtomTable(experiment);
            if (observed != null && observations != null)
                observed.text = "<color=#D9603A><b>OBSERVED</b></color>     " + observations.Summary;
            conclusion.text = atoms.ResultNote + (none
                ? "No condition needed: it runs at room temperature. The same atoms are there before and after, " +
                  "only rearranged, so the total mass stays the same."
                : $"Without the condition ({condition}) nothing happens. The same atoms, in the same numbers, " +
                  "are there before and after: they only change partners, so the equation is balanced.") +
                (string.IsNullOrEmpty(experiment.takeaway) ? "" : " " + experiment.takeaway);
            panel.SetActive(true);
        }

        public void TryAgain()
        {
            if (Watching()) return;
            panel.SetActive(false);
            atoms.ResetLab();
        }

        public void BackToExperiments()
        {
            if (Watching()) return;
            panel.SetActive(false);
            flow.BackToChooser();
        }

        private bool Watching()
        {
            if (atoms.Blocked) caption.text = atoms.WatchNote;
            return atoms.Blocked;
        }
    }
}

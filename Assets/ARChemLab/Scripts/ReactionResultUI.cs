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
        private void OnEnable() => atoms.Reacted += Show;
        private void OnDisable() => atoms.Reacted -= Show;

        private void Show()
        {
            var experiment = atoms.Experiment;
            caption.text = $"EXPERIMENT {experiment.number}   /   REACTION COMPLETE";
            equationView.Set(experiment);
            string condition = experiment.condition.ToLowerInvariant();
            conditionTag.text = "CONDITION:  " + experiment.condition.ToUpperInvariant();
            table.text = ChemistryRules.AtomTable(experiment);
            if (observed != null && observations != null)
                observed.text = "<color=#82EBC4><b>OBSERVED</b></color>     " + observations.Summary;
            conclusion.text = $"The condition matters: without it ({condition}), {ChemistryRules.Formula(experiment.reactants)} " +
                "can stay mixed and never react. Count the atoms: the same kinds and numbers before and after. " +
                "Atoms only change partners, so the equation is balanced.";
            panel.SetActive(true);
        }

        public void TryAgain()
        {
            panel.SetActive(false);
            atoms.ResetLab();
        }

        public void BackToExperiments()
        {
            panel.SetActive(false);
            flow.BackToChooser();
        }
    }
}

using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The learner picks an experiment first; that choice sets the goal, the header and the bench rules.
    // Scanning for a tabletop only starts once an experiment is chosen.
    public sealed class ExperimentFlow : MonoBehaviour
    {
        [SerializeField] private GameObject chooser;
        [SerializeField] private TMP_Text chooserNote;
        [SerializeField] private TMP_Text eyebrow;
        [SerializeField] private EquationView equationView;
        [SerializeField] private LabSurfaceScanner scanner;
        [SerializeField] private LabAtoms atoms;

        public ExperimentDefinition Current { get; private set; }

        private void Awake()
        {
            chooser.SetActive(true);
            scanner.Paused = true;
        }

        public void Choose(ExperimentDefinition experiment)
        {
            if (!experiment.playable)
            {
                chooserNote.text = $"Experiment {experiment.number}, {experiment.title}, is coming soon. Start with Experiment 01.";
                return;
            }
            Current = experiment;
            eyebrow.text = $"EXPERIMENT {experiment.number}   /   {experiment.title.ToUpperInvariant()}";
            equationView.Set(experiment);
            atoms.SetExperiment(experiment);
            chooser.SetActive(false);
            scanner.Paused = false;
        }

        // Back to the list; the bench stays where it was locked, cleared for the next experiment.
        public void BackToChooser()
        {
            atoms.ResetLab();
            chooserNote.text = "Tap Experiment 01 to begin.";
            chooser.SetActive(true);
            scanner.Paused = true;
        }
    }
}

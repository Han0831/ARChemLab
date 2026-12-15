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

        // Raised when the chooser opens or closes (the app's pages follow it).
        public event System.Action<bool> ChooserShown;
        public TMP_Text ChooserNote => chooserNote;

        // The chooser page is built at run time and handed over before Awake.
        public void UseChooser(GameObject page, TMP_Text note)
        {
            chooser = page;
            chooserNote = note;
        }

        private void Awake()
        {
            if (chooser != null) chooser.SetActive(true);
            scanner.Paused = true;
        }

        public void Choose(ExperimentDefinition experiment)
        {
            if (atoms.Blocked)
            {
                chooserNote.text = atoms.WatchNote;
                return;
            }
            if (!experiment.playable)
            {
                chooserNote.text = $"Experiment {experiment.number}, {experiment.title}, is coming soon. Try one of the others.";
                return;
            }
            atoms.Do(new LabAction("Choose", experiment.name), () => { Open(experiment); return ""; }, true);
        }

        private void Open(ExperimentDefinition experiment)
        {
            Current = experiment;
            eyebrow.text = experiment.title;
            equationView.Set(experiment);
            atoms.SetExperiment(experiment);
            if (chooser != null) chooser.SetActive(false);
            scanner.Paused = false;
            ChooserShown?.Invoke(false);
        }

        // Back to the list; the bench stays where it was locked, cleared for the next experiment.
        public void BackToChooser() => atoms.Do(new LabAction("Back"), () => { ShowChooser(); return ""; }, true);

        private void ShowChooser()
        {
            atoms.ResetLab();
            if (chooserNote != null) chooserNote.text = "";
            if (chooser != null) chooser.SetActive(true);
            scanner.Paused = true;
            ChooserShown?.Invoke(true);
        }
    }
}

using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The textbook "observations" list, shown once the reactants are in the jar. Each item is ticked off
    // (hollow to filled dot) as it actually happens during the reaction.
    public sealed class ObservationsUI : MonoBehaviour
    {
        [SerializeField] private GameObject card;
        [SerializeField] private TMP_Text list;
        [SerializeField] private LabAtoms atoms;
        private bool[] seen = new bool[0];

        // For the step guide, which keeps this card right under the step bar.
        public RectTransform Card => (RectTransform)card.transform;

        // "Loud pop   Flash and heat   ..." with filled dots for what has been seen; used by the result card too.
        public string Summary => Build();

        private void Awake() => card.SetActive(false);

        private void OnEnable()
        {
            atoms.Observed += Tick;
            atoms.Cleared += Clear;
        }

        private void OnDisable()
        {
            atoms.Observed -= Tick;
            atoms.Cleared -= Clear;
        }

        private void Update()
        {
            bool show = atoms.Experiment != null && atoms.Experiment.observations.Length > 0
                && atoms.ShowObservations && atoms.Phase != LabPhase.Done;
            if (card.activeSelf != show)
            {
                if (show && seen.Length != atoms.Experiment.observations.Length)
                    seen = new bool[atoms.Experiment.observations.Length];
                card.SetActive(show);
                list.text = Build();
            }
        }

        private void Tick(int index)
        {
            if (seen.Length != atoms.Experiment.observations.Length)
                seen = new bool[atoms.Experiment.observations.Length];
            seen[index] = true;
            list.text = Build();
        }

        private void Clear()
        {
            seen = new bool[0];
            card.SetActive(false);
        }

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
    }
}

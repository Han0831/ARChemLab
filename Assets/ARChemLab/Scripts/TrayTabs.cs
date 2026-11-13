using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // The bottom tray holds two libraries: Elements (what reacts) and Conditions (what makes it react).
    public sealed class TrayTabs : MonoBehaviour
    {
        [SerializeField] private GameObject conditionsPage;
        [SerializeField] private TMP_Text elementsTab;
        [SerializeField] private TMP_Text conditionsTab;
        [SerializeField] private TMP_Text countLabel;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private int availableConditions = 1;
        [SerializeField] private int totalConditions = 5;

        private static readonly Color Active = Color.white;
        private static readonly Color Inactive = new Color(0.45f, 0.53f, 0.57f);
        private bool showingConditions;

        private void Start() => ShowElements();

        public void ShowElements() => Show(false);
        public void ShowConditions() => Show(true);

        private void Show(bool conditions)
        {
            showingConditions = conditions;
            conditionsPage.SetActive(conditions);
            elementsTab.color = conditions ? Inactive : Active;
            conditionsTab.color = conditions ? Active : Inactive;
            countLabel.text = conditions ? $"{availableConditions:00} OF {totalConditions:00} READY" : "02  AVAILABLE";
        }

        // The Conditions tab breathes orange while the reaction is waiting for its condition.
        private void Update()
        {
            if (showingConditions || atoms == null || !atoms.NeedsCondition)
            {
                if (!showingConditions) conditionsTab.color = Inactive;
                return;
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            conditionsTab.color = Color.Lerp(Inactive, new Color(1f, 0.6f, 0.32f), pulse);
        }
    }
}

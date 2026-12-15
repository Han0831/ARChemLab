using System;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    public enum TrayTab { Elements, Substances, Conditions }

    // The bottom tray holds three separate libraries, one visible at a time: Elements and Substances
    // (what reacts) and Conditions (what makes it react). A green dot marks a library that holds
    // something the current experiment needs.
    public sealed class TrayTabs : MonoBehaviour
    {
        [SerializeField] private TMP_Text elementsTab;
        [SerializeField] private TMP_Text substancesTab;
        [SerializeField] private TMP_Text conditionsTab;
        [SerializeField] private GameObject elementsGrid;
        [SerializeField] private GameObject substancesGrid;
        [SerializeField] private GameObject conditionsPage;
        [SerializeField] private GameObject sharedDetails;
        [SerializeField] private GameObject elementsNeededDot;
        [SerializeField] private GameObject substancesNeededDot;
        [SerializeField] private TMP_Text countLabel;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private int availableConditions = 1;
        [SerializeField] private int totalConditions = 5;
        // A butter pill that sits behind the open tab.
        [SerializeField] private RectTransform tabHighlight;

        private static readonly Color Active = LabTheme.Ink;
        private static readonly Color Inactive = LabTheme.Muted;
        private string elementsCount = "", substancesCount = "";
        private bool elementsNeeded, substancesNeeded;

        public TrayTab Current { get; private set; }

        // For the step guide: the label of each tab, to highlight it.
        public RectTransform TabRect(TrayTab tab) => (tab switch
        {
            TrayTab.Elements => elementsTab,
            TrayTab.Substances => substancesTab,
            _ => conditionsTab,
        }).rectTransform;
        // The chemicals panel listens so it can select a card in the library just opened.
        public event Action<TrayTab> Changed;

        private void Awake() => Show(TrayTab.Elements);

        public void ShowElements() => Show(TrayTab.Elements);
        public void ShowSubstances() => Show(TrayTab.Substances);
        public void ShowConditions() => Show(TrayTab.Conditions);

        // Per-library "02  NEEDED" counts and whether each holds something needed, from the chemicals panel.
        public void SetChemicalsCounts(string elements, bool elementsHaveNeeded, string substances, bool substancesHaveNeeded)
        {
            elementsCount = elements;
            substancesCount = substances;
            elementsNeeded = elementsHaveNeeded;
            substancesNeeded = substancesHaveNeeded;
            Refresh();
        }

        public void Show(TrayTab tab)
        {
            Current = tab;
            elementsGrid.SetActive(tab == TrayTab.Elements);
            substancesGrid.SetActive(tab == TrayTab.Substances);
            conditionsPage.SetActive(tab == TrayTab.Conditions);
            sharedDetails.SetActive(tab != TrayTab.Conditions);
            Refresh();
            Changed?.Invoke(tab);
        }

        private void Refresh()
        {
            elementsTab.text = "Elements";
            substancesTab.text = "Substances";
            elementsNeededDot.SetActive(elementsNeeded);
            substancesNeededDot.SetActive(substancesNeeded);
            elementsTab.color = Current == TrayTab.Elements ? Active : Inactive;
            substancesTab.color = Current == TrayTab.Substances ? Active : Inactive;
            conditionsTab.color = Current == TrayTab.Conditions ? Active : Inactive;
            if (tabHighlight != null)
            {
                var open = TabRect(Current);
                tabHighlight.anchoredPosition = open.anchoredPosition;
                tabHighlight.sizeDelta = open.sizeDelta;
            }
            countLabel.text = Current switch
            {
                TrayTab.Elements => elementsCount,
                TrayTab.Substances => substancesCount,
                _ => ConditionsReady(),
            };
        }

        // Counted from the cards themselves, so opening a condition later keeps the count right.
        private string ConditionsReady()
        {
            var cards = conditionsPage.GetComponentsInChildren<ConditionCard>(true);
            if (cards.Length == 0) return $"{availableConditions:00}/{totalConditions:00} READY";
            int ready = 0;
            foreach (var card in cards)
                if (card.Condition != null && card.Condition.available) ready++;
            return $"{ready:00}/{cards.Length:00} READY";
        }

        // The Conditions tab breathes orange while the reaction is waiting for its condition.
        private void Update()
        {
            // Pulse while no tool is connected, or after a wrong one was tried: time to swap.
            bool hint = atoms != null && atoms.NeedsCondition && (!atoms.ToolReady || atoms.WrongTries > 0);
            if (Current == TrayTab.Conditions || !hint)
            {
                if (Current != TrayTab.Conditions) conditionsTab.color = Inactive;
                return;
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            conditionsTab.color = Color.Lerp(Inactive, LabTheme.OrangeText, pulse);
        }
    }
}

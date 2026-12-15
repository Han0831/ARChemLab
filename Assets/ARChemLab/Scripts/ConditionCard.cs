using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ARChemLab
{
    // A card in the Conditions library. Drag it up out of the tray and onto the bench; a tap explains how.
    public sealed class ConditionCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] private ConditionDefinition condition;
        public ConditionDefinition Condition => condition;
        [SerializeField] private LabConditions library;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private TMP_Text feedback;
        private bool carrying;

        // The card's look was baked when the tray was built; a condition opened later (the catalyst) must not
        // still read SOON, so the card follows its condition when the app starts.
        private void Awake() => Refresh();

        public void Refresh()
        {
            if (condition == null) return;
            bool open = condition.available;
            var fill = transform.Find("Card fill");
            if (fill == null) return;
            if (fill.Find("Tool")?.GetComponent<TMP_Text>() is TMP_Text tool) tool.text = condition.toolName;
            var pill = fill.Find("Status");
            if (pill == null) return;
            if (pill.GetComponent<UnityEngine.UI.Graphic>() is UnityEngine.UI.Graphic back) back.color = open ? LabTheme.Butter : LabTheme.Off;
            if (pill.Find("Label")?.GetComponent<TMP_Text>() is TMP_Text label)
            {
                label.text = open ? "DRAG" : "SOON";
                label.color = open ? LabTheme.Ink : LabTheme.Muted;
            }
        }

        public void OnBeginDrag(PointerEventData eventData) => carrying = library.BeginCarry(condition);

        public void OnDrag(PointerEventData eventData)
        {
            if (carrying) library.Carry(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (carrying) library.Drop(eventData.position);
            carrying = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.dragging) return;
            string message = condition.available
                ? $"Drag the {condition.toolName} out of the tray and drop it next to the reaction vessel."
                : $"{condition.displayName} ({condition.toolName}) is coming soon to the conditions library.";
            atoms.Say(message);
            if (feedback != null) feedback.text = message;
        }
    }
}

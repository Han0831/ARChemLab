using UnityEngine;
using UnityEngine.EventSystems;

namespace ARChemLab
{
    // A card in the Conditions library. Drag it up out of the tray and onto the bench; a tap explains how.
    public sealed class ConditionCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] private ConditionDefinition condition;
        [SerializeField] private LabConditions library;
        [SerializeField] private LabAtoms atoms;
        private bool carrying;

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
            atoms.Say(condition.available
                ? $"Drag the {condition.toolName} out of the tray and drop it next to the bell jar."
                : $"{condition.displayName} ({condition.toolName}) is coming soon to the conditions library.");
        }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;

namespace ARChemLab
{
    // Tells a button apart from a press-and-hold: while the finger stays down, the owner can repeat an action
    // (a steady drip); the click that ends a hold is then skipped.
    public sealed class HoldDetector : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool Held { get; private set; }
        public float Since { get; private set; }
        // Set by the owner once the hold has repeated, so the release does not count as one more tap.
        public bool Repeated { get; set; }

        public void OnPointerDown(PointerEventData eventData)
        {
            Held = true;
            Since = Time.unscaledTime;
            Repeated = false;
        }

        public void OnPointerUp(PointerEventData eventData) => Held = false;

        public void OnPointerExit(PointerEventData eventData) => Held = false;
    }
}

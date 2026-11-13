using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ARChemLab
{
    public static class ScreenInput
    {
        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();

        // True when a screen point lies on a panel or button rather than the camera view.
        public static bool IsOverUI(Vector2 screenPosition)
        {
            var events = EventSystem.current;
            if (events == null)
                return false;
            UiHits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = screenPosition }, UiHits);
            return UiHits.Count > 0;
        }

        // True when a screen point lies on a 3D lab object (an atom), which owns that touch.
        public static bool IsOverLabObject(Vector2 screenPosition)
        {
            var cam = Camera.main;
            if (cam == null)
                return false;
            Physics.SyncTransforms();
            return Physics.Raycast(cam.ScreenPointToRay(screenPosition), 3f);
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARChemLab
{
    // Stage 1 diagnostic UI. Chemistry and workspace placement come in later stages.
    public sealed class ARSurfaceStatus : MonoBehaviour
    {
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private RectTransform safeAreaPanel;
        private Rect lastSafeArea;

        private void Update()
        {
            var safeArea = Screen.safeArea;
            if (safeAreaPanel != null && safeArea != lastSafeArea)
            {
                safeAreaPanel.anchorMin = safeArea.position / new Vector2(Screen.width, Screen.height);
                safeAreaPanel.anchorMax = (safeArea.position + safeArea.size) / new Vector2(Screen.width, Screen.height);
                lastSafeArea = safeArea;
            }

            int trackedPlanes = 0;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.trackingState == TrackingState.Tracking && plane.subsumedBy == null)
                    trackedPlanes++;
            }

            string instruction;
            if (ARSession.state == ARSessionState.Unsupported)
                instruction = "AR is unavailable. Use a supported iPhone or iPad with ARKit enabled.";
            else if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
                instruction = "Allow camera access in Settings to use AR.";
            else if (ARSession.state != ARSessionState.SessionTracking)
                instruction = "Move the phone slowly in a well-lit area. Tracking: " + ARSession.notTrackingReason;
            else if (trackedPlanes == 0)
                instruction = "Scan a textured tabletop slowly from different angles.";
            else
                instruction = "Horizontal surface detected! Stage 1 ready for device verification.";

            statusText.text = "AR ChemLab | Surface Test\n" + instruction
                + "\nAR: " + ARSession.state + " | Tracked planes: " + trackedPlanes;
        }
    }
}

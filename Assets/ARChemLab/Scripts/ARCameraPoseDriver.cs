using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARChemLab
{
    // Replaces the camera's TrackedPoseDriver. On this iPhone build ARKit hands Unity a landscape camera
    // (pose rolled 90 degrees, projection zoomed 4:3) while the app is portrait, so virtual objects were drawn
    // tilted and slid across the table as the phone moved. The roll is measured from native hit tests, and the
    // projection is rebuilt from ARKit's camera intrinsics for the real screen, so a correct setup is unchanged.
    [RequireComponent(typeof(Camera))]
    public sealed class ARCameraPoseDriver : MonoBehaviour
    {
        private const int VotesToSwitch = 4;
        private Camera cam;
        private ARCameraManager cameraManager;
        private HandheldARInputDevice device;
        private int candidate = -1;
        private int votes;
        private float nextLog;

        public int RollQuarterTurns { get; private set; }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cameraManager = GetComponent<ARCameraManager>();
            var trackedPose = GetComponent<TrackedPoseDriver>();
            if (trackedPose != null)
                trackedPose.enabled = false;
        }

        private void OnEnable()
        {
            InputSystem.onAfterUpdate += ApplyPose;
            Application.onBeforeRender += ApplyProjection;
        }

        private void OnDisable()
        {
            InputSystem.onAfterUpdate -= ApplyPose;
            Application.onBeforeRender -= ApplyProjection;
        }

        private void LateUpdate() => ApplyProjection();

        // Runs after both the frame and the before-render input updates, like TrackedPoseDriver.
        private void ApplyPose()
        {
            if (device == null || !device.added)
                device = InputSystem.GetDevice<HandheldARInputDevice>();
            if (device == null)
                return;
            transform.localPosition = device.devicePosition.ReadValue();
            transform.localRotation = device.deviceRotation.ReadValue() * CameraRollCalibration.Roll(RollQuarterTurns);
        }

        // ARCameraBackground assigns ARKit's matrix each camera frame; replace it just before rendering.
        private void ApplyProjection()
        {
            if (cameraManager == null || !cameraManager.TryGetIntrinsics(out var intrinsics))
                return;
            var size = new Vector2(cam.pixelWidth, cam.pixelHeight);
            float focal = DisplayProjection.ScreenFocalPixels(intrinsics.focalLength, intrinsics.resolution, size);
            cam.projectionMatrix = DisplayProjection.WithFocal(cam.projectionMatrix, focal, size);
        }

        // ARKit hit worldPoint at expectedScreenPoint; vote for the roll that draws it there.
        public void Observe(Vector2 expectedScreenPoint, Vector3 worldPoint)
        {
            if (device == null)
                return;
            ApplyProjection();
            var rawRotation = transform.rotation * Quaternion.Inverse(CameraRollCalibration.Roll(RollQuarterTurns));
            var size = new Vector2(cam.pixelWidth, cam.pixelHeight);
            int best = CameraRollCalibration.BestQuarterTurn(transform.position, rawRotation, cam.projectionMatrix,
                size, worldPoint, expectedScreenPoint, out float error);
            if (Debug.isDebugBuild && Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 1f;
                Debug.Log($"[AR ChemLab] Alignment: roll {RollQuarterTurns * 90}, best {best * 90}, " +
                    $"error {error:F0}px, P11 {cam.projectionMatrix.m11:F2}");
            }
            if (best < 0 || error > 0.12f * Mathf.Min(size.x, size.y))
                return;
            if (best == RollQuarterTurns)
            {
                candidate = -1;
                votes = 0;
                return;
            }
            votes = best == candidate ? votes + 1 : 1;
            candidate = best;
            if (votes < VotesToSwitch)
                return;
            RollQuarterTurns = best;
            candidate = -1;
            votes = 0;
            ApplyPose();
            Debug.Log("[AR ChemLab] Camera roll corrected by " + best * 90 + " degrees.");
        }
    }
}

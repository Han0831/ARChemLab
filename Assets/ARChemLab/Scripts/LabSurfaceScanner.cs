using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARChemLab
{
    public sealed class LabSurfaceScanner : MonoBehaviour
    {
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private ARRaycastManager raycastManager;
        [SerializeField] private RectTransform aimPoint;
        [SerializeField] private Transform surfaceMarker;
        [SerializeField] private TMP_Text status;
        [SerializeField] private TMP_Text guidance;

        // The step guide shows these hints in its step bar, so the label over the camera view can be hidden.
        public string Hint => guidance != null ? guidance.text : "";
        public void HideHintLabel()
        {
            if (guidance != null) guidance.gameObject.SetActive(false);
        }
        [SerializeField] private RectTransform safeArea;
        // "iPad" or "iPhone", for the scanning hints.
        private static string Device => SystemInfo.deviceModel.StartsWith("iPad") ? "iPad" : "iPhone";
        [SerializeField] private LabBench bench;
        private readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        private readonly SurfaceStabilityFilter stability = new SurfaceStabilityFilter();
        private Rect lastSafeArea;
        private FocusReticle reticle;
        private UnityEngine.UI.Graphic[] screenBrackets;
        private ARCameraManager cameraManager;
        private float lastCameraFrame = float.NegativeInfinity;
        private const float MaxSurfaceDistance = 3f;
        private ARSession session;
        private ARCameraPoseDriver poseDriver;
        private ARAnchorManager anchorManager;
        private Transform lockedSurface;
        private string lockedKind;
        private float lastTapTime = float.NegativeInfinity;
        private Vector2 lastTapPosition;
        private Vector3 smoothedPosition;
        // Shared table: a guest's bench stands where the host locked it, on the host's AR anchor.
        private bool following;
        private System.Func<Transform> hostSpot;
        // The anchor this phone locked the bench to, or null.
        public ARAnchor LockedAnchor => lockedSurface != null ? lockedSurface.GetComponent<ARAnchor>() : null;
        public ARAnchorManager Anchors => anchorManager;

        public void Follow(System.Func<Transform> spot)
        {
            if (lockedSurface != null) Unlock();
            following = spot != null;
            hostSpot = spot;
        }

#pragma warning disable CS0414
        private bool coachingConfigured;
#pragma warning restore CS0414

        private void Awake()
        {
            cameraManager = Camera.main.GetComponent<ARCameraManager>();
            if (!Application.isEditor)
                poseDriver = cameraManager.gameObject.AddComponent<ARCameraPoseDriver>();
            session = FindFirstObjectByType<ARSession>();
            anchorManager = planeManager.GetComponent<ARAnchorManager>();
            if (anchorManager == null)
                anchorManager = planeManager.gameObject.AddComponent<ARAnchorManager>();
            var oldLine = surfaceMarker.GetComponent<LineRenderer>();
            oldLine.enabled = false;
            surfaceMarker.gameObject.AddComponent<MeshFilter>();
            surfaceMarker.gameObject.AddComponent<MeshRenderer>();
            reticle = surfaceMarker.gameObject.AddComponent<FocusReticle>();
            reticle.Initialize(oldLine.sharedMaterial);
            screenBrackets = aimPoint.GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
        }

        private void OnEnable() => cameraManager.frameReceived += OnCameraFrame;
        private void OnDisable() => cameraManager.frameReceived -= OnCameraFrame;
        private void OnCameraFrame(ARCameraFrameEventArgs args) => lastCameraFrame = Time.unscaledTime;

        public bool SurfaceReady { get; private set; }
        // True while the learner is still choosing an experiment.
        public bool Paused { get; set; }
        public Pose SurfacePose { get; private set; }

        private void Update()
        {
            if (Screen.safeArea != lastSafeArea)
            {
                lastSafeArea = Screen.safeArea;
                safeArea.anchorMin = lastSafeArea.position / new Vector2(Screen.width, Screen.height);
                safeArea.anchorMax = (lastSafeArea.position + lastSafeArea.size) / new Vector2(Screen.width, Screen.height);
            }
            SurfaceReady = false;
            if (Paused)
            {
                Clear("CHOOSE", "");
                return;
            }
            if (Application.isEditor)
            {
                Clear("EDITOR PREVIEW", $"Scan a tabletop on your {Device}");
                return;
            }
            // ARKit owns this camera. Generic WebCam authorization must not gate AR.
            if (cameraManager.subsystem == null)
            {
                Clear("STARTING AR", "Starting the AR camera • " + ARSession.state);
                return;
            }
            if (!cameraManager.permissionGranted && Time.unscaledTime - lastCameraFrame > 3f)
            {
                Clear("CAMERA ACCESS", "AR camera access pending. Check camera permission, then reopen the app.");
                return;
            }
            if (lockedSurface != null)
            {
                UpdateLocked();
                return;
            }
            if (ARSession.state != ARSessionState.SessionTracking)
            {
                Clear("FINDING POSITION", ARSession.state + " • " + ARSession.notTrackingReason + ". Move slowly in good light.");
                return;
            }
            if (following)
            {
                var spot = hostSpot();
                if (spot == null)
                {
                    Clear("FINDING HOST LAB", "Stand beside the host and slowly scan the same table and lab spot.");
                    return;
                }
                // A copy of the host's anchor, so the bench survives if the host moves the lab.
                lockedSurface = new GameObject("Host lab spot").transform;
                lockedSurface.SetPositionAndRotation(spot.position, spot.rotation);
                if (bench != null) bench.Place(lockedSurface);
                UpdateLocked();
                return;
            }
            ConfigureCoaching();
            int trackedPlanes = 0;
            foreach (var detected in planeManager.trackables)
                if (detected.trackingState == TrackingState.Tracking && detected.subsumedBy == null
                    && detected.alignment == PlaneAlignment.HorizontalUp)
                    trackedPlanes++;
            if (CoachingActive)
            {
                Clear("FOLLOW THE GUIDE", $"Move your {Device} slowly over the tabletop.");
                return;
            }

            // ARKit only supports screen-point hit tests (no world-ray raycasts), like Apple's
            // focus square: prefer a detected plane, then an estimated plane, then the plane's extension.
            var screenPoint = RectTransformUtility.WorldToScreenPoint(null, aimPoint.position);
            raycastManager.Raycast(screenPoint, hits,
                TrackableType.PlaneWithinPolygon | TrackableType.PlaneEstimated | TrackableType.PlaneWithinInfinity);
            if (!TryPickSurface(out var hitPose, out var normal, out var plane, out bool onDetectedPlane))
            {
                Clear("SCANNING", trackedPlanes == 0
                    ? $"Point at a textured tabletop and move your {Device} slowly side to side."
                    : "Aim the target at the tabletop.");
                return;
            }

            // Keep the rendered camera aligned with the camera image ARKit hit-tested against.
            if (poseDriver != null)
                poseDriver.Observe(screenPoint, hitPose.position);
            var camera = cameraManager.transform;
            var position = hitPose.position + normal * 0.004f;
            bool jumped = !surfaceMarker.gameObject.activeSelf
                || Vector3.Distance(smoothedPosition, position) > 0.25f;
            SetScreenBrackets(false);
            smoothedPosition = jumped ? position
                : Vector3.Lerp(smoothedPosition, position, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            SurfacePose = new Pose(smoothedPosition, SurfaceHitGeometry.FacingRotation(camera.forward, normal));

            bool stable = onDetectedPlane
                && stability.Observe(plane.trackableId, smoothedPosition, Time.unscaledTime);
            if (!onDetectedPlane) stability.Reset();
            reticle.Show(SurfacePose, camera.position, false, jumped);
            string kind = plane != null && (plane.classifications & PlaneClassifications.Table) != 0 ? "TABLE"
                : plane != null && (plane.classifications & PlaneClassifications.Floor) != 0 ? "FLOOR" : "SURFACE";
            if (stable)
            {
                Lock(plane, SurfacePose, kind);
                return;
            }
            status.text = onDetectedPlane ? kind + " FOUND" : "ESTIMATING";
            guidance.text = onDetectedPlane ? "Hold still to lock the surface."
                : "Keep moving slowly so ARKit can confirm this surface.";
            status.color = LabTheme.OrangeText;
        }

        // Pins the lab to the table: an ARKit anchor on the plane keeps it in place however the phone moves.
        private void Lock(ARPlane plane, Pose pose, string kind)
        {
            var anchor = anchorManager != null ? anchorManager.AttachAnchor(plane, pose) : null;
            lockedSurface = anchor != null ? anchor.transform : new GameObject("Locked lab surface").transform;
            if (anchor == null)
                lockedSurface.SetPositionAndRotation(pose.position, pose.rotation);
            lockedKind = kind;
            stability.Reset();
            if (bench != null)
                bench.Place(lockedSurface);
            UpdateLocked();
        }

        private void Unlock()
        {
            if (bench != null)
                bench.Remove();
            var anchor = lockedSurface.GetComponent<ARAnchor>();
            if (anchor == null || anchorManager == null || !anchorManager.TryRemoveAnchor(anchor))
                Destroy(lockedSurface.gameObject);
            lockedSurface = null;
            reticle.Hide();
        }

        private void UpdateLocked()
        {
            if (following)
            {
                var spot = hostSpot();
                if (spot != null)
                {
                    float ease = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
                    lockedSurface.SetPositionAndRotation(Vector3.Lerp(lockedSurface.position, spot.position, ease),
                        Quaternion.Slerp(lockedSurface.rotation, spot.rotation, ease));
                }
            }
            else if (WasDoubleTapped())
            {
                Unlock();
                Clear("SCANNING", "Aim the target at the tabletop.");
                return;
            }
            if (ARSession.state != ARSessionState.SessionTracking)
            {
                // Keep the lock; ARKit puts the anchor back once it relocalises.
                reticle.Hide();
                if (bench != null)
                    bench.SetVisible(false);
                status.text = "FINDING POSITION";
                status.color = LabTheme.Muted;
                guidance.text = "Move slowly in good light. Your table spot is kept.";
                return;
            }
            SurfacePose = new Pose(lockedSurface.position, lockedSurface.rotation);
            SurfaceReady = true;
            SetScreenBrackets(false);
            status.color = LabTheme.Good;
            if (bench == null)
            {
                reticle.ShowFixed(SurfacePose);
                status.text = lockedKind + " LOCKED";
                guidance.text = "Lab spot fixed. Double-tap the camera view to pick another spot.";
                return;
            }
            // The focus ring grows into the bench.
            reticle.Hide();
            bench.SetVisible(true);
            status.text = "LAB READY";
            guidance.text = "Lab placed. Tap Add to bring atoms. Double-tap empty space to move the lab.";
        }

        // A double tap on the camera view (not on a panel or button) releases the lock.
        private bool WasDoubleTapped()
        {
            var touch = UnityEngine.InputSystem.Touchscreen.current?.primaryTouch;
            if (touch == null || !touch.press.wasPressedThisFrame)
                return false;
            var position = touch.position.ReadValue();
            if (ScreenInput.IsOverUI(position) || ScreenInput.IsOverLabObject(position))
                return false;
            bool isDouble = Time.unscaledTime - lastTapTime < 0.35f && Vector2.Distance(position, lastTapPosition) < 120f;
            lastTapTime = isDouble ? float.NegativeInfinity : Time.unscaledTime;
            lastTapPosition = position;
            return isDouble;
        }

        private bool TryPickSurface(out Pose pose, out Vector3 normal, out ARPlane plane, out bool onDetectedPlane)
        {
            // Hits are sorted nearest first, so a tabletop wins over the floor beneath it.
            foreach (var type in new[] { TrackableType.PlaneWithinPolygon, TrackableType.PlaneEstimated, TrackableType.PlaneWithinInfinity })
            {
                foreach (var hit in hits)
                {
                    if ((hit.hitType & type) == 0 || hit.distance > MaxSurfaceDistance) continue;
                    var candidate = type == TrackableType.PlaneEstimated ? null : planeManager.GetPlane(hit.trackableId);
                    if (type != TrackableType.PlaneEstimated && (candidate == null || candidate.subsumedBy != null
                        || candidate.trackingState != TrackingState.Tracking || candidate.alignment != PlaneAlignment.HorizontalUp))
                        continue;
                    var up = candidate != null ? candidate.normal : hit.pose.up;
                    if (!SurfaceHitGeometry.IsUpwardFacing(up)) continue;
                    pose = hit.pose; normal = up; plane = candidate;
                    onDetectedPlane = candidate != null;
                    return true;
                }
            }
            pose = default; normal = Vector3.up; plane = null; onDetectedPlane = false;
            return false;
        }

        private bool CoachingActive
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return session != null && session.subsystem is UnityEngine.XR.ARKit.ARKitSessionSubsystem arkit
                    && arkit.coachingActive;
#else
                return false;
#endif
            }
        }

        // Apple's ARCoachingOverlayView: the system guide for finding a horizontal surface.
        private void ConfigureCoaching()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (coachingConfigured || session == null
                || !(session.subsystem is UnityEngine.XR.ARKit.ARKitSessionSubsystem arkit)
                || !UnityEngine.XR.ARKit.ARKitSessionSubsystem.coachingOverlaySupported)
                return;
            arkit.requestedCoachingGoal = UnityEngine.XR.ARKit.ARCoachingGoal.HorizontalPlane;
            arkit.coachingActivatesAutomatically = true;
            coachingConfigured = true;
#endif
        }

        // Like Apple Measure: the flat screen target shows only until the reticle lands on a surface.
        private void SetScreenBrackets(bool visible)
        {
            foreach (var bracket in screenBrackets)
                bracket.enabled = visible;
        }

        private void Clear(string label, string hint)
        {
            stability.Reset();
            reticle.Hide();
            SetScreenBrackets(true);
            status.text = label;
            status.color = LabTheme.Muted;
            guidance.text = hint;
        }
    }
}

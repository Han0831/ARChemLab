# 2. Phase 1 – AR Surface Detection

## 2.1 Design Reference: Apple Measure-Style Focus Ring

Our first task was to let the user aim at a real tabletop and lock a virtual lab bench onto it. We looked at Apple's Measure app for reference and decided to use a similar approach: a flat ring with a centre dot that lies on the detected surface, so the user immediately sees where the system is detecting.

**How we built the focus ring:**

We generated the ring as a procedural mesh (`FocusReticle.cs`) with 96 segments split into four arcs with gaps between them. While the system is still searching, the four open arcs look like directional brackets, telling the user that the surface is not yet confirmed. Once the surface is locked, the gaps close smoothly into a full circle and the colour fades from white to green.

During the search phase the ring scales with camera distance (`ScreenSizeFactor = 0.13`) so it keeps a steady size on screen no matter how far the phone is from the table. After locking, we switch it to a fixed world size so it stays put like a sticker on the table.

*[Figure 2.1a – Apple Measure reference vs. AR ChemLab focus ring on a real table]*

**Surface detection logic (`LabSurfaceScanner.cs`):**

We found that ARKit on iOS does not support world-based raycasts (`supportsWorldBasedRaycast = false`). Like Apple's own apps, we cast a ray from the screen-centre aim point and test it against ARKit's plane data. Hits come back sorted nearest-first, so a tabletop at arm's length naturally wins over a floor further below.

We try the candidates in three tiers of confidence:

```csharp
foreach (var type in new[] {
    TrackableType.PlaneWithinPolygon,   // best: inside a confirmed plane boundary
    TrackableType.PlaneEstimated,       // acceptable: ARKit's best guess before full detection
    TrackableType.PlaneWithinInfinity}) // fallback: the infinite extension of a detected plane
{
    foreach (var hit in hits)
    {
        if ((hit.hitType & type) == 0 || hit.distance > MaxSurfaceDistance) continue;
        // ... validate plane tracking state, horizontal alignment, upward-facing normal
    }
}
```

We only accept surfaces whose normal is within 25° of straight up (`IsUpwardFacing`), which rejects walls and ceilings. We also display ARKit's plane classification (`PlaneClassifications.Table` / `.Floor`) in the status text so the user knows what they are aiming at.

**Stability and locking:**

We did not want the surface to lock the moment it was detected — a brief detection on a passing hand or while the phone is sweeping past would cause a false lock. So we added a stability filter (`SurfaceStabilityFilter.cs`): the detection point must stay within a 3.5 cm radius on the same tracked plane for at least 0.65 seconds before we accept it. Slow cumulative drift also resets the timer, because the filter measures every frame against the position where the dwell started, not the previous frame.

```csharp
public bool Observe(TrackableId id, Vector3 position, float time)
{
    if (!hasSample || id != planeId || Vector3.Distance(sampleOrigin, position) > 0.035f)
    {
        hasSample = true;
        planeId = id;
        sampleOrigin = position;
        stableSince = time;
    }
    return time - stableSince >= 0.65f;
}
```

Once stable, we attach an `ARAnchor` to the ARKit plane at the locked pose. The anchor is managed by ARKit's SLAM system, so the lab bench stays in place as the phone moves. We also added a double-tap gesture on the camera view to release the anchor and return to scanning, in case the user wants to pick a different spot. If ARKit loses tracking temporarily (e.g. the camera is covered), we keep the lock and the bench reappears automatically when tracking recovers.

We also enabled ARKit's coaching overlay (`ARCoachingOverlayView`) on first launch to guide the user through the scanning motion. It is guarded with `#if UNITY_IOS && !UNITY_EDITOR` so the editor preview is not affected.

*[Figure 2.1b – Annotated screenshot: open arcs, centre dot, status text "TABLE FOUND", guidance text]*

---

## 2.2 Challenge: Ring Orientation Was Wrong

**Symptom:**
When we first tested on a real iPhone, the focus ring appeared standing upright in the air instead of lying flat on the table. We could not tell which surface the system had detected.

*[Figure 2.2a – Screenshot: ring standing vertically]*

**Analysis:**
After investigating, we found that the ARKit camera sensor is physically mounted in landscape orientation (1920 × 1440). When our app runs in portrait, the device rotation reported by ARKit (`HandheldARInputDevice.deviceRotation`) is still in the landscape sensor frame. Unity's default `TrackedPoseDriver` applies this rotation directly, which rolled every 3D object by 90°.

**Solution (`CameraRollCalibration.cs` + `ARCameraPoseDriver.cs`):**
We replaced Unity's `TrackedPoseDriver` with our own `ARCameraPoseDriver` that detects and compensates the roll at runtime. Each time ARKit reports a surface hit, we project the hit point onto the screen using four candidate rotations (0°, 90°, 180°, 270°) and pick the one whose projected position best matches where ARKit actually placed the hit on screen:

```csharp
public static int BestQuarterTurn(Vector3 cameraPosition, Quaternion rawRotation,
    Matrix4x4 projection, Vector2 screenSize, Vector3 worldPoint,
    Vector2 expectedScreenPoint, out float error)
{
    int best = -1;
    error = float.PositiveInfinity;
    for (int k = 0; k < 4; k++)
    {
        if (!TryProject(cameraPosition, rawRotation * Roll(k),
            projection, screenSize, worldPoint, out var screen))
            continue;
        float distance = Vector2.Distance(screen, expectedScreenPoint);
        if (distance < error) { error = distance; best = k; }
    }
    return best;
}
```

We added a voting mechanism that requires four consecutive agreements before switching the roll correction, so a single noisy frame cannot flip the orientation.

*[Figure 2.2b – Screenshot: ring lying flat on the table after the fix]*

**Conclusion:**
We learned that ARKit's sensor coordinate frame and the app's display orientation can differ silently, and Unity's default pose driver does not handle this. Rather than hard-coding a fixed rotation offset (which might not hold on every device or iOS version), we chose to measure the actual discrepancy from ARKit's own hit-test data at runtime. This made the fix self-correcting.

---

## 2.3 Challenge: Ring Drifted When Phone Moved

**Symptom:**
After fixing the orientation, the ring lay flat on the table correctly. But when we moved the phone up, down, left or right, the ring visibly slid across the table instead of staying fixed at the locked point. It felt like the ring was floating above the table rather than being stuck to it.

*[Figure 2.3a – Before: ring slides as the phone pans]*

**Analysis:**
We realised that the previous fix only corrected the camera **rotation** (pose) but not the camera **projection** (field of view). ARKit was delivering its camera intrinsics (focal length) for the landscape sensor image (1920 × 1440). Unity built the projection matrix from these values as-is, but our screen was portrait (1179 × 2556). This meant the virtual 3D layer was zoomed by approximately **4/3** relative to the camera feed. As the phone moved, the two layers panned at different rates, making the ring appear to slide.

We added debug logging to the device build, and the numbers confirmed our theory:

| Metric | Before fix | After fix | Expected |
|--------|-----------|-----------|----------|
| Projection `m11` (vertical scale) | 1.95 | 1.46 | 1.46 |
| Screen-point error | **93 px** | **2 px** | 0 px |
| Ratio before / after | 1.95 / 1.46 ≈ **1.33** | — | 4/3 = 1.333 |

The ratio of 1.95 to 1.46 equals exactly 4∶3, the landscape sensor's aspect ratio — which confirmed that the projection was indeed built for the wrong orientation.

**Solution (`DisplayProjection.cs`):**
To fix this, we read ARKit's true camera focal length and image resolution each frame, then recompute the focal length in screen pixels for the actual display orientation:

```csharp
public static float ScreenFocalPixels(Vector2 focalLength, Vector2Int imageResolution, Vector2 screenSize)
{
    bool portrait = screenSize.y > screenSize.x;
    float imageWidth  = portrait ? imageResolution.y : imageResolution.x;
    float imageHeight = portrait ? imageResolution.x : imageResolution.y;
    float fill = Mathf.Max(screenSize.x / imageWidth, screenSize.y / imageHeight);
    return (focalLength.x + focalLength.y) * 0.5f * fill;
}
```

We apply the corrected focal length to the projection matrix every frame, overriding the matrix that `ARCameraBackground` sets from ARKit's raw intrinsics:

```csharp
public static Matrix4x4 WithFocal(Matrix4x4 projection, float focalPixels, Vector2 screenSize)
{
    projection.m00 = 2f * focalPixels / screenSize.x;
    projection.m11 = 2f * focalPixels / screenSize.y;
    projection.m02 = 0f;
    projection.m12 = 0f;
    return projection;
}
```

*[Figure 2.3b – After: ring stays fixed at the locked point as the phone pans]*

**Conclusion:**
This was one of the most important lessons we learned in the project: camera **pose** (rotation) and **projection** (field of view) are two independent parameters, and both must match the actual screen orientation. In Challenge 2.2 we fixed the pose, which corrected the ring's tilt; here we fixed the projection, which corrected the drift. The root cause of both was the same — ARKit's landscape sensor frame — but the symptoms were entirely different. Going forward, whenever we work with AR on a device whose sensor orientation differs from the display orientation, we now know to verify pose and projection separately.

---

## 2.4 Testing

One thing we did early on was to extract the mathematical core of the AR layer into pure static classes (`DisplayProjection`, `CameraRollCalibration`, `SurfaceHitGeometry`) and a plain C# class (`SurfaceStabilityFilter`) with no dependency on the ARKit runtime. This let us write unit tests that run instantly in the Unity Editor without needing a physical iPhone, which saved a lot of time during debugging.

We wrote three test scripts covering 10 test cases:

| Test file | Tests | What it verifies |
|-----------|-------|------------------|
| `DisplayProjectionTests` | 2 | Portrait focal = 1404 × 2556/1920; confirms `m11` = 1.46 and old/new ratio = 4/3 |
| `CameraRollCalibrationTests` | 2 | Landscape sensor pose in portrait needs a 90° correction; correct pose is unchanged |
| `SurfaceStabilityFilterTests` | 6 | First detection waits 0.65 s; plane switching never false-triggers; slow drift resets the dwell; handheld jitter keeps the candidate visible; vertical surfaces rejected; lost tracking requires a new dwell |

*[Figure 2.4 – Unity Test Runner: 10 tests passing]*

---

## 2.5 Design Insight

Looking back at this phase, we noticed three places where different fields influenced each other in ways we did not expect:

1. **AR technology shaped our interaction design.** We originally considered a tap-to-place model where the user taps the screen to place the lab bench. But ARKit only supports screen-point raycasts, which means the detection target is always at screen centre. This limitation actually led us to a better design: a fixed aim point with a surface-following ring, like Apple's Measure app. The user simply points the phone at the table and holds still — no need to understand how to "tap to place." A technical constraint ended up producing a more intuitive interaction.

2. **Teaching needs drove the locking mechanism.** A chemistry experiment requires both hands — dragging atoms, connecting tools, pressing buttons — so the user cannot keep holding the phone aimed at the table the whole time. This made the "lock" step essential: the bench must be anchored to the table so the user can move the phone freely afterwards. We tuned the stability filter (0.65 s dwell within 3.5 cm) specifically to avoid accidental locks on the floor or a passing hand, because a false lock would force the user to restart and break the teaching flow.

3. **Debugging needs shaped the code architecture.** The two bugs in this phase (wrong orientation and wrong projection) were very hard to diagnose on a real device — we could see the ring was wrong, but we could not tell exactly why without precise numbers. This pushed us to extract all the AR maths into pure functions that we could test with exact numerical assertions in the editor. It was not a planned architectural decision; we did it because we needed to. But it turned out to be one of the best decisions in the project: our 10 editor-mode tests run in under a second, compared to the 3–5 minutes it takes to build, deploy and test on a real iPhone each time.

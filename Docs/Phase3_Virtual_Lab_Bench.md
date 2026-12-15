# 3. Phase 2 – Virtual Lab Bench

## 3.1 Bench Layout: BUILD Zone & Bell Jar

Once the surface is locked, the lab bench grows out of the focus ring in a 0.55-second animation. We built the entire bench procedurally in C# — no 3D modelling software was involved. Every shape (the glass slab, the bell jar, the zone rings, the labels) is generated from code at startup using our `LabMeshes` utility class, which provides basic primitives: rounded rectangles, circles, prisms, ribbons and lathe profiles.

**Bench dimensions and layout:**

The bench is a frosted glass slab 36 cm wide × 22 cm deep × 1.2 cm thick, with rounded corners (2.8 cm radius). It is divided into two zones:

- **BUILD zone (left side):** a soft circular pad (6.8 cm radius) with a glowing ring, where atoms appear and are combined into molecules. The label reads "BUILD" with a progress counter below (e.g. "H₂ 1/2 · O₂ 0/1").
- **REACTION zone (right side):** a dark circular base topped by a glass bell jar, where completed molecules are placed for the reaction. The label reads "REACTION" with its own progress counter.

We chose this two-zone layout because it mirrors a real chemistry workflow: prepare your reactants first (build), then put them together in a container (react). This also avoids overwhelming the user with everything in one place.

```csharp
public const float Width = 0.36f;
public const float Depth = 0.22f;
public const float Thickness = 0.012f;
public static readonly Vector3 BuildZoneCentre  = new Vector3(-0.088f, Thickness, 0.022f);
public static readonly Vector3 ReactionZoneCentre = new Vector3( 0.092f, Thickness, 0.022f);
```

*[Figure 3.1a – Annotated screenshot of the bench on a real table: BUILD zone, REACTION zone, bell jar, labels]*

**Procedural bell jar:**

The bell jar is generated as a lathe (surface of revolution) from a 2D profile: a straight cylindrical wall, a quarter-circle dome, and a small knob on top. The profile is rotated around the vertical axis to produce a smooth glass shape. This approach let us tweak the jar's proportions (wall height, dome curvature, knob size) instantly in code, without going back and forth with a modelling tool.

```csharp
private static List<Vector2> BellJarProfile()
{
    const float wall = 0.058f;
    var profile = new List<Vector2> { new Vector2(JarRadius, 0f), new Vector2(JarRadius, wall) };
    for (int i = 1; i <= 10; i++)
    {
        float angle = i / 10f * Mathf.PI * 0.5f;
        profile.Add(new Vector2(JarRadius * Mathf.Cos(angle), wall + JarRadius * Mathf.Sin(angle)));
    }
    // Knob on top
    float knob = wall + JarRadius;
    profile.Add(new Vector2(0.006f, knob));
    profile.Add(new Vector2(0.009f, knob + 0.006f));
    profile.Add(new Vector2(0.007f, knob + 0.012f));
    profile.Add(new Vector2(0f, knob + 0.014f));
    return profile;
}
```

**Why procedural instead of imported models:**

We made everything procedural for three reasons:
1. **Fast iteration.** Changing a dimension (e.g. making the jar taller) is a one-line code change, not a round trip to Blender.
2. **Small build size.** No `.fbx` or `.obj` files to ship. The meshes are generated at startup and disposed on exit.
3. **Consistency.** All sizes are defined as constants in one place (`LabBench.cs`), so the bench, the atoms, the bell jar and the zone rings always match. If we change `JarRadius`, everything that depends on it updates automatically.

**Interactive elements on the bench:**

The bench is not just a static surface — it responds to what the user is doing:
- **Jar guide:** when there are completed molecules on the BUILD zone that have not been placed in the jar yet, a floating label appears above the jar saying "Drop H₂ / O₂ here ▼" with a bobbing arrow. The jar rim also pulses gently.
- **Jar lift:** when the user drags a molecule over the jar, the bell jar lifts up like a lid (2.8 cm), and the rim turns white. When the molecule is released, it flies into the jar along an arc, and the jar settles back down. The progress counter pops briefly to show the update.
- **Condition tool dock:** a marked position beside the jar where condition tools (e.g. the spark generator) snap into place. Wires run from the tool to two small port terminals on the jar base.

*[Figure 3.1b – Screenshot showing jar lifting as a molecule is dragged over it]*

**Vessel switching:**

Different experiments use different containers. Experiment 01 (hydrogen combustion) uses the bell jar; Experiment 02 (electrolysis) uses an electrolysis cell with two collecting tubes. We handle this with a `SetVessel()` method that shows the correct vessel and hides the others. All vessels are built at startup but only one is visible at a time:

```csharp
public void SetVessel(VesselKind kind)
{
    Vessel = kind;
    bool cell = kind == VesselKind.ElectrolysisCell && Cell != null;
    if (bellJar != null) bellJar.gameObject.SetActive(!cell);
    if (Cell != null) Cell.gameObject.SetActive(cell);
    // ...
}
```

This keeps the bench code experiment-agnostic — it does not know which reaction is running, only which vessel shape to show.

---

## 3.2 Challenge: Transparent Material Rendering Order

**Symptom:**
After we added the glass slab and the bell jar, we noticed that the atom labels (floating chemical symbols like "H" and "O") sometimes disappeared behind the glass surface. Looking from certain angles, the glass would cover the labels completely, even though the atoms were clearly sitting on top of the bench.

*[Figure 3.2a – Screenshot: atom labels hidden behind the glass slab]*

**Analysis:**
In URP (Universal Render Pipeline), transparent materials are rendered back-to-front by their render queue value. All transparent materials default to queue 3000. When the glass slab and the atom labels both sit at queue 3000, the draw order depends on which object's centre is closer to the camera — which changes as the phone moves. This is a known limitation of real-time transparency rendering: there is no perfect automatic sort for overlapping transparent surfaces.

What made this harder to fix is that **URP re-derives the render queue** from its own `_QueueOffset` property whenever it validates a material (e.g. when re-importing or when the material inspector opens). So simply setting `material.renderQueue` in code was not enough — URP would reset it.

**Solution:**

We assigned explicit render queue values to each transparent material and set URP's `_QueueOffset` property to match, so URP's own validation keeps our intended order:

```csharp
// URP re-derives the queue from _QueueOffset (-50..50 around 3000),
// so the offset is what keeps the glass behind atom labels and
// the bell jar in front of them.
if (transparent)
    material.SetFloat("_QueueOffset", Mathf.Clamp(queue - 3000, -50, 50));
material.renderQueue = queue;
```

The final render order we settled on:

| Material | Queue | Why |
|----------|-------|-----|
| Glow (edge, zone rings) | 2000 | Opaque, drawn first |
| Jar base | 2000 | Opaque, drawn first |
| Glass slab | 2950 | Behind everything that sits on the bench |
| Zone fill | 2960 | Slightly in front of the glass |
| Atom shadow | 2970 | On the glass, behind the atom |
| Bell jar glass | 3050 | In front of atoms, so it looks like they are inside |

*[Figure 3.2b – Screenshot: atom labels correctly visible on top of the glass slab]*

**Conclusion:**
When working with URP's transparent rendering, setting `renderQueue` alone is not reliable because URP can override it. We learned to always set `_QueueOffset` as well, which is the value URP actually preserves. We also learned that the order of transparent objects in AR needs careful manual control — the automatic depth sort that works for opaque objects does not apply, and even small queue differences (e.g. 2950 vs. 2970) matter.

---

## 3.3 Challenge: URP Debug UI Conflicting with Touch Input

**Symptom:**
On development builds running on the iPhone, the console kept logging two recurring errors:
- `'InputUpdateType.None' is not a valid update mask`
- `Already added touchscreen`

These did not crash the app, but they flooded the log and occasionally caused touch input to stutter.

**Analysis:**
We traced the errors to URP's `DebugManager`, which has a runtime debug UI (accessible by swiping three fingers on screen). This debug UI internally enables Unity's `EnhancedTouch` system when it initialises. Our AR touch handling also uses the Input System's touchscreen, and the two registrations conflicted.

**Solution (`RenderingDebuggerOff.cs`):**
Since we do not use URP's runtime debug UI, we disable it before the scene loads:

```csharp
// URP's Rendering Debugger enables EnhancedTouch in development builds, which logs
// "'InputUpdateType.None' is not a valid update mask" and "Already added touchscreen" on iOS.
public static class RenderingDebuggerOff
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Disable() => DebugManager.instance.enableRuntimeUI = false;
}
```

The `BeforeSceneLoad` timing is important — it must run before URP's own initialisation, otherwise the debug UI has already registered its touch handler. After this fix, the error messages stopped completely and touch input was smooth.

**Conclusion:**
This was a subtle conflict between two Unity systems (URP debug tools and the Input System) that only appeared on iOS device builds, not in the editor. We learned that URP adds hidden touch handlers in development builds, and that disabling unused subsystems early at startup can prevent hard-to-diagnose input issues.

---

## 3.4 Testing

We wrote a mesh validation test (`LabMeshesTests.cs`) to ensure the procedurally generated bench matches its intended dimensions:

```csharp
[Test]
public void BenchSlabMatchesTheAgreedSize()
{
    var slab = new LabMeshes.Builder()
        .Prism(LabMeshes.RoundedRect(0.36f, 0.22f, 0.028f, 0.012f), 0.012f)
        .ToMesh("slab");
    var size = slab.bounds.size;
    Assert.That(size.x, Is.EqualTo(0.36f).Within(1e-4f));
    Assert.That(size.y, Is.EqualTo(0.012f).Within(1e-4f));
    Assert.That(size.z, Is.EqualTo(0.22f).Within(1e-4f));
    Assert.That(slab.bounds.min.y, Is.EqualTo(0f).Within(1e-5f),
        "The bench sits on the real table, not inside it.");
}
```

The last assertion ("sits on the real table, not inside it") checks that the bottom of the bench mesh is at y = 0, which is the real table surface. If the mesh accidentally extended below zero, the glass slab would clip into the real table, breaking the AR illusion.

*[Figure 3.4 – Unity Test Runner showing the mesh test passing]*

---

## 3.5 Design Insight

Looking back at this phase, we see two interesting cross-disciplinary connections:

1. **AR illusion requires physical plausibility.** In a normal 3D app, it does not matter if a table mesh extends a few millimetres below the ground plane — the user would never notice. But in AR, the virtual bench sits on a real table that the user can see and touch. If the glass slab clips below the real surface by even a millimetre, the illusion breaks: it looks like the bench is sinking into the table. This is why we wrote a test specifically for `bounds.min.y == 0`. The constraint comes from AR, but it shows up as a mesh-generation requirement, which is a completely different domain.

2. **Procedural geometry as a teaching tool trade-off.** We chose procedural meshes over imported 3D models for speed and consistency. The trade-off is that our bench looks clean and functional, but not photorealistic — there are no textures, no scratches, no wood grain. For a teaching app this turned out to be an advantage: the simplified look makes the BUILD and REACTION labels, the atom colours and the bell jar shape stand out clearly, without visual noise competing for the student's attention. A realistic wooden bench with detailed glassware might look impressive, but would make it harder for a 13-year-old to quickly find where to drag an atom.

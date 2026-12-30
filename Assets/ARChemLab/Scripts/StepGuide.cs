using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ARChemLab
{
    // "What do I do next?" for every experiment. A step bar under the experiment brief names the one action to
    // take ("STEP 3 / 9  Drag one H atom onto another H atom"). When that action is on a button, card or tab,
    // it gets a glowing frame and a bouncing arrow, and after a few seconds without a touch a ghost fingertip
    // taps it. The AR view itself carries no marks: the bar is the one place for instructions, the scanner's
    // hints included. The step is worked out from the lab's state each frame, so it follows whatever the
    // learner actually does.
    public sealed class StepGuide : MonoBehaviour
    {
        private const float IdleSeconds = 6f;
        private const float DemoSeconds = 2f;
        // The row above the step bar ("Player 2 is operating", Your turn) is only used at a shared table.
        private const float TableRow = 72f;
        private static readonly Color Mint = LabTheme.Orange;

        [SerializeField] private LabAtoms atoms;
        [SerializeField] private LabConditions conditions;
        [SerializeField] private TrayTabs tabs;
        [SerializeField] private ElementSelectionUI chemicals;
        [SerializeField] private RectTransform layer;
        [SerializeField] private Image bar;
        [SerializeField] private TMP_Text stepLabel;
        [SerializeField] private TMP_Text instruction;
        [SerializeField] private TMP_FontAsset font;

        private struct Target
        {
            public RectTransform Rect;
            public Vector3? World;
            public float Radius;
            public bool Valid => Rect != null || World.HasValue;
            public static Target Of(RectTransform rect) => new Target { Rect = rect };
            public static Target At(Vector3 world, float radius) => new Target { World = world, Radius = radius };
        }

        private struct Step
        {
            public int Index, Total;
            public string Text;
            public Target Highlight;
            public Target DragTo;
            public bool HasDrag => DragTo.Valid;
        }

        private Image frame, finger;
        private LabSurfaceScanner scanner;
        private SharedLab shared;
        private RectTransform observations;
        private Vector2 barPlace, observationsPlace;
        private TMP_Text arrow;
        private Color barColor;
        private int lastIndex = -1;
        private string lastText;
        private float flash;
        private float lastTouch;
        private float demo;

        private void Awake()
        {
            barColor = bar.color;
            shared = FindFirstObjectByType<SharedLab>(FindObjectsInactive.Include);
            var list = FindFirstObjectByType<ObservationsUI>(FindObjectsInactive.Include);
            observations = list != null ? list.Card : null;
            barPlace = bar.rectTransform.anchoredPosition;
            if (observations != null) observationsPlace = observations.anchoredPosition;
            CloseGap();
            // The scanner's hints move into the step bar instead of floating over the camera view.
            scanner = FindFirstObjectByType<LabSurfaceScanner>(FindObjectsInactive.Include);
            if (scanner != null) scanner.HideHintLabel();
            frame = Overlay("Guide frame", FrameSprite());
            frame.type = Image.Type.Sliced;
            finger = Overlay("Guide finger", FingerSprite());
            arrow = new GameObject("Guide arrow", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            Centre(arrow.rectTransform);
            arrow.font = font;
            arrow.fontSize = 46;
            arrow.alignment = TextAlignmentOptions.Center;
            arrow.color = Mint;
            arrow.text = "▼";
            arrow.raycastTarget = false;
            arrow.rectTransform.sizeDelta = new Vector2(80, 60);
            HideMarks();
            lastTouch = Time.unscaledTime;
        }

        // Working alone, the step bar and the observations move up into the empty shared-table row.
        private void CloseGap()
        {
            var up = new Vector2(0f, shared != null && shared.Sharing ? 0f : TableRow);
            bar.rectTransform.anchoredPosition = barPlace + up;
            if (observations != null) observations.anchoredPosition = observationsPlace + up;
        }

        private void Update()
        {
            CloseGap();
            var touch = Touchscreen.current?.primaryTouch;
            if (touch != null && touch.press.isPressed)
            {
                lastTouch = Time.unscaledTime;
                demo = 0f;
            }

            var step = Evaluate();
            bar.gameObject.SetActive(step.HasValue);
            if (!step.HasValue)
            {
                HideMarks();
                return;
            }
            var s = step.Value;
            stepLabel.text = $"STEP {s.Index} / {s.Total}";
            // Someone watching a shared table sees the same step, under the name of whoever is doing it.
            bool watching = atoms.Blocked && s.Index > 1;
            instruction.text = watching ? $"<color=#D9603A>Watching {atoms.WatchingWhom()}  ·</color>  {s.Text}" : s.Text;
            // Each completed step flashes the bar mint, so progress is felt, not just read.
            if (s.Index > lastIndex && lastIndex > 0) flash = 1f;
            if (s.Index != lastIndex || s.Text != lastText)
            {
                lastIndex = s.Index;
                lastText = s.Text;
                lastTouch = Time.unscaledTime; // a new step gets a fresh idle timer before any demo
            }
            flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 1.6f);
            bar.color = Color.Lerp(barColor, LabTheme.Butter, flash);

            if (watching)
            {
                HideMarks();
                return;
            }
            ShowHighlight(s.Highlight);
            ShowDemo(s);
        }

        // ---- Which step is it? -------------------------------------------------------------------------

        private Step? Evaluate()
        {
            var experiment = atoms != null ? atoms.Experiment : null;
            var bench = atoms != null ? atoms.Bench : null;
            if (experiment == null || bench == null)
                return null;
            bool pour = experiment.supply == ReactantSupply.PourLiquid;
            bool weigh = experiment.vessel == VesselKind.Balance;
            bool flask = experiment.vessel == VesselKind.Flask;
            bool cylinder = experiment.vessel == VesselKind.Cylinder;
            int total = cylinder ? 9 : flask ? 8 : pour ? 7 : 9;
            if (!bench.IsReady)
                return Make(1, total, scanner != null && !string.IsNullOrEmpty(scanner.Hint) ? scanner.Hint
                    : "Aim at the tabletop and hold still to place the lab.", default);
            if (cylinder)
                return CylinderStep(total, experiment, bench);
            if (atoms.Phase == LabPhase.Done)
                return Make(total, total, "Done! Read the result card below.", default);
            if (atoms.Phase == LabPhase.Reacting)
                return Make(total - 1, total, weigh ? "Watch the nail, the colour and the balance reading."
                    : flask ? "Watch the circle: H<sup>+</sup> + OH<sup>\u2212</sup> \u2192 H<sub>2</sub>O." : "Watch the reaction closely.", Vessel(bench));
            if (weigh)
                return WeighStep(total, experiment);
            if (flask)
                return FlaskStep(total, experiment);

            int k = 2;
            if (!pour)
            {
                foreach (var element in ChemistryRules.Elements(experiment))
                {
                    int need = ChemistryRules.RequiredAtoms(experiment, element), have = atoms.Count(element);
                    if (have < need)
                        return PickAndUse(k, total, TrayTab.Elements, element, element.elementName,
                            $"Tap Add {element.elementName.ToLowerInvariant()} atom  ({have}/{need})");
                }
                k++;
                if (!atoms.ReactantsBuilt)
                    return Bond(k, total, experiment, bench);
                k++;
                if (!atoms.AllInJar)
                    return Load(k, total, experiment, bench);
                k++;
            }
            else
            {
                if (!atoms.AllInJar)
                {
                    if (atoms.IsPouring)
                        return Make(k, total, $"Pouring {experiment.supplyName}...", Vessel(bench));
                    var substance = experiment.PouredSubstance;
                    return PickAndUse(k, total, TrayTab.Substances, substance, substance.moleculeName,
                        $"Tap Pour {experiment.supplyName}");
                }
                k++;
            }

            if (!atoms.HasObserved)
                return Make(k, total, "Watch the reaction vessel: does anything happen?", Vessel(bench));
            k++;

            var tool = conditions != null ? conditions.ActiveTool : null;
            bool wrongTried = tool != null && tool.Condition != experiment.requiredCondition && atoms.WrongTries > 0;
            if (!atoms.ToolReady || wrongTried)
                return Condition(k, total, experiment, bench, wrongTried);
            k++;
            return Make(k, total, $"Press the button on the {tool.Condition.toolName.ToLowerInvariant()}.",
                Target.At(tool.Control.transform.position, 0.025f));
        }

        // Weighing: nail on the pan, solution in the beaker, record the mass, then the nail goes in.
        private Step WeighStep(int total, ExperimentDefinition experiment)
        {
            int k = 2;
            var piece = experiment.solidPiece;
            if (!atoms.PieceOnPan && piece != null)
                return PickAndUse(k, total, TrayTab.Elements, piece, piece.elementName, $"Tap Add {experiment.solidName}");
            k++;
            if (!atoms.SolutionIn)
            {
                if (atoms.IsPouring)
                    return Make(k, total, $"Pouring {experiment.supplyName}...", default);
                var substance = experiment.PouredSubstance;
                return PickAndUse(k, total, TrayTab.Substances, substance, substance.moleculeName, $"Tap Pour {experiment.supplyName}");
            }
            k++;
            if (!atoms.MassRecorded)
                return Make(k, total, "Tap Record mass: note the reading before the reaction.", Target.Of(chemicals.MainButton));
            k++;
            return Make(k, total, $"Drag the {experiment.solidName} into the beaker, or tap the button below.", Target.Of(chemicals.MainButton));
        }

        // Neutralisation: base in, indicator in, dropper filled, then acid drop by drop to the colour change.
        private Step FlaskStep(int total, ExperimentDefinition experiment)
        {
            int k = 2;
            if (!atoms.BaseIn)
            {
                if (atoms.IsPouring)
                    return Make(k, total, $"Pouring {experiment.supplyName}...", default);
                var substance = experiment.PouredSubstance;
                return PickAndUse(k, total, TrayTab.Substances, substance, substance.moleculeName, $"Tap Pour {experiment.supplyName}");
            }
            k++;
            var indicator = experiment.indicator;
            if (!atoms.IndicatorIn && indicator != null)
                return PickAndUse(k, total, TrayTab.Substances, indicator, indicator.moleculeName, "Tap Add 2 drops: the indicator shows acid or base by colour.");
            k++;
            var acid = experiment.dropwise;
            if (!atoms.DropperFilled && acid != null)
                return PickAndUse(k, total, TrayTab.Substances, acid, acid.moleculeName, "Tap Fill the dropper.");
            k++;
            int drops = atoms.Drops;
            string count = drops == 1 ? "1 drop" : $"{drops} drops";
            if (!atoms.EndpointReached)
                return Make(k, total, drops == 0 ? "Tap Add a drop. Hold it for a steady drip."
                    : TitrationCurve.PinkAt(atoms.Ph) < 0.92f ? $"The pink is fading: one drop at a time now.  ({count})"
                    : $"Add acid drop by drop and watch the colour.  ({count})", Target.Of(chemicals.MainButton));
            k++;
            var finish = Target.Of(chemicals.FinishButton);
            return Make(k, total, atoms.DropperEmpty ? "Dropper empty: too much acid. Tap Finish, then Try again."
                : atoms.Overshot ? $"Too far: acidic now (pH {atoms.Ph:0.0}). Tap Finish, then Try again."
                : "Colourless: neutral, pH 7. Stop adding acid and tap Finish.", finish);
        }

        // Elephant toothpaste: peroxide in, soap in, watch, bring the catalyst, pour it, watch, test the gas.
        private Step CylinderStep(int total, ExperimentDefinition experiment, LabBench bench)
        {
            if (atoms.Phase == LabPhase.Done)
                return Make(total, total, "Done! Read the result card below.", default);
            if (atoms.Phase == LabPhase.Reacting)
            {
                if (atoms.GasTested)
                    return Make(total - 1, total, $"Watch the glowing splint {atoms.SplintSpot}.", Vessel(bench));
                if (atoms.CanTestGas)
                    return Make(total - 1, total, $"Tap Test the gas: hold a glowing splint {atoms.SplintSpot}.", Target.Of(chemicals.MainButton));
                return Make(total - 2, total, $"Watch the {(atoms.NoFoam ? "bubbles" : "foam")}, the thermometer and the circle.", Vessel(bench));
            }
            int k = 2;
            if (!atoms.AllInJar)
            {
                if (atoms.IsPouring)
                    return Make(k, total, $"Pouring {experiment.supplyName}...", Vessel(bench));
                var substance = experiment.PouredSubstance;
                return PickAndUse(k, total, TrayTab.Substances, substance, substance.moleculeName, $"Tap Pour {experiment.supplyName}");
            }
            k++;
            var soap = experiment.additive;
            if (soap != null && !atoms.SoapIn)
                return PickAndUse(k, total, TrayTab.Substances, soap, soap.moleculeName,
                    $"Tap Add {soap.moleculeName.ToLowerInvariant()}: it will trap any gas in bubbles.");
            k++;
            if (!atoms.HasObserved)
                return Make(k, total, "Watch the cylinder: does anything happen?", Vessel(bench));
            k++;
            var tool = conditions != null ? conditions.ActiveTool : null;
            bool wrongTried = tool != null && tool.Condition != experiment.requiredCondition && atoms.WrongTries > 0;
            if (!atoms.ToolReady || wrongTried)
                return Condition(k, total, experiment, bench, wrongTried);
            k++;
            return Make(k, total, tool is CatalystTool ? "Tap the catalyst beaker, or the button below, to pour it in. Stand back!"
                : $"Press the button on the {tool.Condition.toolName.ToLowerInvariant()}.", Target.Of(chemicals.MainButton));
        }

        // Open the right library, select the item, then use the main button: one instruction at a time.
        private Step PickAndUse(int k, int total, TrayTab tab, ScriptableObject item, string name, string useText)
        {
            if (tabs.Current != tab)
                return Make(k, total, $"Open {tab} to find {name}.", Target.Of(tabs.TabRect(tab)));
            if (chemicals.Selected != item)
            {
                chemicals.RevealCard(item);
                return Make(k, total, $"Select {name}.", Target.Of(chemicals.CardRect(item)));
            }
            return Make(k, total, useText, Target.Of(chemicals.MainButton));
        }

        private Step Bond(int k, int total, ExperimentDefinition experiment, LabBench bench)
        {
            foreach (var reactant in experiment.reactants)
            {
                var molecule = reactant.molecule;
                if (atoms.BuiltCount(molecule) >= reactant.count || molecule.atoms.Length != 2) continue;
                Atom a = FreeAtom(molecule.atoms[0], null), b = FreeAtom(molecule.atoms[1], a);
                if (a == null || b == null) continue;
                string text = molecule.atoms[0] == molecule.atoms[1]
                    ? $"Drag one {molecule.atoms[0].symbol} atom onto another {molecule.atoms[1].symbol} atom to make {molecule.formula}."
                    : $"Drag a {molecule.atoms[0].symbol} atom onto a {molecule.atoms[1].symbol} atom to make {molecule.formula}.";
                return Make(k, total, text, AtomTarget(a, bench), AtomTarget(b, bench));
            }
            return Make(k, total, "Drag matching atoms together to bond them.", default);
        }

        private Step Load(int k, int total, ExperimentDefinition experiment, LabBench bench)
        {
            foreach (var molecule in atoms.Molecules)
            {
                if (molecule.InJar) continue;
                int need = ChemistryRules.Needed(experiment, molecule.Definition);
                string text = $"Drag {molecule.Definition.formula} into the bell jar  ({atoms.InJarCount(molecule.Definition)}/{need})";
                var from = Target.At(molecule.Atoms[0].transform.position, molecule.Footprint);
                return Make(k, total, text, from, Vessel(bench));
            }
            return Make(k, total, "Drag the molecules into the bell jar.", Vessel(bench));
        }

        private Step Condition(int k, int total, ExperimentDefinition experiment, LabBench bench, bool swap)
        {
            var required = experiment.requiredCondition;
            if (tabs.Current != TrayTab.Conditions)
                return Make(k, total, swap
                    ? $"Not that one. Open Conditions and swap in the {required.toolName.ToLowerInvariant()}."
                    : $"Open Conditions: this reaction needs {experiment.condition.ToLowerInvariant()}.",
                    Target.Of(tabs.TabRect(TrayTab.Conditions)));
            RectTransform card = null;
            foreach (var c in FindObjectsByType<ConditionCard>(FindObjectsSortMode.None))
                if (c.Condition == required) card = (RectTransform)c.transform;
            var dock = Target.At(bench.transform.TransformPoint(LabBench.ToolDock) + bench.transform.up * 0.01f, 0.03f);
            return Make(k, total, $"Drag the {required.toolName.ToLowerInvariant()} up next to the reaction vessel.",
                Target.Of(card), dock);
        }

        private Atom FreeAtom(ElementDefinition element, Atom not)
        {
            foreach (var atom in atoms.Atoms)
                if (atom != not && atom.MoleculeModel == null && atom.Element == element) return atom;
            return null;
        }

        private static Target AtomTarget(Atom atom, LabBench bench)
            => Target.At(atom.transform.position + bench.transform.up * atom.Radius, atom.Radius * 1.6f);

        private static Target Vessel(LabBench bench)
            => Target.At(bench.ReactionZone + bench.transform.up * 0.06f, 0.07f);

        private static Step Make(int index, int total, string text, Target highlight, Target dragTo = default)
            => new Step { Index = index, Total = total, Text = text, Highlight = highlight, DragTo = dragTo };

        // ---- Drawing -----------------------------------------------------------------------------------

        private void ShowHighlight(Target target)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            frame.enabled = arrow.enabled = false;
            // Only on-screen controls (tabs, cards, buttons) are marked; the AR view itself stays clean,
            // and the step bar names what to do there.
            if (target.Rect == null || !ToLayer(target, out var centre, out var size))
                return;
            float bob = Mathf.Sin(Time.unscaledTime * 4f) * 8f;
            frame.enabled = true;
            frame.rectTransform.anchoredPosition = centre;
            frame.rectTransform.sizeDelta = size + Vector2.one * (18f + 8f * pulse);
            frame.color = new Color(Mint.r, Mint.g, Mint.b, 0.55f + 0.45f * pulse);
            arrow.rectTransform.anchoredPosition = centre + Vector2.up * (size.y * 0.5f + 46f + bob);
            arrow.enabled = true;
        }

        // After a few idle seconds the fingertip shows the move: a tap on the target, or a drag from it to the goal.
        private void ShowDemo(Step step)
        {
            bool idle = Time.unscaledTime - lastTouch > IdleSeconds;
            // The fingertip only taps on-screen controls; it never moves over the AR view.
            if (!idle || step.Highlight.Rect == null || step.HasDrag || !ToLayer(step.Highlight, out var from, out _))
            {
                finger.enabled = false;
                return;
            }
            demo = (demo + Time.unscaledDeltaTime / DemoSeconds) % 1f;
            var to = from;
            if (step.HasDrag && !ToLayer(step.DragTo, out to, out _))
                to = from;
            finger.enabled = true;
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, demo));
            finger.rectTransform.anchoredPosition = step.HasDrag ? Vector2.Lerp(from, to, travel) : from;
            float press = demo < 0.15f ? demo / 0.15f : demo > 0.85f ? (1f - demo) / 0.15f : 1f;
            float tap = step.HasDrag ? 1f : 1f - 0.25f * Mathf.Sin(demo * Mathf.PI * 2f);
            finger.rectTransform.sizeDelta = Vector2.one * 72f * tap;
            finger.color = new Color(1f, 1f, 1f, 0.85f * press);
        }

        // Screen position (and size) of a target in the guide layer's coordinates.
        private bool ToLayer(Target target, out Vector2 centre, out Vector2 size)
        {
            centre = size = Vector2.zero;
            if (target.Rect != null)
            {
                if (!target.Rect.gameObject.activeInHierarchy) return false;
                var corners = new Vector3[4];
                target.Rect.GetWorldCorners(corners);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, RectTransformUtility.WorldToScreenPoint(null, corners[0]), null, out var min);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, RectTransformUtility.WorldToScreenPoint(null, corners[2]), null, out var max);
                centre = (min + max) * 0.5f;
                size = new Vector2(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y));
                return true;
            }
            var cam = Camera.main;
            if (cam == null) return false;
            var screen = cam.WorldToScreenPoint(target.World.Value);
            if (screen.z <= 0f) return false;
            var edge = cam.WorldToScreenPoint(target.World.Value + cam.transform.right * target.Radius);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out centre);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, edge, null, out var rim);
            size = Vector2.one * (rim - centre).magnitude * 2f;
            return true;
        }

        private void HideMarks()
        {
            frame.enabled = finger.enabled = false;
            arrow.enabled = false;
        }

        private Image Overlay(string name, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Centre(image.rectTransform);
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private void Centre(RectTransform rect)
        {
            rect.SetParent(layer, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        }

        // ---- Procedural sprites (no image assets needed) --------------------------------------------------

        // A rounded rectangle outline that slices cleanly to any size.
        private static Sprite FrameSprite()
        {
            const int size = 64, radius = 20, line = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d + 0.5f) * Mathf.Clamp01(d - (radius - line) + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        // A soft white fingertip with a darker rim, visible on any background.
        private static Sprite FingerSprite()
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude / r;
                float body = Mathf.Clamp01((0.78f - d) * 30f);
                float rim = Mathf.Clamp01((1f - d) * 30f) * (1f - body);
                byte shade = (byte)(rim > 0.01f ? 40 : 255);
                pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(Mathf.Max(body * 0.9f, rim * 0.7f) * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}

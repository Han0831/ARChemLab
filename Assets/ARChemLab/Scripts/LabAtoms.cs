using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ARChemLab
{
    // The learner's hands on the bench: add atoms, drag atoms and molecules, and bond matching atoms.
    // Every rule comes from the chosen experiment: which atoms (and how many) it needs, and which
    // pairs make one of its reactants. A pair that is not a reactant bounces apart with an explanation.
    public enum LabPhase { Building, Reacting, Done }

    public sealed class LabAtoms : MonoBehaviour
    {
        private const float Gap = 0.004f;
        private const float EdgeMargin = 0.006f;
        private const float BondReach = 0.022f;
        private const float BounceGap = 0.03f;

        [SerializeField] private LabBench bench;
        [SerializeField] private Material shadowMaterial;
        [SerializeField] private Material glowMaterial;
        [SerializeField] private Material bondMaterial;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private LabConditions conditions;

        private readonly List<Atom> atoms = new List<Atom>();
        private readonly List<Molecule> molecules = new List<Molecule>();
        private readonly Dictionary<MoleculeDefinition, int> built = new Dictionary<MoleculeDefinition, int>();
        private readonly Dictionary<MoleculeDefinition, int> inJar = new Dictionary<MoleculeDefinition, int>();
        private readonly List<Molecule> jarMolecules = new List<Molecule>();
        private LabMeshKit kit;
        private Transform scatter;
        private ILabPiece dragged;
        private Vector3 grabOffset;

        public ExperimentDefinition Experiment { get; private set; }
        public IReadOnlyList<Atom> Atoms => atoms;
        public IReadOnlyList<Molecule> Molecules => molecules;
        // Teaching feedback for the panel under the Add button.
        public event Action<string> Message;
        public event Action<ExperimentDefinition> ExperimentChanged;
        // Raised once every reactant molecule is inside the bell jar.
        public event Action ReadyToReact;
        public bool AllInJar { get; private set; }
        public LabPhase Phase { get; private set; }
        // True once the learner has watched the mixture do nothing and the right condition tool is connected.
        public bool IgniterReady { get; private set; }
        // The learner has watched the unreacted mixture and now needs to bring in the condition.
        public bool NeedsCondition => AllInJar && observed && !IgniterReady;
        private const float ObserveSeconds = 3.5f;
        private float allInJarSince;
        private bool observed;
        // For the step guide.
        public bool HasObserved => observed;
        public bool IsPouring => pouring;
        public bool ReactantsBuilt => Experiment != null && AllReactantsBuilt();
        public int BuiltCount(MoleculeDefinition molecule) => built.TryGetValue(molecule, out int n) ? n : 0;
        public int InJarCount(MoleculeDefinition molecule) => inJar.TryGetValue(molecule, out int n) ? n : 0;
        public LabBench Bench => bench;
        private bool rejecting;
        // A connected tool may be pressed now (right or wrong condition: the learner gets to try).
        public bool ToolReady { get; private set; }
        public int WrongTries { get; private set; }
        public ConditionDefinition ToolCondition => conditions != null && conditions.ActiveTool != null ? conditions.ActiveTool.Condition : null;
        private bool pouring;

        // Weighing experiments (the balance): the solid piece goes on the pan, the solution into the beaker,
        // the learner records the mass, then drops the piece in; the reaction runs without a condition.
        public bool UsesBalance => Experiment != null && Experiment.vessel == VesselKind.Balance;
        public bool PieceOnPan { get; private set; }
        public bool SolutionIn { get; private set; }
        public bool MassRecorded { get; private set; }
        public float MassBefore { get; private set; }
        public float MassAfter { get; private set; }
        public bool CanRecordMass => UsesBalance && Phase == LabPhase.Building && PieceOnPan && SolutionIn && !MassRecorded && bench.Balance.NailOnPan;
        public bool CanDropPiece => UsesBalance && Phase == LabPhase.Building && MassRecorded && !AllInJar;
        private bool draggingNail;

        // Drop-by-drop experiments (the flask): base poured in, indicator added, dropper filled, then acid
        // goes in a drop at a time until the indicator's colour is gone.
        public bool UsesFlask => Experiment != null && Experiment.vessel == VesselKind.Flask;
        public bool BaseIn { get; private set; }
        public bool IndicatorIn { get; private set; }
        public bool DropperFilled { get; private set; }
        public int Drops { get; private set; }
        public bool EndpointReached => Drops >= TitrationCurve.EndpointDrops;
        public bool Overshot => Drops > TitrationCurve.EndpointDrops;
        public float Ph => TitrationCurve.PhAfter(Drops);
        public bool CanTitrate => UsesFlask && Phase == LabPhase.Building && DropperFilled;
        // Only three drops past the endpoint fit in the dropper; then it is empty and the run counts as overshot.
        public bool DropperEmpty => Drops >= TitrationCurve.DropperDrops;
        // The learner decides when the titration is done, and can only once the colour has gone.
        public bool CanFinish => UsesFlask && Phase == LabPhase.Building && EndpointReached;
        public int OvershootDrops => Mathf.Max(0, Drops - TitrationCurve.EndpointDrops);
        private bool fadeSeen;
        private float bulbPressed = -1f;
        private float bulbRepeat;
        // The foaming cylinder: hydrogen peroxide poured in, dish soap added, then the catalyst. Afterwards the
        // learner tests the gas with a glowing splint.
        public bool UsesCylinder => Experiment != null && Experiment.vessel == VesselKind.Cylinder;
        public bool SoapIn { get; private set; }
        public bool CanAddSoap => UsesCylinder && Phase == LabPhase.Building && AllInJar && !SoapIn && Experiment.additive != null;
        public bool GasReady { get; private set; }
        public bool GasTested { get; private set; }
        public bool CanTestGas => UsesCylinder && Phase == LabPhase.Reacting && GasReady && !GasTested;
        // The catalyst went in without soap: plenty of gas, but no foam.
        public bool NoFoam { get; private set; }

        // The observations list is shown once something is in the vessel.
        public bool ShowObservations => AllInJar || Phase != LabPhase.Building || (UsesFlask && BaseIn);

        // A line for the result card that only some experiments have: the masses, or the drops and the pH.
        public string ResultNote
        {
            get
            {
                const string mint = "<color=#2B93AC>";
                if (UsesBalance && MassRecorded)
                    return $"{mint}<b>MASS</b></color>     before {MassBefore:0.00} g     after {MassAfter:0.00} g     " +
                        (Mathf.Approximately(MassBefore, MassAfter) ? mint + "unchanged</color>" : "") + "\n";
                if (UsesCylinder && GasTested)
                    return $"{mint}<b>TEMPERATURE</b></color>     {FoamSet.StartTemperature:0} \u00B0C  \u2192  {bench.Foam.Temperature:0} \u00B0C     " +
                        (NoFoam ? "<color=#C93638><b>no soap, no foam: try again</b></color>" : mint + "<b>gas: oxygen, the splint relit</b></color>") + "\n";
                if (UsesFlask && Drops > 0)
                    return $"{mint}<b>ACID ADDED</b></color>     {Drops} drops     pH {Ph:0.0}     " +
                        (Overshot ? $"<color=#C93638><b>overshot by {OvershootDrops}: try again</b></color>" : mint + "<b>neutral: well done</b></color>") + "\n";
                return "";
            }
        }
        // Raised as each of the experiment's observations appears (index into Experiment.observations).
        public event Action<int> Observed;
        // Raised when the lab is cleared for another run.
        public event Action Cleared;

        // Lets other parts of the lab (the conditions library) speak through the same feedback line.
        public void Say(string text) => Message?.Invoke(text);
        // Raised when the reaction animation has finished and the products are in the jar.
        public event Action Reacted;
        // A learner's own wrong move on this phone (never one carried out for someone else at a shared table):
        // a wrong condition or a pair of atoms that is not a reactant. Used for the score.
        public event Action Mistake;
        // A drop past the endpoint added on this phone.
        public event Action Overshoot;

        private void Awake()
        {
            kit = new LabMeshKit(shadowMaterial, glowMaterial, bondMaterial, font);
        }

        public void SetExperiment(ExperimentDefinition experiment)
        {
            Experiment = experiment;
            if (bench != null)
                bench.SetVessel(experiment.vessel);
            RefreshBench();
            ExperimentChanged?.Invoke(experiment);
        }

        public int Count(ElementDefinition element)
        {
            int count = 0;
            foreach (var atom in atoms)
                if (atom.Element == element) count++;
            return count;
        }

        // ---- A shared table ------------------------------------------------------------------------------------
        // Every action goes through Do: someone who is only watching cannot act, and what did happen is passed
        // on so the other phones can carry it out too. The remote flag marks an action that came from them.
        public Func<string> WatchingWhom;
        public event Action<LabAction> Acted;
        private bool remote;
        private int acting;
        public bool Blocked => !remote && WatchingWhom != null && !string.IsNullOrEmpty(WatchingWhom());
        public string WatchNote => $"Watching {(WatchingWhom != null ? WatchingWhom() : "")}. Ask for control to take a turn.";

        public string Do(LabAction action, Func<string> core, bool always = false)
        {
            if (acting > 0) return core();
            if (Blocked)
            {
                Message?.Invoke(WatchNote);
                return WatchNote;
            }
            string before = Signature(), result;
            acting++;
            try { result = core(); }
            finally { acting--; }
            if (!remote && (always || Signature() != before))
                Acted?.Invoke(action);
            return result;
        }

        // Carries out another phone's action here.
        public void Remotely(Action core)
        {
            remote = true;
            try { core(); }
            finally { remote = false; }
        }

        // Changes whenever an action has been accepted.
        private string Signature() => $"{atoms.Count} {molecules.Count} {PieceOnPan} {pouring} {SolutionIn} {BaseIn} {IndicatorIn} " +
            $"{DropperFilled} {Drops} {MassRecorded} {AllInJar} {Phase} {rejecting} {SoapIn} {GasTested}";

        // Whether another phone's action can be carried out yet, or an animation here must finish first.
        public bool CanCarryOut(LabAction action)
        {
            if (action.Clears) return true;
            if (bench == null || !bench.IsReady) return false;
            switch (action.kind)
            {
                case "Record": return CanRecordMass;
                case "DropPiece": return CanDropPiece;
                case "Drip": return CanTitrate && bench.Titration.DropperReady;
                case "Finish": return CanFinish;
                case "Test": return CanTestGas;
                case "Operate": return ToolReady && !rejecting;
                case "Use":
                    if (Experiment == null) return false;
                    if (Experiment.indicator != null && action.name == Experiment.indicator.name) return BaseIn;
                    if (Experiment.dropwise != null && action.name == Experiment.dropwise.name) return bench.Titration.IndicatorFinished;
                    if (Experiment.additive != null && action.name == Experiment.additive.name) return AllInJar && !pouring;
                    return true;
                default: return true;
            }
        }

        private void TryIndex(ILabPiece piece, out int kind, out int index)
        {
            kind = piece is Atom ? 1 : 2;
            index = piece is Atom atom ? atoms.IndexOf(atom) : molecules.IndexOf((Molecule)piece);
        }

        private ILabPiece PieceAt(int kind, int index)
        {
            if (kind == 1 && index >= 0 && index < atoms.Count && atoms[index].MoleculeModel == null) return atoms[index];
            if (kind == 2 && index >= 0 && index < molecules.Count && !molecules[index].InJar) return molecules[index];
            return null;
        }

        // What this learner is carrying right now, so others can see it move.
        public bool Carrying(out int kind, out int index, out Vector3 at)
        {
            kind = index = 0;
            at = default;
            if (dragged != null)
            {
                TryIndex(dragged, out kind, out index);
                at = dragged.RestPosition;
            }
            else if (draggingNail)
            {
                kind = 3;
                at = bench.transform.InverseTransformPoint(bench.Balance.NailPoint);
            }
            return kind != 0;
        }

        public void ShowCarried(int kind, int index, Vector3 at)
        {
            if (Phase != LabPhase.Building || bench == null || !bench.IsReady) return;
            if (kind == 3)
            {
                if (UsesBalance && MassRecorded && !AllInJar) bench.Balance.HoldNail(bench.transform.TransformPoint(at));
                return;
            }
            var piece = PieceAt(kind, index);
            if (piece == null) return;
            piece.SetDragging(true);
            piece.MoveTo(at);
        }

        // The other learner stopped carrying without an action (the nail went back to the pan).
        public void StopCarried(int kind, int index)
        {
            if (kind == 3)
            {
                if (UsesBalance && !AllInJar && bench.Balance.NailHeld) bench.Balance.ReturnNail();
                return;
            }
            PieceAt(kind, index)?.SetDragging(false);
        }

        public void SetDownRemotely(LabAction action)
        {
            var piece = PieceAt(action.piece, action.index);
            if (piece == null) return;
            piece.SetDragging(false);
            piece.MoveTo(action.at);
            SetDown(piece);
        }

        // Returns the feedback line shown under the Add button.
        public string Add(ElementDefinition element) => Do(new LabAction("Add", element.name), () => AddNow(element));
        private string AddNow(ElementDefinition element)
        {
            if (bench == null || !bench.IsReady || Experiment == null)
                return "Lock a tabletop first to place the lab.";
            if (Phase != LabPhase.Building)
                return "The reaction has run. Tap Try again to build it once more.";
            if (element == Experiment.solidPiece)
                return PlacePiece();
            if (Experiment.supply == ReactantSupply.PourLiquid)
                return Pour();
            int need = ChemistryRules.RequiredAtoms(Experiment, element);
            string reactants = ChemistryRules.Formula(Experiment.reactants);
            if (need == 0)
                return $"{element.elementName} is not used in {reactants}.";
            int have = Count(element);
            if (have >= need)
                return $"{need} {element.symbol} atoms is enough: {reactants} needs exactly {need}.";
            if (!TryFindFreeSpot(element.atomRadius, out var spot))
                return "The bench is full. Drag some atoms or molecules closer together first.";

            atoms.Add(Atom.Create(element, bench.transform, spot, kit));
            have++;
            if (AllAtomsAdded())
                return "All atoms are here. Drag two matching atoms together to bond them.";
            var target = MoleculeContaining(element);
            return target != null
                ? $"{element.elementName} atom {have}/{need}. Two {element.symbol} atoms bond to make {target.formula}."
                : $"{element.elementName} atom {have}/{need}.";
        }

        private bool AllAtomsAdded()
        {
            foreach (var element in ChemistryRules.Elements(Experiment))
                if (Count(element) < ChemistryRules.RequiredAtoms(Experiment, element)) return false;
            return true;
        }

        private MoleculeDefinition MoleculeContaining(ElementDefinition element)
        {
            foreach (var reactant in Experiment.reactants)
                if (reactant.molecule.CountOf(element) > 0) return reactant.molecule;
            return null;
        }

        private void Update()
        {
            if (bench == null || !bench.IsReady)
            {
                CancelDrag();
                return;
            }
            if (Phase != LabPhase.Building)
            {
                bench.SetJarGuide(null, false, false);
                return;
            }
            if (UsesBalance)
            {
                UpdateNailDrag();
                return;
            }
            if (UsesFlask)
            {
                UpdateFlask();
                return;
            }
            UpdateCondition();
            if (Blocked) CancelDrag();
            bool draggingMolecule = dragged is Molecule;
            bench.SetJarGuide(JarHint(), draggingMolecule, draggingMolecule && OverJar(dragged.RestPosition));
            if (Blocked) return;
            var touch = Touchscreen.current?.primaryTouch;
            var cam = Camera.main;
            if (touch == null || cam == null)
                return;
            var position = touch.position.ReadValue();
            var ray = cam.ScreenPointToRay(position);

            if (dragged == null)
            {
                if (!touch.press.wasPressedThisFrame || ScreenInput.IsOverUI(position))
                    return;
                Physics.SyncTransforms();
                if (!Physics.Raycast(ray, out var hit, 3f))
                    return;
                var tool = conditions != null ? conditions.ActiveTool : null;
                if (tool != null && hit.collider == tool.Control)
                {
                    if (ToolReady)
                        OperateTool();
                    else if (AllInJar && !observed)
                        Message?.Invoke("Watch first: does anything happen without a condition?");
                    else
                        Message?.Invoke($"The {tool.Condition.toolName} is connected. Get every reactant into the reaction vessel first.");
                    return;
                }
                var atom = hit.collider.GetComponentInParent<Atom>();
                if (atom == null || !atoms.Contains(atom) || !TryHitBench(ray, out var grabbed))
                    return;
                if (atom.Molecule != null && atom.Molecule.InJar)
                {
                    Message?.Invoke($"This {atom.Molecule.Definition.formula} is already inside the reaction vessel.");
                    return;
                }
                dragged = atom.Molecule != null ? atom.Molecule : (ILabPiece)atom;
                grabOffset = dragged.RestPosition - grabbed;
                dragged.SetDragging(true);
                return;
            }

            if (!touch.press.isPressed)
            {
                Drop();
                return;
            }
            if (TryHitBench(ray, out var local))
                dragged.MoveTo(ClampToBench(local + grabOffset, dragged.Footprint));
        }

        // "Drop H<sub>2</sub> / O<sub>2</sub> here" while built molecules wait on the bench; null otherwise.
        private string JarHint()
        {
            var waiting = new List<string>();
            foreach (var molecule in molecules)
                if (!molecule.InJar && !waiting.Contains(molecule.Definition.formula))
                    waiting.Add(molecule.Definition.formula);
            return waiting.Count == 0 ? null : "Drop " + string.Join(" / ", waiting) + " here";
        }

        private void CancelDrag()
        {
            if (dragged == null) return;
            dragged.SetDragging(false);
            dragged = null;
        }

        private void Drop()
        {
            var piece = dragged;
            CancelDrag();
            TryIndex(piece, out int kind, out int index);
            Do(new LabAction("Drag") { piece = kind, index = index, at = piece.RestPosition }, () => { SetDown(piece); return ""; }, true);
        }

        private void SetDown(ILabPiece piece)
        {
            if (OverJar(piece.RestPosition))
            {
                DropOnJar(piece);
                return;
            }
            if (piece is Atom atom && atom.Molecule == null && TryBond(atom))
                return;
            Separate(piece);
        }

        private static bool OverJar(Vector3 local) => Flat(local - LabBench.ReactionZoneCentre).magnitude < LabBench.JarRadius;

        // Only whole reactant molecules go into the jar; anything else is set down beside it with a reason.
        private void DropOnJar(ILabPiece piece)
        {
            if (piece is Molecule molecule)
            {
                var definition = molecule.Definition;
                inJar.TryGetValue(definition, out int count);
                int need = ChemistryRules.Needed(Experiment, definition);
                if (count < need)
                {
                    LoadIntoJar(molecule);
                    inJar[definition] = count + 1;
                    RefreshBench();
                    if (AllReactantsInJar())
                    {
                        AllInJar = true;
                        allInJarSince = Time.unscaledTime;
                        Message?.Invoke(IdleNote());
                        ReadyToReact?.Invoke();
                    }
                    else
                    {
                        Message?.Invoke($"{definition.formula} is in the bell jar ({count + 1}/{need}). " +
                            "Gas molecules spread out to fill their container.");
                    }
                    return;
                }
                Message?.Invoke($"The bell jar already holds enough {definition.formula}.");
            }
            else if (piece is Atom atom)
            {
                var target = MoleculeContaining(atom.Element);
                Message?.Invoke(target != null
                    ? $"Single atoms do not go in. Bond two {atom.Element.symbol} atoms into {target.formula} first."
                    : $"{atom.Element.elementName} is not part of this reaction.");
            }
            // Set it down just outside the jar, on the BUILD side.
            var outside = new Vector3(-1f, 0f, -0.35f).normalized * (LabBench.JarRadius + 0.012f + piece.Footprint);
            piece.MoveTo(ClampToBench(LabBench.ReactionZoneCentre + outside, piece.Footprint));
            Separate(piece);
        }

        // Molecules fill the jar so the learner, looking from the front, sees every one: low left,
        // middle right, high centre (where the dome is widest for the longest molecule), then a ring.
        private void LoadIntoJar(Molecule molecule)
        {
            int total = 0;
            foreach (var reactant in Experiment.reactants)
                total += reactant.count;
            JarSlot(jarMolecules.Count, total, out var offset, out float height, out float yaw);
            var slot = LabBench.ReactionZoneCentre + Vector3.up * LabBench.JarBaseHeight + offset;
            molecule.EnterJar(slot, height, yaw);
            bench.PlayJarLoad();
            jarMolecules.Add(molecule);
        }

        private static void JarSlot(int index, int total, out Vector3 offset, out float height, out float yaw)
        {
            if (total <= 3)
            {
                var front = new[]
                {
                    (new Vector3(-0.024f, 0, -0.006f), 0.028f, 25f),
                    (new Vector3(0.024f, 0, -0.006f), 0.048f, -25f),
                    (new Vector3(0f, 0, 0.012f), 0.074f, 0f),
                };
                var slot = total == 1 ? front[2] : front[index];
                (offset, height, yaw) = slot;
                return;
            }
            float angle = (90f + index * 360f / total) * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            offset = radial * 0.026f;
            height = Mathf.Lerp(0.026f, 0.076f, (float)index / (total - 1));
            var tangent = Vector3.Cross(Vector3.up, radial);
            yaw = Mathf.Atan2(-tangent.z, tangent.x) * Mathf.Rad2Deg;
        }

        // Mixed is not reacted: the learner first watches nothing happen, then must bring in the right
        // condition from the library; only then may the reaction be started.
        private void UpdateCondition()
        {
            if (!AllInJar)
                return;
            if (!observed && Time.unscaledTime - allInJarSince >= ObserveSeconds)
            {
                observed = true;
                var condition = Experiment.requiredCondition;
                if (conditions == null || !conditions.IsMet(condition))
                    Message?.Invoke($"Still nothing: the reaction needs its condition, {Experiment.condition.ToLowerInvariant()}. " +
                        $"Open Conditions and drag the {condition?.toolName ?? "tool"} next to the reaction vessel.");
            }
            bool toolReady = observed && conditions != null && conditions.ActiveTool != null && conditions.ActiveTool.IsDocked;
            bool ready = toolReady && conditions.IsMet(Experiment.requiredCondition);
            if (ready && !IgniterReady && !string.IsNullOrEmpty(Experiment.readyNote))
                Message?.Invoke(Experiment.readyNote);
            IgniterReady = ready;
            ToolReady = toolReady;
            conditions?.ActiveTool?.SetReady(toolReady && !rejecting);
        }

        // Ignite (or whatever the experiment's condition is): bonds break, the same atoms rearrange into
        // the products, and the learner watches what forms.
        public void React()
        {
            if (Phase != LabPhase.Building || !IgniterReady)
                return;
            StartCoroutine(UsesCylinder ? FoamReaction() : ReactionSequence());
        }

        // The learner operates whichever tool is connected: the right condition starts the reaction,
        // a wrong one shows that nothing happens and explains why.
        public void OperateTool() => Do(new LabAction("Operate"), () => { OperateNow(); return ""; });
        private void OperateNow()
        {
            if (Phase != LabPhase.Building || rejecting)
                return;
            if (IgniterReady)
                React();
            else if (ToolReady)
            {
                if (!remote) Mistake?.Invoke();
                StartCoroutine(WrongCondition());
            }
        }

        private IEnumerator WrongCondition()
        {
            rejecting = true;
            var tool = conditions.ActiveTool;
            tool.Operate();
            yield return new WaitForSecondsRealtime(0.35f);
            LabAudio.Play(LabSound.Error);
            tool.Reject();
            bench.ShowNoReaction();
            conditions.FlashRequiredCondition();
            WrongTries++;
            var required = Experiment.requiredCondition;
            // First miss: a nudge to read the equation. Second: say exactly which tool to bring.
            string next = WrongTries >= 2
                ? $" Open Conditions and drag the {required.toolName} next to the reaction vessel."
                : " Look above the arrow in the equation: which condition does this reaction need?";
            Message?.Invoke($"No reaction. {Experiment.WrongConditionNote(tool.Condition)}{next}");
            yield return new WaitForSecondsRealtime(1.2f);
            rejecting = false;
        }

        private string IdleNote() => !string.IsNullOrEmpty(Experiment.idleNote) ? Experiment.idleNote
            : $"{ChemistryRules.Formula(Experiment.reactants)} are mixed in the jar, yet nothing happens: at room temperature " +
              $"they do not react. A reaction needs its condition. Here: {Experiment.condition.ToLowerInvariant()}.";

        // ---- Weighing a reaction on the balance -----------------------------------------------------------

        // The solid piece (iron nail) is laid on the pan beside the beaker.
        private string PlacePiece()
        {
            string name = Experiment.solidName;
            if (!UsesBalance)
                return $"The {name} is not used here.";
            if (PieceOnPan)
                return $"The {name} is already on the balance pan.";
            PieceOnPan = true;
            bench.Balance.PlaceNail();
            RefreshBench();
            return SolutionIn
                ? $"The {name} lies on the pan beside the beaker: the balance weighs everything together. Now record the mass."
                : $"The {name} lies on the pan beside the beaker. Next, pour the {Experiment.supplyName} into the beaker.";
        }

        private IEnumerator FillBeaker()
        {
            float waited = 0f;
            while (!bench.Balance.Filled && waited < 4f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            pouring = false;
            SolutionIn = true;
            RefreshBench();
            Message?.Invoke("The solution is blue because of the copper ions in it, Cu<sup>2+</sup>. " + (PieceOnPan
                ? "Now record the mass before the reaction."
                : $"Next, put an {Experiment.solidName} on the pan."));
        }

        // Writes down the reading before the reaction, to compare with the reading after.
        public string RecordMass() => Do(new LabAction("Record"), RecordMassNow);
        private string RecordMassNow()
        {
            if (!CanRecordMass)
                return MassRecorded ? $"Already recorded: {MassBefore:0.00} g." : "Put everything on the balance first.";
            MassRecorded = true;
            MassBefore = bench.Balance.Reading;
            bench.Balance.FlashDisplay();
            LabAudio.Play(LabSound.Click);
            RefreshBench();
            return $"Mass before: {MassBefore:0.00} g. Now drag the {Experiment.solidName} into the solution. " +
                "Everything stays on the balance.";
        }

        // The piece goes into the solution (by drag, or the main button); no condition is needed.
        public string DropPiece() => Do(new LabAction("DropPiece"), DropPieceNow);
        private string DropPieceNow()
        {
            if (!UsesBalance || Phase != LabPhase.Building || AllInJar)
                return "";
            if (!MassRecorded)
                return "Record the mass first, so you have a reading to compare with afterwards.";
            StartCoroutine(BalanceReaction());
            return $"The {Experiment.solidName} goes into the {Experiment.supplyName}...";
        }

        // Pick the nail up off the pan and drop it into the beaker; elsewhere it goes back to the pan.
        private void UpdateNailDrag()
        {
            if (Blocked)
            {
                if (draggingNail) bench.Balance.ReturnNail();
                draggingNail = false;
                return;
            }
            var touch = Touchscreen.current?.primaryTouch;
            var cam = Camera.main;
            if (touch == null || cam == null || bench.Balance == null)
                return;
            var balance = bench.Balance;
            var position = touch.position.ReadValue();
            var ray = cam.ScreenPointToRay(position);
            if (draggingNail)
            {
                if (!touch.press.isPressed)
                {
                    draggingNail = false;
                    if (balance.NailOverBeaker)
                        Message?.Invoke(DropPiece());
                    else
                    {
                        balance.ReturnNail();
                        Message?.Invoke("Drop the nail right over the beaker.");
                    }
                    return;
                }
                if (TryHitBench(ray, out var local))
                    balance.HoldNail(bench.transform.TransformPoint(local));
                return;
            }
            if (!touch.press.wasPressedThisFrame || ScreenInput.IsOverUI(position) || !PieceOnPan || AllInJar)
                return;
            Physics.SyncTransforms();
            if (!Physics.Raycast(ray, out var hit, 3f) || !balance.IsNail(hit.collider))
                return;
            if (!MassRecorded)
            {
                Message?.Invoke(SolutionIn
                    ? "Record the mass first: tap Record mass, so you have a reading to compare with afterwards."
                    : $"Pour the {Experiment.supplyName} into the beaker first.");
                return;
            }
            draggingNail = true;
            if (TryHitBench(ray, out var start))
                balance.HoldNail(bench.transform.TransformPoint(start));
        }

        // In time-lapse: copper coats the nail, the blue fades to pale green, and the reading never changes.
        private IEnumerator BalanceReaction()
        {
            Phase = LabPhase.Reacting;
            AllInJar = true;
            draggingNail = false;
            var balance = bench.Balance;
            balance.DropNail();
            float waited = 0f;
            while (!balance.NailIn && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            LabAudio.Play(LabSound.Snap);
            ReadyToReact?.Invoke();
            Message?.Invoke($"The nail is in. No condition is needed: iron reacts with copper sulfate at room temperature. " +
                $"Time-lapse \u00D7{MassBalance.TimeLapse}.");
            const float seconds = 10f;
            balance.StartReaction(seconds);
            yield return new WaitForSecondsRealtime(3f);
            Observe(ObservationMoment.ProductsForm);
            Message?.Invoke("A red-brown layer builds up on the nail: copper. Iron atoms leave the surface and copper takes their place.");
            yield return new WaitForSecondsRealtime(3.5f);
            Observe(ObservationMoment.ColourChange);
            Message?.Invoke("The blue fades to pale green: Cu<sup>2+</sup> ions leave the solution as copper, " +
                "and Fe<sup>2+</sup> ions take their place.");
            waited = 0f;
            while (!balance.ReactionDone && waited < seconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            MassAfter = balance.Reading;
            Observe(ObservationMoment.MassChecked);
            RefreshBench();
            Message?.Invoke($"The balance still reads {MassAfter:0.00} g: the total mass did not change.");
            yield return new WaitForSecondsRealtime(2.6f);
            Phase = LabPhase.Done;
            Reacted?.Invoke();
        }

        // ---- Adding acid to base, drop by drop ---------------------------------------------------------------

        // The main button's action for a substance: pour it, add it as the indicator, or fill the dropper.
        public string UseSubstance(MoleculeDefinition substance) => Do(new LabAction("Use", substance.name), () => UseNow(substance));
        private string UseNow(MoleculeDefinition substance)
        {
            if (Experiment != null && substance == Experiment.indicator)
                return AddIndicator();
            if (Experiment != null && substance == Experiment.dropwise)
                return FillDropper();
            if (Experiment != null && substance == Experiment.additive)
                return AddSoap();
            return Pour();
        }

        private string AddIndicator()
        {
            var name = Experiment.indicator.moleculeName.ToLowerInvariant();
            if (!UsesFlask || Phase != LabPhase.Building)
                return $"The {name} is not used here.";
            if (!BaseIn)
                return $"Pour the {Experiment.supplyName} into the flask first.";
            if (IndicatorIn)
                return $"The {name} is already in: two drops are enough.";
            IndicatorIn = true;
            bench.Titration.AddIndicator();
            StartCoroutine(IndicatorColour(name));
            return $"Two drops of {name}...";
        }

        private IEnumerator IndicatorColour(string name)
        {
            float waited = 0f;
            while (!bench.Titration.IndicatorDone && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Observe(ObservationMoment.Indicator);
            Message?.Invoke($"Pink! {char.ToUpperInvariant(name[0]) + name.Substring(1)} turns pink in a base and stays " +
                $"colourless in an acid or a neutral solution. pH {Ph:0.0}: strongly basic.");
        }

        private string FillDropper()
        {
            var acid = Experiment.dropwise.moleculeName.ToLowerInvariant();
            if (!UsesFlask || Phase != LabPhase.Building)
                return $"The {acid} is not used here.";
            if (!BaseIn)
                return $"Pour the {Experiment.supplyName} into the flask first.";
            if (!IndicatorIn)
                return $"Add the {Experiment.indicator.moleculeName.ToLowerInvariant()} first, so the colour can tell you when to stop.";
            if (DropperFilled)
                return $"The dropper already holds {acid}.";
            if (!bench.Titration.IndicatorFinished)
                return "Wait for the indicator to finish dropping in.";
            DropperFilled = true;
            bench.Titration.ShowDropper();
            return $"The dropper holds {acid}. Tap Add a drop, or hold it for a steady drip. Watch the colour.";
        }

        // One drop of acid. Each drop is explained; the colour fades near the end, then is gone at pH 7.
        public string AddDrop() => Do(new LabAction("Drip"), AddDropNow);
        private string AddDropNow()
        {
            if (!CanTitrate)
                return "";
            if (DropperEmpty)
                return "The dropper is empty: too much acid went in. Tap Finish, then Try again.";
            if (!bench.Titration.DropperReady)
                return "The dropper is on its way.";
            Drops++;
            if (Overshot && !remote) Overshoot?.Invoke();
            bench.Titration.Drip();
            RefreshBench();
            float ph = Ph;
            string text;
            if (Drops == TitrationCurve.EndpointDrops)
            {
                Observe(ObservationMoment.Endpoint);
                text = "Colourless! pH 7.0: neutral. The acid has just used up all the base. Stop here and tap Finish.";
            }
            else if (DropperEmpty)
            {
                bulbPressed = -1f;
                bench.Titration.RemoveDropper();
                text = $"The dropper is empty: {OvershootDrops} drops too many, pH {ph:0.0}. The colour could not warn you, " +
                    "but the pH meter did. Tap Finish, then Try again and stop as soon as the pink is gone.";
            }
            else if (Overshot)
                text = $"Too far: pH {ph:0.0}, now acidic. The indicator stays colourless in acid, so the colour cannot " +
                    "warn you; the pH meter can. Near the end, add one drop at a time.";
            else if (TitrationCurve.PinkAt(ph) < 0.92f)
            {
                if (!fadeSeen)
                {
                    fadeSeen = true;
                    Observe(ObservationMoment.ColourChange);
                }
                text = $"Drop {Drops}. pH {ph:0.0}. The pink is fading: most of the OH<sup>−</sup> is used up. One drop at a time now.";
            }
            else if (Drops == 1)
                text = $"Drop 1. pH {ph:0.0}. H<sup>+</sup> from the acid meets OH<sup>−</sup> from the base, and they form water.";
            else
                text = $"Drop {Drops}. pH {ph:0.0}: still basic, still pink.";
            Message?.Invoke(text);
            return text;
        }

        // Tap the dropper's bulb for one drop; keep pressing for a steady drip. The learner taps Finish.
        private void UpdateFlask()
        {
            if (Blocked)
            {
                bulbPressed = -1f;
                return;
            }
            var touch = Touchscreen.current?.primaryTouch;
            var cam = Camera.main;
            if (touch != null && cam != null && bench.Titration != null)
            {
                var position = touch.position.ReadValue();
                if (touch.press.wasPressedThisFrame && !ScreenInput.IsOverUI(position))
                {
                    Physics.SyncTransforms();
                    if (Physics.Raycast(cam.ScreenPointToRay(position), out var hit, 3f) && bench.Titration.IsDropper(hit.collider))
                    {
                        if (CanTitrate)
                        {
                            bulbPressed = bulbRepeat = Time.unscaledTime;
                            AddDrop();
                        }
                        else if (!DropperFilled)
                            Message?.Invoke("Fill the dropper first: select the acid and tap Fill the dropper.");
                    }
                }
                if (!touch.press.isPressed)
                    bulbPressed = -1f;
                else if (bulbPressed >= 0f && Time.unscaledTime - bulbPressed > 0.4f && Time.unscaledTime - bulbRepeat > 0.28f)
                {
                    bulbRepeat = Time.unscaledTime;
                    AddDrop();
                }
            }
        }

        // The learner ends the titration: allowed only once the colour has gone (the endpoint).
        public string FinishTitration() => Do(new LabAction("Finish"), FinishNow);
        private string FinishNow()
        {
            if (!CanFinish)
                return UsesFlask && Phase == LabPhase.Building ? "Not yet: the solution is still pink, so some base is left." : "";
            bulbPressed = -1f;
            bench.Titration.RemoveDropper();
            StartCoroutine(FinishSequence());
            return "Titration finished.";
        }

        private IEnumerator FinishSequence()
        {
            Phase = LabPhase.Reacting;
            AllInJar = true;
            Message?.Invoke((Overshot
                ? $"Overshot by {OvershootDrops} drop{(OvershootDrops == 1 ? "" : "s")}: the extra acid leaves the solution acidic. "
                : "Exactly neutral. ") +
                "H<sup>+</sup> + OH<sup>−</sup> → H<sub>2</sub>O, while Na<sup>+</sup> and Cl<sup>−</sup> stay dissolved as salt water.");
            yield return new WaitForSecondsRealtime(3.5f);
            Phase = LabPhase.Done;
            Reacted?.Invoke();
        }

        private IEnumerator FillFlask()
        {
            float waited = 0f;
            while (!bench.Titration.Filled && waited < 4f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            pouring = false;
            BaseIn = true;
            bench.Titration.ShowLens();
            RefreshBench();
            Message?.Invoke($"The {Experiment.supplyName} looks just like water: you cannot see that it is a base. " +
                "The pH meter can (pH 13), and an indicator can show it by colour.");
        }

        // ---- Elephant toothpaste: the foaming cylinder --------------------------------------------------------

        private IEnumerator FillCylinder()
        {
            float waited = 0f;
            while (!bench.Foam.Filled && waited < 4f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            pouring = false;
            AllInJar = true;
            allInJarSince = Time.unscaledTime;
            bench.Foam.ShowLens();
            RefreshBench();
            Message?.Invoke(IdleNote());
            ReadyToReact?.Invoke();
        }

        // Dish soap with a little food colouring. It takes no part in the reaction.
        private string AddSoap()
        {
            var name = Experiment.additive.moleculeName.ToLowerInvariant();
            if (!UsesCylinder || Phase != LabPhase.Building)
                return $"The {name} is not used here.";
            if (!AllInJar)
                return $"Pour the {Experiment.supplyName} into the cylinder first.";
            if (SoapIn)
                return $"The {name} is already in.";
            SoapIn = true;
            bench.Foam.AddSoap();
            RefreshBench();
            return $"A squeeze of {name} with a little colouring. Soap does not react: it will trap any gas that forms in bubbles.";
        }

        // The catalyst goes in. With soap the oxygen is trapped as a column of foam; without it, it just fizzes
        // away. Then the heat, the particle view, and the learner's test for the gas.
        private IEnumerator FoamReaction()
        {
            bool mine = !remote;
            Phase = LabPhase.Reacting;
            CancelDrag();
            conditions.ActiveTool.Operate();
            // The label over the vessel would sit in the foam: the equation at the top already names the condition.
            bench.HideConditionTag();
            var foam = bench.Foam;
            Message?.Invoke("The catalyst goes in...");
            yield return new WaitForSecondsRealtime(1f);
            bool soap = SoapIn;
            foam.Erupt(soap);
            LabAudio.Haptic();
            if (soap)
            {
                Observe(ObservationMoment.Foam);
                Message?.Invoke("Whoosh! A column of foam shoots out of the cylinder. The catalyst makes hydrogen peroxide " +
                    "break down in seconds instead of months, and the soap traps the oxygen in bubbles.");
            }
            else
            {
                NoFoam = true;
                if (mine) Mistake?.Invoke();
                Message?.Invoke("Lots of bubbles, but no foam: without soap the oxygen escapes straight into the air. " +
                    "Soap traps the gas in bubbles, and that is what makes the foam.");
            }
            RefreshBench();
            yield return new WaitForSecondsRealtime(3f);
            Observe(ObservationMoment.Warm);
            Message?.Invoke($"The thermometer climbs past {Mathf.Floor(foam.Temperature / 10f) * 10f:0} \u00B0C and steam rises: " +
                "breaking down hydrogen peroxide releases heat.");
            yield return new WaitForSecondsRealtime(3f);
            Message?.Invoke("In the circle: I<sup>\u2212</sup> meets the H<sub>2</sub>O<sub>2</sub> molecules, they become H<sub>2</sub>O " +
                "and O<sub>2</sub>, and the I<sup>\u2212</sup> comes out unchanged. A catalyst speeds a reaction up and is not used up.");
            yield return new WaitForSecondsRealtime(3.5f);
            GasReady = true;
            Message?.Invoke($"Which gas is it? Tap Test the gas to hold a glowing splint {SplintSpot}.");
            while (!GasTested)
                yield return null;
            float waited = 0f;
            while (!foam.SplintLit && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Observe(ObservationMoment.Relights);
            Message?.Invoke("The glowing splint bursts back into flame: the gas is oxygen. " +
                "2H<sub>2</sub>O<sub>2</sub> \u2192 2H<sub>2</sub>O + O<sub>2</sub>");
            yield return new WaitForSecondsRealtime(2.6f);
            Phase = LabPhase.Done;
            Reacted?.Invoke();
        }

        // Where the splint is held: in the foam, or just inside the cylinder when there is none.
        public string SplintSpot => NoFoam ? "inside the cylinder" : "in the foam";

        // A glowing splint goes into the foam: oxygen makes it burst back into flame.
        public string TestGas() => Do(new LabAction("Test"), TestGasNow);
        private string TestGasNow()
        {
            if (!CanTestGas)
                return "";
            GasTested = true;
            bench.Foam.TestWithSplint();
            LabAudio.Play(LabSound.Click);
            return $"A glowing splint goes {SplintSpot}...";
        }

        // Poured reactants (water for electrolysis): a beaker fills the cell, then the molecules that stand
        // for the water appear in it. Returns the feedback line.
        public string Pour() => Do(new LabAction("Pour"), PourNow);
        private string PourNow()
        {
            if (bench == null || !bench.IsReady || Experiment == null)
                return "Lock a tabletop first to place the lab.";
            if (UsesCylinder)
            {
                if (pouring || AllInJar)
                    return $"The cylinder already holds the {Experiment.supplyName}.";
                pouring = true;
                bench.Foam.PlayPour();
                StartCoroutine(FillCylinder());
                return $"Pouring the {Experiment.supplyName} into the measuring cylinder...";
            }
            if (UsesFlask)
            {
                if (pouring || BaseIn)
                    return $"The flask already holds the {Experiment.supplyName}.";
                pouring = true;
                bench.Titration.PlayPour();
                StartCoroutine(FillFlask());
                return $"Pouring the {Experiment.supplyName} into the flask...";
            }
            if (UsesBalance)
            {
                if (pouring || SolutionIn)
                    return $"The beaker already holds the {Experiment.supplyName}.";
                pouring = true;
                bench.Balance.PlayPour();
                StartCoroutine(FillBeaker());
                return $"Pouring the {Experiment.supplyName} into the beaker on the balance...";
            }
            if (pouring || AllInJar)
                return $"The cell already holds the {Experiment.supplyName}.";
            pouring = true;
            bench.Cell.PlayPour();
            StartCoroutine(FillCell());
            return $"Pouring {Experiment.supplyName} into the cell...";
        }

        private IEnumerator FillCell()
        {
            float waited = 0f;
            while (!bench.Cell.Filled && waited < 4f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            int index = 0;
            foreach (var reactant in Experiment.reactants)
            {
                for (int n = 0; n < reactant.count; n++, index++)
                {
                    // Two molecules stand for the whole of the water, floating in the front of the trough.
                    var offset = new Vector3(index % 2 == 0 ? -0.016f : 0.016f, 0f, -0.03f);
                    var slot = LabBench.ReactionZoneCentre + Vector3.up * LabBench.JarBaseHeight + offset;
                    var definition = reactant.molecule;
                    var parts = new Atom[definition.atoms.Length];
                    for (int k = 0; k < parts.Length; k++)
                    {
                        parts[k] = Atom.Create(definition.atoms[k], bench.transform, slot, kit);
                        atoms.Add(parts[k]);
                    }
                    var molecule = Molecule.Create(definition, bench.transform, parts, slot, 0f, kit);
                    molecule.PlaceInJar(slot, index % 2 == 0 ? 0.018f : 0.03f, 0f, new Vector3(-0.07f, 0f, 0f),
                        ElectrolysisCell.MoleculeScale, index == 0);
                    molecules.Add(molecule);
                    jarMolecules.Add(molecule);
                }
                inJar[reactant.molecule] = reactant.count;
            }
            pouring = false;
            RefreshBench();
            AllInJar = true;
            allInJarSince = Time.unscaledTime;
            Message?.Invoke(IdleNote());
            ReadyToReact?.Invoke();
        }

        private IEnumerator ReactionSequence()
        {
            Phase = LabPhase.Reacting;
            CancelDrag();
            bool cell = Experiment.vessel == VesselKind.ElectrolysisCell;
            // The learner supplies the condition by operating the tool.
            conditions.ActiveTool.Operate();
            var reactantNames = new List<string>();
            foreach (var reactant in Experiment.reactants)
                reactantNames.Add(reactant.molecule.formula);
            if (cell)
            {
                // Current flows: bubbles at both electrodes, gas gathering in each tube in the products' ratio.
                int negative = Experiment.products.Length > 0 ? Experiment.products[0].count : 1;
                int positive = Experiment.products.Length > 1 ? Experiment.products[1].count : 1;
                float most = Mathf.Max(negative, positive);
                bench.Cell.StartElectrolysis(0.9f * negative / most, 0.9f * positive / most, 5.5f);
                yield return new WaitForSecondsRealtime(0.6f);
                Observe(ObservationMoment.Ignition);
                Message?.Invoke($"Current flows through the water: bubbles rise at both electrodes. " +
                    $"The energy breaks the bonds in {string.Join(" and ", reactantNames)}.");
            }
            else
            {
                // A spark jumps the electrode gap; the mixture goes off with a loud pop, a flash and heat.
                bench.PlaySpark();
                yield return new WaitForSecondsRealtime(0.4f);
                LabAudio.Play(LabSound.Bang);
                LabAudio.Haptic();
                bench.PlayIgnition();
                Observe(ObservationMoment.Ignition);
                Message?.Invoke($"{Experiment.condition}! The energy breaks the bonds in {string.Join(" and ", reactantNames)}.");
                StartCoroutine(Flash());
            }
            foreach (var molecule in jarMolecules)
                molecule.Shaking = true;
            yield return new WaitForSecondsRealtime(0.7f);

            // Bonds break: the atoms burst apart and are free for a moment.
            scatter = new GameObject("Free atoms").transform;
            scatter.SetParent(bench.transform, false);
            scatter.localPosition = LabBench.ReactionZoneCentre + Vector3.up * (LabBench.JarBaseHeight + (cell ? 0.024f : 0.05f));
            scatter.localScale = Vector3.one * (cell ? ElectrolysisCell.MoleculeScale : 0.85f);
            float reach = cell ? 0.025f : 0.04f;
            var free = new List<Atom>();
            foreach (var molecule in jarMolecules)
            {
                foreach (var atom in molecule.Atoms)
                {
                    var spread = scatter.InverseTransformPoint(atom.transform.position) * 1.5f;
                    spread = Vector3.ClampMagnitude(new Vector3(spread.x, 0, spread.z), reach) + Vector3.up * Mathf.Clamp(spread.y, -reach * 0.8f, reach);
                    atom.JoinMolecule(scatter, spread, 9f);
                    free.Add(atom);
                }
                molecules.Remove(molecule);
                Destroy(molecule.gameObject);
            }
            jarMolecules.Clear();
            Message?.Invoke("The bonds break. For a moment the atoms are free.");
            yield return new WaitForSecondsRealtime(0.9f);

            // The same atoms find new partners: build every product from the freed atoms.
            int total = 0;
            foreach (var product in Experiment.products)
                total += product.count;
            int index = 0;
            for (int type = 0; type < Experiment.products.Length; type++)
            {
                var product = Experiment.products[type];
                for (int n = 0; n < product.count; n++, index++)
                {
                    var definition = product.molecule;
                    Vector3 offset, labelSide;
                    float height, yaw;
                    if (cell)
                    {
                        // The first product gathers in the negative tube, the second in the positive tube.
                        var pocket = ElectrolysisCell.GasPocket(type == 0, n * 0.017f);
                        offset = new Vector3(pocket.x, 0f, pocket.z);
                        height = pocket.y;
                        yaw = 0f;
                        labelSide = Vector3.zero;
                    }
                    else
                    {
                        ProductSlot(index, total, out offset, out height, out yaw, out labelSide);
                    }
                    var slot = LabBench.ReactionZoneCentre + Vector3.up * LabBench.JarBaseHeight + offset;
                    var target = bench.transform.TransformPoint(slot + Vector3.up * height);
                    var parts = new Atom[definition.atoms.Length];
                    for (int k = 0; k < parts.Length; k++)
                        parts[k] = TakeNearest(free, definition.atoms[k], target);
                    var formed = Molecule.Create(definition, bench.transform, parts, slot, yaw, kit, cell ? 3.2f : 4.5f, 0.8f);
                    formed.PlaceInJar(slot, height, yaw, labelSide, cell ? ElectrolysisCell.MoleculeScale : 0.85f, !cell);
                    molecules.Add(formed);
                    jarMolecules.Add(formed);
                }
            }
            Destroy(scatter.gameObject);
            scatter = null;
            string products = ChemistryRules.Formula(Experiment.products);
            Message?.Invoke($"The same atoms swap partners and bond again: {products} forms.");
            Observe(ObservationMoment.ProductsForm);
            yield return new WaitForSecondsRealtime(1.6f);

            bench.SetReactionProgress(products + " formed");
            if (cell)
            {
                float waited = 0f;
                while (!bench.Cell.GasCollected && waited < 6f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                bench.Cell.ShowGasLabels(Experiment.products[0].molecule.formula,
                    Experiment.products.Length > 1 ? Experiment.products[1].molecule.formula : "");
                Observe(ObservationMoment.GasCollected);
            }
            if (Experiment.condenses)
            {
                bench.PlayCondensation();
                Observe(ObservationMoment.Condensation);
            }
            if (!string.IsNullOrEmpty(Experiment.observation))
                Message?.Invoke(Experiment.observation);
            yield return new WaitForSecondsRealtime(2.6f);
            Phase = LabPhase.Done;
            Reacted?.Invoke();
        }

        private void Observe(ObservationMoment moment)
        {
            for (int i = 0; i < Experiment.observations.Length; i++)
                if (Experiment.observations[i].moment == moment)
                    Observed?.Invoke(i);
        }

        private static Atom TakeNearest(List<Atom> free, ElementDefinition element, Vector3 target)
        {
            Atom best = null;
            float distance = float.MaxValue;
            foreach (var atom in free)
            {
                if (atom.Element != element) continue;
                float d = Vector3.Distance(atom.transform.position, target);
                if (d < distance) { distance = d; best = atom; }
            }
            free.Remove(best);
            return best;
        }

        // Products stack inside the jar, facing the learner, each labelled outside the glass on its own side.
        private static void ProductSlot(int index, int total, out Vector3 offset, out float height, out float yaw, out Vector3 labelSide)
        {
            if (total <= 2)
            {
                bool upper = total == 2 && index == 1;
                offset = new Vector3(upper ? 0.01f : -0.01f, 0f, 0.004f);
                height = total == 1 ? 0.05f : upper ? 0.078f : 0.026f;
                yaw = upper ? -15f : 15f;
                labelSide = new Vector3(upper ? 0.064f : -0.064f, 0f, 0f);
                return;
            }
            float angle = (90f + index * 360f / total) * Mathf.Deg2Rad;
            offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.022f;
            height = Mathf.Lerp(0.028f, 0.075f, (float)index / (total - 1));
            yaw = 0f;
            labelSide = new Vector3(Mathf.Cos(angle) >= 0f ? 0.07f : -0.07f, 0f, 0f);
        }

        // A short warm flash at the heart of the jar.
        private IEnumerator Flash()
        {
            var flash = LabMeshKit.Visual("Ignition flash", bench.transform, kit.Quad, kit.FlashMaterial).transform;
            flash.localPosition = LabBench.ReactionZoneCentre + Vector3.up * (LabBench.JarBaseHeight + 0.05f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.55f)
            {
                var cam = Camera.main;
                if (cam != null)
                    flash.rotation = Quaternion.FromToRotation(Vector3.up, cam.transform.position - flash.position);
                flash.localScale = Vector3.one * 0.1f * Mathf.Sin(t * Mathf.PI);
                yield return null;
            }
            Destroy(flash.gameObject);
        }

        // Clear the bench for another go at the same (or another) experiment; the bench stays placed.
        public void ResetLab() => Do(new LabAction("Reset"), () => { ResetNow(); return ""; }, true);
        private void ResetNow()
        {
            StopAllCoroutines();
            CancelDrag();
            if (scatter != null)
                Destroy(scatter.gameObject);
            scatter = null;
            foreach (var molecule in molecules)
                if (molecule != null) Destroy(molecule.gameObject);
            foreach (var atom in atoms)
                if (atom != null) Destroy(atom.gameObject);
            atoms.Clear();
            molecules.Clear();
            jarMolecules.Clear();
            built.Clear();
            inJar.Clear();
            AllInJar = false;
            IgniterReady = false;
            ToolReady = false;
            WrongTries = 0;
            rejecting = false;
            observed = false;
            pouring = false;
            PieceOnPan = SolutionIn = MassRecorded = draggingNail = false;
            BaseIn = IndicatorIn = DropperFilled = fadeSeen = false;
            SoapIn = GasReady = GasTested = NoFoam = false;
            Drops = 0;
            bulbPressed = -1f;
            MassBefore = MassAfter = 0f;
            Phase = LabPhase.Building;
            conditions?.ResetTools();
            Cleared?.Invoke();
            if (bench != null)
            {
                bench.ResetReaction();
                bench.SetJarGuide(null, false, false);
            }
            RefreshBench();
        }

        private bool AllReactantsInJar()
        {
            foreach (var reactant in Experiment.reactants)
                if (!inJar.TryGetValue(reactant.molecule, out int n) || n < reactant.count) return false;
            return true;
        }

        // A lone atom dropped next to another lone atom: bond if the pair is a reactant, else bounce.
        private bool TryBond(Atom atom)
        {
            // Prefer the nearest atom it can actually bond with, so a crowded zone never blames the learner
            // for a neighbour they did not aim at; only explain when no partner within reach fits.
            Atom partner = null, mismatch = null;
            float best = float.MaxValue, bestMismatch = float.MaxValue;
            foreach (var other in atoms)
            {
                if (other == atom || other.Molecule != null) continue;
                float distance = Flat(other.RestPosition - atom.RestPosition).magnitude;
                if (distance >= atom.Radius + other.Radius + BondReach) continue;
                bool fits = ChemistryRules.MatchPair(Experiment, atom.Element, other.Element) != null;
                if (fits && distance < best) { best = distance; partner = other; }
                if (!fits && distance < bestMismatch) { bestMismatch = distance; mismatch = other; }
            }
            if (partner == null)
                partner = mismatch;
            if (partner == null)
                return false;

            var definition = ChemistryRules.MatchPair(Experiment, atom.Element, partner.Element);
            string reactants = ChemistryRules.Formula(Experiment.reactants);
            if (definition == null)
            {
                var away = Flat(atom.RestPosition - partner.RestPosition);
                if (away.sqrMagnitude < 1e-8f) away = Vector3.right;
                atom.MoveTo(ClampToBench(partner.RestPosition + away.normalized * (atom.Radius + partner.Radius + BounceGap), atom.Radius));
                Separate(atom);
                if (!remote) Mistake?.Invoke();
                Message?.Invoke($"{atom.Element.symbol} + {partner.Element.symbol} is not a reactant here. " +
                    $"This experiment starts from {reactants}: pair matching atoms first.");
                return true;
            }
            built.TryGetValue(definition, out int made);
            if (made >= ChemistryRules.Needed(Experiment, definition))
            {
                Message?.Invoke($"You already have enough {definition.formula}.");
                return false;
            }

            var centre = (atom.RestPosition + partner.RestPosition) * 0.5f;
            var axis = Flat(partner.RestPosition - atom.RestPosition);
            float yaw = axis.sqrMagnitude > 1e-8f ? Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg : 0f;
            // Keep the bonded atoms in the order the definition lists them (A first, then B).
            var pair = definition.atoms[0] == atom.Element ? new[] { atom, partner } : new[] { partner, atom };
            var molecule = Molecule.Create(definition, bench.transform, pair, centre, yaw, kit);
            molecules.Add(molecule);
            built[definition] = made + 1;
            Separate(molecule);
            RefreshBench();
            Message?.Invoke(AllReactantsBuilt()
                ? $"All reactants are built: {reactants}. Next they go into the bell jar."
                : $"{definition.formula} made! {definition.fact}");
            return true;
        }

        private bool AllReactantsBuilt()
        {
            foreach (var reactant in Experiment.reactants)
                if (!built.TryGetValue(reactant.molecule, out int n) || n < reactant.count) return false;
            return true;
        }

        private void RefreshBench()
        {
            if (bench == null || Experiment == null)
                return;
            if (UsesFlask)
            {
                bench.SetBuildProgress("");
                bench.SetReactionProgress(Drops > 0 ? $"{Drops} drop{(Drops == 1 ? "" : "s")}   \u00B7   pH {Ph:0.0}" : "Acid into base, drop by drop");
                return;
            }
            if (UsesCylinder)
            {
                bench.SetBuildProgress("");
                bench.SetReactionProgress(Phase != LabPhase.Building ? (NoFoam ? "Oxygen fizzes away" : "Oxygen trapped in foam")
                    : SoapIn ? "Peroxide + soap" : AllInJar ? "Hydrogen peroxide" : "A catalyst makes it fast");
                return;
            }
            if (UsesBalance)
            {
                bench.SetBuildProgress("");
                bench.SetReactionProgress(MassAfter > 0f ? $"{MassBefore:0.00} g  \u2192  {MassAfter:0.00} g"
                    : MassRecorded ? $"Before  {MassBefore:0.00} g" : "Weigh before and after");
                return;
            }
            bench.SetBuildProgress(ChemistryRules.Progress(Experiment, built));
            bench.SetReactionProgress(ChemistryRules.Progress(Experiment, inJar));
        }

        // Nudge a piece so it rests beside, not inside, its neighbours.
        private void Separate(ILabPiece piece)
        {
            var position = piece.RestPosition;
            for (int pass = 0; pass < 6; pass++)
            {
                foreach (var other in Pieces())
                {
                    if (other == piece) continue;
                    var away = Flat(position - other.RestPosition);
                    float minimum = other.Footprint + piece.Footprint + Gap;
                    if (away.magnitude >= minimum) continue;
                    if (away.sqrMagnitude < 1e-8f) away = Vector3.right;
                    position = other.RestPosition + away.normalized * minimum;
                }
                // The bell jar is closed: nothing rests on its base unless it was loaded in.
                var fromJar = Flat(position - LabBench.ReactionZoneCentre);
                float clearance = LabBench.JarRadius + 0.008f + piece.Footprint;
                if (fromJar.magnitude < clearance)
                    position = LabBench.ReactionZoneCentre + (fromJar.sqrMagnitude < 1e-8f ? Vector3.left : fromJar.normalized) * clearance;
                position = ClampToBench(position, piece.Footprint);
            }
            piece.MoveTo(position);
        }

        private IEnumerable<ILabPiece> Pieces()
        {
            foreach (var atom in atoms)
                if (atom.MoleculeModel == null) yield return atom;
            foreach (var molecule in molecules)
                if (!molecule.InJar) yield return molecule;
        }

        // First free spot for a new atom: the BUILD zone's centre and inner ring, then widening rings around
        // it across the bench (never on the jar). Built molecules are bigger than atoms and can fill the zone,
        // so the search keeps going instead of refusing the atom.
        private bool TryFindFreeSpot(float radius, out Vector3 spot)
        {
            var centre = LabBench.BuildZoneCentre;
            if (IsFreeForNewAtom(centre, radius))
            {
                spot = centre;
                return true;
            }
            for (float ring = 0.042f; ring <= 0.2f; ring += 0.021f)
            {
                int steps = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * ring / 0.03f));
                for (int i = 0; i < steps; i++)
                {
                    // Start nearest the user (-Z) and alternate left and right of it.
                    int k = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                    float angle = (-90f + k * 360f / steps) * Mathf.Deg2Rad;
                    var candidate = centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ring;
                    if (ClampToBench(candidate, radius) != candidate || !IsFreeForNewAtom(candidate, radius))
                        continue;
                    spot = candidate;
                    return true;
                }
            }
            spot = default;
            return false;
        }

        private bool IsFreeForNewAtom(Vector3 candidate, float radius)
        {
            if (Flat(candidate - LabBench.ReactionZoneCentre).magnitude < LabBench.JarRadius + 0.008f + radius)
                return false;
            foreach (var piece in Pieces())
                if (Flat(piece.RestPosition - candidate).magnitude < piece.Footprint + radius + Gap)
                    return false;
            return true;
        }

        // Where the finger's ray meets the bench top, in bench-local coordinates.
        private bool TryHitBench(Ray ray, out Vector3 local)
        {
            var top = new Plane(bench.transform.up, bench.transform.TransformPoint(Vector3.up * LabBench.Thickness));
            local = default;
            if (!top.Raycast(ray, out float enter) || enter > 3f)
                return false;
            local = bench.transform.InverseTransformPoint(ray.GetPoint(enter));
            local.y = LabBench.Thickness;
            return true;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        private static Vector3 ClampToBench(Vector3 local, float radius)
        {
            float x = LabBench.Width * 0.5f - radius - EdgeMargin;
            float z = LabBench.Depth * 0.5f - radius - EdgeMargin;
            return new Vector3(Mathf.Clamp(local.x, -x, x), LabBench.Thickness, Mathf.Clamp(local.z, -z, z));
        }

        private void OnDestroy() => kit?.Dispose();
    }
}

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
        // Raised as each of the experiment's observations appears (index into Experiment.observations).
        public event Action<int> Observed;
        // Raised when the lab is cleared for another run.
        public event Action Cleared;

        // Lets other parts of the lab (the conditions library) speak through the same feedback line.
        public void Say(string text) => Message?.Invoke(text);
        // Raised when the reaction animation has finished and the products are in the jar.
        public event Action Reacted;

        private void Awake()
        {
            kit = new LabMeshKit(shadowMaterial, glowMaterial, bondMaterial, font);
        }

        public void SetExperiment(ExperimentDefinition experiment)
        {
            Experiment = experiment;
            RefreshBench();
        }

        public int Count(ElementDefinition element)
        {
            int count = 0;
            foreach (var atom in atoms)
                if (atom.Element == element) count++;
            return count;
        }

        // Returns the feedback line shown under the Add button.
        public string Add(ElementDefinition element)
        {
            if (bench == null || !bench.IsReady || Experiment == null)
                return "Lock a tabletop first to place the lab.";
            if (Phase != LabPhase.Building)
                return "The reaction has run. Tap Try again to build it once more.";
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
            UpdateCondition();
            bool draggingMolecule = dragged is Molecule;
            bench.SetJarGuide(JarHint(), draggingMolecule, draggingMolecule && OverJar(dragged.RestPosition));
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
                    if (IgniterReady)
                        React();
                    else if (AllInJar && !observed)
                        Message?.Invoke("Watch the jar first: does anything happen without the condition?");
                    else
                        Message?.Invoke($"The {tool.Condition.toolName} is connected. Load every reactant into the jar first.");
                    return;
                }
                var atom = hit.collider.GetComponentInParent<Atom>();
                if (atom == null || !atoms.Contains(atom) || !TryHitBench(ray, out var grabbed))
                    return;
                if (atom.Molecule != null && atom.Molecule.InJar)
                {
                    Message?.Invoke($"This {atom.Molecule.Definition.formula} is already sealed in the bell jar.");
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
                        Message?.Invoke($"{ChemistryRules.Formula(Experiment.reactants)} are mixed in the jar, yet nothing happens: " +
                            $"at room temperature they do not react. A reaction needs its condition. Here: {Experiment.condition.ToLowerInvariant()}.");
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
                        $"Open Conditions and drag the {condition?.toolName ?? "tool"} next to the bell jar.");
            }
            bool ready = observed && conditions != null && conditions.IsMet(Experiment.requiredCondition);
            if (ready && !IgniterReady)
                Message?.Invoke("Safety: hydrogen mixed with oxygen explodes when lit, so in a real lab always test " +
                    "hydrogen's purity first. Now press the button on the spark generator.");
            IgniterReady = ready;
            conditions?.ActiveTool?.SetReady(ready);
        }

        // Ignite (or whatever the experiment's condition is): bonds break, the same atoms rearrange into
        // the products, and the learner watches what forms.
        public void React()
        {
            if (Phase != LabPhase.Building || !IgniterReady)
                return;
            StartCoroutine(ReactionSequence());
        }

        private IEnumerator ReactionSequence()
        {
            Phase = LabPhase.Reacting;
            CancelDrag();
            // The learner supplies the condition: the button clicks and a spark jumps the electrode gap.
            conditions.ActiveTool.Operate();
            bench.PlaySpark();
            yield return new WaitForSecondsRealtime(0.4f);
            // The mixture goes off: a loud pop, a flash and heat.
            LabAudio.Play(LabSound.Bang);
            LabAudio.Haptic();
            bench.PlayIgnition();
            Observe(ObservationMoment.Ignition);
            var reactantNames = new List<string>();
            foreach (var reactant in Experiment.reactants)
                reactantNames.Add(reactant.molecule.formula);
            Message?.Invoke($"{Experiment.condition}! The energy breaks the bonds in {string.Join(" and ", reactantNames)}.");
            StartCoroutine(Flash());
            foreach (var molecule in jarMolecules)
                molecule.Shaking = true;
            yield return new WaitForSecondsRealtime(0.7f);

            // Bonds break: the atoms burst apart and are free for a moment.
            scatter = new GameObject("Free atoms").transform;
            scatter.SetParent(bench.transform, false);
            scatter.localPosition = LabBench.ReactionZoneCentre + Vector3.up * (LabBench.JarBaseHeight + 0.05f);
            scatter.localScale = Vector3.one * 0.85f;
            var free = new List<Atom>();
            foreach (var molecule in jarMolecules)
            {
                foreach (var atom in molecule.Atoms)
                {
                    var spread = scatter.InverseTransformPoint(atom.transform.position) * 1.5f;
                    spread = Vector3.ClampMagnitude(new Vector3(spread.x, 0, spread.z), 0.04f) + Vector3.up * Mathf.Clamp(spread.y, -0.035f, 0.04f);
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
            foreach (var product in Experiment.products)
            {
                for (int n = 0; n < product.count; n++, index++)
                {
                    var definition = product.molecule;
                    ProductSlot(index, total, out var offset, out float height, out float yaw, out var labelSide);
                    var slot = LabBench.ReactionZoneCentre + Vector3.up * LabBench.JarBaseHeight + offset;
                    var target = bench.transform.TransformPoint(slot + Vector3.up * height);
                    var parts = new Atom[definition.atoms.Length];
                    for (int k = 0; k < parts.Length; k++)
                        parts[k] = TakeNearest(free, definition.atoms[k], target);
                    var formed = Molecule.Create(definition, bench.transform, parts, slot, yaw, kit, 4.5f, 0.8f);
                    formed.PlaceInJar(slot, height, yaw, labelSide);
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
        public void ResetLab()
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
            observed = false;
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

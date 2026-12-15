using System;
using UnityEngine;

namespace ARChemLab
{
    // When an observation becomes visible during the reaction. Ignition means "the condition is applied"
    // (spark, current, ...); GasCollected is when gas has gathered in the collecting tubes. ColourChange is a
    // solution changing colour; MassChecked is the balance read again after the reaction. Indicator is an
    // indicator taking its colour; Endpoint is the solution reaching neutral. Foam is foam bursting out of a vessel,
    // Warm the vessel heating up, Relights a glowing splint bursting into flame (the gas is oxygen).
    public enum ObservationMoment { Ignition, ProductsForm, Condensation, GasCollected, ColourChange, MassChecked, Indicator, Endpoint, Foam, Warm, Relights }

    // The vessel the reaction runs in: a bell jar for gas reactions, an electrolysis cell for splitting water,
    // a beaker on an electronic balance for weighing a reaction before and after, a conical flask for adding
    // one solution to another drop by drop, a tall measuring cylinder on a tray for a reaction that foams over.
    public enum VesselKind { BellJar, ElectrolysisCell, Balance, Flask, Cylinder }

    // How the reactants reach the vessel: built atom by atom, or poured in as a ready substance.
    public enum ReactantSupply { BuildFromAtoms, PourLiquid }

    // One line of the textbook "observations" list, e.g. "Loud pop" at ignition.
    [Serializable]
    public struct Observation
    {
        public string text;
        public ObservationMoment moment;
    }

    // Why a particular wrong condition does not work for this reaction, written for the learner.
    [Serializable]
    public struct ConditionFeedback
    {
        public ConditionDefinition condition;
        [TextArea] public string explanation;
    }

    [Serializable]
    public struct MoleculeAmount
    {
        public MoleculeDefinition molecule;
        public int count;
    }

    // One experiment the learner chooses before scanning: what to build, what reacts, and what forms.
    [CreateAssetMenu(menuName = "AR ChemLab/Experiment")]
    public sealed class ExperimentDefinition : ScriptableObject
    {
        public string number;
        public string title;
        [Tooltip("Rich text equation shown in the header, e.g. 2H<sub>2</sub> + O<sub>2</sub> → 2H<sub>2</sub>O")]
        public string equation;
        [Tooltip("Reaction type and condition, e.g. Combination · Ignite")]
        public string tags;
        [Tooltip("Shown on the bell-jar button, e.g. Ignite")]
        public string condition;
        public bool playable;
        [Tooltip("What the learner sees once the products form, e.g. droplets on the glass.")]
        [TextArea] public string observation;
        [Tooltip("The product is a vapour that condenses on the bell jar (fog, then droplets).")]
        public bool condenses;
        [Tooltip("The condition from the conditions library this reaction needs.")]
        public ConditionDefinition requiredCondition;
        public VesselKind vessel;
        public ReactantSupply supply;
        [Tooltip("Name of the poured substance, e.g. water")]
        public string supplyName;
        [Tooltip("A solid reactant laid on the bench by hand (e.g. an iron nail), taken from the Elements shelf.")]
        public ElementDefinition solidPiece;
        [Tooltip("What the solid piece is called, e.g. iron nail")]
        public string solidName;
        [Tooltip("An indicator added before the reaction to show it by colour, e.g. phenolphthalein.")]
        public MoleculeDefinition indicator;
        [Tooltip("The reactant added drop by drop from a dropper, e.g. hydrochloric acid.")]
        public MoleculeDefinition dropwise;
        [Tooltip("Something stirred in that takes no part in the reaction but changes what you see, e.g. dish soap.")]
        public MoleculeDefinition additive;
        [Tooltip("Shown while the reactants sit unreacted, before the condition is supplied.")]
        [TextArea] public string idleNote;
        [Tooltip("Shown once the condition tool is connected and the reaction may start (safety, set-up tips).")]
        [TextArea] public string readyNote;
        [Tooltip("One extra sentence for the result card: the key point of this experiment.")]
        [TextArea] public string takeaway;
        // A short line for the experiment carousel.
        [TextArea] public string blurb;
        // Seconds a careful learner needs; slower runs lose a point a second (see LabScore).
        public float parSeconds = 150f;
        [Tooltip("What to tell the learner when they try a wrong condition tool.")]
        public ConditionFeedback[] wrongConditions = Array.Empty<ConditionFeedback>();

        public string WrongConditionNote(ConditionDefinition tried)
        {
            foreach (var feedback in wrongConditions)
                if (feedback.condition == tried) return feedback.explanation;
            return $"The {tried.toolName.ToLowerInvariant()} provides {tried.arrowLabel}, but that is not the condition this reaction needs.";
        }
        // No condition needed: the reaction runs by itself at room temperature.
        public bool NeedsNoCondition => requiredCondition == null;

        // The liquid that is poured in (copper sulfate solution, water), not a solid piece.
        public MoleculeDefinition PouredSubstance
        {
            get
            {
                foreach (var reactant in reactants)
                    if (reactant.molecule != null && reactant.molecule.state == MatterState.Liquid) return reactant.molecule;
                return reactants.Length > 0 ? reactants[0].molecule : null;
            }
        }

        public Observation[] observations = Array.Empty<Observation>();
        public MoleculeAmount[] reactants = Array.Empty<MoleculeAmount>();
        public MoleculeAmount[] products = Array.Empty<MoleculeAmount>();
    }
}

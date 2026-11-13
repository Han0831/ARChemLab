using System;
using UnityEngine;

namespace ARChemLab
{
    // When an observation becomes visible during the reaction.
    public enum ObservationMoment { Ignition, ProductsForm, Condensation }

    // One line of the textbook "observations" list, e.g. "Loud pop" at ignition.
    [Serializable]
    public struct Observation
    {
        public string text;
        public ObservationMoment moment;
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
        public Observation[] observations = Array.Empty<Observation>();
        public MoleculeAmount[] reactants = Array.Empty<MoleculeAmount>();
        public MoleculeAmount[] products = Array.Empty<MoleculeAmount>();
    }
}

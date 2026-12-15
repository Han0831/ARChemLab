using UnityEngine;

namespace ARChemLab
{
    // The chemicals library, like a reagent shelf: elements in atomic-number order, then substances.
    // The order never changes between experiments; the experiment only decides which items are needed.
    [CreateAssetMenu(menuName = "AR ChemLab/Chemical Library")]
    public sealed class ChemicalLibrary : ScriptableObject
    {
        public ElementDefinition[] elements;
        public MoleculeDefinition[] substances;
    }
}

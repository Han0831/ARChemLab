using UnityEngine;

namespace ARChemLab
{
    public enum MatterState { Gas, Liquid, Solid }

    // A molecule as a ball-and-stick model: which atoms, where they sit, and which pairs are bonded.
    [CreateAssetMenu(menuName = "AR ChemLab/Molecule")]
    public sealed class MoleculeDefinition : ScriptableObject
    {
        [Tooltip("Rich text, e.g. H<sub>2</sub>O")]
        public string formula;
        public string moleculeName;
        [TextArea] public string fact;
        public bool isGas;
        [Header("Chemicals library")]
        public MatterState state;
        [Tooltip("Relative molecular mass, e.g. 18.02")]
        public string molarMass;
        [Tooltip("Card colour in the chemicals library.")]
        public Color accent = Color.white;
        public ElementDefinition[] atoms;
        [Tooltip("Atom centres in metres, molecule space (X along the molecule, Y up).")]
        public Vector3[] positions;
        [Tooltip("Pairs of indices into atoms.")]
        public Vector2Int[] bonds;

        public int CountOf(ElementDefinition element)
        {
            int count = 0;
            foreach (var atom in atoms)
                if (atom == element) count++;
            return count;
        }
    }
}

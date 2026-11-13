using UnityEngine;

namespace ARChemLab
{
    [CreateAssetMenu(menuName = "AR ChemLab/Element")]
    public sealed class ElementDefinition : ScriptableObject
    {
        public string symbol;
        public string elementName;
        public int atomicNumber;
        public string atomicMass;
        [TextArea] public string description;
        public Color accent;
        [Header("3D atom")]
        public Material atomMaterial;
        [Tooltip("Sphere radius on the lab bench, in metres.")]
        public float atomRadius = 0.012f;
    }
}

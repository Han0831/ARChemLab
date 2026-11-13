using UnityEngine;

namespace ARChemLab
{
    // Something the learner can drag around the bench: a lone atom or a whole molecule.
    public interface ILabPiece
    {
        // Resting point in bench-local coordinates (on the bench top).
        Vector3 RestPosition { get; }
        // Radius of the circle it covers on the bench, used to keep pieces apart.
        float Footprint { get; }
        void MoveTo(Vector3 restPosition);
        void SetDragging(bool dragging);
    }
}

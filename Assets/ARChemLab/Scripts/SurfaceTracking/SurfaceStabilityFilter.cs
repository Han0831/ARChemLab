using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace ARChemLab
{
    public sealed class SurfaceStabilityFilter
    {
        private TrackableId planeId;
        private Vector3 sampleOrigin;
        private float stableSince;
        private bool hasSample;

        public bool HasCandidate => hasSample;

        // Measure against the start of the dwell, so slow cumulative drift also resets it.
        public bool Observe(TrackableId id, Vector3 position, float time)
        {
            if (!hasSample || id != planeId || Vector3.Distance(sampleOrigin, position) > 0.035f)
            {
                hasSample = true;
                planeId = id;
                sampleOrigin = position;
                stableSince = time;
            }
            return time - stableSince >= 0.65f;
        }

        public void Reset()
        {
            hasSample = false;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace ARChemLab
{
    // The elephant-toothpaste foam, simulated once in the editor (FoamRopeSim) and stored frame by frame: the
    // device just plays it back, so it costs nothing to compute and looks exactly as it was checked.
    // Each frame is the rope's points from the head (in the opening) to the free end. Points are only ever
    // added at the head, so the same point keeps its place counted from the free end.
    public sealed class FoamBake : ScriptableObject
    {
        public float frameRate = 30f;
        public float mouthY;
        public int[] counts = new int[0];
        public int[] offsets = new int[0];
        public Vector3[] points = new Vector3[0];

        public int Frames => counts.Length;
        public float Duration => Frames > 0 ? (Frames - 1) / frameRate : 0f;

        // The pose at time t (seconds since the foam began to come out), between the two nearest frames.
        public void Sample(float t, List<Vector3> into)
        {
            into.Clear();
            if (Frames == 0) return;
            float f = Mathf.Clamp(t * frameRate, 0f, Frames - 1);
            int a = Mathf.FloorToInt(f), b = Mathf.Min(a + 1, Frames - 1);
            float blend = f - a;
            int countA = counts[a], countB = counts[b];
            for (int k = 0; k < countB; k++)
            {
                var to = points[offsets[b] + k];
                int fromEnd = countB - 1 - k;
                var from = fromEnd < countA ? points[offsets[a] + countA - 1 - fromEnd] : to;
                into.Add(Vector3.LerpUnclamped(from, to, blend));
            }
        }

        public void Record(IReadOnlyList<List<Vector3>> frames, float rate, float mouth)
        {
            frameRate = rate;
            mouthY = mouth;
            counts = new int[frames.Count];
            offsets = new int[frames.Count];
            int total = 0;
            for (int i = 0; i < frames.Count; i++)
            {
                offsets[i] = total;
                counts[i] = frames[i].Count;
                total += frames[i].Count;
            }
            points = new Vector3[total];
            for (int i = 0; i < frames.Count; i++)
                frames[i].CopyTo(points, offsets[i]);
        }
    }
}

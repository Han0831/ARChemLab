using System.Collections.Generic;
using UnityEngine;

namespace ARChemLab
{
    // The physics of the elephant-toothpaste foam rope, run once in the editor and baked (see FoamBake): the
    // device only plays the result back. Because it never runs on the device, it can afford small steps, many
    // constraint passes and full self-collision.
    //
    // The rope is a chain of points (Verlet: gravity, fixed spacing, resistance to sharp folds). Foam is pushed
    // out of the cylinder's opening, fast at first and dying away: new points are inserted at the head, which
    // stays pinned in the opening, so the older foam is pushed up and out. It rises as a column, bends over,
    // and then, like toothpaste squeezed onto a plate, lays itself down in coils that stack on top of each
    // other around the cylinder. Foam is sticky: where it touches the tray or other foam, it stays put.
    // Positions are local to the rig (FoamSet).
    public sealed class FoamRopeSim
    {
        public const float Segment = 0.006f;
        public const float Radius = 0.0165f;
        public const int MaxPoints = 150;
        public const float Step = 1f / 240f;
        private const int Passes = 12;

        public float Gravity = 3.2f;
        public float StartSpeed = 0.55f;
        public float Fade = 1.5f;
        public float Sideways = 0.003f;
        // The way the foam leaves the opening: not quite straight up (to the learner's right, a little back),
        // so the column arcs over instead of crumpling back down onto itself.
        public Vector3 Out = new Vector3(0.16f, 1f, 0.05f).normalized;
        public float Stick = 0.3f;

        private readonly Vector3 mouth;
        private readonly float glassRadius, glassBottom;
        private readonly System.Func<float, float, float> floorAt;
        public Rect Bounds = new Rect(-10f, -10f, 20f, 20f);
        // Round things standing on the bench: x, z of the centre and the radius.
        public readonly List<Vector3> Posts = new List<Vector3>();

        private readonly List<Vector3> pos = new List<Vector3>();
        private readonly List<Vector3> prev = new List<Vector3>();
        private readonly List<bool> touching = new List<bool>();
        private readonly System.Random random = new System.Random(11);
        private float extruded, settling;

        public float Time { get; private set; }
        public IReadOnlyList<Vector3> Points => pos;
        // Set: nothing has come out for a while and the foam has stopped. The bake ends here.
        public bool Settled => settling > 2.5f;
        public bool Pushing => Speed(Time) > 0f && pos.Count < MaxPoints;

        public FoamRopeSim(Vector3 mouth, float glassRadius, float glassBottom, System.Func<float, float, float> floorAt)
        {
            this.mouth = mouth;
            this.glassRadius = glassRadius;
            this.glassBottom = glassBottom;
            this.floorAt = floorAt;
        }

        // How fast foam leaves the opening, in metres a second.
        public float Speed(float t)
        {
            float speed = StartSpeed * Mathf.Exp(-t / Fade);
            return speed < 0.015f ? 0f : speed;
        }

        // Thinner in the neck of the cylinder, swelling as it comes out; slowly thicker and thinner along its length.
        // index counts from the head (the opening); the free end is index count - 1.
        public static float RadiusAt(int index, int count, float height, float mouthY)
        {
            int id = count - 1 - index;
            float lump = 0.9f + 0.16f * Mathf.PerlinNoise(id * 0.07f, 0.5f);
            float neck = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((height - mouthY) / 0.015f + (index > 3 ? 1f : 0f)));
            return Radius * lump * neck;
        }

        private float RadiusOf(int i) => RadiusAt(i, pos.Count, pos[i].y, mouth.y);

        public void Tick()
        {
            float speed = pos.Count < MaxPoints ? Speed(Time) : 0f;
            Time += Step;
            if (speed > 0f)
            {
                if (pos.Count == 0) Add(speed);
                extruded += speed * Step;
                while (extruded >= Segment && pos.Count < MaxPoints)
                {
                    extruded -= Segment;
                    Add(speed);
                }
            }
            if (pos.Count == 0) return;
            pos[0] = mouth + Out * Mathf.Min(extruded, Segment);
            prev[0] = pos[0];

            // Once nothing more comes out, the foam drains and sets: it slows to a stop within a second or two.
            if (speed <= 0f) settling += Step; else settling = 0f;
            float keep = Mathf.Lerp(0.997f, 0.94f, Mathf.Clamp01(settling / 1.5f));
            var gravity = Vector3.down * Gravity * Step * Step;
            for (int i = 1; i < pos.Count; i++)
            {
                var velocity = (pos[i] - prev[i]) * keep;
                prev[i] = pos[i];
                pos[i] += velocity + gravity;
                touching[i] = false;
            }
            for (int pass = 0; pass < Passes; pass++)
            {
                for (int i = 0; i + 1 < pos.Count; i++)
                    Keep(i, i + 1, Segment, 1f, true);
                // Foam has body: it bends in curves, it does not fold flat.
                for (int i = 0; i + 2 < pos.Count; i++)
                    Keep(i, i + 2, Segment * 1.93f, 0.6f, false);
                Collide();
            }
            // Sticky foam: anything resting on the tray or on other foam loses most of its motion.
            for (int i = 1; i < pos.Count; i++)
                if (touching[i])
                    prev[i] = Vector3.Lerp(prev[i], pos[i], Stick);
        }

        // Largest movement of any point in the last step, in metres a second.
        public int MostMoving()
        {
            int best = 0; float most = -1f;
            for (int i = 1; i < pos.Count; i++)
            {
                float m = (pos[i] - prev[i]).sqrMagnitude;
                if (m > most) { most = m; best = i; }
            }
            return best;
        }

        public float Motion()
        {
            float most = 0f;
            for (int i = 1; i < pos.Count; i++)
                most = Mathf.Max(most, (pos[i] - prev[i]).magnitude / Step);
            return most;
        }

        private void Add(float speed)
        {
            // A little wobble.
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            var sideways = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Sideways * (float)random.NextDouble();
            pos.Insert(0, mouth);
            prev.Insert(0, mouth);
            touching.Insert(0, false);
            if (pos.Count > 1)
                prev[1] = pos[1] - (Out * speed + sideways) * Step;
        }

        private void Keep(int a, int b, float length, float stiffness, bool exact)
        {
            var delta = pos[b] - pos[a];
            float distance = delta.magnitude;
            if (distance < 1e-7f) return;
            if (!exact && distance >= length) return;
            var correction = delta * ((distance - length) / distance) * stiffness;
            if (a == 0)
                pos[b] -= correction;
            else
            {
                pos[a] += correction * 0.5f;
                pos[b] -= correction * 0.5f;
            }
        }

        private float Floor(Vector3 p, float r)
        {
            float highest = floorAt(p.x, p.z);
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                foreach (float reach in new[] { 0.5f, 1f })
                    highest = Mathf.Max(highest, floorAt(p.x + Mathf.Cos(a) * r * reach, p.z + Mathf.Sin(a) * r * reach));
            }
            return highest;
        }

        private void Collide()
        {
            // Foam rests on foam: coils stack instead of sinking into each other.
            for (int i = 1; i < pos.Count; i++)
            {
                float ri = RadiusOf(i);
                for (int j = i + 7; j < pos.Count; j++)
                {
                    var delta = pos[j] - pos[i];
                    float limit = (ri + RadiusOf(j)) * 0.94f;
                    float distance2 = delta.sqrMagnitude;
                    if (distance2 >= limit * limit) continue;
                    if (distance2 < 1e-12f) delta = Vector3.up * 1e-6f;
                    float distance = Mathf.Max(1e-6f, Mathf.Sqrt(distance2));
                    var push = delta * ((limit - distance) / distance) * 0.5f;
                    pos[i] -= push;
                    pos[j] += push;
                    touching[i] = touching[j] = true;
                }
            }
            // Then the solid things, last, so nothing is left pushed into them.
            for (int i = 1; i < pos.Count; i++)
            {
                var p = pos[i];
                float r = RadiusOf(i);
                var radial = new Vector2(p.x - mouth.x, p.z - mouth.z);
                float fromAxis = radial.magnitude;
                if (i <= 2)
                {
                    // Still in the opening: on the line the foam leaves along.
                    var along = mouth + Out * Mathf.Max(0f, Vector3.Dot(p - mouth, Out));
                    p = Vector3.Lerp(p, along, 0.5f);
                }
                else
                {
                    if (fromAxis < 1e-6f) radial = Vector2.right; else radial /= fromAxis;
                    if (p.y < mouth.y && p.y > glassBottom - r)
                    {
                        // Beside the glass: out to its wall. Inside its outline (fallen onto the opening): up on top.
                        if (fromAxis < glassRadius + r)
                        {
                            if (fromAxis > glassRadius * 0.6f || p.y < mouth.y - r)
                            {
                                p.x = mouth.x + radial.x * (glassRadius + r);
                                p.z = mouth.z + radial.y * (glassRadius + r);
                            }
                            else
                                p.y = mouth.y;
                            touching[i] = true;
                        }
                    }
                    // The rim of the opening.
                    var rim = new Vector3(mouth.x + radial.x * glassRadius, mouth.y, mouth.z + radial.y * glassRadius);
                    var off = p - rim;
                    if (off.sqrMagnitude < r * r && fromAxis > glassRadius * 0.5f)
                    {
                        p = rim + off.normalized * r;
                        touching[i] = true;
                    }
                }
                p.x = Mathf.Clamp(p.x, Bounds.xMin + r, Bounds.xMax - r);
                p.z = Mathf.Clamp(p.z, Bounds.yMin + r, Bounds.yMax - r);
                foreach (var post in Posts)
                {
                    var away = new Vector2(p.x - post.x, p.z - post.z);
                    float clear = post.y + r;
                    if (away.sqrMagnitude >= clear * clear) continue;
                    if (away.sqrMagnitude < 1e-10f) away = Vector2.right;
                    away = away.normalized * clear;
                    p.x = post.x + away.x;
                    p.z = post.z + away.y;
                    touching[i] = true;
                }
                // Pushed out of the glass, a post or past the edge: carried along, not flung away.
                if (i > 2) prev[i] += p - pos[i];
                float floor = Floor(p, r) + r * 1.04f;
                if (p.y < floor)
                {
                    p.y = floor;
                    // Resting on it, not bouncing off it: no speed into or out of the floor.
                    var before = prev[i];
                    prev[i] = new Vector3(before.x, Mathf.Max(before.y, p.y), before.z);
                    touching[i] = true;
                }
                pos[i] = p;
            }
        }
    }
}

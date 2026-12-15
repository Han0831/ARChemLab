using System.Collections.Generic;
using UnityEngine;

namespace ARChemLab
{
    // Draws the elephant-toothpaste foam rope from a list of points (head in the cylinder's opening, then out
    // to the free end): a smooth, thick tube with a rounded end, like toothpaste. The motion itself is baked in
    // the editor (FoamRopeSim, FoamBake); this only turns a pose into a mesh, and only when the pose changes.
    // Positions are local to the rig.
    public sealed class FoamRope
    {
        private const int Sides = 16;
        private const int Subdivisions = 3;
        private const int CapRings = 6;
        // Just inside the measuring cylinder's inner wall.
        private const float NeckLimit = 0.0102f;

        private readonly Vector3 mouth;
        private readonly Mesh mesh;
        private readonly GameObject body;
        private readonly List<Vector3> shown = new List<Vector3>();

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public int Count => shown.Count;

        public FoamRope(Transform parent, Material material, Vector3 mouth)
        {
            this.mouth = mouth;
            mesh = new Mesh { name = "Foam rope" };
            mesh.MarkDynamic();
            body = LabMeshKit.Visual("Foam rope", parent, mesh, material);
            Clear();
        }

        public void Destroy()
        {
            if (mesh != null) Object.Destroy(mesh);
        }

        public void Clear()
        {
            shown.Clear();
            body.SetActive(false);
        }

        // The highest point of the foam, for the splint and the steam.
        public Vector3 Top
        {
            get
            {
                var top = mouth;
                foreach (var p in shown)
                    if (p.y > top.y) top = p;
                return top;
            }
        }

        public void Show(List<Vector3> points)
        {
            shown.Clear();
            shown.AddRange(points);
            if (points.Count < 2)
            {
                body.SetActive(false);
                return;
            }
            Build(points, mouth, vertices, normals, uvs, triangles);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            body.SetActive(true);
        }

        // The tube for a pose. Also used by the editor bake to check the drawn surface against everything
        // around it.
        public static void Build(IReadOnlyList<Vector3> points, Vector3 mouth, List<Vector3> vertices, List<Vector3> normals,
            List<Vector2> uvs, List<int> triangles)
        {
            vertices.Clear();
            normals.Clear();
            uvs.Clear();
            triangles.Clear();
            int count = points.Count;
            if (count < 2) return;

            // Control points from inside the cylinder out to the free end, eased a little so no corner is sharp.
            var control = new List<Vector3>(count + 1) { mouth + Vector3.down * 0.025f };
            var radius = new List<float>(count + 1) { FoamRopeSim.Radius * 0.58f };
            for (int i = 0; i < count; i++)
            {
                control.Add(points[i]);
                radius.Add(FoamRopeSim.RadiusAt(i, count, points[i].y, mouth.y));
            }
            for (int k = 2; k + 1 < control.Count; k++)
                control[k] = Vector3.Lerp(control[k], (control[k - 1] + control[k + 1]) * 0.5f, 0.25f);

            var centre = new List<Vector3>();
            var width = new List<float>();
            int n = control.Count;
            for (int k = 0; k + 1 < n; k++)
            {
                var p0 = control[Mathf.Max(0, k - 1)];
                var p1 = control[k];
                var p2 = control[k + 1];
                var p3 = control[Mathf.Min(n - 1, k + 2)];
                for (int s = 0; s < Subdivisions; s++)
                {
                    float t = (float)s / Subdivisions;
                    centre.Add(CatmullRom(p0, p1, p2, p3, t));
                    width.Add(Mathf.Lerp(radius[k], radius[k + 1], t));
                }
            }
            centre.Add(control[n - 1]);
            width.Add(radius[n - 1]);

            // Where the rope bends tighter than it is thick, its inner side would fold through itself: pinch
            // it there instead, as a real foam rope creases.
            var pinched = new List<float>(width);
            // Measured over one control segment each way, so small wobbles do not count as bends.
            for (int k = Subdivisions; k + Subdivisions < centre.Count; k++)
            {
                float bend = BendRadius(centre[k - Subdivisions], centre[k], centre[k + Subdivisions]);
                if (bend < width[k] * 1.05f) pinched[k] = Mathf.Max(width[k] * 0.62f, bend * 0.95f);
            }
            for (int k = 1; k + 1 < centre.Count; k++)
                width[k] = Mathf.Min(pinched[k], (pinched[k - 1] + pinched[k] * 2f + pinched[k + 1]) * 0.25f);

            // Inside the cylinder's neck the foam fills the glass but never cuts into its wall.
            for (int k = 0; k < centre.Count; k++)
                if (centre[k].y < mouth.y + 0.006f)
                    width[k] = Mathf.Min(width[k], NeckLimit);

            int ring = Sides + 1;
            var tangent = (centre[1] - centre[0]).normalized;
            var normal = Vector3.Cross(tangent, Vector3.right).normalized;
            if (normal.sqrMagnitude < 0.1f) normal = Vector3.Cross(tangent, Vector3.forward).normalized;
            float length = 0f;
            for (int k = 0; k < centre.Count; k++)
            {
                if (k > 0) length += Vector3.Distance(centre[k], centre[k - 1]);
                var next = k + 1 < centre.Count ? centre[k + 1] - centre[k] : centre[k] - centre[k - 1];
                if (next.sqrMagnitude > 1e-12f)
                {
                    var newTangent = next.normalized;
                    normal = Quaternion.FromToRotation(tangent, newTangent) * normal;
                    tangent = newTangent;
                }
                AddRing(centre[k], tangent, normal, width[k], 0f, length / (Mathf.PI * 2f * FoamRopeSim.Radius), vertices, normals, uvs);
            }
            // A rounded end.
            var end = centre[centre.Count - 1];
            float endWidth = width[width.Count - 1];
            for (int c = 1; c <= CapRings; c++)
            {
                float angle = c / (float)CapRings * Mathf.PI * 0.5f;
                float v = (length + endWidth * Mathf.Sin(angle)) / (Mathf.PI * 2f * FoamRopeSim.Radius);
                AddRing(end + tangent * endWidth * Mathf.Sin(angle), tangent, normal, endWidth * Mathf.Max(0.02f, Mathf.Cos(angle)), angle, v,
                    vertices, normals, uvs);
            }
            int rings = vertices.Count / ring;
            for (int k = 0; k + 1 < rings; k++)
                for (int side = 0; side < Sides; side++)
                {
                    int a = k * ring + side, b = a + 1, c = a + ring, d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
        }

        private static void AddRing(Vector3 centre, Vector3 tangent, Vector3 normal, float width, float capAngle, float v,
            List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs)
        {
            var binormal = Vector3.Cross(tangent, normal);
            for (int side = 0; side <= Sides; side++)
            {
                float angle = side * Mathf.PI * 2f / Sides;
                var direction = normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle);
                vertices.Add(centre + direction * width);
                normals.Add((direction * Mathf.Cos(capAngle) + tangent * Mathf.Sin(capAngle)).normalized);
                uvs.Add(new Vector2((float)side / Sides, v));
            }
        }

        // Radius of the circle through three points (infinite when they are in a line).
        private static float BendRadius(Vector3 a, Vector3 b, Vector3 c)
        {
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), ca = Vector3.Distance(c, a);
            float twiceArea = Vector3.Cross(b - a, c - a).magnitude;
            return twiceArea < 1e-12f ? float.MaxValue : ab * bc * ca / (2f * twiceArea);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}

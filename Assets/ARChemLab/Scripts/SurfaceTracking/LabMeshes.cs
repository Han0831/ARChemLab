using System.Collections.Generic;
using UnityEngine;

namespace ARChemLab
{
    // Small procedural shapes for the lab bench, built in the bench's local frame (Y up, surface at y = 0).
    public static class LabMeshes
    {
        public static List<Vector3> RoundedRect(float width, float depth, float radius, float y, float offset = 0, int cornerSegments = 8)
        {
            var points = new List<Vector3>();
            float hx = width * 0.5f - radius, hz = depth * 0.5f - radius;
            var centres = new[] { new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(-hx, -hz), new Vector2(hx, -hz) };
            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i <= cornerSegments; i++)
                {
                    float angle = (c + (float)i / cornerSegments) * Mathf.PI * 0.5f;
                    var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var p = centres[c] + normal * (radius + offset);
                    points.Add(new Vector3(p.x, y, p.y));
                }
            }
            return points;
        }

        public static List<Vector3> Circle(Vector3 centre, float radius, int segments = 64)
        {
            var points = new List<Vector3>(segments);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                points.Add(centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
            }
            return points;
        }

        public sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public Builder Fan(Vector3 centre, IReadOnlyList<Vector3> loop)
            {
                int c = vertices.Count;
                vertices.Add(centre);
                vertices.AddRange(loop);
                for (int i = 0; i < loop.Count; i++)
                {
                    triangles.Add(c);
                    triangles.Add(c + 1 + (i + 1) % loop.Count);
                    triangles.Add(c + 1 + i);
                }
                return this;
            }

            // Quads between two matching closed loops.
            public Builder Strip(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b)
            {
                int start = vertices.Count, n = a.Count;
                vertices.AddRange(a);
                vertices.AddRange(b);
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    triangles.Add(start + i); triangles.Add(start + n + i); triangles.Add(start + j);
                    triangles.Add(start + j); triangles.Add(start + n + i); triangles.Add(start + n + j);
                }
                return this;
            }

            // A flat outline band of the given width centred on a closed loop around `centre`.
            public Builder Ribbon(IReadOnlyList<Vector3> loop, Vector3 centre, float width)
            {
                var inner = new List<Vector3>(loop.Count);
                var outer = new List<Vector3>(loop.Count);
                foreach (var p in loop)
                {
                    var outward = Vector3.ProjectOnPlane(p - centre, Vector3.up).normalized * (width * 0.5f);
                    inner.Add(p - outward);
                    outer.Add(p + outward);
                }
                return Strip(inner, outer);
            }

            public Builder Prism(IReadOnlyList<Vector3> topLoop, float height)
            {
                var bottom = new List<Vector3>(topLoop.Count);
                var centre = Vector3.zero;
                foreach (var p in topLoop)
                {
                    bottom.Add(p - Vector3.up * height);
                    centre += p;
                }
                return Strip(bottom, topLoop).Fan(centre / topLoop.Count, topLoop);
            }

            // Surface of revolution around the local Y axis through `axis`; profile is (radius, height).
            public Builder Lathe(Vector3 axis, IReadOnlyList<Vector2> profile, int segments = 48)
            {
                for (int i = 0; i + 1 < profile.Count; i++)
                    Strip(Circle(axis + Vector3.up * profile[i].y, Mathf.Max(profile[i].x, 1e-4f), segments),
                        Circle(axis + Vector3.up * profile[i + 1].y, Mathf.Max(profile[i + 1].x, 1e-4f), segments));
                return this;
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}

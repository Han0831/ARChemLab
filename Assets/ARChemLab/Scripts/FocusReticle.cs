using UnityEngine;

namespace ARChemLab
{
    // Apple Measure-style focus reticle: a ring lying flat on the surface with a centre dot.
    // Open arcs mean "still finding the surface"; the ring closes once the surface is locked.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FocusReticle : MonoBehaviour
    {
        private const int Segments = 96;
        private const int Gaps = 4;
        private const float OpenGapDegrees = 26f;
        private const float RingInner = 0.9f;
        private const float DotRadius = 0.07f;
        // Radius as a fraction of camera distance, so the ring keeps a steady size on screen.
        private const float ScreenSizeFactor = 0.13f;

        private Mesh mesh;
        private Material material;
        private float openness = 1f;
        private float targetOpenness = 1f;
        private float builtOpenness = -1f;
        private Color color = Color.white;
        private Color targetColor = Color.white;

        public void Initialize(Material source)
        {
            material = new Material(source);
            material.SetFloat("_Cull", 0);
            mesh = new Mesh { name = "Focus reticle" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            Rebuild();
        }

        public void Show(Pose pose, Vector3 cameraPosition, bool locked, bool instant)
        {
            targetOpenness = locked ? 0f : 1f;
            targetColor = locked ? new Color(0.51f, 0.92f, 0.77f) : Color.white;
            if (instant || !gameObject.activeSelf)
            {
                openness = targetOpenness;
                color = targetColor;
            }
            float radius = Mathf.Clamp(Vector3.Distance(cameraPosition, pose.position) * ScreenSizeFactor, 0.03f, 0.3f);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            transform.localScale = Vector3.one * radius;
            gameObject.SetActive(true);
        }

        // Locked: a real object on the table. Keep its world size so it does not grow or shrink as the phone moves.
        public void ShowFixed(Pose pose)
        {
            targetOpenness = 0f;
            targetColor = new Color(0.51f, 0.92f, 0.77f);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            float blend = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
            openness = Mathf.MoveTowards(openness, targetOpenness, Time.unscaledDeltaTime * 4f);
            color = Color.Lerp(color, targetColor, blend);
            material.SetColor("_BaseColor", color);
            if (Mathf.Abs(openness - builtOpenness) > 0.01f) Rebuild();
        }

        private void Rebuild()
        {
            builtOpenness = openness;
            float gap = OpenGapDegrees * openness * Mathf.Deg2Rad;
            float arc = Mathf.PI * 2f / Gaps - gap;
            int perArc = Segments / Gaps;
            const int dotSegments = 24;
            var vertices = new Vector3[Gaps * (perArc + 1) * 2 + dotSegments + 1];
            var triangles = new int[Gaps * perArc * 6 + dotSegments * 3];
            int v = 0, t = 0;
            for (int a = 0; a < Gaps; a++)
            {
                // Gaps sit on the diagonals, so the ring reads as four open brackets while searching.
                float start = a * Mathf.PI * 2f / Gaps + gap * 0.5f + Mathf.PI / Gaps;
                int first = v;
                for (int i = 0; i <= perArc; i++)
                {
                    float angle = start + arc * i / perArc;
                    var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    vertices[v++] = direction * RingInner;
                    vertices[v++] = direction;
                }
                for (int i = 0; i < perArc; i++)
                {
                    int k = first + i * 2;
                    triangles[t++] = k; triangles[t++] = k + 2; triangles[t++] = k + 1;
                    triangles[t++] = k + 1; triangles[t++] = k + 2; triangles[t++] = k + 3;
                }
            }
            int centre = v;
            vertices[v++] = Vector3.zero;
            for (int i = 0; i < dotSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / dotSegments;
                vertices[v++] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * DotRadius;
                triangles[t++] = centre;
                triangles[t++] = centre + 1 + (i + 1) % dotSegments;
                triangles[t++] = centre + 1 + i;
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }
    }
}

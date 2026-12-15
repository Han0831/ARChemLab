using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // A magnified circle beside the apparatus: what the particles do, drawn as a simplified model. A dark disc
    // with a mint ring always faces the learner, with a title above, a legend below that says it is a
    // simplified model, and a thin line to the spot it magnifies. The rig that owns it moves the particles.
    public sealed class MagnifiedView : LabRig
    {
        public const float Radius = 0.034f;
        private const float Depth = -0.003f;

        // A particle moving in the lens plane (x right, y up). Size is its diameter.
        public sealed class Particle
        {
            public Transform Body;
            public MeshRenderer Renderer;
            public Vector2 Home, Start;
            public Color Colour;
            public float Size;
            public float Phase;
            public bool Fixed;
        }

        private readonly List<Particle> particles = new List<Particle>();
        private MaterialPropertyBlock block;
        private Material particleMaterial, liquid;
        private TMP_FontAsset font;
        private LineRenderer leader;
        private Transform target;
        private Vector3 targetPoint;
        private float appear;

        public IReadOnlyList<Particle> Particles => particles;

        public static MagnifiedView Create(Transform parent, Vector3 localPosition, Material liquid, Material metal, Material glow,
            TMP_FontAsset font, string title, string legend)
        {
            var view = new GameObject("Magnified view").AddComponent<MagnifiedView>();
            view.transform.SetParent(parent, false);
            view.transform.localPosition = localPosition;
            view.Build(liquid, metal, glow, font, title, legend);
            view.gameObject.SetActive(false);
            return view;
        }

        private void Build(Material liquidSource, Material metal, Material glow, TMP_FontAsset labelFont, string title, string legend)
        {
            block = new MaterialPropertyBlock();
            liquid = liquidSource;
            font = labelFont;
            particleMaterial = Tinted(metal, Color.white);
            // Discs are built flat (XZ) and turned to face the learner (-Z in the view).
            Flat(Part("Lens disc", transform, new LabMeshes.Builder().Fan(Vector3.zero, LabMeshes.Circle(Vector3.zero, Radius)),
                Tinted(liquid, new Color(0.17f, 0.12f, 0.09f, 0.9f))), 0f);
            Flat(Part("Lens ring", transform, new LabMeshes.Builder().Ribbon(LabMeshes.Circle(Vector3.zero, Radius), Vector3.zero, 0.0016f),
                Tinted(glow, LabTheme.Butter)), -0.0004f);

            var heading = Text(transform, font, 0.06f, LabTheme.Butter, new Vector2(0.14f, 0.012f));
            heading.text = title;
            heading.fontStyle = FontStyles.Bold;
            heading.transform.localPosition = new Vector3(0f, Radius + 0.009f, 0f);
            var key = Text(transform, font, 0.05f, LabTheme.Cream, new Vector2(0.15f, 0.022f));
            key.text = "<color=#D8C9B4>Simplified model</color>\n" + legend;
            key.transform.localPosition = new Vector3(0f, -Radius - 0.021f, 0f);

            leader = new GameObject("Lens leader", typeof(LineRenderer)).GetComponent<LineRenderer>();
            leader.transform.SetParent(transform, false);
            leader.useWorldSpace = true;
            leader.positionCount = 2;
            leader.material = Tinted(glow, LabTheme.Alpha(LabTheme.Butter, 0.8f));
            leader.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            leader.widthMultiplier = 0.0009f;
        }

        // Small captions just under the circle, e.g. NAIL on the left and SOLUTION on the right.
        public void AddSideLabels(string left, string right)
        {
            foreach (var (word, x) in new[] { (left, -0.024f), (right, 0.022f) })
            {
                var side = Text(transform, font, 0.042f, LabTheme.Cream, new Vector2(0.04f, 0.008f));
                side.text = word;
                side.fontStyle = FontStyles.Bold;
                side.transform.localPosition = new Vector3(x, -Radius - 0.004f, 0f);
            }
        }

        // A faint band filling the circle left of x: a solid surface (the nail) at the edge of the view.
        public void AddBand(float x, Color colour)
        {
            var loop = new List<Vector3>();
            float limit = Mathf.Acos(Mathf.Clamp(x / Radius, -1f, 1f));
            for (int i = 0; i <= 24; i++)
            {
                float angle = Mathf.Lerp(limit, Mathf.PI * 2f - limit, i / 24f);
                loop.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Radius);
            }
            Flat(Part("Band", transform, new LabMeshes.Builder().Fan(new Vector3((x - Radius) * 0.5f, 0f, 0f), loop), Tinted(liquid, colour)), -0.0002f);
        }

        // The leader line runs from the circle's right edge to this point on the apparatus.
        public void PointAt(Transform spot, Vector3 localPoint)
        {
            target = spot;
            targetPoint = localPoint;
        }

        public Particle Add(Vector2 home, Color colour, float size, bool fixedInPlace = false)
        {
            var body = Visual("Particle", transform, Sphere, particleMaterial).transform;
            var particle = new Particle
            {
                Body = body, Renderer = body.GetComponent<MeshRenderer>(), Home = home, Start = home, Colour = colour,
                Size = size, Phase = particles.Count * 1.7f, Fixed = fixedInPlace,
            };
            particles.Add(particle);
            Place(particle, home);
            Paint(particle);
            return particle;
        }

        // A smaller sphere fixed to a particle (the H in OH-), offset in units of the particle's diameter.
        public MeshRenderer Attach(Particle particle, Vector2 offset, Color colour, float scale)
        {
            var part = Visual("Attached", particle.Body, Sphere, particleMaterial).transform;
            part.localPosition = new Vector3(offset.x, offset.y, 0f);
            part.localScale = Vector3.one * scale;
            var meshRenderer = part.GetComponent<MeshRenderer>();
            Paint(meshRenderer, colour);
            return meshRenderer;
        }

        public void Paint(Particle particle)
        {
            particle.Body.localScale = Vector3.one * particle.Size;
            Paint(particle.Renderer, particle.Colour);
        }

        public void Paint(MeshRenderer meshRenderer, Color colour)
        {
            block.SetColor("_BaseColor", colour);
            meshRenderer.SetPropertyBlock(block);
        }

        public static void Place(Particle particle, Vector2 position)
            => particle.Body.localPosition = new Vector3(position.x, position.y, Depth);

        public static Vector2 PositionOf(Particle particle) => particle.Body.localPosition;

        // Where a free particle drifts this frame: gently around its home.
        public static Vector2 Drift(Particle particle, float amount = 0.0022f)
        {
            float wobble = Time.time * 1.6f + particle.Phase;
            return particle.Home + new Vector2(Mathf.Sin(wobble), Mathf.Cos(wobble * 0.8f)) * amount;
        }

        // Every particle not fixed in place drifts around its home.
        public void DriftAll()
        {
            foreach (var particle in particles)
                if (!particle.Fixed && particle.Body.gameObject.activeSelf)
                    Place(particle, Drift(particle));
        }

        public void Show()
        {
            if (gameObject.activeSelf) return;
            gameObject.SetActive(true);
            appear = 0f;
            transform.localScale = Vector3.zero;
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            appear = Mathf.MoveTowards(appear, 1f, Time.unscaledDeltaTime / 0.5f);
            transform.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, appear);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, cam.transform.up);
            Aim();
        }

        // Turns the view toward a viewer and updates the leader line (also used for offscreen previews).
        public void FaceTowards(Vector3 eye, Vector3 up)
        {
            transform.rotation = Quaternion.LookRotation(transform.position - eye, up);
            transform.localScale = Vector3.one;
            Aim();
        }

        private void Aim()
        {
            leader.enabled = target != null;
            if (target == null) return;
            leader.SetPosition(0, transform.TransformPoint(new Vector3(Radius, -0.004f, 0f)));
            leader.SetPosition(1, target.TransformPoint(targetPoint));
        }

        private static void Flat(GameObject part, float depth)
        {
            part.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            part.transform.localPosition = new Vector3(0f, 0f, depth);
        }
    }
}

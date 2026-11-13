using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // One atom: a lit sphere, a soft contact shadow and a floating symbol. On its own it rests on the
    // bench (positions in bench-local space); once bonded it becomes part of a Molecule's model.
    public sealed class Atom : MonoBehaviour, ILabPiece
    {
        private const float DropHeight = 0.06f;
        private const float DropSeconds = 0.45f;
        private const float LiftHeight = 0.012f;

        private Transform sphere;
        private Transform shadow;
        private TMP_Text symbol;
        private float drop = 1f;
        private float lift;
        private bool dragging;
        private float joinSpeed = 16f;

        public ElementDefinition Element { get; private set; }
        public float Radius => Element.atomRadius;
        public float Footprint => Radius;
        public Vector3 RestPosition { get; private set; }
        // The molecule this atom is bonded into, or null while it is free.
        public Transform MoleculeModel { get; private set; }
        public Molecule Molecule => MoleculeModel != null ? MoleculeModel.GetComponentInParent<Molecule>() : null;

        public static Atom Create(ElementDefinition element, Transform bench, Vector3 restPosition, LabMeshKit kit)
        {
            var atom = new GameObject(element.elementName + " atom").AddComponent<Atom>();
            atom.Element = element;
            atom.transform.SetParent(bench, false);

            atom.sphere = LabMeshKit.Visual("Sphere", atom.transform, kit.Sphere, element.atomMaterial).transform;
            atom.sphere.localScale = Vector3.one * element.atomRadius * 2f;
            var collider = atom.sphere.gameObject.AddComponent<SphereCollider>();
            collider.radius = 0.75f; // a little larger than the ball, so it is easy to grab

            atom.shadow = LabMeshKit.Visual("Contact shadow", atom.transform, kit.Quad, kit.ShadowMaterial).transform;

            atom.symbol = new GameObject("Symbol", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            atom.symbol.transform.SetParent(atom.sphere, false);
            atom.symbol.font = kit.Font;
            atom.symbol.fontSize = 0.12f / (element.atomRadius * 2f);
            atom.symbol.fontStyle = FontStyles.Bold;
            atom.symbol.alignment = TextAlignmentOptions.Center;
            atom.symbol.color = Color.white;
            atom.symbol.outlineWidth = 0.25f;
            atom.symbol.outlineColor = new Color32(10, 20, 26, 255);
            atom.symbol.text = element.symbol;
            atom.symbol.rectTransform.sizeDelta = Vector2.one;

            atom.MoveTo(restPosition);
            atom.drop = 0f;
            atom.Animate();
            return atom;
        }

        public void MoveTo(Vector3 restPosition)
        {
            RestPosition = restPosition;
            Animate();
        }

        public void SetDragging(bool value) => dragging = value;

        // Becomes part of a molecule: slides from where it is to its place in the model.
        public void JoinMolecule(Transform model, Vector3 position, float speed = 16f)
        {
            MoleculeModel = model;
            joinSpeed = speed;
            transform.SetParent(model, true);
            RestPosition = position;
            dragging = false;
            lift = 0f;
            shadow.gameObject.SetActive(false);
            symbol.gameObject.SetActive(false);
            // Keep the ball where it was in the world while the atom root jumps to the model.
            var ballPosition = sphere.position;
            transform.localRotation = Quaternion.identity;
            sphere.localPosition = Vector3.zero;
            sphere.localScale = Vector3.one * Radius * 2f;
            transform.position = ballPosition;
        }

        private void Update() => Animate();

        private void LateUpdate()
        {
            if (MoleculeModel != null) return;
            // Keep the symbol above the ball and facing the camera.
            var cam = Camera.main;
            if (cam == null) return;
            symbol.transform.position = sphere.position + transform.parent.up * (Radius + 0.01f);
            symbol.transform.rotation = Quaternion.LookRotation(symbol.transform.position - cam.transform.position, cam.transform.up);
        }

        private void Animate()
        {
            float dt = Time.unscaledDeltaTime;
            if (MoleculeModel != null)
            {
                // Snap into the bond position.
                transform.localPosition = Vector3.Lerp(transform.localPosition, RestPosition, 1f - Mathf.Exp(-joinSpeed * dt));
                return;
            }
            drop = Mathf.MoveTowards(drop, 1f, dt / DropSeconds);
            lift = Mathf.MoveTowards(lift, dragging ? 1f : 0f, dt * 8f);
            float fall = DropHeight * (1f - EaseOutBounce(drop));
            transform.localPosition = RestPosition;
            sphere.localPosition = Vector3.up * (Radius + fall + LiftHeight * lift);
            sphere.localScale = Vector3.one * Radius * 2f * (1f + 0.15f * lift);
            // The shadow tightens as the atom settles onto the bench.
            float height = fall + LiftHeight * lift;
            shadow.localPosition = Vector3.up * 0.0005f;
            shadow.localScale = Vector3.one * Radius * (1.25f + height * 12f);
        }

        private static float EaseOutBounce(float t)
        {
            const float n = 7.5625f, d = 2.75f;
            if (t < 1f / d) return n * t * t;
            if (t < 2f / d) return n * (t -= 1.5f / d) * t + 0.75f;
            if (t < 2.5f / d) return n * (t -= 2.25f / d) * t + 0.9375f;
            return n * (t -= 2.625f / d) * t + 0.984375f;
        }
    }
}

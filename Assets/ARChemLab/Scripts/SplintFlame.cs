using UnityEngine;

namespace ARChemLab
{
    // The fire on the tip of a wooden splint, made of particles the way game fire is: many soft, glowing puffs
    // that rise, shrink and fade, so it flickers and sways by itself. Layers: a blue base where the wood gas
    // starts to burn, a bright yellow-white core, orange tongues above it, a faint halo, a few sparks and a
    // thin curl of smoke. Before it is lit, only a dull red glow and the odd spark (a glowing splint).
    // Rising and drifting is in world space, so the flame stays upright and trails when the splint moves.
    public sealed class SplintFlame : MonoBehaviour
    {
        // Additive and alpha-blended particle materials, made by AR ChemLab > Stage 17 (kept in Resources so
        // their shader variants are in the build).
        public const string GlowMaterial = "FlameGlow";
        public const string SmokeMaterial = "FlameSmoke";

        private ParticleSystem core, tongues, blue, halo, sparks, smoke, ember;
        private bool lit;

        public static SplintFlame Create(Transform tip)
        {
            var flame = new GameObject("Splint flame").AddComponent<SplintFlame>();
            flame.transform.SetParent(tip, false);
            var glow = Resources.Load<Material>(GlowMaterial);
            var soot = Resources.Load<Material>(SmokeMaterial);
            if (glow == null || soot == null)
                Debug.LogWarning("[AR ChemLab] Flame materials missing: run AR ChemLab > Stage 17 > Make Flame Materials.");

            flame.ember = flame.Layer("Ember glow", glow, 12f, new Vector2(0.25f, 0.4f), new Vector2(0.004f, 0.006f), 0.0008f, 0.004f,
                Fade(new Color(1f, 0.32f, 0.08f), 0.55f, new Color(0.7f, 0.08f, 0.02f)));
            flame.blue = flame.Layer("Blue base", glow, 40f, new Vector2(0.08f, 0.14f), new Vector2(0.0022f, 0.003f), 0.0012f, 0.02f,
                Fade(new Color(0.35f, 0.55f, 1f), 0.6f, new Color(0.25f, 0.3f, 0.9f)));
            flame.core = flame.Layer("Core", glow, 90f, new Vector2(0.18f, 0.26f), new Vector2(0.0028f, 0.0042f), 0.0012f, 0.05f,
                Fade(new Color(1f, 0.97f, 0.85f), 0.95f, new Color(1f, 0.7f, 0.25f)));
            flame.tongues = flame.Layer("Tongues", glow, 70f, new Vector2(0.3f, 0.45f), new Vector2(0.0035f, 0.0055f), 0.0018f, 0.075f,
                Tongue());
            flame.halo = flame.Layer("Halo", glow, 8f, new Vector2(0.4f, 0.6f), new Vector2(0.018f, 0.024f), 0.002f, 0.02f,
                Fade(new Color(1f, 0.55f, 0.2f), 0.22f, new Color(1f, 0.35f, 0.1f)));
            flame.sparks = flame.Layer("Sparks", glow, 5f, new Vector2(0.4f, 0.8f), new Vector2(0.0006f, 0.001f), 0.002f, 0.06f,
                Fade(new Color(1f, 0.85f, 0.45f), 1f, new Color(1f, 0.4f, 0.1f)));
            var sparkMain = flame.sparks.main;
            sparkMain.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            var sparkShape = flame.sparks.shape;
            sparkShape.shapeType = ParticleSystemShapeType.Cone;
            sparkShape.angle = 35f;
            sparkShape.rotation = new Vector3(-90f, 0f, 0f);
            flame.smoke = flame.Layer("Smoke", soot, 5f, new Vector2(1f, 1.4f), new Vector2(0.0025f, 0.004f), 0.001f, 0.035f,
                Fade(new Color(0.55f, 0.53f, 0.5f), 0.12f, new Color(0.7f, 0.7f, 0.7f)));
            var grow = flame.smoke.sizeOverLifetime;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.6f)));
            // Smoke starts above the flame.
            var smokeShape = flame.smoke.shape;
            smokeShape.position = new Vector3(0f, 0.018f, 0f);
            flame.SetLit(false, 0f);
            return flame;
        }

        // Glowing (not lit) or burning; strength 0..1 grows the flame as it catches.
        public void SetLit(bool burning, float growth)
        {
            if (burning && !lit)
                sparks.Emit(14);
            lit = burning;
            Rate(ember, burning ? 0f : 12f);
            Rate(blue, burning ? 40f * growth : 0f);
            Rate(core, burning ? 140f * growth : 0f);
            Rate(tongues, burning ? 110f * growth : 0f);
            Rate(halo, burning ? 8f * growth : 0f);
            Rate(sparks, burning ? 4f : 1.2f);
            Rate(smoke, burning ? 5f * growth : 0f);
            // The flame grows as it catches.
            float size = burning ? Mathf.Lerp(0.5f, 1f, growth) : 1f;
            Size(core, new Vector2(0.0042f, 0.006f) * size);
            Size(tongues, new Vector2(0.0055f, 0.008f) * size);
            Size(blue, new Vector2(0.003f, 0.0042f) * size);
        }

        public void Stop()
        {
            foreach (var layer in new[] { ember, blue, core, tongues, halo, sparks, smoke })
                layer.Clear();
            SetLit(false, 0f);
        }

        private static void Size(ParticleSystem layer, Vector2 range)
        {
            var main = layer.main;
            main.startSize = new ParticleSystem.MinMaxCurve(range.x, range.y);
        }

        private static void Rate(ParticleSystem layer, float perSecond)
        {
            var emission = layer.emission;
            emission.rateOverTime = perSecond;
        }

        private ParticleSystem Layer(string name, Material material, float rate, Vector2 life, Vector2 size, float spread, float rise,
            Gradient colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var layer = go.AddComponent<ParticleSystem>();
            layer.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = layer.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 160;
            var emission = layer.emission;
            emission.rateOverTime = rate;
            var shape = layer.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = spread;
            // Hot gas rises; a little random sway makes the flicker.
            var velocity = layer.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-rise * 0.08f, rise * 0.08f);
            velocity.y = new ParticleSystem.MinMaxCurve(rise * 0.8f, rise * 1.2f);
            velocity.z = new ParticleSystem.MinMaxCurve(-rise * 0.08f, rise * 0.08f);
            var noise = layer.noise;
            noise.enabled = true;
            noise.strength = rise * 0.35f;
            noise.frequency = 4f;
            noise.scrollSpeed = 2f;
            var sizeOverLife = layer.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.15f)));
            var colourOverLife = layer.colorOverLifetime;
            colourOverLife.enabled = true;
            colourOverLife.color = colour;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 1f;
            layer.Play();
            return layer;
        }

        // From a colour at full strength to another, fading in quickly and out slowly.
        private static Gradient Fade(Color from, float alpha, Color to)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.12f), new GradientAlphaKey(alpha * 0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        // Orange tongues: yellow where they leave the core, deepening to red as they rise and vanish.
        private static Gradient Tongue()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.12f), 0.45f),
                    new GradientColorKey(new Color(0.85f, 0.18f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.1f), new GradientAlphaKey(0.45f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }
    }
}

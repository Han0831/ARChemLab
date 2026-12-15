using UnityEngine;

namespace ARChemLab
{
    public enum LabSound { Click, Crackle, Bang, Snap, Error, Whoosh }

    // Lab sounds synthesised in code (no audio files): a button click, a crackling spark, the loud pop of
    // hydrogen burning, a soft snap when a tool connects, and the rushing whoosh of foam bursting out. Mute is remembered between sessions.
    public sealed class LabAudio : MonoBehaviour
    {
        private const string MuteKey = "archemlab.muted";
        private const int Rate = 44100;
        private static LabAudio instance;
        private AudioSource source;
        private AudioClip click, crackle, bang, snap, error, whoosh;

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private void Awake()
        {
            instance = this;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            click = Make("Click", 0.05f, ClickSample);
            crackle = Make("Crackle", 0.45f, CrackleSample);
            bang = Make("Bang", 0.9f, BangSample);
            snap = Make("Snap", 0.08f, SnapSample);
            error = Make("Error", 0.36f, ErrorSample);
            whoosh = Make("Whoosh", 2.4f, WhooshSample);
        }

        public static void Play(LabSound sound, float volume = 1f)
        {
            if (instance == null || Muted) return;
            var clip = sound switch
            {
                LabSound.Click => instance.click,
                LabSound.Crackle => instance.crackle,
                LabSound.Bang => instance.bang,
                LabSound.Error => instance.error,
                LabSound.Whoosh => instance.whoosh,
                _ => instance.snap,
            };
            instance.source.PlayOneShot(clip, volume);
        }

        private delegate float Sample(float t, float duration, System.Random random);

        private static AudioClip Make(string name, float duration, Sample sample)
        {
            int count = Mathf.CeilToInt(duration * Rate);
            var data = new float[count];
            var random = new System.Random(name.GetHashCode());
            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(sample((float)i / Rate, duration, random), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random random) => (float)random.NextDouble() * 2f - 1f;

        // A sharp tick: a few milliseconds of bright noise plus a high blip.
        private static float ClickSample(float t, float d, System.Random r)
            => Mathf.Exp(-t * 180f) * (0.6f * Noise(r) + 0.5f * Mathf.Sin(2f * Mathf.PI * 2400f * t));

        // Electric crackle: random sharp impulses over a faint hiss.
        private static float CrackleSample(float t, float d, System.Random r)
        {
            float envelope = Mathf.Clamp01(1f - t / d);
            float impulse = r.NextDouble() < 0.004 ? Noise(r) * 1.2f : 0f;
            return envelope * (impulse + 0.08f * Noise(r));
        }

        // The pop of a hydrogen-oxygen mixture: an instant noise burst with a deep, fast-decaying thump.
        private static float BangSample(float t, float d, System.Random r)
        {
            float burst = Mathf.Exp(-t * 14f) * Noise(r);
            float thump = Mathf.Exp(-t * 9f) * Mathf.Sin(2f * Mathf.PI * (70f - 30f * t) * t);
            return 0.85f * burst + 0.9f * thump;
        }

        // "Not this one": two short, low buzzes.
        private static float ErrorSample(float t, float d, System.Random r)
        {
            bool on = t < 0.13f || (t > 0.2f && t < 0.33f);
            if (!on) return 0f;
            float local = t < 0.13f ? t : t - 0.2f;
            float envelope = Mathf.Clamp01(local / 0.01f) * Mathf.Clamp01((0.13f - local) / 0.02f);
            return 0.35f * envelope * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 140f * t));
        }

        // Foam rushing out: a fast swell of soft (low-passed) noise that fades, with fizzing pops on top.
        private static float lowPass;
        private static float WhooshSample(float t, float d, System.Random r)
        {
            if (t == 0f) lowPass = 0f;
            float envelope = Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-t * 1.6f);
            lowPass += (Noise(r) - lowPass) * Mathf.Lerp(0.35f, 0.08f, t / d);
            float fizz = r.NextDouble() < 0.02 * Mathf.Exp(-t) ? Noise(r) * 0.5f : 0f;
            return envelope * (1.6f * lowPass + 0.06f * Noise(r)) + fizz * Mathf.Exp(-t * 0.8f);
        }

        // A soft mechanical snap when a tool locks into place.
        private static float SnapSample(float t, float d, System.Random r)
            => Mathf.Exp(-t * 90f) * (0.35f * Noise(r) + 0.6f * Mathf.Sin(2f * Mathf.PI * 900f * t));

        // A short buzz on iPhone, felt with the bang.
        public static void Haptic()
        {
#if UNITY_IOS || UNITY_ANDROID
            if (!Muted) Handheld.Vibrate();
#endif
        }
    }
}

using UnityEngine;

namespace ARChemLab
{
    public enum LabSound { Click, Crackle, Bang, Snap }

    // Lab sounds synthesised in code (no audio files): a button click, a crackling spark, the loud pop of
    // hydrogen burning, and a soft snap when a tool connects. Mute is remembered between sessions.
    public sealed class LabAudio : MonoBehaviour
    {
        private const string MuteKey = "archemlab.muted";
        private const int Rate = 44100;
        private static LabAudio instance;
        private AudioSource source;
        private AudioClip click, crackle, bang, snap;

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
        }

        public static void Play(LabSound sound, float volume = 1f)
        {
            if (instance == null || Muted) return;
            var clip = sound switch
            {
                LabSound.Click => instance.click,
                LabSound.Crackle => instance.crackle,
                LabSound.Bang => instance.bang,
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

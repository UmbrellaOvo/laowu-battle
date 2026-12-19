using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Tiny procedural sound effects (no audio assets): meow, hiss, yowl, hit thump, bell ding.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        public static Sfx Instance;
        public static bool Muted = false;

        private AudioSource _source;
        private AudioClip _meow, _hiss, _yowl, _hit, _bell;
        private float _lastMeow, _lastHiss, _lastYowl, _lastHit, _lastBell;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.32f;
            _meow = MakeMeow();
            _hiss = MakeHiss();
            _yowl = MakeYowl();
            _hit = MakeHit();
            _bell = MakeBell();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static AudioClip Build(string name, float seconds, System.Func<float, float> sample)
        {
            const int rate = 22050;
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = sample((float)i / rate);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Env(float t, float dur, float attack = 0.02f, float release = 0.08f)
        {
            if (t < attack) return t / attack;
            if (t > dur - release) return Mathf.Max(0f, (dur - t) / release);
            return 1f;
        }

        private static AudioClip MakeMeow()
        {
            const float dur = 0.3f;
            return Build("meow", dur, t =>
            {
                float k = t / dur;
                float f = k < 0.35f ? Mathf.Lerp(520f, 780f, k / 0.35f) : Mathf.Lerp(780f, 430f, (k - 0.35f) / 0.65f);
                float phase = 2f * Mathf.PI * (f * t + 12f * Mathf.Sin(t * 38f));
                return (Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2f) * 0.2f) * Env(t, dur) * 0.8f;
            });
        }

        private static AudioClip MakeHiss()
        {
            const float dur = 0.26f;
            var rng = new System.Random(7);
            float prev = 0f;
            return Build("hiss", dur, t =>
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = white - prev * 0.6f;
                prev = white;
                float gate = t < dur * 0.5f ? 1f : 0.55f;
                return hp * gate * Env(t, dur, 0.012f, 0.1f) * 0.55f;
            });
        }

        private static AudioClip MakeYowl()
        {
            const float dur = 0.7f;
            return Build("yowl", dur, t =>
            {
                float k = t / dur;
                float f = k < 0.3f ? Mathf.Lerp(360f, 600f, k / 0.3f) : Mathf.Lerp(600f, 380f, (k - 0.3f) / 0.7f);
                float phase = 2f * Mathf.PI * (f * t + 28f * Mathf.Sin(t * 30f));
                return (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2f) * 0.22f + Mathf.Sin(phase * 3f) * 0.08f) * Env(t, dur, 0.04f, 0.15f) * 0.8f;
            });
        }

        private static AudioClip MakeHit()
        {
            const float dur = 0.14f;
            var rng = new System.Random(11);
            return Build("hit", dur, t =>
            {
                float thump = Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-t * 26f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 45f) * 0.5f;
                return (thump * 0.8f + noise) * Env(t, dur, 0.005f, 0.05f) * 0.8f;
            });
        }

        private static AudioClip MakeBell()
        {
            const float dur = 0.42f;
            return Build("bell", dur, t =>
            {
                float a = Mathf.Sin(2f * Mathf.PI * 1560f * t) * Mathf.Exp(-t * 9f);
                float b = Mathf.Sin(2f * Mathf.PI * 2340f * t) * Mathf.Exp(-t * 12f) * 0.6f;
                float c = Mathf.Sin(2f * Mathf.PI * 780f * t) * Mathf.Exp(-t * 6f) * 0.35f;
                return (a + b + c) * Env(t, dur, 0.004f, 0.15f) * 0.6f;
            });
        }

        private void Play(AudioClip clip, ref float last, float minGap, float pitchJitter = 0.12f)
        {
            if (Muted || _source == null || clip == null) return;
            float now = Time.unscaledTime;
            if (now - last < minGap) return;
            last = now;
            _source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _source.PlayOneShot(clip, 1f);
        }

        public void PlayMeow() { Play(_meow, ref _lastMeow, 0.12f); }
        public void PlayHiss() { Play(_hiss, ref _lastHiss, 0.1f); }
        public void PlayYowl() { Play(_yowl, ref _lastYowl, 0.25f); }
        public void PlayHit() { Play(_hit, ref _lastHit, 0.06f); }
        public void PlayBell() { Play(_bell, ref _lastBell, 0.08f); }
    }
}

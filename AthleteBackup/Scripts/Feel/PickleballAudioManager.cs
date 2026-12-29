using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Feel
{
    /// <summary>
    /// Procedural Web/Desktop-safe Pickleball sound effects generator
    /// (authentic hollow polymer paddle POP, court bounce, net thud, chimes).
    /// Zero external audio files required!
    /// </summary>
    public class PickleballAudioManager : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private AudioSource _sfxSource;
        private AudioClip _popClip;
        private AudioClip _bounceClip;
        private AudioClip _netClip;
        private AudioClip _pointClip;
        private AudioClip _faultClip;
        private AudioClip _clickClip;

        public float MasterVolume { get; private set; } = 0.85f;
        public float SfxVolume { get; private set; } = 0.90f;

        private void Awake()
        {
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            MasterVolume = PlayerPrefs.GetFloat("PB_MasterVol", 0.85f);
            SfxVolume = PlayerPrefs.GetFloat("PB_SfxVol", 0.90f);

            _popClip = CreatePolymerPopClip();
            _bounceClip = CreateBounceClip();
            _netClip = CreateNetThudClip();
            _pointClip = CreateChimeClip(new[] { 523.25f, 659.25f, 783.99f }, 0.34f);
            _faultClip = CreateFaultClip();
            _clickClip = CreateToneClip(740f, 0.055f, 0.28f);
        }

        public void SetMasterVolume(float v)
        {
            MasterVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("PB_MasterVol", MasterVolume);
        }

        public void SetSfxVolume(float v)
        {
            SfxVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("PB_SfxVol", SfxVolume);
        }

        public void PlayPaddleHit(ShotType shot, bool perfect, bool smash)
        {
            float pitch = shot == ShotType.Dink ? 0.86f :
                          shot == ShotType.Slice ? 0.95f :
                          shot == ShotType.Lob ? 0.92f :
                          smash ? 1.24f :
                          perfect ? 1.12f : 1.0f;
            float vol = (shot == ShotType.Dink ? 0.58f : (smash ? 1.0f : 0.85f)) * MasterVolume * SfxVolume;
            _sfxSource.pitch = pitch + Random.Range(-0.03f, 0.03f);
            _sfxSource.PlayOneShot(_popClip, vol);
        }

        public void PlayBounce()
        {
            _sfxSource.pitch = 1.0f + Random.Range(-0.05f, 0.05f);
            _sfxSource.PlayOneShot(_bounceClip, 0.62f * MasterVolume * SfxVolume);
        }

        public void PlayNetHit()
        {
            _sfxSource.pitch = 0.95f;
            _sfxSource.PlayOneShot(_netClip, 0.68f * MasterVolume * SfxVolume);
        }

        public void PlayPointChime()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_pointClip, 0.55f * MasterVolume * SfxVolume);
        }

        public void PlayFaultBuzz()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_faultClip, 0.45f * MasterVolume * SfxVolume);
        }

        public void PlayUIClick()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_clickClip, 0.42f * MasterVolume * SfxVolume);
        }

        private static AudioClip CreatePolymerPopClip()
        {
            int len = Mathf.FloorToInt(SampleRate * 0.09f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 68f);
                // Hollow polymer Pickleball resonance (~920 Hz + 1480 Hz + crisp click transient)
                float body = Mathf.Sin(2f * Mathf.PI * 920f * t) * 0.55f
                           + Mathf.Sin(2f * Mathf.PI * 1480f * t) * 0.30f;
                float click = (Random.value * 2f - 1f) * Mathf.Exp(-t * 240f) * 0.45f;
                data[i] = Mathf.Clamp((body + click) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("PB_Pop", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBounceClip()
        {
            int len = Mathf.FloorToInt(SampleRate * 0.075f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 82f);
                float tone = Mathf.Sin(2f * Mathf.PI * 460f * t) * 0.65f
                           + Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.25f;
                data[i] = Mathf.Clamp(tone * env, -1f, 1f);
            }
            var clip = AudioClip.Create("PB_Bounce", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNetThudClip()
        {
            int len = Mathf.FloorToInt(SampleRate * 0.14f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 28f);
                float thud = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.6f
                           + (Random.value * 2f - 1f) * 0.25f;
                data[i] = Mathf.Clamp(thud * env, -1f, 1f);
            }
            var clip = AudioClip.Create("PB_Net", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChimeClip(float[] freqs, float dur)
        {
            int len = Mathf.FloorToInt(SampleRate * dur);
            var data = new float[len];
            float step = dur / freqs.Length;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                int noteIdx = Mathf.Min(freqs.Length - 1, Mathf.FloorToInt(t / step));
                float localT = t - noteIdx * step;
                float env = Mathf.Exp(-localT * 10f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freqs[noteIdx] * t) * env * 0.45f;
            }
            var clip = AudioClip.Create("PB_Chime", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFaultClip()
        {
            int len = Mathf.FloorToInt(SampleRate * 0.26f);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float f = t < 0.12f ? 260f : 195f;
                float env = Mathf.Exp(-t * 7f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) > 0f ? 0.35f : -0.35f) * env;
            }
            var clip = AudioClip.Create("PB_Fault", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneClip(float freq, float dur, float amp)
        {
            int len = Mathf.FloorToInt(SampleRate * dur);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = 1f - (t / dur);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
            }
            var clip = AudioClip.Create("PB_Click", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

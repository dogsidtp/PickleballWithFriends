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
        private AudioClip _popClip, _edgeClip, _softClip;
        private AudioSource _paddle;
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

            _paddle = gameObject.AddComponent<AudioSource>();
            _paddle.playOnAwake = false;
            _popClip = CreatePolymerPopClip();
            _edgeClip = ContactSound(true);
            _softClip = ContactSound(false);
            _bounceClip = CreateBounceClip();
            _netClip = CreateNetThudClip();
            _pointClip = CreateChimeClip(new[] { 523.25f, 659.25f, 783.99f }, 0.34f);
            _faultClip = CreateFaultClip();
            _clickClip = CreateToneClip(740f, 0.055f, 0.28f);
        }

        Gameplay.PickleballRulesManager court;
        AudioClip step, brake, applause;
        readonly AudioSource[] shoes = new AudioSource[2];
        readonly float[] stride = new float[2], cooldown = new float[2];
        readonly Vector3[] previous = new Vector3[2];

        void Start()
        {
            court=FindFirstObjectByType<Gameplay.PickleballRulesManager>();
            if(!court) return;
            for(int i=0;i<2;i++)
            {
                shoes[i]=gameObject.AddComponent<AudioSource>();
                shoes[i].playOnAwake=false;
            }
            step=FloorSound(false);
            brake=FloorSound(true);
            var rng=new System.Random(522);
            var data=new float[SampleRate*2];
            // Stagger independent short claps across the stand.
            for(int n=0;n<480;n++)
            {
                int offset=(int)(rng.NextDouble()*SampleRate*1.72);
                float gain=.18f*Mathf.Sin(Mathf.PI*Mathf.Sqrt(offset/(1.72f*SampleRate)));
                float low=0;
                for(int k=0;k<2600;k++)
                {
                    low+=.39f*((float)rng.NextDouble()-.5f-low);
                    data[offset+k]+=gain*low*Mathf.Exp(-k/530f);
                }
            }
            applause=AudioClip.Create("Gallery",data.Length,1,SampleRate,false);
            applause.SetData(data,0);
            court.OnStateChanged+=React;
        }

        void React(MatchState state)
        {
            if(state==MatchState.MatchOver || (state==MatchState.PointOver && court.RallyHitCount>=5))
                _sfxSource.PlayOneShot(applause,.68f*MasterVolume*SfxVolume);
            for(int i=0;i<2;i++)
            {
                previous[i]=Vector3.zero;
                stride[i]=cooldown[i]=0;
            }
        }

        void OnDestroy()
        {
            if(court) court.OnStateChanged-=React;
        }

        void LateUpdate()
        {
            if(!court || court.IsPaused || court.State!=MatchState.Rally) return;
            for(int i=0;i<2;i++)
            {
                var player=i==0 ? court.Player1 : court.Player2;
                var velocity=player.Velocity;
                float speed=velocity.magnitude;
                float dt=Mathf.Min(Time.deltaTime,.05f);
                cooldown[i]-=dt;
                stride[i]+=speed*dt;
                float gain=MasterVolume*SfxVolume*(i==0 ? .41f : .24f);
                shoes[i].panStereo=Mathf.Clamp(player.transform.position.x*.16f,-.68f,.68f);
                if(cooldown[i]<=0 && previous[i].magnitude>3.4f &&
                    Vector3.Dot(previous[i].normalized,previous[i]-velocity)>dt*13f)
                {
                    shoes[i].PlayOneShot(brake,gain);
                    cooldown[i]=.42f;
                    stride[i]=0;
                }
                else if(speed>1.6f && stride[i]>.67f+.105f*speed)
                {
                    shoes[i].PlayOneShot(step,gain*Mathf.Clamp01(speed/5));
                    stride[i]=0;
                }
                previous[i]=velocity;
            }
        }

        static AudioClip FloorSound(bool skid)
        {
            var data=new float[SampleRate/7];
            var rng=new System.Random(831);
            float phase=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)SampleRate;
                float noise=(float)rng.NextDouble()-.5f;
                phase+=2*Mathf.PI*(skid ? 1020+180*Mathf.Sin(41*t)+noise*150 : 139-355*t)/SampleRate;
                float env=Mathf.Min(1,t*450)*Mathf.Exp(-t*(skid?34:49));
                data[i]=env*((skid?.21f:.56f)*Mathf.Sin(phase)+noise*.34f);
            }
            var clip=AudioClip.Create(skid?"Sole slide":"Footfall",data.Length,1,SampleRate,false);
            clip.SetData(data,0);
            return clip;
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

        public void PlayPaddleHit(ShotType shot, bool perfect, bool smash, float quality = 1f)
        {
            float pitch = shot == ShotType.Dink ? 0.86f :
                          shot == ShotType.Slice ? 0.95f :
                          shot == ShotType.Lob ? 0.92f :
                          smash ? 1.24f :
                          perfect ? 1.12f : 1.0f;
            float vol = (shot == ShotType.Dink ? 0.58f : (smash ? 1.0f : 0.85f)) * MasterVolume * SfxVolume;
            _paddle.pitch = pitch + Random.Range(-0.03f, 0.03f);
            float rim = Mathf.Clamp01((.88f-quality)*1.65f);
            _paddle.PlayOneShot(shot==ShotType.Dink ? _softClip : _popClip,vol*(1-.64f*rim));
            if (rim>.02f) _paddle.PlayOneShot(_edgeClip,vol*rim);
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

        // Short damped shell resonances. Local noise avoids changing gameplay randomness.
        private static AudioClip ContactSound(bool edge)
        {
            var data = new float[SampleRate/8];
            var rng = new System.Random(58);
            for (int i=0;i<data.Length;i++)
            {
                float t=i/(float)SampleRate;
                float a=t*2*Mathf.PI;
                float tone=Mathf.Sin(a*(edge?1370:477))*.46f+Mathf.Sin(a*(edge?2360:826))*.24f;
                float noise=(float)(rng.NextDouble()-.5)*Mathf.Exp(-320*t);
                data[i]=(tone+.36f*noise)*Mathf.Exp(-(edge?62:85)*t)*Mathf.Min(1,t*2100);
            }
            var clip=AudioClip.Create(edge?"Rim":"Soft block",data.Length,1,SampleRate,false);
            clip.SetData(data,0);
            return clip;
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

using System.Collections;
using UnityEngine;
using PickleballGame.Core;
using PickleballGame.Gameplay;

namespace PickleballGame.Feel
{
    /// <summary>
    /// Handles impact spark bursts, expanding bounce ripple rings, crisp hit-stop
    /// on Perfect/Smash shots, and coordinates camera shake + SFX hooks.
    /// Builds particle systems at runtime in Awake() using a saved URP/Unlit material asset.
    /// </summary>
    public class PickleballVFXManager : MonoBehaviour
    {
        [SerializeField] private PickleballRulesManager rules;
        [SerializeField] private PickleballAudioManager audioManager;
        [SerializeField] private MatchpointCameraRig camRig;
        [SerializeField] private Material particleMaterial;

        private ParticleSystem _hitSparks;
        private ParticleSystem _bounceRing;
        private Coroutine _hitStopRoutine;
        private bool _subscribed;

        public void Configure(
            PickleballRulesManager rulesRef,
            PickleballAudioManager audioRef,
            MatchpointCameraRig camRigRef,
            Material matAsset)
        {
            rules = rulesRef;
            audioManager = audioRef;
            camRig = camRigRef;
            particleMaterial = matAsset;
        }

        private void Awake()
        {
            if (rules == null) rules = FindFirstObjectByType<PickleballRulesManager>();
            if (audioManager == null) audioManager = FindFirstObjectByType<PickleballAudioManager>();
            if (camRig == null) camRig = FindFirstObjectByType<MatchpointCameraRig>();

            Material mat = particleMaterial != null ? particleMaterial : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            _hitSparks = BuildHitSparkSystem(mat);
            _bounceRing = BuildBounceSystem(mat);
        }

        private void Start()
        {
            if (rules != null && !_subscribed)
            {
                _subscribed = true;
                rules.OnShotHit += HandleShotHit;
                rules.OnBounceFX += HandleBounce;
                rules.OnCallout += HandleCalloutAudio;
            }
        }

        private void OnDestroy()
        {
            if (rules != null && _subscribed)
            {
                rules.OnShotHit -= HandleShotHit;
                rules.OnBounceFX -= HandleBounce;
                rules.OnCallout -= HandleCalloutAudio;
            }
        }

        private void HandleShotHit(Vector3 pos, ShotType shot, bool perfect, bool smash)
        {
            var profile = ShotProfile.Get(shot);
            var hitter = rules.Ball.LastHitterIndex == 0 ? rules.Player1 : rules.Player2;
            float quality = hitter && shot != ShotType.Serve ? hitter.ContactQuality : .85f;
            audioManager?.PlayPaddleHit(shot, perfect, smash, quality);

            if (_hitSparks != null)
            {
                _hitSparks.transform.position = pos;
                var main = _hitSparks.main;
                main.startColor = smash ? new Color(1f, 0.35f, 0.1f) :
                                  perfect ? new Color(1f, 0.92f, 0.18f) : profile.Color;
                _hitSparks.Emit(smash ? 18 : shot == ShotType.Dink ? 2 : perfect ? 10 : 4);
            }

            // The first stroke after a serve is a return. Keep the live clock and camera steady.
            if (rules.RallyHitCount == 1) return;

            if (smash)
            {
                camRig?.AddShake(0.105f);
                TriggerHitStop(0.027f);
            }
            else if (perfect && shot == ShotType.Drive)
            {
                camRig?.AddShake(0.035f);
                TriggerHitStop(0.014f);
            }
        }

        private void HandleBounce(Vector3 pos, bool isNet)
        {
            if (isNet) audioManager?.PlayNetHit();
            else audioManager?.PlayBounce();

            if (_bounceRing != null)
            {
                _bounceRing.transform.position = new Vector3(pos.x, isNet ? pos.y : 0.04f, pos.z);
                var main = _bounceRing.main;
                main.startColor = isNet ? Color.white : new Color(0.84f, 1f, 0.16f);
                _bounceRing.Emit(isNet ? 6 : 8);
            }
        }

        private void HandleCalloutAudio(string msg, Color col)
        {
            if (msg.Contains("FAULT") || msg.Contains("OUT") || msg.Contains("DOUBLE BOUNCE"))
                audioManager?.PlayFaultBuzz();
            else if (msg.Contains("WINS") || msg.Contains("MATCH POINT"))
                audioManager?.PlayPointChime();
        }

        private void TriggerHitStop(float duration)
        {
            if (_hitStopRoutine != null) StopCoroutine(_hitStopRoutine);
            _hitStopRoutine = StartCoroutine(HitStopCo(duration));
        }

        private IEnumerator HitStopCo(float duration)
        {
            float prev = Time.timeScale;
            if (prev <= 0f) yield break;
            Time.timeScale = 0.12f;
            yield return new WaitForSecondsRealtime(duration);
            if (rules == null || !rules.IsPaused) Time.timeScale = 1f;
            _hitStopRoutine = null;
        }

        private ParticleSystem BuildHitSparkSystem(Material mat)
        {
            var go = new GameObject("VFX_HitSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.28f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.10f);
            main.gravityModifier = 0.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            return ps;
        }

        private ParticleSystem BuildBounceSystem(Material mat)
        {
            var go = new GameObject("VFX_BouncePuff");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.25f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            return ps;
        }
    }
}

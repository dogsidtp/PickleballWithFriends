using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Gameplay
{
    /// <summary>
    /// Analytic ballistic Pickleball physics controller with spin-adjusted bounce,
    /// subtle plastic-ball drag, net-cord collision, landing prediction, and TrailRenderer feedback.
    /// </summary>
    public class PickleballBallController : MonoBehaviour
    {
        public float Gravity = -14.8f; // Tuned for crisp, readable stylized sports feel

        public bool IsInPlay { get; private set; }
        public int LastHitterIndex { get; private set; } = -1;
        public ShotType CurrentShot { get; private set; } = ShotType.None;
        public int BouncesOnCurrentSide { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 PredictedLandingPoint { get; private set; }
        public float TimeToLanding { get; private set; }
        public bool HasCrossedNet { get; private set; }
        public int LastBounceSide { get; private set; } = -1;

        [SerializeField] private TrailRenderer trail;
        [SerializeField] private PickleballRulesManager rules;
        private float _lastZ;
        private Transform _heldAnchor;
        private bool _isHeld;
        private Vector3 _spinVelocity; // Visual spin speed deg/sec

        private void Awake()
        {
            if (trail == null) trail = GetComponent<TrailRenderer>();
            if (rules == null) rules = FindFirstObjectByType<PickleballRulesManager>();
        }

        public void Initialize(PickleballRulesManager rulesRef, TrailRenderer trailRef)
        {
            rules = rulesRef;
            trail = trailRef;
            SetTrailEnabled(false);
        }

        public void AttachToHand(Transform handAnchor)
        {
            _heldAnchor = handAnchor;
            _isHeld = true;
            IsInPlay = false;
            Velocity = Vector3.zero;
            BouncesOnCurrentSide = 0;
            HasCrossedNet = false;
            LastBounceSide = -1;
            SetTrailEnabled(false);
            if (_heldAnchor != null)
            {
                transform.position = _heldAnchor.position + Vector3.up * 0.08f;
            }
        }

        public void StopAtPosition(Vector3 pos)
        {
            _isHeld = false;
            IsInPlay = false;
            Velocity = Vector3.zero;
            transform.position = new Vector3(pos.x, CourtConstants.BallRadius, pos.z);
            SetTrailEnabled(false);
        }

        public void LaunchToTarget(Vector3 start, Vector3 target, ShotType shot, int hitterIndex, float power01, float accuracyError)
        {
            _isHeld = false;
            IsInPlay = true;
            LastHitterIndex = hitterIndex;
            CurrentShot = shot;
            BouncesOnCurrentSide = 0;
            HasCrossedNet = false;
            LastBounceSide = -1;

            var profile = ShotProfile.Get(shot);

            // Apply slight Matchpoint accuracy scatter
            Vector2 scatter = Random.insideUnitCircle * accuracyError;
            Vector3 finalTarget = new Vector3(target.x + scatter.x, CourtConstants.BallRadius, target.z + scatter.y);

            // Flight time blends between max & min based on charge power
            float t = Mathf.Lerp(profile.MaxFlightTime, profile.MinFlightTime, Mathf.Clamp01(power01));
            float g = Mathf.Abs(Gravity);

            // Check horizontal velocity
            Vector3 disp = finalTarget - start;
            float vx = disp.x / t;
            float vz = disp.z / t;
            float vy = (disp.y + 0.5f * g * t * t) / t;

            // Ensure trajectory clears the net cleanly (unless severe scatter forces a mistake)
            float netCrossT = -1f;
            if (Mathf.Abs(vz) > 0.01f && start.z * finalTarget.z < 0f)
            {
                netCrossT = -start.z / vz;
                if (netCrossT > 0.02f && netCrossT < t - 0.02f)
                {
                    float xAtNet = start.x + vx * netCrossT;
                    float yAtNet = start.y + vy * netCrossT - 0.5f * g * netCrossT * netCrossT;
                    float minY = CourtConstants.GetNetHeightAtX(xAtNet) + profile.MinNetClearance;
                    if (yAtNet < minY)
                    {
                        // Lengthen flight time slightly so arc naturally clears the net and STILL lands on target!
                        float f = netCrossT / t;
                        t = Mathf.Sqrt(t*t + 2f*(minY-yAtNet)/(g*f*(1f-f)));
                        vx = disp.x / t;
                        vz = disp.z / t;
                        vy = (disp.y + 0.5f * g * t * t) / t;
                    }
                }
            }

            // Extra loft for Lob shots
            if (shot == ShotType.Lob && t < 1.32f)
            {
                t = 1.42f;
                vx = disp.x / t;
                vz = disp.z / t;
                vy = (disp.y + 0.5f * g * t * t) / t;
            }

            transform.position = start;
            _lastZ = start.z;
            float drag = profile.DragFactor * 0.18f;
            float correction = t / HorizontalTime(t, drag);
            Velocity = new Vector3(vx * correction, vy, vz * correction);
            PredictedLandingPoint = finalTarget;
            TimeToLanding = t;

            _spinVelocity = shot == ShotType.Drive ? new Vector3(950f, 0f, 0f) :
                            shot == ShotType.Slice ? new Vector3(-720f, 0f, 0f) :
                            new Vector3(360f, 180f, 0f);

            UpdateTrailColor(profile.Color);
            SetTrailEnabled(true);
        }

        private void Update() => Step(Mathf.Min(Time.deltaTime, 0.05f));

        public void Step(float dt)
        {
            if (_isHeld)
            {
                if (_heldAnchor != null)
                {
                    // Gentle pre-serve hover bob
                    float bob = Mathf.Sin(Time.time * 4f) * 0.025f;
                    transform.position = _heldAnchor.position + new Vector3(0f, 0.12f + bob, 0f);
                }
                return;
            }

            if (!IsInPlay) return;

            if (dt <= 0f) return;
            _lastZ = transform.position.z;

            // Gentle gravity & plastic perforated-ball air drag
            var profile = ShotProfile.Get(CurrentShot);
            Vector3 v = Velocity;
            float drag = profile.DragFactor * 0.18f;
            dt = Mathf.Min(dt, TimeToLanding);
            Vector3 nextPos = Predict(dt);
            float decay = Mathf.Exp(-drag * dt);
            v.x *= decay;
            v.z *= decay;
            v.y += Gravity * dt;

            // Check net crossing (Z crosses 0)
            if (_lastZ * nextPos.z <= 0f && Mathf.Abs(nextPos.z - _lastZ) > 0.0001f)
            {
                float frac = Mathf.Clamp01(Mathf.Abs(_lastZ) / Mathf.Abs(nextPos.z - _lastZ));
                float xNet = Mathf.Lerp(transform.position.x, nextPos.x, frac);
                float yNet = Mathf.Lerp(transform.position.y, nextPos.y, frac);
                float netH = CourtConstants.GetNetHeightAtX(xNet);

                if (Mathf.Abs(xNet) <= CourtConstants.NetHalfWidth + 0.05f)
                {
                    if (yNet < netH - 0.03f)
                    {
                        // Net hit! Bounce softly downward and report fault
                        nextPos.z = _lastZ > 0f ? 0.09f : -0.09f;
                        v.z = -v.z * 0.22f;
                        v.x *= 0.45f;
                        v.y = Mathf.Min(v.y, -1.2f);
                        Velocity = v;
                        transform.position = nextPos;
                        transform.Rotate(_spinVelocity * dt, Space.Self);
                        rules?.OnNetHit(nextPos, LastHitterIndex, false);
                        return;
                    }
                    else if (yNet <= netH + 0.045f)
                    {
                        // Dramatic net-cord clip that tips over!
                        v.z *= 0.86f;
                        v.y = Mathf.Max(v.y, 0.85f);
                        rules?.OnNetHit(nextPos, LastHitterIndex, true);
                    }
                }

                HasCrossedNet = true;
            }

            // Ground bounce
            if (nextPos.y <= CourtConstants.BallRadius + 0.0001f && v.y < 0f)
            {
                nextPos.y = CourtConstants.BallRadius;
                int bounceSide = nextPos.z < 0f ? 0 : 1;
                LastBounceSide = bounceSide;
                BouncesOnCurrentSide++;

                v.y = -v.y * profile.BounceRestitution;
                v.x *= profile.BounceSpeedMult;
                v.z *= profile.BounceSpeedMult;

                // Stop micro-bouncing
                if (v.y < 0.75f)
                {
                    v.y = 0f;
                    v.x *= 0.75f;
                    v.z *= 0.75f;
                }

                Velocity = v;
                transform.position = nextPos;
                RecomputePrediction();
                rules?.OnBallBounce(nextPos, bounceSide, BouncesOnCurrentSide);
                return;
            }

            Velocity = v;
            transform.position = nextPos;
            transform.Rotate(_spinVelocity * dt, Space.Self);
            RecomputePrediction();

            // Safety out-of-arena check
            if (Mathf.Abs(nextPos.x) > 10.5f || Mathf.Abs(nextPos.z) > 14.0f)
            {
                rules?.OnBallOutOfArena(LastHitterIndex);
            }
        }

        private void RecomputePrediction()
        {
            if (transform.position.y <= CourtConstants.BallRadius && Velocity.y <= 0f)
            {
                PredictedLandingPoint = new Vector3(transform.position.x, 0f, transform.position.z);
                TimeToLanding = 0f;
                return;
            }

            float g = Mathf.Abs(Gravity);
            float y0 = Mathf.Max(0f, transform.position.y - CourtConstants.BallRadius);
            float vy = Velocity.y;
            float disc = vy * vy + 2f * g * y0;
            float t = (vy + Mathf.Sqrt(Mathf.Max(0f, disc))) / g;
            TimeToLanding = Mathf.Max(0f, t);
            PredictedLandingPoint = Predict(TimeToLanding);
        }

        private static float HorizontalTime(float t, float drag) =>
            drag < 0.00001f ? t : (1f - Mathf.Exp(-drag * t)) / drag;

        // Same ballistic model for movement, first bounce and interception planning.
        public Vector3 Predict(float t)
        {
            var profile = ShotProfile.Get(CurrentShot);
            float drag = profile.DragFactor * 0.18f;
            Vector3 p = transform.position;
            Vector3 v = Velocity;
            if (t > TimeToLanding && BouncesOnCurrentSide == 0)
            {
                p = PredictedLandingPoint;
                p.y = CourtConstants.BallRadius;
                float rebound = -(v.y + Gravity * TimeToLanding) * profile.BounceRestitution;
                v *= Mathf.Exp(-drag * TimeToLanding) * profile.BounceSpeedMult;
                v.y = rebound;
                t -= TimeToLanding;
            }
            float h = HorizontalTime(t, drag);
            return p + new Vector3(v.x*h, (v.y + 0.5f*Gravity*t)*t, v.z*h);
        }

        public void SetTrailEnabled(bool enabled)
        {
            if (trail == null) return;
            if (!enabled) trail.Clear();
            trail.emitting = enabled;
        }

        private void UpdateTrailColor(Color col)
        {
            if (trail == null) return;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(col, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            trail.colorGradient = grad;
        }
    }
}

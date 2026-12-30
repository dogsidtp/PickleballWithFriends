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
        public Technique Special {get; private set;}
        float Fall => Gravity - (BouncesOnCurrentSide==0 && Special==Technique.Topspin ? 5.6f : 0);
        float Pace(ShotProfile p) => Special switch
        {
            Technique.Topspin => .94f,
            Technique.Block => .54f,
            Technique.Reset => .49f,
            Technique.ThirdDrop => .56f,
            _ => p.BounceSpeedMult
        };
        float Bounce(ShotProfile p) => Special switch
        {
            Technique.Topspin => .57f,
            Technique.Block => .39f,
            Technique.Reset => .37f,
            Technique.ThirdDrop => .44f,
            Technique.ATP => .48f,
            _ => p.BounceRestitution
        };
        public Vector3 Velocity { get; private set; }
        public Vector3 PredictedLandingPoint { get; private set; }
        public float TimeToLanding { get; private set; }
        public bool HasCrossedNet { get; private set; }
        // Shared clock for the receiving player's feet, racket and strike decision.
        // Positive before contact, negative once the intended contact has passed.
        const float RiseTime = .078f;
        float sinceBounce;
        public float ReturnETA => BouncesOnCurrentSide == 0 ? TimeToLanding + RiseTime : RiseTime - sinceBounce;

        public int LastBounceSide { get; private set; } = -1;
#if UNITY_EDITOR
        // Deterministic, post-bounce segment for the editor drive matrix.
        public void SampleDrive(int receiver,Vector3 point,Vector3 velocity,bool volley=false,float? returnEta=null)
        {
            IsInPlay=true;
            CurrentShot=returnEta.HasValue?ShotType.Serve:ShotType.Drive;
            sinceBounce=RiseTime-returnEta.GetValueOrDefault();
            Special=Technique.None;
            BouncesOnCurrentSide=volley?0:1;
            LastHitterIndex=1-receiver;
            TimeToLanding=1;
            transform.position=point;
            Velocity=velocity;
        }
#endif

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
            sinceBounce = 0;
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

        public void LaunchToTarget(Vector3 start, Vector3 target, ShotType shot, int hitterIndex, float power01, float accuracyError, Technique technique=Technique.None)
        {
            _isHeld = false;
            IsInPlay = true;
            LastHitterIndex = hitterIndex;
            CurrentShot = shot;
            Special=technique;
            sinceBounce = 0;
            BouncesOnCurrentSide = 0;
            HasCrossedNet = false;
            LastBounceSide = -1;

            var profile = ShotProfile.Get(shot);

            // Apply slight Matchpoint accuracy scatter
            Vector2 scatter = Random.insideUnitCircle * accuracyError;
            Vector3 finalTarget = new Vector3(target.x + scatter.x, CourtConstants.BallRadius, target.z + scatter.y);

            // Flight time blends between max & min based on charge power
            float t = Mathf.Lerp(profile.MaxFlightTime, profile.MinFlightTime, Mathf.Clamp01(power01));
            float g = Mathf.Abs(Fall);

            // Check horizontal velocity
            Vector3 disp = finalTarget - start;
            if(technique!=Technique.None)
            {
                float distance=new Vector2(disp.x,disp.z).magnitude;
                t=Mathf.Clamp(technique.Flight(distance,power01,Velocity.magnitude),.2f,1.42f);
                // Solve height on the actual damped path. An ATP can pass below tape.
                if(start.z*finalTarget.z<0 && !(technique==Technique.ATP && StrokeTechnique.AroundPost(start,finalTarget)))
                {
                    float fraction=-start.z/disp.z;
                    float net= CourtConstants.GetNetHeightAtX(start.x+fraction*disp.x)+technique.Clearance();
                    float k=profile.DragFactor*.18f;
                    for(int i=0;i<3;i++)
                    {
                        float f=k<.00001f ? fraction : -Mathf.Log(1-fraction*(1-Mathf.Exp(-k*t)))/(k*t);
                        float need=2*(net-start.y-disp.y*f)/(g*Mathf.Max(.001f,f*(1-f)));
                        t=Mathf.Max(t,Mathf.Sqrt(Mathf.Max(0,need)));
                    }
                }
            }
            float vx = disp.x / t;
            float vz = disp.z / t;
            float vy = (disp.y + 0.5f * g * t * t) / t;

            // Ensure trajectory clears the net cleanly (unless severe scatter forces a mistake)
            float netCrossT = -1f;
            if (technique==Technique.None && Mathf.Abs(vz) > 0.01f && start.z * finalTarget.z < 0f)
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

            if(technique!=Technique.None)
            {
                float rpm=technique==Technique.Topspin ? 1450 : technique==Technique.SpeedUp ? 690 :
                    technique==Technique.Block ? -90 : technique==Technique.Reset ? -130 : 310;
                _spinVelocity=new Vector3(Mathf.Sign(vz)*6*rpm,technique==Technique.ATP ? -Mathf.Sign(start.x)*940 : 0,0);
            }
            UpdateTrailColor(profile.Color);
            SetTrailEnabled(true);
        }

        private void Update()
        {
            if (rules && rules.Replay && rules.State == MatchState.PointOver && rules.Replay.Reviewed) return;
            Step(Mathf.Min(Time.deltaTime, 0.05f));
        }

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
            float remaining = Mathf.Max(0f, dt - TimeToLanding);
            dt = Mathf.Min(dt, TimeToLanding);
            if (BouncesOnCurrentSide==1) sinceBounce += dt;
            Vector3 nextPos = Predict(dt);
            float decay = Mathf.Exp(-drag * dt);
            v.x *= decay;
            v.z *= decay;
            v.y += Fall * dt;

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

                v.y = -v.y * Bounce(profile);
                v.x *= Pace(profile);
                v.z *= Pace(profile);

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
                sinceBounce = 0;
                rules?.OnBallBounce(nextPos, bounceSide, BouncesOnCurrentSide);
                // Preserve the fractional frame after a legal serve bounce for a human.
                // A fault ends the rally immediately. Never advance through a second bounce.
                if (remaining > 0 && CurrentShot == ShotType.Serve && BouncesOnCurrentSide == 1 &&
                    rules != null && rules.State == MatchState.Rally)
                {
                    var receiver = bounceSide == 0 ? rules.Player1 : rules.Player2;
                    if (receiver != null && receiver.InputSource is PickleballGame.InputSystemLayer.KeyboardPlayerInput)
                        Step(remaining);
                }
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

            float g = Mathf.Abs(Fall);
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
            float fall=Fall;
            if (t > TimeToLanding && BouncesOnCurrentSide == 0)
            {
                p = PredictedLandingPoint;
                p.y = CourtConstants.BallRadius;
                float rebound = -(v.y + fall * TimeToLanding) * Bounce(profile);
                v *= Mathf.Exp(-drag * TimeToLanding) * Pace(profile);
                v.y = rebound;
                fall=Gravity;
                t -= TimeToLanding;
            }
            float h = HorizontalTime(t, drag);
            return p + new Vector3(v.x*h, (v.y + 0.5f*fall*t)*t, v.z*h);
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

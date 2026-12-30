using UnityEngine;
using PickleballGame.Core;
using PickleballGame.InputSystemLayer;

namespace PickleballGame.Gameplay
{
    /// <summary>
    /// Controls a Pickleball player's footwork, Matchpoint hold-to-aim shot charging,
    /// strike timing quality (Early / Perfect / Late), official rule checks (Kitchen
    /// Non-Volley Zone & Double-Bounce), and Animator blend/trigger updates.
    /// </summary>
    public class PickleballPlayerController : MonoBehaviour
    {
        [Header("Identity")]
        public int PlayerIndex = 0; // 0 = P1 (-Z), 1 = P2/Bot (+Z)

        [Header("Movement Tuning")]
        public float MoveSpeed = 5.4f;
        public float SprintMultiplier = 1.38f;
        public float Acceleration = 24f;
        public float AimMoveSpeed = 6.8f;
        public float StrikeReachRadius = 1.48f;
        public float StrikeMaxHeight = 2.65f;

        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform paddleSocket;
        [SerializeField] private AimMarkerView aimMarker;
        [SerializeField] private PickleballBallController ball;
        [SerializeField] private PickleballRulesManager rules;

        public IPlayerInputSource InputSource { get; set; }
        public Vector3 AimTarget { get; private set; }
        public ShotType ChargingShot { get; private set; } = ShotType.None;
        public float Charge01 { get; private set; }
        public string LastTimingLabel { get; private set; } = "";
        public float ContactQuality { get; private set; } = 1f;
        public bool IsHoldingShot => ChargingShot != ShotType.None;

        private Vector3 _velocity;
        public Vector3 Velocity => _velocity;
        CourtMotion motion;
        float serveAge,serveWindup;
        const float ReturnBufferSeconds = .08f;
        ShotType pendingReturn;
        const float ServeDuration=.46f;
        float ServeProgress => InputSource is BotAIInput ? Mathf.Clamp01((serveAge-.39f)/ServeDuration) : serveWindup/ServeDuration;

        private void Start() => BindMotion();

        public void BindMotion()
        {
            if(motion!=null) return;
            motion = CourtMotion.Bind(transform, paddleSocket);
            if (motion != null && animator != null)
            {
                animator.enabled = false;
                AthleteKit.Fit(transform,PlayerIndex);
                animator = null;
            }
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying || motion == null) return;
            var skin = GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh || skin.sharedMesh.name != "Court Pro") return;
            foreach (var mat in skin.sharedMaterials)
                if (mat && mat.name.StartsWith("Court Pro ")) Destroy(mat);
            Destroy(skin.sharedMesh);
        }

        private void LateUpdate() => PoseAt(Time.deltaTime);
#if UNITY_EDITOR
        public void SampleDrive(float dt, Vector3 velocity, float t, bool late)
        {
            if(t==0) motion.Strike(ball.transform.position, ShotType.Drive,false,false);
            motion.Pose(dt,velocity,t<0 ? ball : null,PlayerIndex,late?0:1,false,
                late ? ShotType.None : ShotType.Drive,0,false);
        }
        public bool IsSupport(int i)=>motion.IsSupport(i);
        public void SampleStroke(float dt,float t,ShotType shot,Technique style,bool volley,bool smash,bool returning)
        {
            bool serve=shot==ShotType.Serve && t<0;
            float progress=Mathf.Clamp01(1+t/ServeDuration);
            if(t==0) motion.Strike(ball.transform.position,shot,volley,smash,returning,style);
            motion.Pose(dt,Vector3.zero,t<0 && !serve?ball:null,PlayerIndex,1,serve,
                t<0?shot:ShotType.None,progress,returning,t<0?style:Technique.None);
            if(serve) ball.transform.position=motion.ServeBall(progress);
        }
#endif

        public void PoseAt(float elapsed)
        {
            if (motion != null && elapsed > 0)
                motion.Pose(Mathf.Min(elapsed, 0.05f), _velocity, ball, PlayerIndex, Charge01,
                    rules.State == MatchState.PreServe && rules.ServerIndex == PlayerIndex, ChargingShot, ServeProgress, InputSource is KeyboardPlayerInput && rules.RallyHitCount == 0 && rules.State == MatchState.Rally, Preparing);
            if (motion!=null && elapsed>0 && rules.State==MatchState.PreServe && rules.ServerIndex==PlayerIndex)
                ball.transform.position=motion.ServeBall(ServeProgress);
        }
        public Technique Preparing { get; private set; }
        private float _swingCooldown;
        private float _chargeTime;
        private bool _hasSwungThisIncoming;
        private int _lastSeenHitter = -1;

        private static readonly int HashMoveX = Animator.StringToHash("MoveX");
        private static readonly int HashMoveY = Animator.StringToHash("MoveY");
        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashSwingFH = Animator.StringToHash("SwingFH");
        private static readonly int HashSwingBH = Animator.StringToHash("SwingBH");
        private static readonly int HashDinkFH = Animator.StringToHash("DinkFH");
        private static readonly int HashDinkBH = Animator.StringToHash("DinkBH");
        private static readonly int HashVolley = Animator.StringToHash("Volley");
        private static readonly int HashSmash = Animator.StringToHash("Smash");
        private static readonly int HashServe = Animator.StringToHash("Serve");
        private static readonly int HashLunge = Animator.StringToHash("Lunge");
        private static readonly int HashSplitStep = Animator.StringToHash("SplitStep");

        public Transform GetHandAnchor()
        {
            return paddleSocket != null ? paddleSocket : transform;
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (ball == null) ball = FindFirstObjectByType<PickleballBallController>();
            if (rules == null) rules = FindFirstObjectByType<PickleballRulesManager>();
        }

        public void Initialize(
            int playerIndex,
            Animator anim,
            Transform socket,
            AimMarkerView marker,
            PickleballBallController ballRef,
            PickleballRulesManager rulesRef)
        {
            PlayerIndex = playerIndex;
            animator = anim;
            paddleSocket = socket;
            aimMarker = marker;
            ball = ballRef;
            rules = rulesRef;
            ResetAimTarget();
        }

        internal void SetAimLayer(int layer)
        {
            if(!aimMarker) return;
            aimMarker.SetVisible(false);
            foreach(var part in aimMarker.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer=layer;
        }

        public void SetAimTarget(Vector3 target)
        {
            AimTarget = target;
        }

        public void ResetAimTarget()
        {
            motion?.Reset();
            Preparing=Technique.None;
            serveAge=serveWindup=0;
            pendingReturn = ShotType.None;
            float oppSign = PlayerIndex == 0 ? 1f : -1f;
            AimTarget = new Vector3(0f, 0f, oppSign * 4.4f);
            ChargingShot = ShotType.None;
            Charge01 = 0f;
            _chargeTime = 0f;
            _swingCooldown = 0f;
            _hasSwungThisIncoming = false;
            _lastSeenHitter = -1;
            _velocity = Vector3.zero;
            if (aimMarker != null) aimMarker.SetVisible(false);
            if (animator != null)
            {
                animator.SetFloat(HashMoveX, 0f);
                animator.SetFloat(HashMoveY, 0f);
                animator.SetFloat(HashSpeed, 0f);
            }
        }

        public void TeleportTo(Vector3 pos, float yawDeg)
        {
            transform.position = new Vector3(pos.x, 0f, pos.z);
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            _velocity = Vector3.zero;
            _swingCooldown = 0f;
            ChargingShot = ShotType.None;
            Charge01 = 0f;
            if (aimMarker != null) aimMarker.SetVisible(false);
        }

        public void TriggerSplitStep()
        {
            motion?.Split();
            if (animator != null) animator.SetTrigger(HashSplitStep);
        }

        private void Update() => Step(Mathf.Min(Time.deltaTime, 0.05f));

        public void Step(float dt)
        {
            if (rules == null || InputSource == null) return;

            if (dt <= 0) return;
            if (_swingCooldown > 0f) _swingCooldown -= dt;

            // Reset swing lock whenever opponent hits a new ball
            if (ball != null && ball.LastHitterIndex != _lastSeenHitter)
            {
                _lastSeenHitter = ball.LastHitterIndex;
                if (ball.LastHitterIndex != PlayerIndex)
                {
                    _hasSwungThisIncoming = false;
                    // Subtle split-step when opponent hits
                    if (rules.State == MatchState.Rally && _velocity.magnitude < 1.2f)
                    {
                        TriggerSplitStep();
                    }
                }
            }

            if (rules.State == MatchState.MainMenu || rules.State == MatchState.MatchOver || rules.State == MatchState.PointOver)
            {
                _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, Acceleration * dt);
                UpdateAnimator(dt);
                if (aimMarker != null) aimMarker.SetVisible(false);
                return;
            }

            PlayerInputState input = InputSource.SampleInput(dt);

            // Face net direction steadily (Matchpoint sports posture)
            float desiredYaw = PlayerIndex == 0 ? 0f : 180f;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, desiredYaw, 0f), 10f * dt);

            // Pre-Serve State
            if (rules.State == MatchState.PreServe)
            {
                if (rules.ServerIndex == PlayerIndex)
                {
                    // Allow server to aim diagonal service box with MoveDir
                    AimTarget += new Vector3(input.MoveDir.x, 0f, input.MoveDir.y) * AimMoveSpeed * dt;
                    AimTarget = CourtConstants.ClampTargetToServiceBox(AimTarget, PlayerIndex, rules.ServerRightSide);

                    if (aimMarker != null)
                    {
                        aimMarker.SetVisible(true);
                        aimMarker.UpdateMarker(AimTarget, ShotProfile.Get(ShotType.Serve).Color, 0.55f);
                    }

                    serveAge+=dt;
                    if (InputSource is BotAIInput)
                    {
                        if (input.ServePressed) ExecuteServe();
                    }
                    else if (input.ServePressed || serveWindup>0)
                    {
                        serveWindup=Mathf.Min(ServeDuration,serveWindup+dt);
                        if (serveWindup>=ServeDuration) ExecuteServe();
                    }
                }
                else
                {
                    if (aimMarker != null) aimMarker.SetVisible(false);
                    // Receiver can slightly adjust stance behind baseline
                    HandleMovement(input.MoveDir, false, dt, true);
                }
                UpdateAnimator(dt);
                return;
            }

            // Active Rally State
            bool ballIncoming = ball.IsInPlay && ball.LastHitterIndex != PlayerIndex && !_hasSwungThisIncoming;

            // A near-bounce release commits the shot, not a volley. Both held and
            // released shots follow the same rising ball instead of hitting the floor.
            bool receiving = ballIncoming && ball.CurrentShot == ShotType.Serve &&
                             rules.RallyHitCount == 0 && InputSource is KeyboardPlayerInput;
            if (!receiving || input.HeldShot != ShotType.None || ball.ReturnETA < -.09f)
                pendingReturn = ShotType.None;
            if (receiving && input.ReleasedShot != ShotType.None &&
                ((ball.BouncesOnCurrentSide == 0 && ball.TimeToLanding <= ReturnBufferSeconds) ||
                 (ball.BouncesOnCurrentSide == 1 && ball.ReturnETA >= 0)))
                pendingReturn = input.ReleasedShot;
            if (pendingReturn != ShotType.None)
            {
                input.HeldShot = pendingReturn;
                input.ReleasedShot = ShotType.None;
                input.MoveDir = Vector2.zero;
            }

            Technique technique=InputSource is KeyboardPlayerInput
                ? StrokeTechnique.Select(input.Special,rules.RallyHitCount,ball.BouncesOnCurrentSide>0,Mathf.Abs(transform.position.z))
                : Technique.None;
            if (input.HeldShot != ShotType.None)
            {
                // Matchpoint hold-to-aim mode!
                if (ChargingShot != input.HeldShot || Preparing!=technique)
                {
                    Preparing=technique;
                    ChargingShot = input.HeldShot;
                    _chargeTime = 0f;
                    // Default target depth based on shot type when first pressed
                    float oppSign = PlayerIndex == 0 ? 1f : -1f;
                    float defaultZ = ChargingShot == ShotType.Dink ? 1.45f :
                                     ChargingShot == ShotType.Lob ? 5.65f : 4.55f;
                    if(technique!=Technique.None) defaultZ=technique.Depth();
                    if (InputSource is KeyboardPlayerInput)
                        AimTarget = CourtConstants.ClampTargetToOpponentCourt(
                            new Vector3(AimTarget.x, 0f, oppSign * defaultZ), PlayerIndex);
                }

                if (pendingReturn == ShotType.None) _chargeTime += dt;
                Charge01 = Mathf.Clamp01(_chargeTime / 0.52f);

                // Directional input steers Aim Marker on opponent's court (only for human keyboard players!)
                if(technique.Wide()) AimTarget=StrokeTechnique.Lane(technique,ball.transform.position,PlayerIndex);
                else if (InputSource is KeyboardPlayerInput)
                {
                    AimTarget += new Vector3(input.MoveDir.x, 0f, input.MoveDir.y) * AimMoveSpeed * dt;
                    AimTarget = CourtConstants.ClampTargetToOpponentCourt(AimTarget, PlayerIndex);
                }

                if (InputSource is BotAIInput || technique.Wide())
                    HandleMovement(input.MoveDir, input.SprintHeld, dt, false);
                else
                {
                    Vector3 assist = Vector3.zero;
                    if (ballIncoming)
                    {
                        float side = PlayerIndex == 0 ? -1 : 1;
                        float t = Mathf.Min(0.13f, ball.TimeToLanding);
                        // Plant behind the projected rise, without reversing the assist
                        // direction when TimeToLanding switches to the second bounce.
                        if (receiving) t = Mathf.Max(0f, ball.ReturnETA);
                        // Let the return rise after the compulsory bounce.
                        if(technique==Technique.ThirdDrop && ball.BouncesOnCurrentSide==0)
                            t=Mathf.Min(.28f,ball.TimeToLanding+.084f);
                        Vector3 p = ball.Predict(t);
                        p.y = 0;
                        p.z += side * (receiving ? .42f : .52f);
                        if (receiving)
                        {
                            float lateral = p.x - transform.position.x;
                            p.x -= Mathf.Clamp(lateral, -.28f, .28f);
                        }
                        if(!receiving && technique==Technique.None)
                        {
                            // Leave space beside the hip for the stroke.
                            float space=ChargingShot==ShotType.Drive ? .48f : .34f;
                            p.x-=Mathf.Clamp(p.x-transform.position.x,-space,space);
                        }
                        if(technique!=Technique.None)
                        {
                            float gap=p.x-transform.position.x;
                            p.x-=Mathf.Clamp(gap,-.38f,.38f);
                        }
                        if (ball.BouncesOnCurrentSide == 0 && rules.RallyHitCount >= 2)
                            p.z = side * Mathf.Max(side * p.z, CourtConstants.KitchenDepth + 0.25f);
                        Vector3 delta = p - transform.position;
                        if (delta.magnitude < 2.25f)
                        {
                            float approach = receiving ? Mathf.SmoothStep(0, 1, (.48f - ball.ReturnETA) / .18f) : 1;
                            assist = Vector3.ClampMagnitude(delta * (receiving ? 8 : 5), MoveSpeed * .65f) * approach;
                        }
                    }
                    _velocity = Vector3.MoveTowards(_velocity, assist, Acceleration * dt);
                    ApplyClampedMovement(dt);
                }

                if (aimMarker != null)
                {
                    bool showAim = InputSource is KeyboardPlayerInput;
                    aimMarker.SetVisible(showAim);
                    if (showAim)
                    {
                        aimMarker.UpdateMarker(AimTarget, ShotProfile.Get(ChargingShot).Color, Charge01);
                    }
                }

                // Auto-strike smoothly once incoming ball enters optimal strike zone while charged!
                if (ballIncoming && _swingCooldown <= 0f && ReadyToHit(dt))
                {
                    ExecuteStroke(ChargingShot);
                }
            }
            else
            {
                if (aimMarker != null) aimMarker.SetVisible(false);

                // Check button release strike window (generous forgiveness!)
                if (input.ReleasedShot != ShotType.None && ballIncoming && _swingCooldown <= 0f && IsBallInStrikeZone(1.30f))
                {
                    Preparing=technique;
                    ExecuteStroke(input.ReleasedShot);
                }

                Preparing=Technique.None;
                ChargingShot = ShotType.None;
                Charge01 = Mathf.MoveTowards(Charge01, 0f, dt * 4f);
                HandleMovement(input.MoveDir, input.SprintHeld, dt, false);
            }

            UpdateAnimator(dt);
        }

        private void HandleMovement(Vector2 moveDir, bool sprint, float dt, bool receiverClamp)
        {
            float maxSpeed = MoveSpeed * (sprint ? SprintMultiplier : 1f);
            Vector3 desiredVel = new Vector3(moveDir.x, 0f, moveDir.y) * maxSpeed;
            _velocity = Vector3.MoveTowards(_velocity, desiredVel, Acceleration * dt);
            ApplyClampedMovement(dt, receiverClamp);
        }

        private void ApplyClampedMovement(float dt, bool receiverClamp = false)
        {
            Vector3 p = transform.position + _velocity * dt;
            p.x = Mathf.Clamp(p.x, -CourtConstants.PlayableMaxX, CourtConstants.PlayableMaxX);
            if (PlayerIndex == 0)
            {
                float zMax = receiverClamp ? -CourtConstants.KitchenDepth - 0.5f : -CourtConstants.MinDistFromNet;
                p.z = Mathf.Clamp(p.z, -CourtConstants.PlayableMaxZ, zMax);
            }
            else
            {
                float zMin = receiverClamp ? CourtConstants.KitchenDepth + 0.5f : CourtConstants.MinDistFromNet;
                p.z = Mathf.Clamp(p.z, zMin, CourtConstants.PlayableMaxZ);
            }
            p.y = 0f;
            _velocity = (p - transform.position) / dt;
            transform.position = p;
        }

        private bool ReadyToHit(float dt)
        {
            float reach = InputSource is BotAIInput cpu ? cpu.ReachScale : 1f;
            bool returning = ball.CurrentShot == ShotType.Serve && rules.RallyHitCount == 0 &&
                             InputSource is KeyboardPlayerInput;
            if (pendingReturn != ShotType.None) reach = 1.30f;
            if (!IsBallInStrikeZone(reach)) return false;
            if (ball.BouncesOnCurrentSide == 0 &&
                (rules.RallyHitCount < 2 || CourtConstants.IsInKitchen(transform.position, 0.04f))) return false;
            Vector3 offset = ball.transform.position - transform.position;
            float front = Vector3.Dot(offset, transform.forward);
            offset.y = 0;
            Vector3 next = offset + (ball.Velocity - _velocity) * dt;
            next.y = 0;
            // Wait for a comfortable contact unless this is the last reachable frame.
            if (front < -0.35f) return false;
            if (returning)
            {
                // Meet the rising ball; take an earlier legal contact only if passing the player.
                bool lastChance = Vector3.Dot(next, transform.forward) < .10f || next.magnitude > reach * StrikeReachRadius;
                return (ball.ReturnETA <= dt * .5f && (front < .75f || ball.ReturnETA < -.05f)) || lastChance;
            }
            if (next.magnitude > reach * StrikeReachRadius || next.magnitude >= offset.magnitude) return true;
            if (Preparing!=Technique.None && !Preparing.Wide() && ball.BouncesOnCurrentSide==1 &&
                ball.Velocity.y>0 && ball.transform.position.y<.39f && Vector3.Dot(next,transform.forward)>.23f)
                return false;
            if (ball.transform.position.y < 0.27f && front > 0.44f) return false;
            return front <= 0.57f + Mathf.Abs(ball.Velocity.z) * dt * 0.5f;
        }

        private bool IsBallInStrikeZone(float radiusMult)
        {
            if (ball == null || !ball.IsInPlay) return false;
            Vector3 bp = ball.transform.position;
            float sideSign = PlayerIndex == 0 ? -1f : 1f;
            if (bp.z * sideSign < 0.05f) return false; // Still on opponent's side
            if (bp.y > StrikeMaxHeight) return false;
            if (ball.BouncesOnCurrentSide >= 2) return false;

            float distXZ = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(bp.x, bp.z));
            return distXZ <= StrikeReachRadius * radiusMult;
        }

        private void ExecuteServe()
        {
            _swingCooldown = 0.45f;
            _hasSwungThisIncoming = true;
            if (animator != null) animator.SetTrigger(HashServe);
            if (aimMarker != null) aimMarker.SetVisible(false);

            Vector3 start = motion!=null ? transform.TransformPoint(.34f,.81f,.46f) :
                GetHandAnchor().position + Vector3.up * 0.06f;
            // Keep serve contact strictly below waist (official Pickleball underhand rule)
            start.y = Mathf.Clamp(start.y, 0.72f, 0.96f);
            Vector3 target = CourtConstants.ClampTargetToServiceBox(AimTarget, PlayerIndex, rules.ServerRightSide);
            motion?.Strike(start, ShotType.Serve, false, false);
            ball.LaunchToTarget(start, target, ShotType.Serve, PlayerIndex, 0.65f, 0.14f);
            rules.OnServeHit(PlayerIndex);
        }

        public static float GradeContact(Vector3 local, float speed, float charge, bool volley)
        {
            float timing = Mathf.Clamp01((Mathf.Abs(local.z-.54f)-.12f)/.65f);
            float stretch = Mathf.Clamp01((new Vector2(local.x,local.z).magnitude-.76f)/.67f);
            float moving = Mathf.InverseLerp(1.55f,6.9f,speed);
            float rushed = 1-Mathf.Clamp01(charge/(volley ? .18f : .42f));
            return Mathf.Clamp01(1-.32f*timing-.39f*stretch-.23f*moving-.21f*rushed);
        }

        private bool WideContact(Vector3 bp, bool volley)
        {
            var pos=transform.position;
            if(Mathf.Abs(pos.x)<CourtConstants.HalfWidth || pos.x*bp.x<=0 ||
               Vector3.Distance(new Vector3(bp.x,0,bp.z),pos)>1.17f) return false;
            if(Preparing==Technique.ATP)
                return !volley && bp.y>.11f && StrokeTechnique.AroundPost(bp,StrokeTechnique.Lane(Preparing,bp,PlayerIndex));
            // Run around the kitchen. Plant outside the sideline with room to brake.
            float inward=Mathf.Max(0,-Mathf.Sign(pos.x)*_velocity.x);
            return volley && rules.RallyHitCount>=2 && Mathf.Abs(pos.z)<=CourtConstants.KitchenDepth &&
                Mathf.Abs(pos.x)-inward*inward/(2*Acceleration)>CourtConstants.HalfWidth+.34f &&
                bp.y>.72f && motion!=null && motion.OutsideLine(Mathf.Sign(pos.x));
        }

        private void ExecuteStroke(ShotType requestedShot)
        {
            Vector3 bp = ball.transform.position;
            bool isVolley = ball.BouncesOnCurrentSide == 0;

            var technique=Preparing;
            if(technique.Wide() && !WideContact(bp,isVolley)) return;
            if(technique!=Technique.None && isVolley && rules.RallyHitCount<2) return;
            // Check official Pickleball Double-Bounce Rule (first 2 hits must bounce!)
            if (isVolley && rules.RallyHitCount < 2)
            {
                rules.AwardPoint(1 - PlayerIndex, "DOUBLE BOUNCE RULE!");
                return;
            }

            // Check official Pickleball Kitchen (Non-Volley Zone) Fault!
            if (isVolley && CourtConstants.IsInKitchen(transform.position, 0.01f))
            {
                rules.AwardPoint(1 - PlayerIndex, "KITCHEN FAULT!");
                return;
            }

            // Grade the point of contact in player space, including running and stretched saves.
            float distXZ = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(bp.x, bp.z));
            bool isPerfect = distXZ <= 0.95f && Charge01 >= 0.45f;
            bool isSmash = technique==Technique.None && bp.y >= 1.68f && Mathf.Abs(transform.position.z) <= 4.0f && requestedShot != ShotType.Dink;

            Vector3 local = transform.InverseTransformPoint(bp);
            ContactQuality = GradeContact(local, _velocity.magnitude, Charge01, isVolley);
            bool human = InputSource is KeyboardPlayerInput;
            if (human) isPerfect = ContactQuality >= .875f && Charge01 >= .32f;
            LastTimingLabel = isSmash ? "SMASH!" :
                              isPerfect ? "PERFECT!" :
                              distXZ > 1.12f ? "STRETCH" : local.z < .17f ? "LATE" :
                              (local.z > .92f || Charge01 < .25f ? "EARLY" : "GOOD");

            float accuracyError = isPerfect ? 0.08f : Mathf.Lerp(0.45f, 0.18f, Charge01);
            if (InputSource is BotAIInput bot)
            {
                accuracyError = bot.Difficulty == GameMode.VsBotEasy ? 0.42f :
                                bot.Difficulty == GameMode.VsBotMedium ? 0.22f : 0.10f;
            }

            float power01 = isSmash ? 1.0f : Mathf.Clamp01(0.35f + Charge01 * 0.65f);
            ShotType actualShot = isSmash ? ShotType.Drive : requestedShot;

            Vector3 target = CourtConstants.ClampTargetToOpponentCourt(AimTarget, PlayerIndex);
            if (human)
            {
                // Keep the default hold-to-hit controls. Reward planting before a drive.
                float clean = Mathf.SmoothStep(0,1,ContactQuality);
                float control = requestedShot == ShotType.Dink ? .55f : 1f;
                power01 = Mathf.Clamp01(power01 * Mathf.Lerp(.68f,1.035f,clean));
                accuracyError = Mathf.Lerp(.49f,.065f,clean);
                float carry = Mathf.Clamp(_velocity.x/MoveSpeed,-1,1);
                target.x += carry*(1-clean)*.42f*control;
                target.z *= Mathf.Lerp(1-.12f*control,1,clean);
                if (!isSmash && actualShot==ShotType.Drive && bp.y<.65f)
                    power01 *= Mathf.Lerp(.82f,1,bp.y/.65f);
            }
            // Keep the existing rally balance. A return leaves from the exact contact point.
            bool returnStroke = human && ball.CurrentShot == ShotType.Serve && rules.RallyHitCount == 0;
            Vector3 start = returnStroke ? bp : new Vector3(bp.x, Mathf.Clamp(bp.y, .35f, 2.35f), bp.z);
            pendingReturn = ShotType.None;

            if(technique!=Technique.None)
            {
                start=bp;
                if(technique.Wide()) target=StrokeTechnique.Lane(technique,bp,PlayerIndex);
                if(technique==Technique.ATP) accuracyError*=.46f;
                if(technique==Technique.Block) power01=Mathf.Clamp01(ball.Velocity.magnitude/20);
                LastTimingLabel=technique.Label();
            }
            motion?.Strike(start, actualShot, isVolley, isSmash, returnStroke,technique);
            Preparing=Technique.None;
            ball.LaunchToTarget(start, target, actualShot, PlayerIndex, power01, accuracyError,technique);
            _swingCooldown = 0.26f;
            _hasSwungThisIncoming = true;
            ChargingShot = ShotType.None;
            Charge01 = 0f;
            if (aimMarker != null) aimMarker.SetVisible(false);

            // Pick authentic animation clip!
            if (animator != null)
            {
                // Character-local X determines forehand vs backhand
                float localBallX = transform.InverseTransformPoint(bp).x;
                bool isForehand = localBallX >= -0.08f;

                if (isSmash) animator.SetTrigger(HashSmash);
                else if (distXZ > 1.25f) animator.SetTrigger(HashLunge);
                else if (isVolley && Mathf.Abs(transform.position.z) < 3.4f) animator.SetTrigger(HashVolley);
                else if (actualShot == ShotType.Dink) animator.SetTrigger(isForehand ? HashDinkFH : HashDinkBH);
                else animator.SetTrigger(isForehand ? HashSwingFH : HashSwingBH);
            }

            rules.OnPlayerStroke(PlayerIndex, actualShot, isPerfect, isSmash, start);
        }

        private void UpdateAnimator(float dt)
        {
            if (animator == null) return;
            Vector3 localVel = transform.InverseTransformDirection(_velocity);
            float normX = Mathf.Clamp(localVel.x / MoveSpeed, -1f, 1f);
            float normY = Mathf.Clamp(localVel.z / MoveSpeed, -1f, 1f);
            float speed = Mathf.Clamp01(_velocity.magnitude / MoveSpeed);

            animator.SetFloat(HashMoveX, normX, 0.08f, dt);
            animator.SetFloat(HashMoveY, normY, 0.08f, dt);
            animator.SetFloat(HashSpeed, speed, 0.08f, dt);
        }
    }
}

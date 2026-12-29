using UnityEngine;
using PickleballGame.Core;
using PickleballGame.Gameplay;

namespace PickleballGame.InputSystemLayer
{
    public class BotAIInput : MonoBehaviour, IPlayerInputSource
    {
        public GameMode Difficulty = GameMode.VsBotMedium;
        PickleballPlayerController self, opponent;
        PickleballBallController ball;
        PickleballRulesManager rules;
        float delay, serveTimer, planIn, eta;
        Vector3 stance, target;
        ShotType shot;
        bool tracking;
        bool Easy => Difficulty == GameMode.VsBotEasy;
        bool Hard => Difficulty == GameMode.VsBotHard;
        public float ReachScale => Hard ? 0.94f : Easy ? 0.69f : 0.79f;
        float Side => self.PlayerIndex == 0 ? -1f : 1f;

        public void Wire(PickleballPlayerController player, PickleballPlayerController other,
                         PickleballBallController projectile, PickleballRulesManager match)
        {
            self = player;
            opponent = other;
            ball = projectile;
            rules = match;
        }

        public void ResetState()
        {
            serveTimer = 0.85f;
            tracking = false;
        }

        public PlayerInputState SampleInput(float dt)
        {
            var input = new PlayerInputState();
            if (!rules || !self || !ball || !opponent) return input;
            if (rules.State == MatchState.PreServe && rules.ServerIndex == self.PlayerIndex)
            {
                float x = (rules.ServerRightSide ? Side : -Side) * (Hard ? 2.45f : 1.6f);
                self.SetAimTarget(new Vector3(x, 0, -Side * (Hard ? 6.18f : 5.45f)));
                input.ServePressed = (serveTimer -= dt) <= 0;
                return input;
            }
            if (rules.State != MatchState.Rally || !ball.IsInPlay) return input;

            if (ball.LastHitterIndex == self.PlayerIndex)
            {
                tracking = false;
                float depth = rules.RallyHitCount == 0 ? 6.65f : Easy ? 4.5f : 2.58f;
                stance = new Vector3(ball.PredictedLandingPoint.x * 0.32f, 0, Side * depth);
            }
            else
            {
                if (!tracking)
                {
                    tracking = true;
                    delay = Hard ? Random.Range(0.06f,0.11f) : Easy ? Random.Range(0.28f,0.43f) : Random.Range(0.16f,0.29f);
                    // A player wrong-footed during recovery needs extra time to brake.
                    if (self.Velocity.x * (ball.PredictedLandingPoint.x-self.transform.position.x) < -2)
                        delay += Hard ? 0.025f : 0.08f;
                    planIn = 0;
                    shot = ShotType.None;
                }
                if ((delay -= dt) > 0) return input;
                eta -= dt;
                if ((planIn -= dt) <= 0)
                {
                    planIn = Hard ? 0.045f : Easy ? 0.19f : 0.095f;
                    PlanIntercept();
                }
                if (eta < (Hard ? 0.62f : Easy ? 0.24f : 0.44f))
                {
                    if (shot == ShotType.None) ChooseShot();
                    self.SetAimTarget(target);
                    input.HeldShot = shot;
                }
            }

            Vector3 delta = stance - self.transform.position;
            float distance = delta.magnitude;
            input.SprintHeld = !Easy && distance > (Hard ? 0.95f : 1.65f);
            float speed = self.MoveSpeed * (input.SprintHeld ? self.SprintMultiplier : 1f);
            float brake = Mathf.Sqrt(1.65f * self.Acceleration * distance) / speed;
            float throttle = Mathf.Min(Hard ? 1f : Easy ? 0.72f : 0.92f, brake, distance * 2f);
            input.MoveDir = new Vector2(delta.x, delta.z).normalized * throttle;
            return input;
        }

        void PlanIntercept()
        {
            float best = float.PositiveInfinity;
            Vector3 pos = self.transform.position;
            eta = 0;
            stance = pos;
            bool flying = ball.BouncesOnCurrentSide == 0;
            float end = ball.TimeToLanding + (flying ? 0.65f : 0f);
            float speed = self.MoveSpeed * (Hard ? self.SprintMultiplier : Easy ? 0.72f : 1.18f);
            for (float t = 0; t <= end; t += 0.025f)
            {
                bool volley = flying && t < ball.TimeToLanding;
                if (volley && (rules.RallyHitCount < 2 || Easy)) continue;
                Vector3 p = ball.Predict(t);
                if (p.y < 0.045f || p.y > self.StrikeMaxHeight || p.z * Side < 0.1f) continue;
                float depth = Mathf.Clamp(p.z * Side + 0.52f,
                    volley ? CourtConstants.KitchenDepth + 0.29f : 0.65f, CourtConstants.PlayableMaxZ);
                float offset = Mathf.Abs(p.x - pos.x) < 0.3f ? -Side : Mathf.Sign(p.x - pos.x);
                Vector3 feet = new Vector3(Mathf.Clamp(p.x - offset * 0.38f, -4.5f, 4.5f), 0, depth * Side);
                float run = Vector3.Distance(feet, pos);
                float miss = Mathf.Max(0, run - speed * Mathf.Max(0, t - 0.08f));
                float score = miss * 4 + t + run * 0.16f + Mathf.Max(0, 0.62f - p.y) * 0.95f
                    + Mathf.Max(0, p.y - 1.85f) + Mathf.Abs(depth - p.z * Side - 0.52f) * 3;
                if (score >= best) continue;
                best = score;
                stance = feet;
                eta = t;
            }
        }

        void ChooseShot()
        {
            Vector3 opp = opponent.transform.position;
            float projected = opp.x + opponent.Velocity.x * (Hard ? 0.22f : 0);
            float wing = Mathf.Abs(projected) < 0.2f ? (Random.value < 0.5f ? 1 : -1) : -Mathf.Sign(projected);
            if (Mathf.Abs(opp.x) < 1.25f && Random.value < 0.28f) wing *= -1;
            float depth = Hard ? 6.13f : 5.45f;
            float width = Hard ? 2.57f : Easy ? 1.5f : 2.12f;
            shot = ShotType.Drive;
            float roll = Random.value;
            if (rules.RallyHitCount > 0 && ball.Predict(eta).y < 1.22f)
            {
                if (Mathf.Abs(opp.z) > 5 && Mathf.Abs(stance.z) < 4 && roll < 0.67f)
                {
                    shot = ShotType.Dink;
                    depth = 1.34f;
                }
                else if (Mathf.Abs(opp.z) < 3.3f)
                {
                    if (roll < 0.23f && !Easy) shot = ShotType.Lob;
                    else if (roll < 0.57f) { shot = ShotType.Dink; depth = 1.68f; }
                    else depth = 3.85f;
                }
                else if (roll < 0.23f) shot = ShotType.Slice;
            }
            float spread = Hard ? 0.12f : Easy ? 0.85f : 0.38f;
            target = new Vector3(wing * width + Random.Range(-spread, spread), 0, -Side * depth);
        }
    }
}

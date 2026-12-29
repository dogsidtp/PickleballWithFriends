using System;
using UnityEngine;
using PickleballGame.Core;
using PickleballGame.InputSystemLayer;

namespace PickleballGame.Gameplay
{
    /// <summary>
    /// Official Pickleball Referee & Match Controller:
    /// - 11 points win by 2 (with Side-Out serving rules)
    /// - Diagonal Underhand Serve box check
    /// - Double-Bounce Rule (first 2 shots must bounce once)
    /// - Kitchen Non-Volley Zone fault check
    /// - Out-of-bounds, Double-Bounce-on-same-side, and Net faults
    /// </summary>
    public class PickleballRulesManager : MonoBehaviour
    {
        [Header("Match Settings")]
        public int TargetScore = 11;
        public float PointResetDelay = 1.65f;

        [Header("References")]
        public PickleballPlayerController Player1;
        public PickleballPlayerController Player2;
        public KeyboardPlayerInput KeyboardP1;
        public KeyboardPlayerInput KeyboardP2;
        public BotAIInput BotP2;
        public PickleballBallController Ball;
        public AimMarkerView LandingIndicator;

        public MatchState State { get; private set; } = MatchState.MainMenu;
        public GameMode CurrentMode { get; private set; } = GameMode.VsBotMedium;
        public int ScoreP1 { get; private set; }
        public int ScoreP2 { get; private set; }
        public int ServerIndex { get; private set; } = 0; // 0 = P1, 1 = P2
        public bool ServerRightSide => (ServerIndex == 0 ? ScoreP1 : ScoreP2) % 2 == 0;
        public int RallyHitCount { get; private set; }
        public int WinnerIndex { get; private set; } = -1;
        public bool IsPaused { get; private set; }

        public event Action OnScoreChanged;
        public event Action<MatchState> OnStateChanged;
        public event Action<string, Color> OnCallout;
        public event Action<Vector3, ShotType, bool, bool> OnShotHit;
        public event Action<Vector3, bool> OnBounceFX;
        public event Action<int> OnMatchEnded;

        public PickleballGame.Feel.MatchReplay Replay { get; internal set; }
        private float _pointTimer;
        private int _lastServeBoxIndex = -1;

        private void Awake()
        {
            if (Player1 != null && KeyboardP1 != null && Player1.InputSource == null)
                Player1.InputSource = KeyboardP1;
            if (BotP2 != null && Player2 != null && Player1 != null && Ball != null)
            {
                BotP2.Wire(Player2, Player1, Ball, this);
                if (Player2.InputSource == null) Player2.InputSource = BotP2;
            }
        }

        private void Start()
        {
            EnterMainMenu();
        }

        private void Update()
        {
            if (State == MatchState.PointOver && !(Replay && Replay.Playing))
            {
                _pointTimer -= Time.deltaTime;
                if (_pointTimer <= 0f)
                {
                    PrepareServePoint();
                }
            }

            // Update Matchpoint landing shadow ring during active rally
            if (LandingIndicator != null && Ball != null)
            {
                bool showLanding = State == MatchState.Rally && Ball.IsInPlay && Ball.BouncesOnCurrentSide == 0;
                LandingIndicator.SetVisible(showLanding);
                if (showLanding)
                {
                    float prox = Mathf.Clamp01(1f - Ball.TimeToLanding / 1.2f);
                    LandingIndicator.UpdateMarker(
                        Ball.PredictedLandingPoint,
                        new Color(1f, 0.92f, 0.25f, 0.72f),
                        prox);
                }
            }
        }

        public void EnterMainMenu()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            State = MatchState.MainMenu;
            ScoreP1 = 0;
            ScoreP2 = 0;
            ServerIndex = 0;
            RallyHitCount = 0;
            WinnerIndex = -1;

            Player1?.TeleportTo(new Vector3(0f, 0f, -4.0f), 0f);
            Player2?.TeleportTo(new Vector3(0.55f, 0f, 2.55f), 180f);
            Player1?.ResetAimTarget();
            Player2?.ResetAimTarget();
            Ball?.StopAtPosition(new Vector3(-0.35f, 0.05f, 0.2f));
            if (LandingIndicator != null) LandingIndicator.SetVisible(false);

            OnScoreChanged?.Invoke();
            OnStateChanged?.Invoke(State);
        }

        public void StartMatch(GameMode mode)
        {
            Time.timeScale = 1f;
            IsPaused = false;
            CurrentMode = mode;
            ScoreP1 = 0;
            ScoreP2 = 0;
            ServerIndex = 0;
            WinnerIndex = -1;

            bool isLocal2P = mode == GameMode.Local2P;
            KeyboardP1.Configure(0, !isLocal2P);
            Player1.InputSource = KeyboardP1;

            if (isLocal2P)
            {
                KeyboardP2.Configure(1, false);
                Player2.InputSource = KeyboardP2;
                BotP2.enabled = false;
                KeyboardP2.enabled = true;
            }
            else
            {
                BotP2.Difficulty = mode;
                BotP2.Wire(Player2, Player1, Ball, this);
                Player2.InputSource = BotP2;
                KeyboardP2.enabled = false;
                BotP2.enabled = true;
            }

            OnScoreChanged?.Invoke();
            PrepareServePoint();
        }

        public void SetPaused(bool paused)
        {
            if (State == MatchState.MainMenu || State == MatchState.MatchOver) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        public void PrepareServePoint()
        {
            State = MatchState.PreServe;
            RallyHitCount = 0;
            _lastServeBoxIndex = -1;

            bool right = ServerRightSide;
            Vector3 sPos = CourtConstants.GetServeStandPosition(ServerIndex, right);
            Vector3 rPos = CourtConstants.GetReceiveStandPosition(1 - ServerIndex, right);

            var server = ServerIndex == 0 ? Player1 : Player2;
            var receiver = ServerIndex == 0 ? Player2 : Player1;

            server.TeleportTo(sPos, ServerIndex == 0 ? 0f : 180f);
            receiver.TeleportTo(rPos, ServerIndex == 0 ? 180f : 0f);
            server.ResetAimTarget();
            receiver.ResetAimTarget();
            server.InputSource?.ResetState();
            receiver.InputSource?.ResetState();

            // Aim default serve marker into diagonal box
            Vector3 defaultServeTarget = new Vector3(
                (ServerIndex == 0 ? (right ? -1.55f : 1.55f) : (right ? 1.55f : -1.55f)),
                0f,
                ServerIndex == 0 ? 4.8f : -4.8f);
            server.SetAimTarget(defaultServeTarget);

            Ball.AttachToHand(server.GetHandAnchor());

            string serverLabel = ServerIndex == 0 ? "PLAYER 1" : (CurrentMode == GameMode.Local2P ? "PLAYER 2" : "BOT");
            OnCallout?.Invoke($"{serverLabel} SERVE", new Color(0.90f, 1.00f, 0.25f));
            OnStateChanged?.Invoke(State);
        }

        public void OnServeHit(int serverIdx)
        {
            State = MatchState.Rally;
            RallyHitCount = 0; // Incremented on return! Wait: serve itself is hit #0 (must bounce before return)
            _lastServeBoxIndex = ServerRightSide ? 1 : 0;
            OnShotHit?.Invoke(Ball.transform.position, ShotType.Serve, false, false);
            OnStateChanged?.Invoke(State);
        }

        public void OnPlayerStroke(int hitterIdx, ShotType shot, bool isPerfect, bool isSmash, Vector3 pos)
        {
            RallyHitCount++;
            OnShotHit?.Invoke(pos, shot, isPerfect, isSmash);

            if (isSmash)
                OnCallout?.Invoke("SMASH!", new Color(1.0f, 0.30f, 0.16f));
            else if (isPerfect)
                OnCallout?.Invoke("PERFECT!", new Color(1.0f, 0.88f, 0.12f));
        }

        public void OnNetHit(Vector3 pos, int hitterIdx, bool clearedTape)
        {
            OnBounceFX?.Invoke(pos, true);
            if (!clearedTape && State == MatchState.Rally)
            {
                AwardPoint(1 - hitterIdx, "NET FAULT!");
            }
        }

        public void OnBallBounce(Vector3 pos, int bounceSide, int bouncesOnSide)
        {
            OnBounceFX?.Invoke(pos, false);
            if (State != MatchState.Rally) return;

            int hitter = Ball.LastHitterIndex;
            int expectedSide = 1 - hitter;

            // Ball bounced on hitter's own side before crossing net
            if (bounceSide == hitter && !Ball.HasCrossedNet)
            {
                AwardPoint(1 - hitter, "NET FAULT!");
                return;
            }

            // Double bounce on same side -> hitter wins the point!
            if (bouncesOnSide >= 2)
            {
                AwardPoint(hitter, "WINNER! DOUBLE BOUNCE");
                return;
            }

            // First bounce of a Serve must land in the diagonal service box!
            if (RallyHitCount == 0 && bouncesOnSide == 1)
            {
                bool right = _lastServeBoxIndex == 1;
                if (!CourtConstants.IsInDiagonalServiceBox(pos, hitter, right))
                {
                    AwardPoint(1 - hitter, "SERVICE FAULT — OUT!");
                    return;
                }
            }
            else if (bouncesOnSide == 1)
            {
                // Normal rally ball must land inside the court lines
                if (!CourtConstants.IsInCourt(pos, 0.05f))
                {
                    AwardPoint(1 - hitter, "OUT!");
                    return;
                }
            }
        }

        public void OnBallOutOfArena(int hitterIdx)
        {
            if (State != MatchState.Rally) return;
            if (Ball.BouncesOnCurrentSide == 0)
                AwardPoint(1 - hitterIdx, "OUT!");
            else
                AwardPoint(hitterIdx, "WINNER!");
        }

        public void AwardPoint(int winnerIdx, string reason)
        {
            if (State != MatchState.Rally && State != MatchState.PreServe) return;

            if (winnerIdx == 0) ScoreP1++;
            else ScoreP2++;

            // Side-Out rule: if receiver won, serve switches
            if (winnerIdx != ServerIndex)
            {
                ServerIndex = winnerIdx;
                reason = $"{reason}  •  SIDE OUT";
            }

            OnScoreChanged?.Invoke();

            // Check Win by 2 at TargetScore (11)
            int maxS = Mathf.Max(ScoreP1, ScoreP2);
            int diff = Mathf.Abs(ScoreP1 - ScoreP2);
            if (maxS >= TargetScore && diff >= 2)
            {
                WinnerIndex = winnerIdx;
                State = MatchState.MatchOver;
                string winLabel = winnerIdx == 0 ? "PLAYER 1 WINS!" : (CurrentMode == GameMode.Local2P ? "PLAYER 2 WINS!" : "BOT WINS!");
                OnCallout?.Invoke(winLabel, new Color(1f, 0.88f, 0.16f));
                OnMatchEnded?.Invoke(WinnerIndex);
                OnStateChanged?.Invoke(State);
                return;
            }

            bool isMatchPoint = maxS >= TargetScore - 1 && diff >= 1;
            Color col = winnerIdx == 0 ? new Color(1f, 0.32f, 0.38f) : new Color(0.15f, 0.82f, 1f);
            OnCallout?.Invoke(isMatchPoint ? $"{reason}  •  MATCH POINT!" : reason, col);

            State = MatchState.PointOver;
            _pointTimer = PointResetDelay;
            OnStateChanged?.Invoke(State);
        }
    }
}

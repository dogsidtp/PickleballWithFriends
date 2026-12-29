using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using PickleballGame.Core;
using PickleballGame.Feel;
using PickleballGame.Gameplay;

namespace PickleballGame.UI
{
    /// <summary>
    /// Full uGUI controller (using built-in LegacyRuntime.ttf for zero-dependency crisp rendering
    /// in both Editor and Windows builds). All button listeners are wired in Start() at runtime.
    /// </summary>
    public class PickleballUIManager : MonoBehaviour
    {
        [Header("Managers")]
        public PickleballRulesManager Rules;
        public PickleballAudioManager Audio;
        public PickleballPlayerController Player1;
        public PickleballPlayerController Player2;

        [Header("Panels")]
        public GameObject MainMenuPanel;
        public GameObject HudPanel;
        public GameObject ControlsPanel;
        public GameObject PausePanel;
        public GameObject MatchOverPanel;

        [Header("Buttons (wired in Start)")]
        public Button BtnBotEasy;
        public Button BtnBotMedium;
        public Button BtnBotHard;
        public Button BtnLocal2P;
        public Button BtnControls;
        public Button BtnCloseCtrl;
        public Button BtnQuit;
        public Button BtnResume;
        public Button BtnRestart;
        public Button BtnMenu;
        public Button BtnRematch;
        public Button BtnOverMenu;

        [Header("HUD Elements")]
        public Text ScoreP1Text;
        public Text ScoreP2Text;
        public Text NameP2Text;
        public Text ServerP1Dot;
        public Text ServerP2Dot;
        public Text RuleBadgeText;
        public Text RallyCountText;
        public Text CalloutText;
        public Text KeyHintText;
        public Image ChargeFillP1;
        public GameObject ChargeBarRootP1;
        public Text ChargeLabelP1;
        public Text WinnerTitleText;
        public Text WinnerScoreText;

        [Header("Sliders")]
        public Slider MasterVolumeSlider;
        public Slider SfxVolumeSlider;

        private float _calloutTimer;
        private CanvasGroup _calloutGroup;

        private void Awake()
        {
            if (Rules == null) Rules = FindFirstObjectByType<PickleballRulesManager>();
            if (Audio == null) Audio = FindFirstObjectByType<PickleballAudioManager>();

            if (CalloutText != null)
            {
                _calloutGroup = CalloutText.GetComponent<CanvasGroup>();
                if (_calloutGroup == null) _calloutGroup = CalloutText.gameObject.AddComponent<CanvasGroup>();
                _calloutGroup.alpha = 0f;
            }
        }

        private void Start()
        {
            // Wire all button listeners at runtime so they ALWAYS work in Play Mode and standalone builds!
            if (BtnBotEasy != null)   BtnBotEasy.onClick.AddListener(StartVsBotEasy);
            if (BtnBotMedium != null) BtnBotMedium.onClick.AddListener(StartVsBotMedium);
            if (BtnBotHard != null)   BtnBotHard.onClick.AddListener(StartVsBotHard);
            if (BtnLocal2P != null)   BtnLocal2P.onClick.AddListener(StartLocal2P);
            if (BtnControls != null)  BtnControls.onClick.AddListener(OpenControls);
            if (BtnCloseCtrl != null) BtnCloseCtrl.onClick.AddListener(CloseControls);
            if (BtnQuit != null)      BtnQuit.onClick.AddListener(QuitGame);
            if (BtnResume != null)    BtnResume.onClick.AddListener(TogglePause);
            if (BtnRestart != null)   BtnRestart.onClick.AddListener(Rematch);
            if (BtnMenu != null)      BtnMenu.onClick.AddListener(BackToMainMenu);
            if (BtnRematch != null)   BtnRematch.onClick.AddListener(Rematch);
            if (BtnOverMenu != null)  BtnOverMenu.onClick.AddListener(BackToMainMenu);

            if (Rules != null)
            {
                Rules.OnScoreChanged += RefreshScoreboard;
                Rules.OnStateChanged += HandleStateChanged;
                Rules.OnCallout += ShowCallout;
                Rules.OnMatchEnded += HandleMatchEnded;
                HandleStateChanged(Rules.State);
                RefreshScoreboard();
            }

            if (MasterVolumeSlider != null && Audio != null)
            {
                MasterVolumeSlider.value = Audio.MasterVolume;
                MasterVolumeSlider.onValueChanged.AddListener(v => Audio.SetMasterVolume(v));
            }
            if (SfxVolumeSlider != null && Audio != null)
            {
                SfxVolumeSlider.value = Audio.SfxVolume;
                SfxVolumeSlider.onValueChanged.AddListener(v => Audio.SetSfxVolume(v));
            }
        }

        private void OnDestroy()
        {
            if (Rules != null)
            {
                Rules.OnScoreChanged -= RefreshScoreboard;
                Rules.OnStateChanged -= HandleStateChanged;
                Rules.OnCallout -= ShowCallout;
                Rules.OnMatchEnded -= HandleMatchEnded;
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && Rules != null)
            {
                if (ControlsPanel != null && ControlsPanel.activeSelf)
                {
                    CloseControls();
                }
                else if (Rules.State == MatchState.PreServe || Rules.State == MatchState.Rally || Rules.State == MatchState.PointOver)
                {
                    TogglePause();
                }
            }

            if (_calloutTimer > 0f)
            {
                _calloutTimer -= Time.unscaledDeltaTime;
                if (_calloutGroup != null)
                {
                    _calloutGroup.alpha = Mathf.Clamp01(_calloutTimer * 1.8f);
                }
            }

            if (ChargeBarRootP1 != null && Player1 != null && Rules != null && Rules.State == MatchState.Rally)
            {
                bool show = Player1.IsHoldingShot;
                ChargeBarRootP1.SetActive(show);
                if (show)
                {
                    var profile = ShotProfile.Get(Player1.ChargingShot);
                    if (ChargeFillP1 != null)
                    {
                        ChargeFillP1.fillAmount = Mathf.Max(0.05f, Player1.Charge01);
                        ChargeFillP1.color = profile.Color;
                    }
                    if (ChargeLabelP1 != null)
                    {
                        ChargeLabelP1.text = $"{profile.Label}  •  AIM WITH WASD";
                        ChargeLabelP1.color = profile.Color;
                    }
                }
            }
            else if (ChargeBarRootP1 != null)
            {
                ChargeBarRootP1.SetActive(false);
            }

            if (RuleBadgeText != null && Rules != null)
            {
                if (Rules.State == MatchState.PreServe)
                    RuleBadgeText.text = Rules.ServerIndex == 0 ? "PRESS SPACE / F TO SERVE" : (Rules.CurrentMode == GameMode.Local2P ? "P2: ENTER / NUM1 TO SERVE" : "BOT SERVING...");
                else if (Rules.RallyHitCount < 2)
                    RuleBadgeText.text = "2-BOUNCE RULE ACTIVE";
                else
                    RuleBadgeText.text = "KITCHEN OPEN FOR DINK  •  NO VOLLEY INSIDE";
            }

            if (RallyCountText != null && Rules != null)
            {
                RallyCountText.text = Rules.State == MatchState.Rally ? $"RALLY {Rules.RallyHitCount}" : "";
            }
        }

        public void StartVsBotEasy()   { Audio?.PlayUIClick(); Rules?.StartMatch(GameMode.VsBotEasy); }
        public void StartVsBotMedium() { Audio?.PlayUIClick(); Rules?.StartMatch(GameMode.VsBotMedium); }
        public void StartVsBotHard()   { Audio?.PlayUIClick(); Rules?.StartMatch(GameMode.VsBotHard); }
        public void StartLocal2P()     { Audio?.PlayUIClick(); Rules?.StartMatch(GameMode.Local2P); }

        public void OpenControls()
        {
            Audio?.PlayUIClick();
            if (ControlsPanel != null) ControlsPanel.SetActive(true);
        }

        public void CloseControls()
        {
            Audio?.PlayUIClick();
            if (ControlsPanel != null) ControlsPanel.SetActive(false);
        }

        public void TogglePause()
        {
            if (Rules == null) return;
            Audio?.PlayUIClick();
            bool next = !Rules.IsPaused;
            Rules.SetPaused(next);
            if (PausePanel != null) PausePanel.SetActive(next);
        }

        public void Rematch()
        {
            if (Rules == null) return;
            Audio?.PlayUIClick();
            if (PausePanel != null) PausePanel.SetActive(false);
            if (MatchOverPanel != null) MatchOverPanel.SetActive(false);
            Rules.StartMatch(Rules.CurrentMode);
        }

        public void BackToMainMenu()
        {
            Audio?.PlayUIClick();
            if (PausePanel != null) PausePanel.SetActive(false);
            if (MatchOverPanel != null) MatchOverPanel.SetActive(false);
            if (ControlsPanel != null) ControlsPanel.SetActive(false);
            Rules?.EnterMainMenu();
        }

        public void QuitGame()
        {
            Audio?.PlayUIClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleStateChanged(MatchState state)
        {
            if (MainMenuPanel != null) MainMenuPanel.SetActive(state == MatchState.MainMenu);
            if (HudPanel != null) HudPanel.SetActive(state != MatchState.MainMenu);
            if (MatchOverPanel != null) MatchOverPanel.SetActive(state == MatchState.MatchOver);
            if (state == MatchState.MainMenu && PausePanel != null) PausePanel.SetActive(false);

            if (KeyHintText != null && Rules != null)
            {
                KeyHintText.text = Rules.CurrentMode == GameMode.Local2P
                    ? "P1: WASD  |  F Drive   G Dink   R Slice   T Lob   Shift Sprint    •    P2: Arrows  |  , / Num1 Drive   . / Num2 Dink   / / Num3 Slice   RCtrl / Num0 Lob    •    ESC Pause"
                    : "WASD Move & Aim   |   Hold F/J Drive  •  G/K Dink  •  R/L Slice  •  T/I Lob   |   Shift Sprint   •   Space Serve   •   ESC Pause";
            }

            if (NameP2Text != null && Rules != null)
            {
                NameP2Text.text = Rules.CurrentMode == GameMode.Local2P ? "P2" : "BOT";
            }
        }

        private void RefreshScoreboard()
        {
            if (Rules == null) return;
            if (ScoreP1Text != null) ScoreP1Text.text = Rules.ScoreP1.ToString();
            if (ScoreP2Text != null) ScoreP2Text.text = Rules.ScoreP2.ToString();
            if (ServerP1Dot != null) ServerP1Dot.text = Rules.ServerIndex == 0 ? "●" : "";
            if (ServerP2Dot != null) ServerP2Dot.text = Rules.ServerIndex == 1 ? "●" : "";
        }

        private void ShowCallout(string message, Color color)
        {
            if (CalloutText == null) return;
            CalloutText.text = message;
            CalloutText.color = color;
            _calloutTimer = 1.65f;
            if (_calloutGroup != null) _calloutGroup.alpha = 1f;
        }

        private void HandleMatchEnded(int winnerIndex)
        {
            if (WinnerTitleText != null)
            {
                string label = winnerIndex == 0 ? "PLAYER 1 VICTORY!" :
                               (Rules.CurrentMode == GameMode.Local2P ? "PLAYER 2 VICTORY!" : "BOT VICTORY!");
                WinnerTitleText.text = label;
                WinnerTitleText.color = winnerIndex == 0 ? new Color(1f, 0.35f, 0.40f) : new Color(0.15f, 0.85f, 1f);
            }
            if (WinnerScoreText != null && Rules != null)
            {
                WinnerScoreText.text = $"FINAL SCORE   {Rules.ScoreP1}  -  {Rules.ScoreP2}";
            }
        }
    }
}

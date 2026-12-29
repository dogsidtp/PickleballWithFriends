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
            var guide=ControlsPanel ? ControlsPanel.transform.Find("CtrlBody")?.GetComponent<Text>() : null;
            if(guide)
            {
                guide.fontSize=18;
                guide.text="<b>PLAYER 1</b>    WASD move / aim    Shift sprint    Space serve\n"+
                    "F drive    G dink    R slice    T lob    V replay after a point\n\n"+
                    "<b>Q</b> topspin drive    <b>E</b> third shot drop / reset    <b>X</b> speed-up near net\n"+
                    "<b>Z</b> block a volley    <b>C</b> Erne / ATP    •    Hold to prepare a shot.\n"+
                    "For C, move outside the sideline. Plant both feet for an Erne\n"+
                    "or wait for a wide bounce to hit around the post.\n\n"+
                    "<b>PLAYER 2</b>    Right view    Arrows move / aim    Right Shift sprint    Enter serve\n"+
                    "Num 1 / 2 / 3 / 0    Drive / dink / slice / lob\n"+
                    "Num 4 / 5 / 6 / 7 / 8    Topspin / drop or reset / speed-up / block / wide";
            }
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

            UpdateCharge(Player1,ChargeBarRootP1,ChargeFillP1,ChargeLabelP1,"WASD");
            if(splitHud) UpdateCharge(Player2,chargeP2,fillP2,labelP2,"ARROWS");

            if (RuleBadgeText != null && Rules != null)
            {
                if (Rules.Replay && Rules.Replay.Available)
                    RuleBadgeText.text = Rules.Replay.Playing ? "REPLAY   0.5x     [V] SKIP" : "[V]   WATCH REPLAY";
                else if (Rules.State == MatchState.PreServe)
                    RuleBadgeText.text = Rules.ServerIndex == 0 ? "PRESS SPACE / F TO SERVE" : (Rules.CurrentMode == GameMode.Local2P ? "P2: ENTER / NUM1 TO SERVE" : "BOT SERVING...");
                else if (Rules.State==MatchState.Rally && Rules.Ball.Special!=Technique.None)
                    RuleBadgeText.text=Rules.Ball.Special.Label()+"   •   "+(Rules.Ball.LastHitterIndex==0?"P1":"P2");
                else if (Rules.RallyHitCount < 2)
                    RuleBadgeText.text = "2-BOUNCE RULE ACTIVE";
                else
                    RuleBadgeText.text = "KITCHEN OPEN FOR DINK  •  NO VOLLEY INSIDE";
            }

            if (RallyCountText != null && Rules != null)
            {
                RallyCountText.text = Rules.State == MatchState.Rally
                    ? (Rules.Replay ? $"{Rules.Replay.Speed} km/h   •   RALLY {Rules.RallyHitCount}" : $"RALLY {Rules.RallyHitCount}") : "";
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

        bool splitHud;
        GameObject chargeP2,splitDecor;
        Image fillP2;
        Text labelP2;
        Vector2 normalCallout;
        int normalSize;

        void UpdateCharge(PickleballPlayerController player,GameObject panel,Image fill,Text label,string keys)
        {
            if(!panel) return;
            bool show=player && Rules && Rules.State==MatchState.Rally && player.IsHoldingShot;
            panel.SetActive(show);
            if(!show) return;
            var profile=ShotProfile.Get(player.ChargingShot);
            var special=player.Preparing;
            fill.fillAmount=Mathf.Max(.05f,player.Charge01);
            fill.color=profile.Color;
            label.text=special.Wide() ? "ERNE / ATP   •   MOVE OUTSIDE WITH "+keys :
                $"{(special==Technique.None ? profile.Label : special.Label())}  •  AIM WITH {keys}";
            label.color=profile.Color;
        }

        void SetSplitHud(bool split)
        {
            if(split==splitHud) return;
            splitHud=split;
            if(!splitDecor)
            {
                normalCallout=CalloutText.rectTransform.anchoredPosition;
                normalSize=CalloutText.fontSize;
                chargeP2=Instantiate(ChargeBarRootP1,HudPanel.transform,false);
                chargeP2.name="ChargeBarRootP2";
                fillP2=chargeP2.transform.Find("ChargeFill").GetComponent<Image>();
                labelP2=chargeP2.transform.Find("ChargeLabel").GetComponent<Text>();
                var right=chargeP2.GetComponent<RectTransform>();
                right.anchorMin=right.anchorMax=new Vector2(.75f,0);
                splitDecor=new GameObject("Split layout",typeof(RectTransform),typeof(Image));
                var line=splitDecor.GetComponent<RectTransform>();
                line.SetParent(HudPanel.transform,false);
                line.SetAsFirstSibling();
                line.anchorMin=new Vector2(.5f,0);
                line.anchorMax=new Vector2(.5f,1);
                line.sizeDelta=new Vector2(5,0);
                var divider=splitDecor.GetComponent<Image>();
                divider.color=new Color(.025f,.065f,.12f,.95f);
                divider.raycastTarget=false;
                for(int i=0;i<2;i++)
                {
                    var strip=Instantiate(KeyHintText.transform.parent.gameObject,HudPanel.transform,false);
                    var rect=strip.GetComponent<RectTransform>();
                    rect.anchorMin=new Vector2(i*.5f,0);
                    rect.anchorMax=new Vector2(i*.5f+.5f,0);
                    rect.sizeDelta=new Vector2(-12,38);
                    var hint=strip.GetComponentInChildren<Text>();
                    hint.rectTransform.anchorMin=new Vector2(0,.5f);
                    hint.rectTransform.anchorMax=new Vector2(1,.5f);
                    hint.rectTransform.sizeDelta=new Vector2(-12,32);
                    hint.resizeTextForBestFit=true;
                    hint.resizeTextMinSize=10;
                    hint.resizeTextMaxSize=17;
                    hint.text=i==0 ? "P1    WASD    •    F G R T    |    Q E X Z C    |    SPACE  Serve" :
                        "P2    ARROWS    •    NUM 1 2 3 0    |    NUM 4 5 6 7 8    |    ENTER  Serve";
                    hint.color=i==0 ? new Color(1,.61f,.61f) : new Color(.45f,.93f,1);
                    strips[i]=strip;
                }
            }
            splitDecor.SetActive(split);
            foreach(var strip in strips) strip.SetActive(split);
            KeyHintText.transform.parent.gameObject.SetActive(!split);
            chargeP2.SetActive(false);
            var left=ChargeBarRootP1.GetComponent<RectTransform>();
            left.anchorMin=left.anchorMax=new Vector2(split?.25f:.5f,0);
            CalloutText.fontSize=split ? 29 : normalSize;
            CalloutText.rectTransform.anchoredPosition=split ? new Vector2(0,106) : normalCallout;
        }
        readonly GameObject[] strips=new GameObject[2];

        private void HandleStateChanged(MatchState state)
        {
            SetSplitHud(state!=MatchState.MainMenu && Rules.CurrentMode==GameMode.Local2P);
            if (MainMenuPanel != null) MainMenuPanel.SetActive(state == MatchState.MainMenu);
            if (HudPanel != null) HudPanel.SetActive(state != MatchState.MainMenu);
            if (MatchOverPanel != null) MatchOverPanel.SetActive(state == MatchState.MatchOver);
            if (state == MatchState.MainMenu && PausePanel != null) PausePanel.SetActive(false);

            if (KeyHintText != null && Rules != null)
            {
                KeyHintText.text = Rules.CurrentMode == GameMode.Local2P
                    ? "P1   WASD   F G R T   |   P2   Arrows   Num 1 2 3 0   |   Topspin / Drop / Speed-up / Block / Wide     P1   Q E X Z C     P2   Num 4 5 6 7 8   |   Esc Pause"
                    : "WASD Move / Aim   •   F Drive   G Dink   R Slice   T Lob   |   Q Topspin   E Drop / Reset   X Speed-up   Z Block   C Erne / ATP   |   Shift Sprint   Space Serve   Esc Pause";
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

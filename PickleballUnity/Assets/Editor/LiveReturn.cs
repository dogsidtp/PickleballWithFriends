using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PickleballGame.Core;
using PickleballGame.Gameplay;
using PickleballGame.Feel;

// Run from -batchmode -executeMethod LiveReturn.Run without -quit.
[InitializeOnLoad]
public static class LiveReturn
{
    const string Flag="Matchpoint.LiveReturn";
    static double deadline;
    static int start, contact=-1;
    static bool perfect, reviewing;
    static int points;
    static Vector3 lastBall;
    static bool moved;
    static float minimum=1;
    static Keyboard device;
    static PickleballRulesManager rules;
    static LiveReturn()
    {
        if(SessionState.GetBool(Flag,false)) EditorApplication.update+=Tick;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        SessionState.SetBool(Flag,true);
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }

    static void End(int status)
    {
        SessionState.EraseBool(Flag);
        EditorApplication.update-=Tick;
        InputSystem.onAfterUpdate-=HoldDrive;
        if(device!=null) InputSystem.RemoveDevice(device);
        EditorApplication.Exit(status);
    }

    static void HoldDrive()
    {
        if(device==null || contact>=0) return;
        device.MakeCurrent();
        InputState.Change(device,new KeyboardState(Key.F));
    }

    static void Tick()
    {
        if(deadline==0) deadline=EditorApplication.timeSinceStartup+60;
        if(EditorApplication.timeSinceStartup>deadline) { End(5);return; }
        if(!EditorApplication.isPlaying || Time.frameCount<8) return;
        if(!rules)
        {
            rules=Object.FindFirstObjectByType<PickleballRulesManager>();
            if(!rules || !Object.FindFirstObjectByType<PickleballVFXManager>()) {End(2);return;}
            start=Time.frameCount;
            Random.InitState(72);
            rules.StartMatch(GameMode.VsBotMedium);
            rules.AwardPoint(1,"setup");
            rules.PrepareServePoint();
            device=InputSystem.AddDevice<Keyboard>();
            InputSystem.onAfterUpdate+=HoldDrive;
            rules.OnBounceFX+=(pos,net)=>Debug.Log($"LIVE bounce={pos} charge={rules.Player1.Charge01} key={Keyboard.current?.fKey.isPressed} player={rules.Player1.transform.position}");
            rules.OnCallout+=(text,color)=>Debug.Log("LIVE call "+text);
            rules.OnShotHit+=(pos,shot,clean,smash)=>{
                if(rules.RallyHitCount!=1)return;
                contact=Time.frameCount;
                perfect=clean && shot==ShotType.Drive;
                minimum=Time.timeScale;
                Debug.Log($"LIVE RETURN clean={perfect} scale={minimum} frame={contact}");
            };
        }
        if(contact>=0)
        {
            if(reviewing)
            {
                if(points!=rules.ScoreP1+rules.ScoreP2) {End(7);return;}
                if(rules.Replay.Playing)
                {
                    if(Vector3.Distance(lastBall,rules.Ball.transform.position)>.25f) moved=true;
                    return;
                }
                if(rules.State!=MatchState.PreServe) return;
                Debug.Log($"LIVE REVIEW motion={moved} state={rules.State} points={points}");
                End(moved ? 0 : 9);
                return;
            }
            minimum=Mathf.Min(minimum,Time.timeScale);
            if(Time.frameCount-contact>=4)
            {
                Debug.Log($"LIVE RESULT perfect={perfect} minTimeScale={minimum}");
                if(!perfect || minimum!=1 || !rules.Replay) { End(3);return; }
                if(rules.State==MatchState.Rally) rules.AwardPoint(0,"review setup");
                if(!rules.Replay.Available) { End(6);return; }
                points=rules.ScoreP1+rules.ScoreP2;
                lastBall=rules.Ball.transform.position;
                reviewing=true;
                rules.Replay.Toggle();
            }
        }
        else
        {
            HoldDrive();
            if(Time.frameCount-start>15000 || rules.State==MatchState.PointOver)
            {
                Debug.LogError($"No return: {rules.State} {rules.Player1.ChargingShot}");
                End(4);
            }
        }
    }
}

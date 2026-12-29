using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PickleballGame.Core;
using PickleballGame.Gameplay;

public static class ReturnTimingProbe
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        var p=r.Player1;
        p.BindMotion();
        var kb=InputSystem.AddDevice<Keyboard>();
        var bat=p.GetHandAnchor().GetChild(0);
        try
        {
            foreach(int mode in new[]{0,1,2})
            foreach(float depth in new[]{5.45f,6.18f})
            foreach(int release in new[]{-3,-1,0,999})
            {
                Random.InitState(77);
                r.StartMatch(GameMode.VsBotMedium);
                r.AwardPoint(1,"setup");
                r.PrepareServePoint();
                var b=r.Ball;
                var start=r.Player2.transform.TransformPoint(.34f,.81f,.46f);
                b.LaunchToTarget(start,new Vector3(-1.6f,0,-depth),mode==2?ShotType.Drive:ShotType.Serve,1,.65f,0);
                r.OnServeHit(1);
                // In mode 1 keep the exact flight and change only the rally phase.
                if(mode>0)
                {
                    r.OnPlayerStroke(0,ShotType.Drive,false,false,start);
                    r.OnPlayerStroke(1,ShotType.Drive,false,false,start);
                }
                const float dt=1f/60;
                int bounce=Mathf.CeilToInt(b.TimeToLanding*60-.0001f);
                for(int i=1;i<=180 && r.State==MatchState.Rally;i++)
                {
                    bool down=i>bounce-30 && i<bounce+release;
                    InputSystem.QueueStateEvent(kb,down?new KeyboardState(Key.F):new KeyboardState());
                    InputSystem.Update();
                    b.Step(dt);
                    Vector3 before=b.transform.position, foot=p.transform.position, face=bat.TransformPoint(0,.215f,0);
                    p.Step(dt);
                    p.PoseAt(dt);
                    if(b.LastHitterIndex==0)
                    {
                        Debug.Log($"PROBE gap={Vector3.Distance(before,bat.TransformPoint(0,.215f,0)):F3} mode={mode} depth={depth} release={release} hitFrame={i-bounce} height={before.y:F3} jump={b.transform.position.y-before.y:F3} footStep={(foot-p.transform.position).magnitude:F3} paddleStep={(face-bat.TransformPoint(0,.215f,0)).magnitude:F3}");
                        break;
                    }
                }
            }
        }
        finally{InputSystem.RemoveDevice(kb);}
        ReturnCheck.Run();
    }
}

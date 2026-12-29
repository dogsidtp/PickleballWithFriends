using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PickleballGame.Core;
using PickleballGame.Gameplay;

public static class ReturnCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        var p=r.Player1;
        p.BindMotion();
        var keyboard=InputSystem.AddDevice<Keyboard>();
        int perfect=0,attempts=0, faults=0, matches=0;
        r.OnShotHit+=(pos,kind,clean,smash)=>{if(clean && kind==ShotType.Drive) perfect++;};
        r.OnCallout+=(msg,color)=>{if(msg.Contains("DOUBLE BOUNCE RULE")) faults++;};
        try
        {
            foreach(int fps in new[]{30,60,120})
            foreach(int releaseFrame in new[]{-1,0,1,999})
            {
                int hits=0, count=0, prior=perfect, priorFault=faults;
                float dt=1f/fps;
                foreach(float x in new[]{-1.60f,-2.45f})
                foreach(float depth in new[]{5.45f,6.18f})
                foreach(Key key in new[]{Key.F,Key.G,Key.R,Key.T})
                {
                    r.StartMatch(GameMode.VsBotHard);
                    r.AwardPoint(1,"setup");
                    r.PrepareServePoint();
                    Vector3 start=r.Player2.transform.TransformPoint(.34f,.81f,.46f);
                    r.Ball.LaunchToTarget(start,new Vector3(x,0,-depth),ShotType.Serve,1,.65f,0);
                    r.OnServeHit(1);
                    float duration=r.Ball.TimeToLanding;
                    int bounce=Mathf.CeilToInt(duration*fps-.0001f);
                    bool bounced=false;
                    for(int i=1;i<=fps*3 && r.State==MatchState.Rally && r.RallyHitCount==0;i++)
                    {
                        bool down=i>bounce-fps/2 && i<bounce+releaseFrame;
                        InputSystem.QueueStateEvent(keyboard,down?new KeyboardState(key):new KeyboardState());
                        InputSystem.Update();
                        r.Ball.Step(dt);
                        bounced |= r.Ball.BouncesOnCurrentSide==1;
                        p.Step(dt);
                        if(r.RallyHitCount>0 && !bounced) throw new System.Exception("Illegal volley");
                        p.PoseAt(dt);
                    }
                    if(r.RallyHitCount==1 && r.Ball.LastHitterIndex==0 && r.State==MatchState.Rally)hits++;
                    count++;
                }
                Debug.Log($"RECEIVE fps={fps} release={releaseFrame} hit={hits}/{count} perfectDrive={perfect-prior} faults={faults-priorFault}");
                attempts+=count;matches+=hits;
            }
        }
        finally { InputSystem.RemoveDevice(keyboard); }
        Debug.Log($"RETURN TOTAL {matches}/{attempts}, perfect drives={perfect}, early faults={faults}");
        if(matches!=attempts || faults!=0 || perfect==0) throw new System.Exception("Return regression");
    }
}

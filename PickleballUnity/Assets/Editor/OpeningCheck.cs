using UnityEditor.SceneManagement;
using UnityEngine;
using PickleballGame.Core;
using PickleballGame.Gameplay;
public static class OpeningCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        var bot=r.Player2;
        bot.BindMotion();
        Random.InitState(123);
        foreach(var mode in new[]{GameMode.VsBotHard,GameMode.VsBotMedium,GameMode.VsBotEasy})
        foreach(var kind in new[]{ShotType.Serve,ShotType.Drive,ShotType.Dink,ShotType.Slice,ShotType.Lob})
        {
            int total=0,hit=0,serveFault=0,late=0;
            foreach(float fps in new[]{30,60,120})
            foreach(float x in new[]{-2.84f,-1.6f,-.26f,.26f,1.6f,2.84f})
            foreach(float z in new[]{.8f,1.45f,2.6f,4.55f,6.45f})
            foreach(float power in new[]{.4f,1f})
            {
                bool serve=kind==ShotType.Serve;
                if(serve && (x>0 || z<2.5f))continue;
                float dt=1/fps;
                r.StartMatch(mode);
                Vector3 pos=new Vector3(1.79f,.81f,-6.5956f);
                if(serve) r.OnServeHit(0);
                else
                {
                    r.AwardPoint(1,"setup");r.PrepareServePoint();
                    for(int f=0;f<fps*3 && r.Ball.BouncesOnCurrentSide==0 && r.State!=MatchState.PointOver;f++)
                    {r.Ball.Step(dt);bot.Step(dt);}
                    if(r.State!=MatchState.Rally){serveFault++;continue;}
                    for(int f=0;f<fps*.075f;f++){r.Ball.Step(dt);bot.Step(dt);}
                    pos=r.Ball.transform.position;
                    pos.y=Mathf.Max(.35f,pos.y);
                    r.OnPlayerStroke(0,kind,false,false,pos);
                }
                r.Ball.LaunchToTarget(pos,new Vector3(x,0,z),kind,0,power,0);
                total++;
                float min=100;
                for(int f=0;f<fps*4 && r.State==MatchState.Rally && r.Ball.LastHitterIndex==0;f++)
                {
                    r.Ball.Step(dt);
                    if(r.Ball.BouncesOnCurrentSide==1)
                    {
                        Vector3 d=r.Ball.transform.position-bot.transform.position;
                        d.y=0; min=Mathf.Min(min,d.magnitude);
                    }
                    bot.Step(dt);
                }
                if(r.Ball.LastHitterIndex==1)hit++;
                else
                {
                    if(min<bot.StrikeReachRadius*r.BotP2.ReachScale)late++;
                    if(total-hit<=3)Debug.Log($"MISS {mode} {kind} x={x} z={z} power={power} fps={fps} min={min:F2} bot={bot.transform.position}");
                }
            }
            Debug.Log($"OPEN {mode} {kind} hit={hit}/{total} late={late} faults={serveFault}");
        }
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PickleballGame.Gameplay;
using PickleballGame.Core;
using PickleballGame.InputSystemLayer;
using UnityEditor.Build.Reporting;

public static class CourtChecks
{
    public static void Simulate()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        var bot=r.Player1.gameObject.AddComponent<BotAIInput>();
        bot.Wire(r.Player1,r.Player2,r.Ball,r);
        bot.Difficulty=GameMode.VsBotMedium;
        r.TargetScore=1000;
        r.Player1.BindMotion();
        r.Player2.BindMotion();
        int faults=0;
        r.OnCallout+=(s,c)=>{ if(s.Contains("FAULT") || s.Contains("DOUBLE BOUNCE RULE")) faults++; };
        foreach(int fps in new[]{30,60,120})
        foreach(var mode in new[]{GameMode.VsBotEasy,GameMode.VsBotMedium,GameMode.VsBotHard})
        {
            Random.InitState(91);
            r.StartMatch(mode);
            r.Player1.InputSource=bot;
            int count=0, hits=0, max=0, returns=0, received=0;
            faults=0;
            while(count<60)
            {
                r.PrepareServePoint();
                bool receiving=r.ServerIndex==0;
                int frame=0;
                float dt=1f/fps;
                while(r.State!=MatchState.PointOver && frame++<fps*60)
                {
                    r.Ball.Step(dt);
                    r.Player1.Step(dt);
                    r.Player2.Step(dt);
                    if(count < 4)
                    {
                        r.Player1.PoseAt(dt);
                        r.Player2.PoseAt(dt);
                    }
                }
                if(r.State!=MatchState.PointOver) throw new System.Exception("Timeout "+r.State+" hits="+r.RallyHitCount);
                if(receiving){ received++; if(r.RallyHitCount>0) returns++; }
                hits+=r.RallyHitCount;
                max=Mathf.Max(max,r.RallyHitCount);
                count++;
            }
            Debug.Log($"SIM {fps} {mode} P2 won {r.ScoreP2}/{count} returns {returns}/{received} hits {hits} max {max} faults {faults}");
        }
    }

    public static void Serves()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        r.Player1.BindMotion();
        r.Player2.BindMotion();
        Random.InitState(47);
        foreach(int fps in new[]{30,60,120})
        {
            float dt=1f/fps;
            int returned=0;
            foreach(float x in new[]{-0.28f,-1.45f,-2.81f})
            foreach(float z in new[]{2.55f,3.7f,5.4f,6.48f})
            for(int i=0;i<5;i++)
            {
                r.StartMatch(GameMode.VsBotHard);
                r.Player1.PoseAt(dt);
                r.Player2.PoseAt(dt);
                var start=r.Player1.transform.position+new Vector3(0.25f,0.83f,0.4f);
                r.Ball.LaunchToTarget(start,new Vector3(x,0,z),ShotType.Serve,0,i/4f,0);
                r.OnServeHit(0);
                for(int frame=0;frame<fps*3 && r.State==MatchState.Rally && r.RallyHitCount==0;frame++)
                {
                    r.Ball.Step(dt);
                    r.Player2.Step(dt);
                    r.Player2.PoseAt(dt);
                }
                if(r.RallyHitCount==1) returned++;
            }
            Debug.Log($"SERVES {fps} Hard returned {returned}/60");
        }
    }

    public static void Verify()
    {
        Simulate();
        Serves();
    }

    public static void Preview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        r.Player2.BindMotion();
        r.StartMatch(GameMode.VsBotHard);
        var cam=Camera.main;
        var rt=new RenderTexture(360,440,24);
        cam.targetTexture=rt;
        cam.fieldOfView=36;
        var tex=new Texture2D(1080,440,TextureFormat.RGB24,false);
        r.Ball.LaunchToTarget(new Vector3(1,0.83f,-6.7f),new Vector3(-2.8f,0,3.2f),ShotType.Serve,0,0.7f,0);
        r.OnServeHit(0);
        var skin=r.Player2.GetComponentInChildren<SkinnedMeshRenderer>();
        Debug.Log($"SKIN {skin} bones={skin?.bones.Length}");
        var baked=new Mesh();
        if(skin)
        {
            skin.enabled=false;
            var proxy=new GameObject("Preview");
            proxy.transform.SetParent(skin.transform,false);
            proxy.AddComponent<MeshFilter>().sharedMesh=baked;
            proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
        }
        int col=0;
        for(int frame=0;frame<100;frame++)
        {
            r.Ball.Step(1f/60);
            r.Player2.Step(1f/60);
            r.Player2.PoseAt(1f/60);
            if(frame!=0 && frame!=32 && r.RallyHitCount==0) continue;
            Vector3 center=r.Player2.transform.position+Vector3.up*0.84f;
            cam.transform.position=center+new Vector3(1.35f,0.48f,-3.1f);
            cam.transform.LookAt(center);
            if(skin) skin.BakeMesh(baked);
            var socket=r.Player2.GetHandAnchor();
            Debug.Log($"POSE {frame} socket {socket.position} hand {socket.parent.position} pad {socket.GetChild(0).up} hips {skin?.rootBone.position}");
            cam.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,360,440),col*360,0);
            if(++col==3) break;
        }
        RenderTexture.active=null;
        cam.targetTexture=null;
        tex.Apply();
        System.IO.File.WriteAllBytes("../poses.png",tex.EncodeToPNG());
    }

    public static void Build()
    {
        Verify();
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var report=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/MainPickleball.unity"},
            "../Builds/MatchpointMotion/PickleballMatchpoint.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(report.summary.result!=BuildResult.Succeeded) throw new System.Exception(report.summary.result.ToString());
    }
}

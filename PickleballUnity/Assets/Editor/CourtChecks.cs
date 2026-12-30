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
        var centered=new Vector3(.34f,1,.55f);
        float planted=PickleballPlayerController.GradeContact(centered,0,.8f,false);
        float moving=PickleballPlayerController.GradeContact(centered,6,.8f,false);
        float stretch=PickleballPlayerController.GradeContact(new Vector3(1.33f,.4f,.32f),6,.18f,false);
        Debug.Log($"CONTACT planted {planted:F3} moving {moving:F3} stretch {stretch:F3}");
        if(!(planted>moving && moving>stretch)) throw new System.Exception("Contact grading failed");
    }

    public static void ArenaPreview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        r.Player1.BindMotion();
        r.Player2.BindMotion();
        r.StartMatch(GameMode.VsBotHard);
        foreach(var p in new[]{r.Player1,r.Player2}) p.PoseAt(.016f);
        var cam=Camera.main;
        cam.GetComponent<PickleballGame.Feel.MatchpointCameraRig>().Initialize(r.Ball,r);
        cam.gameObject.AddComponent<PickleballGame.Feel.ArenaStyle>().Setup();
        var rig=cam.GetComponent<PickleballGame.Feel.MatchpointCameraRig>();
        cam.transform.position=rig.Eye;
        cam.transform.LookAt(rig.Focus);
        var rt=new RenderTexture(960,540,24);
        cam.targetTexture=rt;
        cam.Render();
        RenderTexture.active=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        System.IO.File.WriteAllBytes("../arena.png",tex.EncodeToPNG());
        RenderTexture.active=null;
        cam.targetTexture=null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }

    public static void Preview()
    {
        RenderPlayer(false);
        RenderPlayer(true);
        RenderPlayer(true,true);
    }

    static void RenderPlayer(bool near, bool receiving=false)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        var subject=near?r.Player1:r.Player2;
        subject.BindMotion();
        r.StartMatch(GameMode.VsBotHard);
        var cam=Camera.main;
        var rt=new RenderTexture(360,440,24);
        cam.targetTexture=rt;
        cam.fieldOfView=36;
        int columns=near?5:3;
        var tex=new Texture2D(360*columns,440,TextureFormat.RGB24,false);
        UnityEngine.InputSystem.Keyboard device=null;
        if(receiving)
        {
            r.AwardPoint(1,"setup");
            r.PrepareServePoint();
            r.Ball.LaunchToTarget(r.Player2.transform.TransformPoint(.34f,.81f,.46f),
                new Vector3(-2.45f,0,-6.18f),ShotType.Serve,1,.65f,0);
            r.OnServeHit(1);
            device=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
        }
        else if(near)
        {
            var server=subject.gameObject.AddComponent<BotAIInput>();
            server.Wire(subject,r.Player2,r.Ball,r);
            subject.InputSource=server;
            server.ResetState();
        }
        else
        {
            r.Ball.LaunchToTarget(new Vector3(1,0.83f,-6.7f),new Vector3(-2.8f,0,3.2f),ShotType.Serve,0,0.7f,0);
            r.OnServeHit(0);
        }
        var skin=subject.GetComponentInChildren<SkinnedMeshRenderer>();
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
            if(receiving)
            {
                var state=frame>=32 && frame<60 ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F)
                    : new UnityEngine.InputSystem.LowLevel.KeyboardState();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,state);
                UnityEngine.InputSystem.InputSystem.Update();
            }
            r.Ball.Step(1f/60);
            subject.Step(1f/60);
            subject.PoseAt(1f/60);
            if(receiving ? frame!=56 && frame!=60 && frame!=63 && frame!=67 && frame!=73 : near ? frame!=36 && frame!=45 && frame!=51 && frame!=56 && frame!=63 : frame!=0 && frame!=32 && r.RallyHitCount==0) continue;
            Vector3 center=subject.transform.position+Vector3.up*0.84f;
            cam.transform.position=center+(near ? new Vector3(-1.25f,.46f,3.15f) : new Vector3(1.35f,0.48f,-3.1f));
            cam.transform.LookAt(center);
            if(skin) skin.BakeMesh(baked);
            var socket=subject.GetHandAnchor();
            Debug.Log($"POSE {frame} socket {socket.position} hand {socket.parent.position} pad {socket.GetChild(0).up} hips {skin?.rootBone.position}");
            if(near && !receiving && frame==51)
            {
                var face=socket.GetChild(0).TransformPoint(0,.215f,0);
                Debug.Log($"SERVE gap={Vector3.Distance(face,r.Ball.transform.position):F4} index={frame}");
            }
            cam.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,360,440),col*360,0);
            if(++col==columns) break;
        }
        RenderTexture.active=null;
        cam.targetTexture=null;
        tex.Apply();
        if(receiving) UnityEngine.InputSystem.InputSystem.RemoveDevice(device);
        System.IO.File.WriteAllBytes(receiving?"../smoothReturn.png":near?"../serve3D.png":"../return3D.png",tex.EncodeToPNG());
    }

    sealed class TapServe : IPlayerInputSource
    {
        bool tapped;
        public void ResetState() => tapped=false;
        public PlayerInputState SampleInput(float dt)
        {
            var input=new PlayerInputState{ServePressed=!tapped};
            tapped=true;
            return input;
        }
    }

    public static void TestServeMotion()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var rules=Object.FindFirstObjectByType<PickleballRulesManager>();
        rules.Player1.BindMotion();
        rules.Player2.BindMotion();
        foreach(int fps in new[]{30,60,120})
        foreach(int index in new[]{0,1})
        {
            rules.StartMatch(GameMode.VsBotHard);
            if(index==1) rules.AwardPoint(1,"Set up bot serve");
            rules.Player1.InputSource=new TapServe();
            rules.PrepareServePoint();
            var p=index==0 ? rules.Player1 : rules.Player2;
            float dt=1f/fps;
            int frames=0;
            while(rules.State==MatchState.PreServe && frames++<2*fps)
            {
                rules.Ball.Step(dt);
                p.Step(dt);
                p.PoseAt(dt);
            }
            var center=p.GetHandAnchor().GetChild(0).TransformPoint(0,.215f,0);
            float gap=Vector3.Distance(center,rules.Ball.transform.position);
            Debug.Log($"CONTACT3D fps={fps} side={index} time={frames*dt:F3} gap={gap:F4}m");
            if(rules.State!=MatchState.Rally || rules.Ball.LastHitterIndex!=index || !(gap<.1f))
                throw new System.Exception("Serve motion check failed");
        }
    }

    public static void Review()
    {
        TechniqueCheck.Run();
        ReturnCheck.Run();
        TestServeMotion();
        ArenaPreview();
        Preview();
        Verify();
    }

    public static void Build()
    {
        Review();
        BuildWindows();
    }

    public const string WindowsPlayer="../Builds/MatchpointStrokes/PickleballMatchpoint.exe";

    [MenuItem("Matchpoint/Build Windows")]
    public static void BuildWindows()
    {
        const string scene="Assets/Scenes/MainPickleball.unity";
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var report=BuildPipeline.BuildPlayer(new[]{scene},WindowsPlayer,
            BuildTarget.StandaloneWindows64,BuildOptions.None);
        Debug.Log($"MATCHPOINT BUILD {report.summary.result} errors={report.summary.totalErrors}");
        if(report.summary.result!=BuildResult.Succeeded) throw new System.Exception(report.summary.result.ToString());
    }
}

using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PickleballGame.Core;
using PickleballGame.Gameplay;

public static class TechniqueCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var r=Object.FindFirstObjectByType<PickleballRulesManager>();
        var b=r.Ball;
        r.Player1.BindMotion();
        r.Player2.BindMotion();
        var keyboard=InputSystem.AddDevice<Keyboard>();
        int passed=0;
        float maxGap=0;
        var cam=Camera.main;
        var rt=new RenderTexture(246,288,24);
        var sheet=new Texture2D(246*5,288,TextureFormat.RGB24,false);
        try
        {
            Random.InitState(264);
            foreach(int fps in new[]{30,60,120})
            foreach(int index in new[]{0,1})
            foreach(int side in new[]{1,-1})
            foreach(Technique tech in new[]{Technique.Topspin,Technique.ThirdDrop,Technique.Reset,Technique.Block,Technique.SpeedUp,Technique.Erne,Technique.ATP})
            {
                float dt=1f/fps;
                int dir=index==0 ? 1 : -1;
                var p=index==0?r.Player1:r.Player2;
                r.StartMatch(GameMode.Local2P);
                r.OnServeHit(index);
                bool third=tech==Technique.ThirdDrop, atp=tech==Technique.ATP, erne=tech==Technique.Erne;
                int hits=third?1:3;
                for(int h=0;h<hits;h++) r.OnPlayerStroke(h%2==0?1-index:index,ShotType.Drive,false,false,Vector3.zero);
                var origin=new Vector3(atp?-2.8f*side:erne?3.45f*side:0,1.2f,dir*(atp?2:5));
                var target=new Vector3(side*(atp?2.98f:erne?3f:.4f),0,-dir*(atp?1.45f:third?4.8f:erne?2.8f:5.3f));
                b.LaunchToTarget(origin,target,ShotType.Drive,1-index,.65f,0);

                if(third || atp)
                {
                    for(int j=0;j<fps*2 && b.BouncesOnCurrentSide==0;j++) b.Step(dt);
                    for(int j=0;j<Mathf.RoundToInt(fps*(atp?.185f:.12f));j++) b.Step(dt);
                }
                else
                    for(int j=0;j<fps*2 && b.transform.position.z*dir>(erne?-.7f:-2.05f);j++) b.Step(dt);
                Vector3 contact=b.transform.position;
                var pos=new Vector3(erne?side*3.59f:contact.x-.31f*side,0,contact.z-dir*.43f);
                p.TeleportTo(pos,index*180);
                p.PoseAt(dt);
                Key key=tech switch
                {
                    Technique.Topspin=>index==0?Key.Q:Key.Numpad4,
                    Technique.SpeedUp=>index==0?Key.X:Key.Numpad6,
                    Technique.Reset or Technique.ThirdDrop=>index==0?Key.E:Key.Numpad5,
                    Technique.Block=>index==0?Key.Z:Key.Numpad7,
                    _=>index==0?Key.C:Key.Numpad8
                };
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
                InputSystem.Update();
                p.Step(dt);
                p.PoseAt(dt);
                var center=p.GetHandAnchor().GetChild(0).TransformPoint(0,.215f,0);
                float gap=Vector3.Distance(center,contact);
                maxGap=Mathf.Max(maxGap,gap);
                var landing=b.PredictedLandingPoint;
                bool low=false;
                for(int j=0;j<fps*3 && b.BouncesOnCurrentSide==0 && r.State==MatchState.Rally;j++)
                {
                    bool crossed=b.HasCrossedNet;
                    b.Step(dt);
                    if(!crossed && b.HasCrossedNet && b.transform.position.y<.91f) low=true;
                    p.PoseAt(dt);
                }
                if(b.Special!=tech || b.LastHitterIndex!=index || r.State!=MatchState.Rally ||
                    !b.HasCrossedNet || b.BouncesOnCurrentSide!=1 || (atp&&!low) ||
                    Vector3.Distance(landing,b.transform.position)>.03f || !float.IsFinite(gap))
                    Debug.LogError($"TECH FAIL {tech} fps={fps} index={index} side={side} result={b.Special} pos={pos} contact={contact} gap={gap:F3} landing={landing} end={b.transform.position} state={r.State} low={low}");
                else passed++;
                if(gap>.045f || fps==60 && index==0) Debug.Log($"TECH {tech} side={side} gap={gap:F3} contact={contact} land={landing}");
            }
            int early=0;
            foreach(int fps in new[]{30,60,120})
            foreach(int side in new[]{1,-1})
            {
                r.StartMatch(GameMode.Local2P);
                r.OnServeHit(0);
                r.OnPlayerStroke(1,ShotType.Drive,false,false,Vector3.zero);
                var p=r.Player1;
                float dt=1f/fps;
                p.TeleportTo(new Vector3(1.5f*side,0,-6.9f),0);
                b.LaunchToTarget(new Vector3(0,1.12f,5.6f),new Vector3(1.8f*side,0,-5.42f),ShotType.Drive,1,.65f,0);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                InputSystem.Update();
                bool render=fps==60 && side==-1;
                var skin=p.GetComponentInChildren<SkinnedMeshRenderer>();
                var baked=new Mesh();
                var proxy=new GameObject("Stroke Preview");
                if(render)
                {
                    skin.enabled=false;
                    proxy.transform.SetParent(skin.transform,false);
                    proxy.AddComponent<MeshFilter>().sharedMesh=baked;
                    proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                    cam.targetTexture=rt;
                    cam.fieldOfView=37;
                    var center=p.transform.position+Vector3.up*.86f;
                    cam.transform.position=center+new Vector3(-1.35f,.46f,3.15f);
                    cam.transform.LookAt(center);
                }
                void Snap(int column)
                {
                    skin.BakeMesh(baked);
                    cam.Render();
                    RenderTexture.active=rt;
                    sheet.ReadPixels(new Rect(0,0,246,288),column*246,0);
                    RenderTexture.active=null;
                }
                bool bounced=false;
                for(int i=0;i<fps*2 && r.State==MatchState.Rally && r.RallyHitCount==1;i++)
                {
                    b.Step(dt);
                    bounced |= b.BouncesOnCurrentSide==1;
                    p.Step(dt);
                    p.PoseAt(dt);
                    if(render && !bounced && b.TimeToLanding<.18f && b.TimeToLanding>.163f) Snap(0);
                    if(render && !bounced && b.TimeToLanding<.05f && b.TimeToLanding>.033f) Snap(1);
                }
                float miss=Vector3.Distance(p.GetHandAnchor().GetChild(0).TransformPoint(0,.215f,0),b.transform.position);
                Debug.Log($"DROP HOLD fps={fps} side={side} result={b.Special} bounce={bounced} gap={miss:F4} local={p.transform.InverseTransformPoint(b.transform.position)}");
                if(render)
                {
                    Snap(2);
                    for(int f=1;f<=15;f++)
                    {
                        b.Step(dt);
                        p.PoseAt(dt);
                        if(f==5 || f==15) Snap(f==5 ? 3 : 4);
                    }
                    sheet.Apply();
                    System.IO.File.WriteAllBytes("../thirdDrop.png",sheet.EncodeToPNG());
                    cam.targetTexture=null;
                    skin.enabled=true;
                }
                Object.DestroyImmediate(proxy);
                Object.DestroyImmediate(baked);
                if(bounced && b.Special==Technique.ThirdDrop && r.State==MatchState.Rally) early++;
            }
            if(early!=6) throw new System.Exception("Held third drop failed");
            if(StrokeTechnique.AroundPost(new Vector3(3.45f,.3f,-2),new Vector3(2.8f,0,5)))
                throw new System.Exception("ATP cut through the post");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            cam.targetTexture=null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(sheet);
        }
        Debug.Log($"TECH TOTAL {passed}/84 worstGap={maxGap:F4}");
        if(passed!=84 || maxGap>.05f) throw new System.Exception("Technique test failed");
    }
}

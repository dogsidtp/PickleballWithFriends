using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PickleballGame.Core;
using PickleballGame.Gameplay;

public static class MovementCheck
{
    public static void Verify()
    {
        DriveMatrix.Check();
        Run();
        TechniqueCheck.Run();
        ReturnCheck.Run();
        CourtChecks.TestServeMotion();
        CourtChecks.Verify();
    }

    public static void Build()
    {
        Verify();
        DriveMatrix.Capture();
        CourtChecks.BuildWindows();
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var rules=Object.FindFirstObjectByType<PickleballRulesManager>();
        var p=rules.Player1;
        var ball=rules.Ball;
        p.BindMotion();
        var keyboard=InputSystem.AddDevice<Keyboard>();
        var cam=Camera.main;
        const int w=240,h=256;
        var rt=new RenderTexture(w,h,24);
        var sheet=new Texture2D(w*6,h*2,TextureFormat.RGB24,false);
        var skin=p.GetComponentInChildren<SkinnedMeshRenderer>();
        var baked=new Mesh();
        var proxy=new GameObject("Preview");
        try
        {
            skin.enabled=false;
            proxy.transform.SetParent(skin.transform,false);
            proxy.AddComponent<MeshFilter>().sharedMesh=baked;
            proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
            cam.targetTexture=rt;
            cam.fieldOfView=41;
            foreach(var trail in ball.GetComponentsInChildren<TrailRenderer>()) trail.enabled=false;
            foreach(bool late in new[]{true,false})
            foreach(int side in new[]{1,-1})
            {
                rules.StartMatch(GameMode.Local2P);
                rules.OnServeHit(0);
                rules.OnPlayerStroke(1,ShotType.Drive,false,false,Vector3.zero);
                p.TeleportTo(new Vector3(0,0,-6.6f),0);
                ball.LaunchToTarget(new Vector3(.58f*side,1.18f,5),new Vector3(.58f*side,0,-4.55f),ShotType.Drive,1,.65f,0);
                void Snap(int col)
                {
                    if(late) return;
                    var center=p.transform.position+Vector3.up*.84f;
                    cam.transform.position=center+new Vector3(-.67f,.36f,3.15f);
                    cam.transform.LookAt(center);
                    skin.BakeMesh(baked);
                    cam.Render();
                    RenderTexture.active=rt;
                    sheet.ReadPixels(new Rect(0,0,w,h),col*w,side>0?h:0);
                    RenderTexture.active=null;
                }
                InputSystem.QueueStateEvent(keyboard,late?new KeyboardState():new KeyboardState(Key.F));
                InputSystem.Update();
                const float dt=1f/60;
                int elapsed=-1;
                bool pressed=!late;
                bool set=false,approach=false;
                for(int i=0;i<140;i++)
                {
                    ball.Step(dt);
                    if(!pressed && ball.BouncesOnCurrentSide==1 &&
                        ball.transform.position.z-p.transform.position.z<1.08f)
                    {
                        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F));
                        InputSystem.Update();
                        pressed=true;
                    }
                    if(elapsed<0) p.Step(dt);
                    p.PoseAt(dt);
                    if(rules.RallyHitCount==1 && elapsed<0)
                    {
                        float eta=(ball.transform.position.z-p.transform.position.z-.57f)/Mathf.Max(1,-ball.Velocity.z);
                        if(!set && eta<=.26f) { Snap(0); set=true; }
                        if(!approach && eta<=.115f) { Snap(1); approach=true; }
                        continue;
                    }
                    elapsed++;
                    if(elapsed==0)
                    {
                        float gap=Vector3.Distance(p.GetHandAnchor().GetChild(0).TransformPoint(0,.215f,0),ball.transform.position);
                        Debug.Log($"DRIVE {side} late={late} {p.transform.InverseTransformPoint(ball.transform.position)} gap={gap}");
                        if(!(gap<.01f) || ball.LastHitterIndex!=0 || ball.CurrentShot!=ShotType.Drive)
                            throw new System.Exception("Missed drive");
                        Snap(2);
                    }
                    if(elapsed==3) Snap(3);
                    if(elapsed==13)
                    {
                        var blade=p.GetHandAnchor().GetChild(0).TransformPoint(0,.215f,0);
                        var finish=p.transform.InverseTransformPoint(blade);
                        if(!(finish.x*side<-.2f && finish.y>1.2f))
                            throw new System.Exception("Drive failed to finish across the body");
                        Snap(4);
                    }
                    if(elapsed==35) { Snap(5); break; }
                }
                if(!set || !approach || elapsed!=35) throw new System.Exception("Incomplete drive");
            }
            sheet.Apply();
            System.IO.File.WriteAllBytes("../drives.png",sheet.EncodeToPNG());
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            cam.targetTexture=null;
            skin.enabled=true;
            Object.DestroyImmediate(proxy);
            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(sheet);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}

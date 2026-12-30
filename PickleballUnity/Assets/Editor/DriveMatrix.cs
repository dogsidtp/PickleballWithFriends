using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using PickleballGame.Gameplay;
using PickleballGame.Feel;
using Object = UnityEngine.Object;

// Repeatable animation fixture. Gameplay input, launch and scoring are tested in MovementCheck.
public static class DriveMatrix
{
    public static void Check()=>Evaluate("after",false);
    public static void Capture()=>Evaluate("after",true);
    static readonly float[] levels={.36f,.84f,1.22f};
    const string folder="../Reviews/DriveReview/";
    static float Horizontal(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;

    internal sealed class Athlete
    {
        public PickleballPlayerController player;
        public Dictionary<string,Transform> joints=new();
        public Transform bat;
        public Quaternion[] ankle=new Quaternion[2];
        public Vector3[] anchor=new Vector3[2];
        public bool[] planted=new bool[2];
        public Vector3[] bend=new Vector3[2];
        public Vector3 Pos(string key)=>joints[key].position;
        public Athlete(PickleballPlayerController p)
        {
            player=p;
            p.BindMotion();
            foreach(var t in p.GetComponentsInChildren<Transform>()) joints[t.name]=t;
            bat=p.GetHandAnchor().GetChild(0);
            for(int i=0;i<2;i++)
                ankle[i]=Quaternion.Inverse(joints[i==0?"Foot_L":"Foot_R"].rotation)*p.transform.rotation;
        }

        public void Measure(int i,bool first,out float drift,out float floor,out float knee)
        {
            string s=i==0?"_L":"_R";
            var foot=joints["Foot"+s];
            Quaternion shoe=foot.rotation*ankle[i];
            var toe=foot.position+shoe*new Vector3(0,-.093f,.191f);
            var heel=foot.position+shoe*new Vector3(0,-.093f,-.085f);
            floor=Mathf.Min(toe.y,heel.y,foot.position.y-.094f);
            bool support=player.IsSupport(i);
            if(first || !planted[i] || !support) anchor[i]=toe;
            drift=Horizontal(toe,anchor[i]);
            planted[i]=support;
            var hip=Pos("UpperLeg"+s);
            var axis=Vector3.ProjectOnPlane(Pos("LowerLeg"+s)-hip,foot.position-hip).normalized;
            knee=first?0:Vector3.Angle(bend[i],axis);
            bend[i]=axis;
        }
    }

    // One deliberately wide feed plus last-frame input, centre-line jitter and
    // a late reversal. Keep these out of the 108 in-reach measurements.
    static void EdgeCases(PickleballPlayerController p,PickleballBallController ball,string path)
    {
        using var report=new StreamWriter(path+"edges.csv");
        report.WriteLine("fps,case,gap,finishX");
        foreach(int fps in new[]{30,60,120})
        foreach(string scenario in new[]{"wide","centre","reversal","late"})
        {
            p.ResetAimTarget();
            p.TeleportTo(new Vector3(0,0,-5.75f),0);
            float gap=0;
            Vector3 local=Vector3.zero;
            for(int f=-fps/2;f<=Mathf.RoundToInt(.22f*fps);f++)
            {
                float t=(float)f/fps;
                float x=scenario switch
                {
                    "wide"=>1.31f, "centre"=>t<-.14f?-.17f:(f%2==0?-.02f:-.15f),
                    "reversal"=>t<-.11f?.32f:-.16f, _=>-.46f
                };
                ball.SampleDrive(0,p.transform.TransformPoint(x,.84f-4*t+.5f*ball.Gravity*t*t,.55f-9*t),
                    new Vector3(0,-4+ball.Gravity*t,-9));
                p.SampleDrive(1f/fps,Vector3.zero,t,scenario=="late" && f<0);
                var centre=p.GetHandAnchor().GetChild(0).TransformPoint(0,.215f,0);
                if(f==0) gap=Vector3.Distance(centre,ball.transform.position);
                local=p.transform.InverseTransformPoint(centre);
            }
            report.WriteLine(FormattableString.Invariant($"{fps},{scenario},{gap:F4},{local.x:F4}"));
            bool back=scenario=="late" || scenario=="centre";
            if(scenario!="wide" && (!(gap<=.02f) || !(local.x*(back?1:-1)>.19f)))
                throw new Exception("Drive edge case "+scenario+" gap "+gap+" finish "+local.x);
        }
    }

    static void Evaluate(string label,bool capture)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var rules=Object.FindFirstObjectByType<PickleballRulesManager>();
        var ball=rules.Ball;
        foreach(var trail in ball.GetComponentsInChildren<TrailRenderer>()) trail.enabled=false;
        Directory.CreateDirectory(folder+label);
        string path=folder+label+"/";
        using var frames=new StreamWriter(path+"frames.csv");
        using var cases=new StreamWriter(path+"cases.csv");
        frames.WriteLine("id,t,slideL,slideR,floor,elbowDeg,normalX,normalY,normalZ,batX,batY,batZ,speed,kneeDelta,gripGap,plantL,plantR");
        cases.WriteLine("id,fps,player,side,height,move,gap,slide,penetration,kneeDelta,preSpeed,postSpeed,velocityJump,gripGap,finishX,peakSpeed");
        int count=0;
        int failed=0;
        float worstGap=0,worstSlide=0,worstFloor=0,worstKnee=0;
        foreach(var p in new[]{rules.Player1,rules.Player2})
        {
            var a=new Athlete(p);
            int index=p==rules.Player1?0:1;
            using var view=new ReviewView(p,path,capture);
            foreach(int fps in new[]{30,60,120})
            foreach(int side in new[]{1,-1})
            for(int h=0;h<3;h++)
            for(int move=0;move<3;move++)
            {
                string id=$"p{index+1}_{(side>0?"FH":"BH")}_{h}_{move}_{fps}";
                p.ResetAimTarget();
                p.TeleportTo(Vector3.zero,180*index);
                Transform root=p.transform;
                var origin=root.forward*(-5.75f);
                var target=origin+root.TransformVector(.48f*side,levels[h],.55f);
                float dt=1f/fps;
                float gap=0,slide=0,floor=0,knee=0,pre=0,post=0,change=0,grip=0,finish=0,peak=0;
                Vector3 previous=Vector3.zero,entry=Vector3.zero;
                int start=-fps*3/5;
                for(int f=start;f<=fps*3/5;f++)
                {
                    float t=f*dt;
                    // Constant shuffle, or brake at 20 m/s² and plant 50 ms before impact.
                    float brake=Mathf.Clamp(-t-.05f,0,.2f);
                    float x=move==0 ? 0 : move==1 ? 2.65f*t : -10*brake*brake-4*Mathf.Max(0,-t-.25f);
                    float speed=move==0 ? 0 : move==1 ? 2.65f : 20*brake;
                    root.position=origin+root.right*(x*side);
                    var v=root.forward*(-9)+Vector3.up*(-4+ball.Gravity*t);
                    var point=target-root.forward*(9*t)+Vector3.up*((-4+.5f*ball.Gravity*t)*t);
                    if(t>0) point=target+root.forward*(t*13)+Vector3.up*((3+.5f*ball.Gravity*t)*t);
                    ball.SampleDrive(index,point,v);
                    p.SampleDrive(dt,root.right*(speed*side),t,false);
                    var centre=a.bat.TransformPoint(0,.215f,0);
                    var local=root.InverseTransformPoint(centre);
                    var normal=root.InverseTransformDirection(a.bat.forward);
                    var velocity=f==start ? Vector3.zero : (centre-previous)*fps;
                    previous=centre;
                    float elbow=Vector3.Angle(a.Pos("UpperArm_R")-a.Pos("LowerArm_R"),a.Pos("Hand_R")-a.Pos("LowerArm_R"));
                    float handGap=Vector3.Distance(a.Pos("Hand_L"),a.Pos("Hand_R")+a.bat.up*.082f-root.right*.029f);
                    a.Measure(0,f==start,out float l,out float yl,out float kl);
                    a.Measure(1,f==start,out float r,out float yr,out float kr);
                    float y=Mathf.Min(yl,yr),k=Mathf.Max(kl,kr);
                    slide=Mathf.Max(slide,l,r);
                    floor=Mathf.Max(floor,-y);
                    knee=Mathf.Max(knee,k);
                    if(f==0) { gap=Vector3.Distance(centre,target); entry=velocity; pre=entry.magnitude; grip=handGap; }
                    if(f==1) { post=velocity.magnitude; change=(velocity-entry).magnitude; }
                    if(f==Mathf.RoundToInt(fps*.22f)) finish=local.x;
                    if(t>-.5f) peak=Mathf.Max(peak,velocity.magnitude);
                    frames.WriteLine(FormattableString.Invariant($"{id},{t:F5},{l:F5},{r:F5},{y:F5},{elbow:F2},{normal.x:F4},{normal.y:F4},{normal.z:F4},{local.x:F4},{local.y:F4},{local.z:F4},{velocity.magnitude:F3},{k:F2},{handGap:F4},{a.planted[0]},{a.planted[1]}"));
                    if(f%(fps/30)==0) view.Frame(id,side,h,move,2*f/(fps/30));
                }
                cases.WriteLine(FormattableString.Invariant($"{id},{fps},{index+1},{side},{levels[h]},{move},{gap:F5},{slide:F5},{floor:F5},{knee:F2},{pre:F3},{post:F3},{change:F3},{grip:F4},{finish:F4},{peak:F3}"));
                worstGap=Mathf.Max(worstGap,gap);
                worstSlide=Mathf.Max(worstSlide,slide);
                worstFloor=Mathf.Max(worstFloor,floor);
                worstKnee=Mathf.Max(worstKnee,knee);
                if(!(gap<=.02f && slide<=.02f && floor<=.01f && knee<30 && finish*side<-.2f &&
                    (side>0 || grip<.02f) && float.IsFinite(peak)))
                {
                    Debug.LogWarning($"Drive tolerance {id} gap={gap:F4} slide={slide:F4} floor={floor:F4} knee={knee:F2} grip={grip:F4}");
                    failed++;
                }
                count++;
            }
        }
        if(label!="before") EdgeCases(rules.Player1,ball,path);
        if(capture) BlindSheet(path);
        Debug.Log($"MATRIX {label} {count} failed={failed} gap={worstGap:F5} slide={worstSlide:F5} penetration={worstFloor:F5} knee={worstKnee:F1}");
        if(count!=108 || failed!=0) throw new Exception("Drive matrix failed");
    }
    // Shuffle without showing the expected answers on the review sheet.
    static void BlindSheet(string path)
    {
        var ids=new List<string>();
        for(int p=1;p<=2;p++)
        foreach(var side in new[]{"FH","BH"})
        for(int h=0;h<3;h++)
        for(int m=0;m<3;m++) ids.Add($"p{p}_{side}_{h}_{m}_60");
        var rng=new System.Random(913);
        var sheet=new Texture2D(5*272,4*240,TextureFormat.RGB24,false);
        var source=new Texture2D(2,2);
        using var answers=new StreamWriter(path+"key.txt");
        for(int i=0;i<20;i++)
        {
            int choice=rng.Next(ids.Count);
            string id=ids[choice];
            ids.RemoveAt(choice);
            answers.WriteLine(id);
            source.LoadImage(File.ReadAllBytes(path+id+"_0.jpg"));
            sheet.SetPixels(i%5*272,(3-i/5)*240,272,240,source.GetPixels(3*272,3*240,272,240));
        }
        sheet.Apply();
        File.WriteAllBytes(path+"recognition.jpg",sheet.EncodeToJPG(94));
        Object.DestroyImmediate(source);
        Object.DestroyImmediate(sheet);
    }

    internal sealed class ReviewView:IDisposable
    {
        const int w=272,h=240;
        readonly Camera cam;
        readonly Transform root;
        readonly string path;
        readonly Mesh mesh;
        readonly GameObject proxy;
        readonly SkinnedMeshRenderer skin;
        readonly Texture2D[] sheets=new Texture2D[3];
        readonly RenderTexture rt;
        readonly int sign;
        float offset,rate;

        public ReviewView(PickleballPlayerController p,string path,bool capture)
        {
            if(!capture) return;
            this.path=path;
            root=p.transform;
            sign=p.PlayerIndex==0?1:-1;
            cam=Camera.main;
            rt=new RenderTexture(w,h,24);
            cam.targetTexture=rt;
            skin=p.GetComponentInChildren<SkinnedMeshRenderer>();
            mesh=new Mesh();
            proxy=new GameObject("Drive review");
            proxy.transform.SetParent(skin.transform,false);
            proxy.AddComponent<MeshFilter>().sharedMesh=mesh;
            proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
            skin.enabled=false;
            for(int j=0;j<3;j++) sheets[j]=new Texture2D(w*6,h*6,TextureFormat.RGB24,false);
        }

        public void Frame(string id,int side,int level,int move,int f,bool strokes=false)
        {
            if(!cam) return;
            if(f==-36) offset=rate=0;
            offset=Mathf.SmoothDamp(offset,root.position.x*.56f,ref rate,.215f,6,1f/60);
            if(f%2!=0 || f>34) return;
            int n=(f+36)/2;
            skin.BakeMesh(mesh);
            int views=level==1 && move==2?3:1;
            for(int j=0;j<views;j++)
            {
                cam.ResetProjectionMatrix();
                var centre=root.position+Vector3.up*(strokes?1.02f:.84f);
                if(j==0)
                {
                    // Same split camera as the player. Crop around the body after projection.
                    cam.aspect=8f/9;
                    MatchpointCameraRig.FrameDrive(cam,sign,root.position,offset);
                    var uv=cam.WorldToViewportPoint(centre);
                    float sy=strokes?2.94f:3.28f,sx=sy*cam.aspect*h/w;
                    var crop=Matrix4x4.identity;
                    crop.m00=sx; crop.m11=sy;
                    crop.m03=(1-2*uv.x)*sx; crop.m13=(1-2*uv.y)*sy;
                    cam.projectionMatrix=crop*cam.projectionMatrix;
                }
                else
                {
                    cam.aspect=(float)w/h;
                    cam.fieldOfView=strokes?42:38;
                    cam.transform.position=centre+root.TransformVector(j==1?new Vector3(-.52f,.31f,3.42f):new Vector3(side*3.55f,.36f,.14f));
                    cam.transform.LookAt(centre);
                }
                cam.Render();
                var previous=RenderTexture.active;
                RenderTexture.active=rt;
                sheets[j].ReadPixels(new Rect(0,0,w,h),n%6*w,(5-n/6)*h,false);
                RenderTexture.active=previous;
                if(n==35)
                {
                    sheets[j].Apply();
                    File.WriteAllBytes(path+id+"_"+j+".jpg",sheets[j].EncodeToJPG(89));
                }
            }
        }

        public void Dispose()
        {
            if(!cam) return;
            cam.targetTexture=null;
            cam.ResetProjectionMatrix();
            cam.ResetAspect();
            skin.enabled=true;
            Object.DestroyImmediate(proxy);
            Object.DestroyImmediate(mesh);
            foreach(var sheet in sheets) Object.DestroyImmediate(sheet);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}

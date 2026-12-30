using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using PickleballGame.Core;
using PickleballGame.Gameplay;
using Object=UnityEngine.Object;

// Synchronized post-bounce/volley feeds. Actual keyboard routing, faults,
// wide-shot eligibility and ball flight are covered separately in MovementCheck.
public static class StrokeCheck
{
    const string folder="../Reviews/StrokeReview/";
    readonly struct Feed
    {
        public readonly string name;
        public readonly ShotType shot;
        public readonly Technique style;
        public readonly float height,alternate,depth;
        public readonly bool volley;
        public Feed(string name,ShotType shot,float height,float alternate,float depth,
            bool volley=false,Technique style=Technique.None)
        {
            this.name=name; this.shot=shot; this.height=height; this.alternate=alternate;
            this.depth=depth; this.volley=volley; this.style=style;
        }
    }

    static readonly Feed[] feeds={
        new("Dink",ShotType.Dink,.52f,.35f,2.55f),
        new("Block",ShotType.Dink,1.04f,.81f,2.68f,true,Technique.Block),
        new("Reset",ShotType.Dink,1.04f,.54f,2.68f,true,Technique.Reset),
        new("Volley",ShotType.Drive,1.04f,1.34f,2.68f,true),
        new("SpeedUp",ShotType.Drive,1.04f,.69f,2.68f,true,Technique.SpeedUp),
        new("Drive",ShotType.Drive,.84f,.45f,5.75f),
        new("Topspin",ShotType.Drive,.84f,.45f,5.75f,false,Technique.Topspin),
        new("Slice",ShotType.Slice,.84f,.58f,5.75f),
        new("Lob",ShotType.Lob,.84f,.52f,5.75f),
        new("Drop",ShotType.Dink,.52f,.36f,5.75f,false,Technique.ThirdDrop),
        new("Return",ShotType.Drive,.52f,.36f,6.5f),
        new("Serve",ShotType.Serve,.81f,.81f,7.05f),
        new("Smash",ShotType.Drive,1.76f,1.87f,3.4f,true),
        new("Erne",ShotType.Drive,1.04f,1.26f,1.55f,true,Technique.Erne),
        new("ATP",ShotType.Drive,.43f,.32f,2.2f,false,Technique.ATP)
    };

    public static void Check()=>Evaluate(false);
    public static void Review()
    {
        Sheets();
        Check();
    }
    public static void Capture()=>Evaluate(true);
    public static void Verify()
    {
        MovementCheck.Verify();
        Check();
    }

    public static void Build()
    {
        MovementCheck.Verify();
        Capture();
        CourtChecks.BuildWindows();
    }

    static void Evaluate(bool capture)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        var rules=Object.FindFirstObjectByType<PickleballRulesManager>();
        var ball=rules.Ball;
        foreach(var trail in ball.GetComponentsInChildren<TrailRenderer>()) trail.enabled=false;
        Directory.CreateDirectory(folder);
        using var cases=new StreamWriter(folder+"cases.csv");
        using var frames=new StreamWriter(folder+"frames.csv");
        cases.WriteLine("id,fps,variant,gap,slide,penetration,preSpeed,postSpeed,jump,peak,finishX,finishY,finishZ,landing,ready");
        frames.WriteLine("id,fps,variant,t,x,y,z,normalX,normalY,normalZ,elbow,hipY,leftY,rightY,speed");
        int count=0,fail=0;
        foreach(var player in new[]{rules.Player1,rules.Player2})
        {
            var a=new DriveMatrix.Athlete(player);
            int index=player==rules.Player1?0:1;
            using var view=new DriveMatrix.ReviewView(player,folder,capture);
            foreach(var feed in feeds)
            foreach(int side in new[]{1,-1})
            foreach(int fps in new[]{30,60,120})
            for(int variant=0;variant<2;variant++)
            {
                bool serve=feed.name=="Serve",smash=feed.name=="Smash",returning=feed.name=="Return";
                if((serve || smash) && side<0) continue;
                string id=$"p{index+1}_{feed.name}_{(side>0?"FH":"BH")}";
                player.ResetAimTarget();
                float lateral=feed.name=="Erne"?-3.68f*side:feed.name=="ATP"?3.79f*side:0;
                var yaw=Quaternion.Euler(0,180*index,0);
                player.TeleportTo(yaw*new Vector3(lateral,0,-feed.depth),180*index);
                Transform root=player.transform;
                float x=serve?.34f:smash?.22f:side*(variant==0?.38f:.3f);
                float y=variant==0?feed.height:feed.alternate;
                var target=root.TransformPoint(x,y,serve?.46f:.55f);
                float dt=1f/fps;
                float gap=0,slide=0,floor=0,peak=0,post=0,change=0,land=0;
                Vector3 prev=default,entry=default,finish=default,local=default;
                float apex=0,exitY=0,exitZ=0;
                bool landed=false,lineSafe=true;
                int start=-fps*3/5;
                for(int f=start;f<=fps*6/5;f++)
                {
                    float t=f*dt;
                    var v=-root.forward*9+Vector3.up*(-4+ball.Gravity*t);
                    Vector3 pos=target-root.forward*(9*t)+Vector3.up*((-4+.5f*ball.Gravity*t)*t);
                    if(t>0) pos=target+root.forward*(t*11)+Vector3.up*((2+.5f*ball.Gravity*t)*t);
                    ball.SampleDrive(index,pos,v,feed.volley,returning?-t:null);
                    player.SampleStroke(dt,t,feed.shot,feed.style,feed.volley,smash,returning);
                    Vector3 centre=a.bat.TransformPoint(0,.215f,0);
                    Vector3 velocity=f==start?Vector3.zero:(centre-prev)*fps;
                    prev=centre;
                    local=root.InverseTransformPoint(centre);
                    Vector3 normal=root.InverseTransformDirection(a.bat.forward);
                    float elbow=Vector3.Angle(a.Pos("UpperArm_R")-a.Pos("LowerArm_R"),a.Pos("Hand_R")-a.Pos("LowerArm_R"));
                    a.Measure(0,f==start,out float l,out float yl,out _);
                    a.Measure(1,f==start,out float r,out float yr,out _);
                    slide=Mathf.Max(slide,l,r);
                    floor=Mathf.Max(floor,-yl,-yr);
                    if(f==0) {gap=Vector3.Distance(centre,target);entry=velocity;}
                    if(f==1)
                    {
                        post=velocity.magnitude;
                        change=(velocity-entry).magnitude;
                        exitY=velocity.y;
                        exitZ=Vector3.Dot(velocity,root.forward);
                    }
                    if(Mathf.Abs(t)<.05f) apex=Mathf.Max(apex,Mathf.Min(yl,yr));
                    if(t>.13f && t<.31f && Mathf.Max(yl,yr)<.012f) landed=true;
                    if(feed.name=="Erne" && t>=-.05f && t<.18f)
                    {
                        float edge=CourtConstants.HalfWidth+.095f;
                        lineSafe &= Mathf.Abs(a.Pos("Foot_L").x)>edge && Mathf.Abs(a.Pos("Foot_R").x)>edge;
                    }
                    if(t>-.45f) peak=Mathf.Max(peak,velocity.magnitude);
                    // Measure the completed recovery separately from the first landing.
                    if(t>1.1f) land=Mathf.Max(land,yl,yr);
                    if(f==Mathf.RoundToInt(fps*FinishTime(feed.name))) finish=local;
                    frames.WriteLine(FormattableString.Invariant($"{id},{fps},{variant},{t:F5},{local.x:F4},{local.y:F4},{local.z:F4},{normal.x:F4},{normal.y:F4},{normal.z:F4},{elbow:F2},{a.Pos("Hips").y:F4},{yl:F4},{yr:F4},{velocity.magnitude:F3}"));
                    if(capture && fps==60 && variant==0 && f<=34) view.Frame(id,side,1,2,f,true);
                }
                float ready=Vector3.Distance(local,new Vector3(.105f,1.16f,.456f));
                cases.WriteLine(FormattableString.Invariant($"{id},{fps},{variant},{gap:F5},{slide:F5},{floor:F5},{entry.magnitude:F3},{post:F3},{change:F3},{peak:F3},{finish.x:F3},{finish.y:F3},{finish.z:F3},{land:F4},{ready:F4}"));
                bool shape=feed.name switch
                {
                    "Block"=>exitZ<-.3f && finish.z<.49f,
                    "Reset"=>finish.y>y+.09f && finish.z<.61f,
                    "Volley"=>exitZ>1.3f && finish.z>.65f,
                    "Dink"=>exitY>.25f && finish.y<y+.29f,
                    "SpeedUp"=>finish.x*side<.03f && exitY>1.45f,
                    "Drive"=>finish.x*side<-.23f && finish.y>1.23f,
                    "Topspin"=>finish.x*side<-.1f && finish.y>1.53f && exitY>2.9f,
                    "Slice"=>exitY<-.85f && finish.y<y-.06f,
                    "Lob"=>finish.y>1.55f && finish.x*side>.04f,
                    "Drop"=>finish.y>y+.31f && finish.z>.65f,
                    "Return"=>finish.z>.57f && finish.y<1.39f,
                    "Serve"=>finish.x<-.19f && exitY>1.4f,
                    "Smash"=>apex>.06f && landed && exitY< -2 && finish.y<1,
                    "Erne"=>lineSafe && exitY< -1 && finish.y<y-.19f,
                    "ATP"=>finish.y<.72f && exitZ>2 && Mathf.Abs(finish.x)<.27f,
                    _=>false
                };
                if(!(shape && gap<=.02f && slide<=.02f && floor<=.01f && land<.025f && ready<.045f && float.IsFinite(peak)))
                {
                    fail++;
                    Debug.LogWarning($"STROKE MISS {id} {fps} var={variant} gap={gap:F4} slide={slide:F4} floor={floor:F4} land={land:F4} ready={ready:F4} shape={shape} apex={apex} dy={exitY:F2} dz={exitZ:F2}");
                }
                count++;
            }
        }
        if(capture) Sheets();
        Debug.Log($"STROKES checked={count} failed={fail}");
        Exchanges(rules);
        if(count!=336 || fail>0) throw new Exception("Stroke tolerance failed");
    }

    static void Exchanges(PickleballRulesManager rules)
    {
        float maxSpeed=0,maxGap=0;
        foreach(int fps in new[]{30,60,120})
        foreach(var p in new[]{rules.Player1,rules.Player2})
        {
            p.ResetAimTarget();
            int index=p==rules.Player1?0:1;
            p.TeleportTo(Vector3.forward*(index==0?-2.68f:2.68f),180*index);
            var root=p.transform;
            var pad=p.GetHandAnchor().GetChild(0);
            Vector3 prev=default;
            int period=Mathf.RoundToInt(.37f*fps);
            int last=-fps;
            foreach(var style in new[]{Technique.Block,Technique.SpeedUp,Technique.Reset,Technique.None,Technique.Block})
            {
                int side=style==Technique.None || style==Technique.SpeedUp?-1:1;
                for(int f=last+1;f<=0;f++)
                {
                    float t=(float)f/fps;
                    var target=root.TransformPoint(side*.35f,1-4*t+.5f*rules.Ball.Gravity*t*t,.55f-9*t);
                    rules.Ball.SampleDrive(index,target,-root.forward*9+Vector3.up*(-4+rules.Ball.Gravity*t),true);
                    p.SampleStroke(1f/fps,t,style==Technique.Block || style==Technique.Reset?ShotType.Dink:ShotType.Drive,
                        style,true,false,false);
                    var blade=pad.TransformPoint(0,.215f,0);
                    if(prev!=Vector3.zero)
                    {
                        float speed=Vector3.Distance(prev,blade)*fps;
                        if(speed>14 && index==0) Debug.LogWarning($"RAPID {style} {fps} t={t:F3} speed={speed:F2} from {root.InverseTransformPoint(prev)} to {root.InverseTransformPoint(blade)}");
                        maxSpeed=Mathf.Max(maxSpeed,speed);
                    }
                    if(f==0) maxGap=Mathf.Max(maxGap,Vector3.Distance(target,blade));
                    prev=blade;
                }
                last=-period;
            }
        }
        Debug.Log($"EXCHANGE 30 contacts maxSpeed={maxSpeed:F2} gap={maxGap:F4}");
        if(!(maxSpeed<14 && maxGap<.02f)) throw new Exception("Exchange discontinuity");
    }

    public static void Sheets()
    {
        const int w=272,h=240;
        var tile=new Texture2D(2,2);
        var sheet=new Texture2D(w*4,h*5,TextureFormat.RGB24,false);
        for(int group=0;group<3;group++)
        {
            for(int i=0;i<5;i++)
            {
                string name=feeds[5*group+i].name;
                int end=18+Mathf.RoundToInt(FinishTime(name)*30);
                for(int j=0;j<4;j++)
                {
                    string hand=j==3 && name!="Serve" && name!="Smash"?"BH":"FH";
                    int angle=j==3?0:1;
                    tile.LoadImage(File.ReadAllBytes(folder+$"p1_{name}_{hand}_{angle}.jpg"));
                    int n=j==0?14:j==1?18:end;
                    sheet.SetPixels(w*j,h*(4-i),w,h,tile.GetPixels(w*(n%6),h*(5-n/6),w,h));
                }
            }
            sheet.Apply();
            File.WriteAllBytes(folder+"group"+group+".jpg",sheet.EncodeToJPG(94));
        }
        // Sample the same timestamps for all 15 shots, without names or timing hints.
        // Left to right: 167 and 100 ms before contact, 67 and 167 ms after it.
        var order=(Feed[])feeds.Clone();
        var random=new System.Random(7241);
        for(int i=order.Length-1;i>0;i--)
        {
            int k=random.Next(i+1);
            (order[i],order[k])=(order[k],order[i]);
        }
        using var key=new StreamWriter(folder+"answers.txt");
        for(int group=0;group<3;group++)
        {
            for(int i=0;i<5;i++)
            {
                string name=order[5*group+i].name;
                key.WriteLine(name);
                tile.LoadImage(File.ReadAllBytes(folder+$"p2_{name}_FH_1.jpg"));
                int j=0;
                foreach(int n in new[]{13,15,20,23})
                    sheet.SetPixels(w*j++,h*(4-i),w,h,tile.GetPixels(w*(n%6),h*(5-n/6),w,h));
            }
            sheet.Apply();
            File.WriteAllBytes(folder+"blind"+group+".jpg",sheet.EncodeToJPG(94));
        }
        Object.DestroyImmediate(tile);
        Object.DestroyImmediate(sheet);
    }

    static float FinishTime(string name)=>name switch
    {
        "Block"=>.094f,"Reset"=>.168f,"Dink"=>.161f,"Volley"=>.116f,"SpeedUp"=>.123f,
        "Slice"=>.208f,"Topspin"=>.225f,"Serve"=>.253f,"Lob"=>.265f,"Return"=>.194f,
        "Smash"=>.218f,"ATP"=>.213f,"Erne"=>.162f,"Drop"=>.218f,_=>.238f
    };
}

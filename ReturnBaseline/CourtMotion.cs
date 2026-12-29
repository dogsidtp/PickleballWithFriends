using System.Collections.Generic;
using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Gameplay
{
    // Generic FBX rig. Rebuild each pose from bind space so rotation errors never accumulate.
    internal sealed class CourtMotion
    {
        readonly ShotCapture captures = new ShotCapture();
        float capturedWidth, windup;
        readonly Transform root, hips, chest, head, paddle;
        readonly Transform[] limbs;
        readonly Quaternion[] bind;
        readonly Vector3 restHip;
        readonly Vector3[] feet = new Vector3[2];
        Vector3 from, to, lean, contact, focus, wrist;
        Quaternion paddleFace;
        float phase, split, swing, turn, duration;
        int lead;
        ShotType stroke;
        bool stepping, compact, overhead, initialized;

        public static CourtMotion Bind(Transform root, Transform socket)
        {
            if (!socket || socket.childCount == 0) return null;
            var bones = new Dictionary<string,Transform>();
            foreach (var bone in root.GetComponentsInChildren<Transform>()) bones[bone.name] = bone;
            string[] names = { "UpperLeg_L","LowerLeg_L","Foot_L","UpperLeg_R","LowerLeg_R","Foot_R",
                "UpperArm_L","LowerArm_L","Hand_L","UpperArm_R","LowerArm_R","Hand_R","Hips","Chest","Head" };
            var joints = new Transform[names.Length];
            for (int i=0; i<names.Length; i++)
                if (!bones.TryGetValue(names[i], out joints[i])) return null;
            return new CourtMotion(root, socket.GetChild(0), joints);
        }

        CourtMotion(Transform player, Transform bat, Transform[] joints)
        {
            root = player;
            paddle = bat;
            limbs = joints;
            hips = joints[12];
            chest = joints[13];
            head = joints[14];
            restHip = hips.localPosition;
            bind = System.Array.ConvertAll(joints, t => t.localRotation);
        }

        public void Reset()
        {
            initialized = stepping = false;
            lastDrop=capturedWidth=windup=0;
            lean = Vector3.zero;
            swing = split = turn = phase = 0;
            jump=gazePitch=gaitYaw=run=sink=reach=stanceBias=braking=readiness=0;
            previousVelocity=Vector3.zero;
            toes[0]=-8; toes[1]=8;
        }

        float lastDrop;
        Vector3 release;
        public Vector3 ServeBall(float progress)
        {
            Vector3 hand=limbs[8].position+root.TransformVector(new Vector3(.06f,.01f,.045f));
            float drop=Mathf.InverseLerp(.57f,1,progress);
            if(drop==0 || lastDrop==0 || progress<lastDrop) release=hand;
            lastDrop=progress;
            if(drop==0) return hand;
            return Vector3.Lerp(release,root.TransformPoint(.34f,.81f,.46f),drop)
                   + Vector3.up*(1.19f*drop*(1-drop));
        }

        public void Split() => split = 1;

        public void Strike(Vector3 point, ShotType shot, bool volley, bool smash)
        {
            contact = root.InverseTransformPoint(point);
            stroke = shot;
            compact = shot == ShotType.Dink || (volley && !smash);
            overhead = smash;
            duration = smash ? .46f : shot==ShotType.Dink ? .29f : compact ? .205f :
                shot==ShotType.Slice ? .36f : shot==ShotType.Serve ? .49f : .425f;
            swing = 1;
        }

        float jump, gazePitch, gaitYaw, run, sink, reach, stanceBias, braking, readiness;
        Vector3 previousVelocity;
        readonly float[] toes = new float[2];

        Vector3 Rest(int i)
        {
            float s=i==0 ? -1 : 1;
            float width=Mathf.Lerp(0.276f+0.052f*readiness+capturedWidth,0.132f,run);
            var local=new Vector3(s*width+reach*0.085f,0.098f,-s*(0.044f+stanceBias*0.082f));
            return root.TransformPoint(Quaternion.Euler(0,gaitYaw,0)*local);
        }

        // Support foot stays at a court coordinate. Only the free leg tracks a new foothold.
        void Footwork(float dt, Vector3 velocity)
        {
            float speed=velocity.magnitude;
            Vector3 local=root.InverseTransformDirection(velocity);
            float ease=1-Mathf.Exp(-18*dt);
            float stop=Mathf.Clamp01(Vector3.Dot(previousVelocity-velocity,previousVelocity.normalized)/(dt*21));
            braking=Mathf.Lerp(braking,stop*Mathf.Clamp01(previousVelocity.magnitude/3),ease);
            previousVelocity=velocity;
            run=Mathf.Lerp(run,Mathf.SmoothStep(0,1,(speed-2.7f)/3.2f),ease);
            float heading=Mathf.Atan2(local.x,Mathf.Abs(local.z)+.15f)*Mathf.Rad2Deg;
            gaitYaw=Mathf.Lerp(gaitYaw,heading*run*.79f,ease);
            float period=Mathf.Lerp(.208f,.109f,Mathf.Clamp01(speed/6.5f));
            if(!stepping)
            {
                float left=Vector3.Distance(feet[0],Rest(0)),right=Vector3.Distance(feet[1],Rest(1));
                if(speed<.12f && Mathf.Max(left,right)<.085f) return;
                if(speed<.12f) lead=left>right?0:1;
                else if(Mathf.Max(left,right)<.1f) lead=local.x>0?1:0;
                from=feet[lead];
                phase=0;
                stepping=true;
            }
            phase=Mathf.Min(1,phase+dt/period);
            to=Rest(lead)+Vector3.ClampMagnitude(velocity*(period*(1.48f-phase)),.43f);
            float lift=Mathf.Sin(phase*Mathf.PI);
            float travel=Mathf.SmoothStep(0,1,phase);
            feet[lead]=Vector3.Lerp(from,to,travel)+Vector3.up*lift*Mathf.Lerp(.045f,.174f,run);
            toes[lead]=Mathf.LerpAngle(toes[lead],gaitYaw+(lead==0?-8:8)*(1-run),travel);
            if(phase>=1) {stepping=false; lead=1-lead;}
        }

        public void Pose(float dt, Vector3 velocity, PickleballBallController ball, int index, float charge, bool serve, ShotType held, float serveProgress)
        {
            for (int i=0;i<limbs.Length;i++) limbs[i].localRotation = bind[i];
            hips.localPosition = restHip;
            if (!initialized)
            {
                feet[0] = Rest(0);
                feet[1] = Rest(1);
                wrist = new Vector3(0.14f,1.16f,0.47f);
                focus = new Vector3(0,1.34f,5);
                paddleFace = root.rotation;
                initialized = true;
            }

            float smooth = 1-Mathf.Exp(-14*dt);
            lean = Vector3.Lerp(lean,root.InverseTransformDirection(velocity)/7,smooth);
            bool incoming = ball && ball.IsInPlay && ball.LastHitterIndex != index;
            Vector3 aim = incoming ? root.InverseTransformPoint(ball.Predict(Mathf.Min(0.075f,ball.TimeToLanding))) : new Vector3(0,1.3f,5);
            focus = Vector3.Lerp(focus,aim,smooth);
            float prep = incoming ? Mathf.Clamp01((4.2f-aim.z)/3.4f) : 0;
            float side = (swing > 0 ? contact.x : focus.x) < -0.1f ? -1 : 1;
            float arc = Mathf.Sin((1-swing)*Mathf.PI);
            bool soft = held==ShotType.Dink || held==ShotType.Slice;
            bool block = Mathf.Abs(root.position.z)<3.25f && ball && ball.BouncesOnCurrentSide==0;
            // Time warp the preparation to ball arrival. Never delay a live return.
            bool following=swing>0;
            float closingSpeed=Mathf.Max(1,Vector3.Dot(velocity-ball.Velocity,root.forward));
            float arrival=(root.InverseTransformPoint(ball.transform.position).z-.57f)/closingSpeed;
            if(!following && incoming) windup=Mathf.Max(windup,Mathf.Clamp01(1-arrival/.45f));
            else windup=0;
            float time=following ? 1-swing : serve ? serveProgress-1 : windup-1;
            float blend=following ? Mathf.SmoothStep(0,1,swing*2.3f) :
                serve ? Mathf.SmoothStep(0,1,serveProgress*3.5f) : Mathf.SmoothStep(0,1,windup*2);
            var sample=captures.Read(following?stroke:serve?ShotType.Serve:held,
                side<0,following?compact:block,following?overhead:aim.y>1.68f && block,time,blend);
            float mix=sample.weight;
            bool capturedServe=sample.depth && (serve || (following && stroke==ShotType.Serve));
            float service=capturedServe ? mix : 0;
            float coil=service*Mathf.SmoothStep(0,1,-time*3.5f);
            capturedWidth=Mathf.Lerp(capturedWidth,sample.stance*mix,smooth);
            float loadAmount = prep*(soft || block ? .42f : 1);
            float twist = swing>0 ? -side*arc*(compact?11:overhead?47:38) : side*loadAmount*(19+charge*25);
            if (serve) twist=32*Mathf.Sin(serveProgress*Mathf.PI);
            if(sample.depth) twist=Mathf.Lerp(twist,sample.yaw,mix*(capturedServe?.90f:.56f));
            turn = Mathf.Lerp(turn,twist,capturedServe ? 1-Mathf.Exp(-26*dt) : smooth);
            float hop = -.055f*Mathf.Sin(split*Mathf.PI*2)*Mathf.Sin(split*Mathf.PI);
            float low = Mathf.Clamp01(1.06f-(swing>0 ? contact.y : focus.y))*Mathf.Max(prep,swing);
            sink = Mathf.Lerp(sink,low,1-Mathf.Exp(-(low>sink?21:9)*dt));
            readiness = Mathf.Lerp(readiness,Mathf.Max(prep,Mathf.Max(split,swing)),smooth);
            float lateral=swing>0 ? contact.x : aim.x;
            reach=Mathf.Lerp(reach,Mathf.Clamp(lateral*1.42f,-1,1)*Mathf.Max(prep,swing),smooth);
            stanceBias=Mathf.Lerp(stanceBias,Mathf.Lerp((swing>0 ? swing : loadAmount)*side,1.55f,service),smooth);
            Footwork(dt,velocity);

            float cycle=stepping?Mathf.Sin(phase*Mathf.PI):0;
            float support=(lead==0?1:-1)*cycle;
            float bob=.028f*cycle*lean.magnitude+.006f*Mathf.Sin(Time.time*3);
            float rise=overhead && swing>0 ? swing*swing : 0;
            if(incoming && charge>0 && !soft && Mathf.Abs(root.position.z)<4 && aim.y>1.64f)
                rise=Mathf.SmoothStep(0,1,(2.1f-aim.z)/1.55f);
            jump=Mathf.Lerp(jump,rise,1-Mathf.Exp(-21*dt));
            float lift=.088f*jump;
            float shift=lean.x*.052f+reach*.107f+support*.033f*(1-run);
            float height=hop+bob-sink*.179f-.051f-.039f*readiness-.063f*braking+lift;
            float drive=lean.z*.063f+arc*.066f+sink*.06f;
            shift+=mix*sample.shift*.58f;
            shift+=.082f*coil-.042f*(service-coil);
            height-=.075f*coil;
            drive+=service*.055f-coil*.108f;
            height+=mix*sample.height;
            hips.position += root.TransformVector(new Vector3(shift,height,drive));
            float hipTurn=gaitYaw+turn*(.38f+.28f*service);
            hips.rotation = Quaternion.AngleAxis(hipTurn,root.up)*hips.rotation;
            float pitch=lean.z*12+sink*25+braking*9+readiness*5-lift*130;
            float bank=-lean.x*12-reach*12;
            bank=Mathf.Lerp(bank,sample.bank,mix*.55f);
            if(sample.depth) pitch=Mathf.Lerp(pitch,sample.pitch,mix*.54f);
            chest.rotation=root.rotation*Quaternion.Euler(pitch,turn+gaitYaw*.34f,bank)
                *Quaternion.Inverse(root.rotation)*Quaternion.AngleAxis(-hipTurn,root.up)*chest.rotation;
            float gaze=Mathf.Atan2(focus.x,Mathf.Max(1.25f,focus.z))*Mathf.Rad2Deg;
            float gazeDown=incoming?Mathf.Atan2(1.34f-focus.y,Mathf.Max(.9f,focus.z))*Mathf.Rad2Deg:0;
            gazePitch=Mathf.Lerp(gazePitch,Mathf.Clamp(gazeDown,-19,16),smooth);
            head.rotation=root.rotation*Quaternion.Euler(gazePitch-pitch*.7f,
                Mathf.Clamp(gaze,-43,43)-turn*.8f-gaitYaw*.25f,-bank*.7f)*Quaternion.Inverse(root.rotation)*head.rotation;
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                var yaw=Quaternion.AngleAxis(toes[i],Vector3.up);
                Vector3 pole=root.TransformDirection(yaw*new Vector3(sign*.31f,0,1));
                float heel=stepping && i==lead ? cycle*run*30 : 0;
                float push=i==1 ? (service-coil)*.048f : 0;
                heel+=push*390;
                Solve(i*3,feet[i]+Vector3.up*(Mathf.Max(0,hop)+lift+push),pole);
                limbs[i*3+2].rotation=root.rotation*yaw*Quaternion.Euler(heel,0,0)
                    *Quaternion.Inverse(root.rotation)*Quaternion.AngleAxis(-hipTurn,root.up)*limbs[i*3+2].rotation;
            }

            Vector3 ready = serve ? new Vector3(0.32f,0.81f,0.38f) : new Vector3(0.12f,1.16f,0.49f);
            Vector3 load = new Vector3(side*0.49f,Mathf.Clamp(focus.y,0.69f,1.6f),0.32f-charge*0.22f);
            if (block || soft) load=new Vector3(side*.34f,Mathf.Clamp(focus.y,.58f,1.46f),.44f);
            if (held==ShotType.Lob) load.y=.63f;
            if (focus.y>1.72f && !soft && incoming) load=new Vector3(.38f,1.77f,.11f);
            Vector3 goal = Vector3.Lerp(ready,load,prep);
            if (!serve) goal+=new Vector3(.13f,-.13f,-.18f)*run*(1-prep);
            if (incoming && charge > 0)
            {
                // Start the forward swing before the physics hit, including low returns.
                float closing = Vector3.Dot(velocity-ball.Velocity, root.forward);
                float until = (root.InverseTransformPoint(ball.transform.position).z-0.57f)/Mathf.Max(1,closing);
                if (until < 0.17f && until > -0.08f)
                {
                    var strike = root.InverseTransformPoint(ball.Predict(Mathf.Max(0,until)));
                    goal = Vector3.Lerp(goal,strike,Mathf.SmoothStep(0,1,1-until/0.17f));
                }
            }
            if (swing > 0)
            {
                Vector3 finish = new Vector3(-side*.34f,1.38f,.44f);
                if (compact) finish=contact+new Vector3(-side*.13f,.13f,.1f);
                if (stroke==ShotType.Dink) finish=contact+new Vector3(-side*.09f,.29f,.16f);
                if (stroke==ShotType.Slice) finish=new Vector3(side*.21f,.68f,.64f);
                if (stroke==ShotType.Lob || stroke==ShotType.Serve) finish=new Vector3(-.19f,1.59f,.43f);
                if (overhead) finish=new Vector3(-.28f,.79f,.5f);
                goal = Vector3.Lerp(Vector3.Lerp(contact,finish,Mathf.SmoothStep(0,1,(1-swing)*2.55f)),ready,
                    Mathf.SmoothStep(0,1,1-2*swing));
            }
            if(serve)
            {
                float loadArc=Mathf.Sin(serveProgress*Mathf.PI);
                goal=new Vector3(.34f+.25f*loadArc,.81f-.14f*loadArc,.46f-.39f*loadArc);
            }
            // Leave the paddle to IK in the immediate contact window.
            float free=Mathf.SmoothStep(0,1,(Mathf.Abs(time)-.055f)*4.5f);
            goal=sample.Adapt(goal,sample.right,free*.69f);
            if(capturedServe)
            {
                // Offsets are grip to paddle centre. Preserve the measured low-to-high arc
                // but constrain the final approach to the live ball in court space.
                Vector3 path=sample.right;
                path.x+=time<0?.19f:-.045f;
                path.y+=time<0?-.17f:.19f;
                path.z+=time<0?.035f:-.08f;
                if(time>0)
                {
                    float across=Mathf.SmoothStep(0,1,time*3);
                    path.z=Mathf.Max(path.z,.53f*across);
                    path.x-=.085f*across;
                    path.y=Mathf.Min(path.y,1.43f);
                }
                float entry=Mathf.SmoothStep(0,1,(time+1)*4);
                float lockToBall=1-Mathf.SmoothStep(0,1,Mathf.Abs(time)/.24f);
                path=Vector3.Lerp(path,new Vector3(.34f,.81f,.46f),lockToBall);
                goal=Vector3.Lerp(goal,path,entry*service);
            }
            float response=capturedServe ? (time==0 ? 260 : 42) : swing>.8f ? 64 : 24;
            wrist = Vector3.Lerp(wrist,goal,1-Mathf.Exp(-response*dt));
            // Roll the paddle through the side of the body instead of flipping at waist level.
            float angle=Mathf.Lerp(137,12,Mathf.InverseLerp(.48f,1.15f,wrist.y));
            angle+=Mathf.Clamp((Mathf.Abs(wrist.x)-.14f)*65,0,32);
            float roll=angle*Mathf.Deg2Rad*Mathf.Clamp(wrist.x/.12f,-1,1);
            if(capturedServe)
            {
                float through=Mathf.SmoothStep(0,1,(time+.025f)*3.4f);
                roll=Mathf.Lerp(roll,Mathf.Lerp(1.91f,-.65f,through),service);
            }
            Vector3 up=new Vector3(Mathf.Sin(roll),Mathf.Cos(roll),.12f);
            float open = swing>0 ? (stroke==ShotType.Slice ? .42f : stroke==ShotType.Lob ? .58f :
                overhead ? -.38f : compact ? .25f : -.09f) : .13f;
            Quaternion face = root.rotation * Quaternion.LookRotation(new Vector3(-.16f*wrist.x,open,1),up);
            paddleFace = Quaternion.Slerp(paddleFace,face,1-Mathf.Exp(-(swing > 0.8f ? 55 : 22)*dt));
            Quaternion hand = paddleFace * Quaternion.Inverse(paddle.rotation) * limbs[11].rotation;
            Vector3 grip = Quaternion.Inverse(limbs[11].rotation)*(paddle.TransformPoint(0,0.215f,0)-limbs[11].position);
            var poleArm=new Vector3(.7f,-1,-.45f);
            poleArm.x+=Mathf.Clamp(sample.elbow.x,-.5f,.5f)*mix;
            poleArm.y+=Mathf.Clamp(sample.elbow.y,-.25f,.45f)*mix;
            Solve(9,root.TransformPoint(wrist)-hand*grip,root.TransformDirection(poleArm));
            limbs[11].rotation = hand;
            Vector3 counter=new Vector3(-.225f-.15f*reach-.13f*arc,1.06f-sink*.24f,.4f-arc*.22f);
            counter+=new Vector3(-.09f,-.12f,support*.195f)*run*(1-prep);
            if (overhead && swing>0) counter.y-=arc*.24f;
            if (incoming && focus.y>1.7f) counter.y+=prep*.35f;
            counter=sample.Adapt(counter,sample.left,.72f);
            if(capturedServe)
                counter=Vector3.Lerp(counter,sample.left,service*.87f);
            if(serve && capturedServe)
                counter.z=Mathf.Max(counter.z,.32f*Mathf.SmoothStep(0,1,serveProgress*3));
            if(serve && !capturedServe) counter=Vector3.Lerp(new Vector3(.075f,1.02f,.42f),counter,Mathf.SmoothStep(0,1,(serveProgress-.56f)*2.3f));
            Vector3 guiding=limbs[11].position+root.TransformVector(new Vector3(-.048f,.064f,.01f));
            float twoHands=Mathf.SmoothStep(0,1,(-lateral-.1f)*3)*Mathf.Max(prep,swing);
            Solve(6,Vector3.Lerp(root.TransformPoint(counter),guiding,twoHands),
                root.TransformDirection(-.8f,-1,-.35f));
            swing = Mathf.Max(0,swing-dt/Mathf.Max(duration,0.1f));
            split = Mathf.Max(0,split-dt/0.24f);
        }

        // Analytic two-bone IK with a fixed bend plane and no bone stretching.
        void Solve(int i, Vector3 target, Vector3 pole)
        {
            Transform a=limbs[i], b=limbs[i+1], c=limbs[i+2];
            Quaternion orientation = c.rotation;
            float u=Vector3.Distance(a.position,b.position), v=Vector3.Distance(b.position,c.position);
            Vector3 dir = target-a.position;
            float d = Mathf.Clamp(dir.magnitude,Mathf.Abs(u-v)+0.005f,u+v-0.002f);
            dir.Normalize();
            float x = (u*u-v*v+d*d)/(2*d);
            Vector3 elbow = dir*x+Vector3.ProjectOnPlane(pole,dir).normalized*Mathf.Sqrt(Mathf.Max(0,u*u-x*x));
            a.rotation = Quaternion.FromToRotation(b.position-a.position,elbow)*a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position-b.position,dir*d-elbow)*b.rotation;
            c.rotation = orientation;
        }
    }
}

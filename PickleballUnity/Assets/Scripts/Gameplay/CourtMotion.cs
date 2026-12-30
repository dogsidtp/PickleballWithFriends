using System.Collections.Generic;
using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Gameplay
{
    // Generic FBX rig. Rebuild each pose from bind space so rotation errors never accumulate.
    internal sealed partial class CourtMotion
    {
        readonly ShotCapture captures = new ShotCapture();
        float side=1, roll, guide, clock;
        readonly Transform root, hips, chest, head, paddle;
        readonly Transform[] limbs;
        readonly Quaternion[] bind;
        readonly Transform[] hinges=new Transform[4];
        readonly Vector3 restHip;
        readonly Vector3[] feet = new Vector3[2];
        Vector3 from, lean, contact, focus, wrist;
        Quaternion paddleFace;
        Quaternion transitionFace;
        Vector3 transitionBlade, transitionHip;
        float transitionLeft, transitionDuration;
        float phase, split, swing, turn, duration;
        int lead;
        ShotType stroke;
        Technique played;
        public bool OutsideLine(float sign)
        {
            float edge=CourtConstants.HalfWidth+.095f;
            return initialized && feet[0].x*sign>edge && feet[1].x*sign>edge &&
                   feet[0].y<.126f && feet[1].y<.126f;
        }
        bool returnSwing, committed;
        bool stepping, compact, overhead, initialized;
#if UNITY_EDITOR
        public bool IsSupport(int i)=>!stepping || lead!=i;
#endif

        public static CourtMotion Bind(Transform root, Transform socket)
        {
            if (!socket || socket.childCount == 0) return null;
            var bones = new Dictionary<string,Transform>();
            foreach (var bone in root.GetComponentsInChildren<Transform>()) bones[bone.name] = bone;
            string[] names = { "UpperLeg_L","LowerLeg_L","Foot_L","UpperLeg_R","LowerLeg_R","Foot_R",
                "UpperArm_L","LowerArm_L","Hand_L","UpperArm_R","LowerArm_R","Hand_R","Hips","Chest","Head","Spine","Neck","Shoulder_L","Shoulder_R" };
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
            for(int i=0;i<2;i++)
                legSpan[i]=Vector3.Distance(joints[3*i].position,joints[3*i+1].position)
                    +Vector3.Distance(joints[3*i+1].position,joints[3*i+2].position)-.014f;
            bind = System.Array.ConvertAll(joints, t => t.localRotation);
            // Extra deformation bones keep the inside of the knee/elbow from
            // collapsing when the forearm or shin folds back on the upper limb.
            for(int i=0;i<hinges.Length;i++)
            {
                Transform upper=joints[3*i], lower=joints[3*i+1];
                string name=lower.name+"_Bend";
                var joint=upper.Find(name);
                if(!joint)
                {
                    joint=new GameObject(name).transform;
                    joint.SetParent(upper,false);
                    joint.localPosition=lower.localPosition;
                    joint.localRotation=lower.localRotation;
                }
                hinges[i]=joint;
            }
        }

        public void Reset()
        {
            initialized = stepping = committed = false;
            transitionLeft=0;
            lastDrop=roll=guide=clock=supportDrop=0;
            side=1;
            lead=0;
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

        public void Strike(Vector3 point, ShotType shot, bool volley, bool smash, bool returning = false, Technique technique=Technique.None)
        {
            if(smash || shot==ShotType.Serve) side=1;
            else if(!committed) side=root.InverseTransformPoint(point).x<-.08f ? -1 : 1;
            committed=false;
            transitionLeft=0;
            returnSwing = returning;
            contact = root.InverseTransformPoint(point);
            stroke = shot;
            compact = shot == ShotType.Dink || (volley && !smash);
            overhead = smash;
            played=technique;
            duration=Timing.For(Resolve(shot,technique,volley,smash,returning)).total;
            swing = 1;
        }

        float jump, gazePitch, gaitYaw, run, sink, reach, stanceBias, braking, readiness;
        Vector3 previousVelocity;
        readonly float[] toes = new float[2];

        readonly float[] legSpan=new float[2];
        readonly Vector3[] ankleGoal=new Vector3[2];
        readonly Quaternion[] shoePose=new Quaternion[2];
        static readonly Vector3 Toe=new Vector3(0,-.093f,.191f);
        float stepYaw, supportDrop;
        Vector3 Rest(int i)
        {
            float s=i==0 ? -1 : 1;
            float width=Mathf.Lerp(.239f+.055f*readiness,.117f,run);
            var local=new Vector3(s*width+reach*.052f,.094f,-s*(.022f+stanceBias*.113f));
            return root.TransformPoint(Quaternion.Euler(0,gaitYaw,0)*local);
        }

        void Footwork(float dt,Vector3 velocity,bool planted)
        {
            float speed=velocity.magnitude;
            Vector3 local=root.InverseTransformDirection(velocity);
            float ease=1-Mathf.Exp(-18*dt);
            float stop=Mathf.Clamp01(Vector3.Dot(previousVelocity-velocity,previousVelocity.normalized)/(dt*21));
            braking=Mathf.Lerp(braking,stop*Mathf.Clamp01(previousVelocity.magnitude/3),ease);
            previousVelocity=velocity;
            run=Mathf.Lerp(run,Ease((speed-2.8f)/2.7f),ease);
            float heading=Mathf.Atan2(local.x,Mathf.Abs(local.z)+.15f)*Mathf.Rad2Deg;
            gaitYaw=Mathf.Lerp(gaitYaw,heading*run*.82f,ease);
            // Keep short shuffles square to the net. Turn the hips into a crossover
            // at a run. The outside foot takes the longer braking step.
            float period=Mathf.Lerp(.169f,.088f,Mathf.Clamp01(speed/5.9f));
            if(!stepping)
            {
                float left=Vector3.Distance(feet[0],Rest(0)),right=Vector3.Distance(feet[1],Rest(1));
                if(speed<.12f && (planted || Mathf.Max(left,right)<.071f)) return;
                if(speed<.12f) lead=left>right?0:1;
                else if(Mathf.Max(left,right)<.075f) lead=local.x>0?1:0;
                from=feet[lead];
                stepYaw=toes[lead];
                phase=0;
                stepping=true;
            }
            phase=Mathf.Min(1,phase+dt/period);
            float sign=lead==0?-1:1;
            float travel=Ease(phase);
            float anticipation=period*(1.48f-phase)*(1-.62f*braking);
            Vector3 plant=Rest(lead)+Vector3.ClampMagnitude(velocity*anticipation,.48f);
            // Stagger the trailing shoe along the court during fast lateral travel.
            plant+=root.forward*(sign*Mathf.Clamp(local.x/4,-1,1)*.054f*Ease((speed-2.35f)/1.4f));
            if(sign*local.x>0) plant+=root.right*(sign*.058f*braking);
            // Keep an open base in a shuffle. Only cross once the hips turn into a run.
            float clearance=.193f*(1-Ease((speed-2.4f)/1.3f));
            float gap=sign*Vector3.Dot(plant-feet[1-lead],root.right);
            if(gap<clearance && clearance>0)
                plant+=root.right*(sign*(clearance-gap));
            float stride=Vector3.Distance(from,plant);
            float height=Mathf.Lerp(.024f,.075f,Mathf.Clamp01(stride))+.075f*run;
            feet[lead]=Vector3.Lerp(from,plant,travel)+Vector3.up*(Mathf.Sin(phase*Mathf.PI)*height);
            toes[lead]=Mathf.LerpAngle(stepYaw,gaitYaw+stanceBias*13+sign*(11-9*run),travel);
            if(phase>=1) { stepping=false; lead=1-lead; }
        }

        void PlantLegs(float dt,Quaternion baseHip,float cycle,float pushOff,float elevation)
        {
            Quaternion frame=root.rotation;
            float lower=0;
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                bool free=stepping && lead==i;
                float push=sign==side ? pushOff*(1-run) : 0;
                Quaternion neutral=Quaternion.Euler(0,toes[i],0);
                Quaternion shoe=neutral*Quaternion.Euler(push*16+(free?cycle*run*25:0),-sign*push*16,0);
                // Rotate around the ball of the foot instead of translating the shoe.
                Vector3 goal=feet[i]+frame*(neutral*Toe-shoe*Toe)+Vector3.up*elevation;
                ankleGoal[i]=goal;
                shoePose[i]=shoe;
                Vector3 delta=limbs[3*i].position-goal;
                float available=legSpan[i]*legSpan[i]-delta.x*delta.x-delta.z*delta.z;
                lower=Mathf.Max(lower,delta.y-Mathf.Sqrt(Mathf.Max(0,available)));
            }
            // Flex the legs before a planted foot gets dragged by the hip.
            supportDrop=Mathf.Max(Mathf.Min(.16f,lower),supportDrop*Mathf.Exp(-13*dt));
            hips.position-=Vector3.up*supportDrop;
            for(int i=0;i<2;i++)
            {
                int j=i*3;
                var pole=frame*Quaternion.Euler(0,toes[i],0)*new Vector3(i==0?-.14f:.14f,0,1);
                Solve(j,ankleGoal[i],pole);
                limbs[j+2].rotation=frame*shoePose[i]*Quaternion.Inverse(baseHip)*Quaternion.Inverse(frame)*limbs[j+2].rotation;
            }
        }

        static float Ease(float t)=>Mathf.SmoothStep(0,1,t);

        static Vector3 Cubic(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {
            float u=1-t;
            return u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;
        }

        // Match the blade velocity at the join. The entry eases out of the unit
        // turn and the exit slows to a stop above the opposite shoulder.
        Vector3 DriveArc(Vector3 set,Vector3 hit,Vector3 finish,float forward,float through,bool follow)
        {
            Vector3 tangent=new Vector3(-side*2.9f,Mathf.Lerp(4.6f,1.4f,Mathf.InverseLerp(.35f,1.25f,hit.y)),side<0?4.25f:5.5f);
            if(follow)
                return Cubic(hit,hit+tangent*(duration*.44f/3),finish,finish,through);
            Vector3 drop=set+new Vector3((side>0?.073f:.012f)*side,0,.04f);
            drop.y=Mathf.Max(.25f,hit.y-.17f);
            float u=forward*forward*(1.5f-.5f*forward);
            return Cubic(set,drop,hit-tangent*(.175f/4.5f),hit,u);
        }

        // Find the time at the strike plane, accounting for deceleration at the bounce.
        float Arrival(PickleballBallController ball, Vector3 velocity)
        {
            float speed=Mathf.Max(1,Vector3.Dot(velocity-ball.Velocity,root.forward));
            float t=(root.InverseTransformPoint(ball.transform.position).z-.55f)/speed;
            if(t<=0 || t>.65f || ball.BouncesOnCurrentSide>0 || t<=ball.TimeToLanding) return Mathf.Max(0,t);
            float lo=t, hi=.85f;
            for(int i=0;i<7;i++)
            {
                float mid=(lo+hi)*.5f;
                if(root.InverseTransformPoint(ball.Predict(mid)-velocity*mid).z>.55f) lo=mid;
                else hi=mid;
            }
            return hi;
        }

        public void Pose(float dt, Vector3 velocity, PickleballBallController ball, int index, float charge, bool serve, ShotType held, float serveProgress, bool receiving, Technique preparing=Technique.None)
        {
            if (!initialized)
            {
                feet[0] = Rest(0);
                feet[1] = Rest(1);
                if(velocity.sqrMagnitude>.1f)
                {
                    lead=Vector3.Dot(velocity,root.right)>0 ? 1 : 0;
                    Vector3 stagger=Vector3.ClampMagnitude(velocity*.038f,.127f);
                    feet[lead]-=stagger;
                    feet[1-lead]+=stagger;
                }
                wrist = new Vector3(.105f,1.16f,.456f);
                focus = new Vector3(0,1.34f,5);
                paddleFace = root.rotation;
                initialized = true;
            }

            float smooth = 1-Mathf.Exp(-14*dt);
            lean = Vector3.Lerp(lean,root.InverseTransformDirection(velocity)/7,smooth);
            bool incoming = ball && ball.IsInPlay && ball.LastHitterIndex != index;
            Vector3 aim = incoming ? root.InverseTransformPoint(ball.Predict(Mathf.Min(0.075f,ball.TimeToLanding))) : new Vector3(0,1.3f,5);
            focus = Vector3.Lerp(focus,aim,smooth);
            clock+=dt;
            bool following=swing>0;
            bool returning=receiving && incoming && ball.CurrentShot==ShotType.Serve && charge>0;
            float eta=returning ? Mathf.Max(0,ball.ReturnETA) : incoming ? Arrival(ball,velocity) : 1;
            // Blend from the previous finish into the next set. Spend at most
            // two thirds of the remaining flight on this change of direction.
            if(incoming && following && (swing<.54f || eta<.175f))
            {
                transitionBlade=wrist=root.InverseTransformPoint(paddle.TransformPoint(0,.215f,0));
                transitionFace=paddleFace=paddle.rotation;
                transitionHip=hips.localPosition;
                transitionLeft=transitionDuration=Mathf.Clamp(eta*.66f,.035f,.135f);
                swing=0;
                following=false;
            }
            float change=transitionLeft>0 ? Ease(1-transitionLeft/transitionDuration) : 1;
            transitionLeft=Mathf.Max(0,transitionLeft-dt);
            for(int i=0;i<limbs.Length;i++) limbs[i].localRotation=bind[i];
            hips.localPosition=restHip;
            Vector3 hit=following ? contact : serve ? new Vector3(.34f,.81f,.46f) :
                incoming ? root.InverseTransformPoint(ball.Predict(Mathf.Min(.55f,eta))-velocity*Mathf.Min(.16f,eta)) : wrist;
            ShotType shot=following ? stroke : serve ? ShotType.Serve : held;
            Technique style=following ? played : preparing;
            bool smash=following ? overhead : incoming && hit.y>=1.68f && Mathf.Abs(root.position.z)<=4 &&
                shot!=ShotType.Dink && style==Technique.None;
            bool volley=following ? compact : incoming && !returning && ball.BouncesOnCurrentSide==0 && eta<ball.TimeToLanding;
            if(!incoming) committed=false;
            if(!following)
            {
                if(serve || smash) side=1;
                else if(incoming && !committed)
                {
                    if(hit.x<-.14f || hit.x>-.025f || eta>.4f) side=hit.x<-.08f ? -1 : 1;
                    committed=eta<=.18f;
                }
            }
            Form kind=Resolve(shot,style,volley,smash,following ? returnSwing : returning);
            var timing=Timing.For(kind);
            var path=SwingPath.Select(kind,side,hit);
            bool drive=kind==Form.Drive;
            bool guided=side<0 && (drive || kind==Form.Topspin || kind==Form.Return);
            float load=serve ? Ease(serveProgress/.61f) : incoming ?
                Ease((timing.prepare-eta)/(drive?.31f:timing.prepare-timing.entry)) : 0;
            float forward=serve ? Mathf.Clamp01((serveProgress-.61f)/.39f) : Mathf.Clamp01(1-eta/timing.entry);
            float progress=following ? 1-swing : 0;
            float through=Mathf.Clamp01(progress*timing.total/timing.exit);
            float releaseAt=drive?.46f:timing.exit/timing.total+.036f;
            float recover=Ease((progress-releaseAt)/(1-releaseAt));
            float active=following ? 1-recover : load;
            float coil=following ? 0 : load*(1-Ease(forward*1.15f));
            float unwind=Ease(through)*(1-recover);
            float impact=following ? 1-Ease(through) : Ease(forward);
            float low=Mathf.InverseLerp(1.03f,.23f,hit.y);
            float landing=smash && following ? Ease((through-.49f)*2)*(1-recover) : 0;
            var weightShift=Transfer.For(kind,coil,impact,unwind,active,low,landing);
            float depth=low*Mathf.Max(active*.77f,impact);
            var sample=captures.Read(shot,side<0,volley,smash,following ? progress : serve ? serveProgress-1 : -eta/.52f,active);
            float turnGoal=side*(path.coil*coil-path.unwind*unwind);
            if(side<0 && !smash) turnGoal-=(guided?24:16)*impact;
            turn=Mathf.Lerp(turn,turnGoal,1-Mathf.Exp(-28*dt));
            sink=Mathf.Lerp(sink,depth,1-Mathf.Exp(-(depth>sink?23:10)*dt));
            readiness=Mathf.Lerp(readiness,Mathf.Max(split,active),smooth);
            reach=Mathf.Lerp(reach,Mathf.Clamp(hit.x*1.9f,-1,1)*active,smooth);
            stanceBias=Mathf.Lerp(stanceBias,side*active*weightShift.stagger,smooth);
            // Avoid starting a repositioning step while anchored at the line
            // or in midair. A moving player still completes the normal stride.
            bool anchored=(kind==Form.Erne || smash || kind==Form.Block || kind==Form.Volley) &&
                (following ? recover<.18f : eta<.205f);
            Footwork(dt,velocity,anchored);

            float cycle=stepping ? Mathf.Sin(phase*Mathf.PI) : 0;
            float support=(lead==0?1:-1)*cycle;
            float hop=-.044f*Mathf.Sin(split*Mathf.PI*2)*Mathf.Sin(split*Mathf.PI);
            float flight=smash ? (following?1-Ease(through*1.45f):Ease((forward-.22f)/.71f)) : 0;
            jump=Mathf.Lerp(jump,flight,1-Mathf.Exp(-34*dt));
            float lift=.094f*jump;
            float shift=lean.x*.047f+reach*.105f+support*.022f*(1-run)
                +side*(.05f*coil-.065f*unwind)+sample.shift*sample.weight*.12f;
            float height=hop+lift+.02f*cycle*lean.magnitude+.005f*Mathf.Sin(clock*3)-.037f*impact*low;
            height-=.048f+.037f*readiness+.044f*braking+.221f*sink+.03f*coil;
            if(guided) height-=.065f*low*impact;
            height+=weightShift.rise;
            shift+=side*weightShift.lateral;
            float advance=weightShift.advance+lean.z*.057f-.058f*coil+.075f*unwind+.056f*impact;
            if(returning || (following && returnSwing)) height-=.03f*impact;
            hips.position+=root.TransformVector(new Vector3(shift,height,advance));
            if(change<1) hips.localPosition=Vector3.Lerp(transitionHip,hips.localPosition,change);

            // Distribute torso rotation through the pelvis, lumbar and thoracic joints.
            float yaw=turn+gaitYaw*.36f;
            float pelvis=gaitYaw*.78f+turn*.43f-side*impact*8;
            if(drive)
            {
                // Start unwinding at the pelvis while the shoulders are still loaded.
                float opening=following ? 1 : Ease((forward-.04f)*1.6f);
                pelvis=gaitYaw*.71f+side*(path.coil*.44f*coil-path.unwind*.49f*unwind
                    -13*opening*(1-through)-11*impact);
                if(side<0) pelvis-=12*impact;
            }
            float pitch=weightShift.pitch+lean.z*9+sink*23+braking*7+readiness*4-jump*13;
            float bank=side*weightShift.bank-lean.x*8-reach*9;
            Quaternion frame=root.rotation;
            Quaternion body=Quaternion.Euler(pitch,yaw,bank);
            Quaternion waist=Quaternion.Euler(pitch*.53f,Mathf.Lerp(pelvis,yaw,.53f),bank*.5f);
            Quaternion baseHip=Quaternion.Euler(0,pelvis,0);
            void Rotate(Transform bone,Quaternion delta)
            {
                bone.rotation=frame*delta*Quaternion.Inverse(frame)*bone.rotation;
            }
            Rotate(hips,baseHip);
            Rotate(limbs[15],waist*Quaternion.Inverse(baseHip));
            Rotate(chest,body*Quaternion.Inverse(waist));
            float gaze=Mathf.Atan2(focus.x,Mathf.Max(1.25f,focus.z))*Mathf.Rad2Deg;
            float down=incoming ? Mathf.Atan2(1.32f-focus.y,Mathf.Max(.9f,focus.z))*Mathf.Rad2Deg : 0;
            gazePitch=Mathf.Lerp(gazePitch,Mathf.Clamp(down,-20,23),smooth);
            var look=Quaternion.Euler(gazePitch,Mathf.Clamp(gaze,yaw-59,yaw+59),bank*.18f);
            var neck=Quaternion.Slerp(body,look,.48f);
            Rotate(limbs[16],neck*Quaternion.Inverse(body));
            Rotate(head,look*Quaternion.Inverse(neck));

            PlantLegs(dt,baseHip,cycle,weightShift.push*unwind,Mathf.Max(0,hop)+lift);

            Vector3 ready=new Vector3(.105f,1.16f,.456f);
            ready+=new Vector3(.23f,-.19f,-.19f+support*.12f)*run;
            if(serve) ready=new Vector3(.37f,.82f,.45f);
            Vector3 goal=Vector3.Lerp(ready,path.set,load);
            if(following || forward>0)
            {
                Vector3 arc=drive ? DriveArc(path.set,hit,path.finish,forward,through,following)
                    : path.Arc(timing,hit,forward,through,following);
                goal=Vector3.Lerp(arc,ready,recover);
                if(drive || kind==Form.Topspin || kind==Form.Serve || kind==Form.Lob)
                    goal+=new Vector3(0,-.17f,.094f)*(4*recover*(1-recover));
            }
            float lockWeight=following ? 1-recover : Ease(forward);
            if(change<1) goal=Vector3.Lerp(transitionBlade,goal,change);
            wrist=Vector3.Lerp(wrist,goal,Mathf.Lerp(1-Mathf.Exp(-27*dt),1,lockWeight));
            float setRoll=path.setRoll;
            float desired=following ? Mathf.Lerp(path.roll,path.finishRoll,Ease(through)) :
                Mathf.Lerp(setRoll,path.roll,Ease(forward));
            roll=Mathf.Lerp(roll,Mathf.Lerp(-8,desired,active),Mathf.Lerp(smooth,1,lockWeight));
            var up=Quaternion.AngleAxis(-roll,Vector3.forward)*Vector3.up;
            float open=Mathf.Lerp(.12f,path.open,active);
            float sweep=side*(coil*Mathf.Min(48,path.coil*1.12f)-unwind*Mathf.Min(54,path.unwind*1.4f));
            if(kind==Form.Smash) sweep*=.53f;
            if(kind==Form.ATP) sweep-=side*13*impact;
            if(kind==Form.Topspin)
            {
                open-=.17f*unwind;
                sweep+=side*18*Mathf.Sin(through*Mathf.PI);
            }
            if(kind==Form.Reset) open+=.108f*unwind;
            var face=frame*Quaternion.Euler(0,sweep,0)*Quaternion.LookRotation(new Vector3(0,open,1),up);
            if(change<1) face=Quaternion.Slerp(transitionFace,face,change);
            paddleFace=Quaternion.Slerp(paddleFace,face,Mathf.Lerp(1-Mathf.Exp(-25*dt),1,lockWeight));

            // Clavicles follow the reach before the arm chains solve. Keep grip offsets rigid.
            Rotate(limbs[18],body*Quaternion.Euler(0,-17*impact-12*unwind,smash?24*active:5*unwind)*Quaternion.Inverse(body));
            Rotate(limbs[17],body*Quaternion.Euler(0,12*active+(guided?20*impact:0),0)*Quaternion.Inverse(body));
            Quaternion hand=paddleFace*Quaternion.Inverse(paddle.rotation)*limbs[11].rotation;
            Vector3 grip=Quaternion.Inverse(limbs[11].rotation)*(paddle.TransformPoint(0,.215f,0)-limbs[11].position);
            Vector3 blade=root.TransformPoint(wrist);
            Vector3 line=blade-limbs[9].position;
            float span=Vector3.Distance(limbs[9].position,limbs[10].position)
                      +Vector3.Distance(limbs[10].position,limbs[11].position)-.006f;
            float d=line.magnitude,length=grip.magnitude;
            if(d>.001f && length>.001f)
            {
                // Soften extension near full reach: a small wrist adjustment avoids
                // the abrupt elbow snap of a hard IK distance clamp.
                float desiredSpan=span;
                if(drive)
                {
                    float stretch=(line-hand*grip).magnitude;
                    float extra=Mathf.Max(0,stretch-(span-.085f));
                    desiredSpan=span-.085f+.085f*(1-Mathf.Exp(-extra/.085f));
                    desiredSpan=Mathf.Max(desiredSpan,d-length);
                }
                float cosine=(d*d+length*length-desiredSpan*desiredSpan)/(2*d*length);
                float limit=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
                Vector3 axis=hand*grip;
                float correction=Vector3.Angle(axis,line)-limit;
                if(correction>0)
                {
                    var delta=Quaternion.FromToRotation(axis,line);
                    float weight=drive?Mathf.Max(impact,.84f*active):Mathf.Max(impact,.56f*active);
                    hand=Quaternion.RotateTowards(Quaternion.identity,delta,correction*weight)*hand;
                }
            }
            // A low two-handed drive also has to fit the left shoulder's reach.
            // Roll the grip toward that shoulder while preserving the blade centre.
            if(guided && impact>0)
            {
                var offset=grip-Quaternion.Inverse(limbs[11].rotation)*paddle.up*.082f;
                Vector3 toBlade=blade-frame*Vector3.right*.029f-limbs[6].position;
                float reachL=Vector3.Distance(limbs[6].position,limbs[7].position)
                    +Vector3.Distance(limbs[7].position,limbs[8].position)-.006f;
                Vector3 axis=hand*offset;
                float cos=(toBlade.sqrMagnitude+axis.sqrMagnitude-reachL*reachL)/
                    Mathf.Max(.0001f,2*axis.magnitude*toBlade.magnitude);
                float delta=Vector3.Angle(axis,toBlade)-Mathf.Acos(Mathf.Clamp(cos,-1,1))*Mathf.Rad2Deg;
                if(delta>0)
                {
                    var candidate=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(axis,toBlade),
                        Mathf.Min(delta,20)*impact)*hand;
                    float reserve=span-(line-candidate*grip).magnitude;
                    hand=Quaternion.Slerp(hand,candidate,Ease(reserve/.035f));
                }
            }
            Vector3 elbow=new Vector3(.88f,-.82f,-.53f);
            if(smash) elbow=Vector3.Lerp(elbow,new Vector3(1,.15f,-.83f),coil+impact);
            if(kind==Form.Slice) elbow=Vector3.Lerp(elbow,new Vector3(1,-.4f,-.72f),coil);
            if(kind==Form.Block || kind==Form.Reset) elbow.x-=.41f*active;
            elbow+=Vector3.ClampMagnitude(sample.elbow,.28f)*sample.weight*.4f;
            Vector3 gripGoal=blade-hand*grip;
            if(drive)
            {
                // Keep some bend during takeback and through the drop. Release
                // the reserve gradually only when a distant ball requires it.
                Vector3 arm=gripGoal-limbs[9].position;
                float demand=Ease((new Vector2(hit.x,hit.z).magnitude-.73f)/.18f);
                float strength=following ? 1-Ease(through*2) : Ease(forward);
                float reserve=Mathf.Lerp(.425f,.47f,low);
                float radius=Mathf.Lerp(.465f,Mathf.Lerp(reserve,span+.004f,demand),strength);
                float margin=.038f;
                float excess=Mathf.Max(0,arm.magnitude-radius+margin);
                float soft=radius-margin*Mathf.Exp(-excess/margin);
                float meet=following ? 1-Ease(through*4) : Ease((forward-.89f)/.11f);
                float max=Mathf.Lerp(soft,span+.004f,meet);
                gripGoal=limbs[9].position+Vector3.ClampMagnitude(arm,max);
            }
            Solve(9,gripGoal,frame*elbow);
            limbs[11].rotation=hand;

            Vector3 balance=new Vector3(-.19f,1.065f,.46f);
            balance+=new Vector3(-.065f,-.19f,-.22f-support*.21f)*run*(1-active);
            Vector3 counter=new Vector3(-.44f,.97f-.15f*sink,.42f);
            if(side<0) counter=Vector3.Lerp(counter,new Vector3(-.26f,.89f,.5f),unwind);
            if(side>0) counter=Vector3.Lerp(counter,new Vector3(-.07f,1.14f,.54f),coil);
            if(drive && side>0) counter=Vector3.Lerp(counter,new Vector3(-.32f,1.02f,.31f),unwind);
            counter=FreeHand(kind,counter,side,coil,impact,unwind);
            // Clear the handle on a one-handed backhand. Keep the spare hand
            // below and outside the strike line as the paddle passes the chest.
            if(side<0 && !guided && !smash)
            {
                counter.x-=.092f*impact;
                counter.z-=.156f*impact;
                counter.y-=.082f*impact;
            }
            balance=Vector3.Lerp(balance,counter,active);
            if(serve) balance=Vector3.Lerp(new Vector3(.075f,1.02f,.42f),counter,Ease((serveProgress-.56f)/.44f));
            bool twoHands=guided;
            guide=Mathf.Lerp(guide,twoHands ? active*(1-Ease((through-.45f)/.55f)) : 0,1-Mathf.Exp(-27*dt));
            Vector3 supportHand=limbs[11].position+paddle.up*.082f-frame*Vector3.right*.029f;
            Solve(6,Vector3.Lerp(root.TransformPoint(balance),supportHand,guide),frame*new Vector3(-.83f,-1,-.44f));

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
            dir=dir.sqrMagnitude<1e-8f ? root.forward : dir.normalized;
            Vector3 bend=Vector3.ProjectOnPlane(pole,dir);
            if(bend.sqrMagnitude<.0001f) bend=Vector3.ProjectOnPlane(root.right,dir);
            float x = (u*u-v*v+d*d)/(2*d);
            Vector3 elbow = dir*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,u*u-x*x));
            a.rotation = Quaternion.FromToRotation(b.position-a.position,elbow)*a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position-b.position,dir*d-elbow)*b.rotation;
            hinges[i/3].localRotation=Quaternion.Slerp(bind[i+1],b.localRotation,.5f);
            if(i!=6) c.rotation = orientation;
        }
    }
}

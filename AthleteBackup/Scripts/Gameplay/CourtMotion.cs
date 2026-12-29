using System.Collections.Generic;
using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Gameplay
{
    // Generic FBX rig. Rebuild each pose from bind space so rotation errors never accumulate.
    internal sealed class CourtMotion
    {
        readonly Transform root, hips, chest, head, paddle;
        readonly Transform[] limbs;
        readonly Quaternion[] bind;
        readonly Vector3 restHip;
        readonly Vector3[] feet = new Vector3[2];
        Vector3 from, to, lean, contact, focus, wrist;
        Quaternion paddleFace;
        float phase, split, swing, turn, duration;
        int lead;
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
            lean = Vector3.zero;
            swing = split = turn = phase = 0;
        }

        public void Split() => split = 1;

        public void Strike(Vector3 point, ShotType shot, bool volley, bool smash)
        {
            contact = root.InverseTransformPoint(point);
            compact = shot == ShotType.Dink || (volley && !smash);
            overhead = smash;
            duration = compact ? 0.26f : 0.43f;
            swing = 1;
        }

        Vector3 Rest(int i) => root.TransformPoint(new Vector3(i == 0 ? -0.29f : 0.29f, 0.1f, i == 0 ? 0.04f : -0.04f));

        void Footwork(float dt, Vector3 velocity)
        {
            float speed = velocity.magnitude;
            if (!stepping)
            {
                float left = Vector3.Distance(feet[0], Rest(0));
                float right = Vector3.Distance(feet[1], Rest(1));
                if (speed < 0.12f && Mathf.Max(left,right) < 0.07f) return;
                if (speed < 0.12f) lead = left > right ? 0 : 1;
                else if (Mathf.Max(left,right) < 0.09f) lead = Vector3.Dot(root.right,velocity) > 0 ? 1 : 0;
                from = feet[lead];
                phase = 0;
                stepping = true;
            }
            float period = Mathf.Lerp(0.21f,0.108f,Mathf.Clamp01(speed/7));
            phase = Mathf.Min(1, phase + dt/period);
            to = Rest(lead) + Vector3.ClampMagnitude(velocity * (period*(1.45f-phase)),0.34f);
            float lift = Mathf.Sin(phase*Mathf.PI);
            feet[lead] = Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,phase))
                + Vector3.up * lift * Mathf.Lerp(0.055f,0.19f,speed/7);
            if (phase >= 1) { stepping = false; lead = 1-lead; }
        }

        public void Pose(float dt, Vector3 velocity, PickleballBallController ball, int index, float charge, bool serve)
        {
            for (int i=0;i<limbs.Length;i++) limbs[i].localRotation = bind[i];
            hips.localPosition = restHip;
            if (!initialized)
            {
                feet[0] = Rest(0);
                feet[1] = Rest(1);
                wrist = new Vector3(0.14f,1.16f,0.47f);
                focus = Vector3.forward;
                paddleFace = root.rotation;
                initialized = true;
            }
            Footwork(dt,velocity);
            float smooth = 1-Mathf.Exp(-14*dt);
            lean = Vector3.Lerp(lean,root.InverseTransformDirection(velocity)/7,smooth);
            bool incoming = ball && ball.IsInPlay && ball.LastHitterIndex != index;
            Vector3 aim = incoming ? root.InverseTransformPoint(ball.Predict(Mathf.Min(0.075f,ball.TimeToLanding))) : Vector3.forward;
            focus = Vector3.Lerp(focus,aim,smooth);
            float prep = incoming ? Mathf.Clamp01((4.2f-aim.z)/3.4f) : 0;
            float side = (swing > 0 ? contact.x : focus.x) < -0.1f ? -1 : 1;
            float arc = Mathf.Sin((1-swing)*Mathf.PI);
            float twist = swing > 0 ? -side*arc*(compact ? 12 : 36) : side*prep*(15+charge*21);
            turn = Mathf.Lerp(turn,twist,smooth);
            float hop = -0.06f*Mathf.Sin(split*Mathf.PI*2)*Mathf.Sin(split*Mathf.PI);
            float bob = 0.023f*Mathf.Sin(phase*Mathf.PI)*lean.magnitude + 0.007f*Mathf.Sin(Time.time*3);
            float low = Mathf.Clamp01(0.95f-(swing>0 ? contact.y : focus.y)) * Mathf.Max(prep,swing);
            if (swing > 0) low = Mathf.Max(low,Mathf.Clamp01(1-contact.y)*swing);
            hips.position += root.TransformVector(new Vector3(lean.x*0.07f,hop+bob-low*0.17f-0.042f,lean.z*0.06f));
            hips.rotation = Quaternion.AngleAxis(turn*0.33f,root.up)*hips.rotation;
            chest.rotation = root.rotation * Quaternion.Euler(lean.z*10+low*22,turn*0.67f,-lean.x*12)
                * Quaternion.Inverse(root.rotation)*chest.rotation;
            head.rotation = Quaternion.AngleAxis(Mathf.Clamp(focus.x*12,-34,34)-turn*0.75f,root.up)*head.rotation;
            for (int i=0;i<2;i++)
            {
                Vector3 pole = root.TransformDirection(new Vector3(i==0 ? -0.38f : 0.38f,0,1));
                Solve(i*3,feet[i]+Vector3.up*Mathf.Max(0,hop),pole);
            }

            Vector3 ready = serve ? new Vector3(0.32f,0.81f,0.38f) : new Vector3(0.12f,1.16f,0.49f);
            Vector3 load = new Vector3(side*0.49f,Mathf.Clamp(focus.y,0.69f,1.6f),0.32f-charge*0.22f);
            Vector3 goal = Vector3.Lerp(ready,load,prep);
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
                Vector3 finish = new Vector3(-side*(compact ? 0.08f : 0.31f),overhead ? 0.88f : 1.31f,0.55f);
                goal = Vector3.Lerp(Vector3.Lerp(contact,finish,Mathf.SmoothStep(0,1,(1-swing)*2)),ready,
                    Mathf.SmoothStep(0,1,1-2*swing));
            }
            wrist = Vector3.Lerp(wrist,goal,1-Mathf.Exp(-(swing>0.8f ? 64 : 24)*dt));
            Vector3 up = new Vector3(Mathf.Clamp(wrist.x*1.65f,-0.86f,0.86f),Mathf.Clamp((wrist.y-0.87f)*2.8f,-1,1)+0.28f,0.12f);
            Quaternion face = root.rotation * Quaternion.LookRotation(new Vector3(-0.16f*wrist.x,0.13f,1),up);
            paddleFace = Quaternion.Slerp(paddleFace,face,1-Mathf.Exp(-(swing > 0.8f ? 55 : 22)*dt));
            Quaternion hand = paddleFace * Quaternion.Inverse(paddle.rotation) * limbs[11].rotation;
            Vector3 grip = Quaternion.Inverse(limbs[11].rotation)*(paddle.TransformPoint(0,0.215f,0)-limbs[11].position);
            Solve(9,root.TransformPoint(wrist)-hand*grip,root.TransformDirection(0.7f,-1,-0.45f));
            limbs[11].rotation = hand;
            Solve(6,root.TransformPoint(-0.24f-lean.x*0.1f,1.03f-low*0.2f,0.39f-arc*0.2f),
                root.TransformDirection(-0.8f,-1,-0.35f));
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

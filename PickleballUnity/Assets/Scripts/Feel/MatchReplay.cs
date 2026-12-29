using UnityEngine;
using UnityEngine.InputSystem;
using PickleballGame.Core;
using PickleballGame.Gameplay;
using System.Collections.Generic;

namespace PickleballGame.Feel
{
    // Restore live transforms before any input or gameplay Update. The camera calls
    // Present after both athletes have finished posing for the frame.
    [DefaultExecutionOrder(-500)]
    public sealed class MatchReplay : MonoBehaviour
    {
        const int Capacity=151;
        readonly float[] stamps=new float[Capacity];
        Transform[] nodes;
        Pose[] samples;
        PickleballRulesManager rules;
        int next, count, cursor;
        float clock, playhead;
        bool overlay, finalFrame;
        public bool Playing { get; private set; }
        public bool Reviewed { get; private set; }
        public bool Available => rules.State==MatchState.PointOver && count>=3;
        public int Speed { get; private set; }

        public void Bind(PickleballRulesManager owner)
        {
            rules=owner;
            rules.Replay=this;
            rules.OnStateChanged+=StateChanged;
            rules.OnShotHit+=Shot;
        }

        void Shot(Vector3 pos,ShotType shot,bool perfect,bool smash)
        {
            Speed=Mathf.RoundToInt(rules.Ball.Velocity.magnitude*3.6f);
        }

        void StateChanged(MatchState state)
        {
            if(state==MatchState.PointOver) { finalFrame=true; return; }
            Reviewed=Playing=finalFrame=false;
            count=next=0;
            clock=0;
            if(state!=MatchState.Rally) Speed=0;
        }

        void Allocate()
        {
            var list=new List<Transform>{rules.Ball.transform};
            list.AddRange(rules.Player1.GetComponentsInChildren<Transform>(true));
            list.AddRange(rules.Player2.GetComponentsInChildren<Transform>(true));
            nodes=list.ToArray();
            samples=new Pose[(Capacity+1)*nodes.Length];
        }

        void Store(int slot)
        {
            for(int i=0;i<nodes.Length;i++)
            {
                if(!nodes[i]) continue;
                nodes[i].GetLocalPositionAndRotation(out var p,out var q);
                samples[slot*nodes.Length+i]=new Pose(p,q);
            }
        }

        void Show(int a,int b,float t)
        {
            for(int i=0;i<nodes.Length;i++)
            {
                if(!nodes[i]) continue;
                Pose x=samples[a*nodes.Length+i], y=samples[b*nodes.Length+i];
                nodes[i].SetLocalPositionAndRotation(Vector3.Lerp(x.position,y.position,t),Quaternion.Slerp(x.rotation,y.rotation,t));
            }
        }

        int At(int offset) => (next+Capacity-count+offset)%Capacity;
        public void Toggle()
        {
            if(!Available || rules.IsPaused) return;
            Playing=!Playing;
            if(!Playing) return;
            Reviewed=true;
            rules.Ball.SetTrailEnabled(false);
            cursor=0;
            playhead=Mathf.Max(stamps[At(0)],stamps[At(count-1)]-2.4f);
        }

        void Restore()
        {
            if(overlay) Show(Capacity,Capacity,0);
            overlay=false;
        }

        void Update()
        {
            Restore();
            if(Keyboard.current?.vKey.wasPressedThisFrame==true) Toggle();
        }

        public void Present()
        {
            if(!rules.IsPaused && (rules.State==MatchState.Rally || finalFrame))
            {
                if(nodes==null) Allocate();
                clock+=Mathf.Min(.05f,Time.deltaTime);
                if(count==0 || finalFrame || clock-stamps[At(count-1)]>=.015f)
                {
                    stamps[next]=clock;
                    Store(next);
                    next=(next+1)%Capacity;
                    count=Mathf.Min(count+1,Capacity);
                }
                finalFrame=false;
            }
            if(!Playing) return;
            if(!rules.IsPaused) playhead+=Time.unscaledDeltaTime*.5f;
            if(playhead>stamps[At(count-1)]+.12f) { Playing=false; return; }
            while(cursor<count-2 && stamps[At(cursor+1)]<playhead) cursor++;
            int a=At(cursor), b=At(cursor+1);
            Store(Capacity);
            overlay=true;
            Show(a,b,Mathf.InverseLerp(stamps[a],stamps[b],playhead));
        }

        void OnDisable()
        {
            Restore();
            Playing=false;
        }
        void OnDestroy()
        {
            if(!rules) return;
            rules.OnStateChanged-=StateChanged;
            rules.OnShotHit-=Shot;
            rules.Replay=null;
        }
    }
}

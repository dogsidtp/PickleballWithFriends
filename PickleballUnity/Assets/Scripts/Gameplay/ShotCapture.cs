using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Gameplay
{
    // 30 time samples spanning [-.5,.467] seconds. Contact is always sample 15.
    // Each row is R wrist, L wrist, R elbow, lateral shift, hip height,
    // shoulder bank, yaw, pitch and knee separation, in metres and degrees.
    internal sealed class ShotCapture
    {
        [Serializable] sealed class Track
        {
            public int version=0, count=0;
            public bool depth=false;
            public float[] values=null;
        }

        readonly Dictionary<string,Track> tracks = new Dictionary<string,Track>();
        public ShotCapture()
        {
            foreach(var name in new[]{"forehand","backhand","serve","dink","slice","lob","smash","volley"})
            {
                string path=Path.Combine(Application.streamingAssetsPath,"Mocap",name+".json");
                if(!File.Exists(path)) continue;
                try
                {
                    var track=JsonUtility.FromJson<Track>(File.ReadAllText(path));
                    if(track==null || track.version!=1 || track.count<1 || track.values==null ||
                        track.values.Length!=450 || Array.Exists(track.values,v=>float.IsNaN(v)||Mathf.Abs(v)>360))
                        throw new InvalidDataException("Invalid motion data");
                    tracks.Add(name,track);
                }
                catch(Exception ex) { Debug.LogWarning($"Skipping {name} capture: {ex.Message}"); }
            }
        }

        public struct Sample
        {
            public float weight,shift,height,bank,yaw,pitch,stance;
            public Vector3 right,left,elbow;
            public bool depth;

            public Vector3 Adapt(Vector3 target,Vector3 captured,float influence)
            {
                if(!depth) captured.z=target.z;
                return target+Vector3.ClampMagnitude(captured-target,.38f)*weight*influence;
            }
        }

        public Sample Read(ShotType shot,bool back,bool volley,bool smash,float phase,float weight)
        {
            string name=shot==ShotType.Serve?"serve":smash?"smash":shot==ShotType.Dink?"dink":
                volley?"volley":shot==ShotType.Slice?"slice":shot==ShotType.Lob?"lob":back?"backhand":"forehand";
            if(weight<=0 || !tracks.TryGetValue(name,out var track)) return default;
            float cursor=Mathf.Clamp(phase,-1,1)*(phase<0?15:14)+15;
            int frame=Mathf.Min(28,(int)cursor);
            float F(int j)=>Mathf.Lerp(track.values[frame*15+j],track.values[frame*15+15+j],cursor-frame);
            Vector3 Joint(int n)=>Vector3.ClampMagnitude(new Vector3(F(n),F(n+1),F(n+2)),1.12f);
            var right=Joint(0);
            return new Sample {
                weight=weight, depth=track.depth,
                right=right+new Vector3(0,.82f,.13f),left=Joint(3)+Vector3.up*.72f,elbow=Joint(6),
                shift=Mathf.Clamp(F(9),-.15f,.15f),height=Mathf.Clamp((F(10)-.61f)*.6f,-.075f,.065f),
                bank=Mathf.Clamp(F(11),-22,22),yaw=Mathf.Clamp(F(12),-52,52),
                pitch=Mathf.Clamp(F(13),-18,36),stance=Mathf.Clamp((F(14)-.38f)*.35f,-.06f,.075f)
            };
        }
    }
}

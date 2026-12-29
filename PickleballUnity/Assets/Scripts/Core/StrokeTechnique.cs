using UnityEngine;

namespace PickleballGame.Core
{
    public enum Technique { None, Topspin, ThirdDrop, Reset, SpeedUp, Block, Erne, ATP }

    public static class StrokeTechnique
    {
        public static string Label(this Technique t) => t switch
        {
            Technique.Topspin => "TOPSPIN DRIVE",
            Technique.ThirdDrop => "3RD SHOT DROP",
            Technique.Reset => "RESET",
            Technique.SpeedUp => "SPEED-UP",
            Technique.Block => "BLOCK",
            Technique.Erne => "ERNE",
            Technique.ATP => "ATP",
            _ => ""
        };

        public static bool Wide(this Technique t) => t==Technique.Erne || t==Technique.ATP;

        public static Technique Select(Technique key,int hits,bool bounced,float depth)
        {
            // Use standard return timing and contact for the serve.
            if(hits==0) return Technique.None;
            if(key==Technique.Reset && hits==1) return Technique.ThirdDrop;
            if(key==Technique.Block && (bounced || hits<2)) return Technique.Reset;
            if(key==Technique.SpeedUp && depth>3.8f) return Technique.Topspin;
            if(key.Wide()) return bounced || hits<2 ? Technique.ATP : Technique.Erne;
            return key;
        }

        public static float Depth(this Technique t) => t switch
        {
            Technique.ThirdDrop => 1.48f,
            Technique.Reset => 1.27f,
            Technique.Block => 1.72f,
            Technique.SpeedUp => 3.68f,
            Technique.Topspin => 5.52f,
            Technique.Erne => 3.25f,
            Technique.ATP => 5.74f,
            _ => 0
        };

        public static bool AroundPost(Vector3 start,Vector3 target)
        {
            if(start.z*target.z>=0) return false;
            float f=start.z/(start.z-target.z);
            return Mathf.Abs(Mathf.Lerp(start.x,target.x,f))>CourtConstants.NetHalfWidth+.14f;
        }

        // Attack the outside lane only if the straight horizontal path clears the post.
        public static Vector3 Lane(Technique t,Vector3 ball,int index)
        {
            float x=t==Technique.Erne ? 1.82f : 2.77f;
            return new Vector3(Mathf.Sign(ball.x)*x,0,(index==0?1:-1)*t.Depth());
        }

        public static float Flight(this Technique t,float distance,float power,float incoming)
        {
            switch(t)
            {
                case Technique.ThirdDrop: return .67f+distance*.043f-power*.075f;
                case Technique.Reset: return .6f+distance*.045f-power*.054f;
                case Technique.Block: return .49f+distance*.055f-Mathf.Clamp01(incoming/21)*.11f;
                case Technique.SpeedUp: return distance/Mathf.Lerp(10,16,power);
                case Technique.Erne: return distance/Mathf.Lerp(11,17,power);
                case Technique.ATP: return distance/Mathf.Lerp(16.5f,20,power);
                default: return distance/Mathf.Lerp(13,21,power);
            }
        }

        public static float Clearance(this Technique t) => t switch
        {
            Technique.ThirdDrop => .32f,
            Technique.Reset => .21f,
            Technique.Block => .15f,
            Technique.Topspin => .17f,
            _ => .105f
        };
    }
}

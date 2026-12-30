using UnityEngine;
using UnityEngine.Rendering.Universal;
using PickleballGame.Core;
using PickleballGame.Gameplay;

namespace PickleballGame.Feel
{
    // Both views render the same simulation. Layers 28 and 29 are reserved
    // for the two end stands and each player's own aiming indicator.
    internal sealed class LocalSplitView
    {
        public const int LeftLayer=28, RightLayer=29;
        readonly Camera left;
        readonly PickleballRulesManager rules;
        readonly ArenaStyle stadium;
        readonly int mask;
        readonly float fov;
        readonly Rect viewport;
        Camera right;
        bool active;
        Vector2 offsets, velocity;
        float push, zoomRate;

        public LocalSplitView(Camera camera, PickleballRulesManager owner, ArenaStyle arena)
        {
            left=camera;
            rules=owner;
            stadium=arena;
            mask=left.cullingMask;
            fov=left.fieldOfView;
            viewport=left.rect;
        }

        void CreateSecondCamera()
        {
            right=new GameObject("P2 Court Camera").AddComponent<Camera>();
            right.transform.SetParent(left.transform.parent,false);
            right.CopyFrom(left);
            right.depth=left.depth+1;
            right.rect=new Rect(.5f,0,.5f,1);
            right.cullingMask=(mask | (1<<RightLayer)) & ~(1<<LeftLayer);
            var from=left.GetUniversalAdditionalCameraData();
            var to=right.GetUniversalAdditionalCameraData();
            to.renderPostProcessing=from.renderPostProcessing;
            to.antialiasing=from.antialiasing;
            to.renderShadows=from.renderShadows;
            to.volumeLayerMask=from.volumeLayerMask;
            rules.Player1.SetAimLayer(LeftLayer);
            rules.Player2.SetAimLayer(RightLayer);
        }

        public bool Present(float dt,Vector3 kick)
        {
            bool split=rules.CurrentMode==GameMode.Local2P && rules.State!=MatchState.MainMenu;
            if(active!=split)
            {
                active=split;
                if(!right) CreateSecondCamera();
                right.enabled=split;
                stadium.ShowReverse(split);
                left.rect=split ? new Rect(0,0,.5f,1) : viewport;
                left.cullingMask=split ? (mask | (1<<LeftLayer)) & ~(1<<RightLayer) : mask;
                left.fieldOfView=fov;
                left.ResetAspect();
                offsets=velocity=Vector2.zero;
                zoomRate=push=0;
            }
            if(!active) return false;
            Vector3 a=rules.Player1.transform.position, b=rules.Player2.transform.position;
            Vector2 target=new Vector2(a.x,b.x)*.56f;
            offsets=Vector2.SmoothDamp(offsets,target,ref velocity,.215f,6,dt);
            float approach=Mathf.InverseLerp(6.3f,2.8f,Mathf.Max(-a.z,b.z));
            push=Mathf.SmoothDamp(push,approach,ref zoomRate,.4f,2,dt);
            float aspect=Mathf.Max(.3f,(float)left.pixelWidth/Mathf.Max(1,left.pixelHeight));
            float angle=Mathf.Max(41.5f,2*Mathf.Atan(.334f/aspect)*Mathf.Rad2Deg);
            bool replay=rules.Replay && rules.Replay.Playing;
            Frame(left,1,a,offsets.x,angle,aspect,kick,replay,push);
            Frame(right,-1,b,offsets.y,angle,aspect,kick,replay,push);
            return true;
        }

        internal static void Frame(Camera cam,int sign,Vector3 player,float x,float angle,float aspect,Vector3 kick,bool replay,float push)
        {
            cam.fieldOfView=angle;
            float depth=16.6f-2.15f*push;
            // Keep room for a sideline lunge even during a fast retreat.
            float distance=depth+sign*player.z;
            float halfWidth=(.93f*distance+1.48f)*Mathf.Tan(angle*.5f*Mathf.Deg2Rad)*aspect;
            float margin=Mathf.Max(.5f,halfWidth-.7f);
            if(replay) x-=sign*.62f;
            float travel=Mathf.Clamp01(distance/depth);
            float shift=Mathf.Clamp(x*(1-.4f*travel),player.x-margin,player.x+margin);
            x=shift/(1-.4f*travel);
            var eye=new Vector3(x,6.62f-.56f*push,-sign*depth);
            var aim=new Vector3(x*.6f,.27f,0);
            cam.transform.SetPositionAndRotation(eye+kick,Quaternion.LookRotation(aim-eye));
        }
    }
}

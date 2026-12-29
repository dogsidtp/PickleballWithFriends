"""Offline motion extraction. One second around contact, 30 samples, contact at 15."""
import argparse
import csv
import json
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
DEFAULT = HERE.parent/"PickleballUnity/Assets/StreamingAssets/Mocap"
KINDS = ("forehand", "backhand", "serve", "dink", "volley", "smash", "slice", "lob")


def smooth(p):
    # Symmetric FIR avoids shifting contact timing.
    padded = np.pad(p, ((2,2),(0,0),(0,0)), mode="edge")
    return sum(w*padded[i:i+len(p)] for i,w in enumerate((1,4,6,4,1)))/16


def curves(p, is3d):
    hip = p[:,7:9].mean(axis=1)
    shoulder = p[:,1:3].mean(axis=1)
    axis = shoulder-hip
    width = p[:,2]-p[:,1]
    scale = .48/max(.1,np.median(np.linalg.norm(axis,axis=1)))
    local = (p-hip[:,None])*scale
    base = local[:,11:13].mean(axis=1)
    bank = np.degrees(np.arctan2(width[:,1],np.maximum(abs(width[:,0]),.16)))
    if is3d:
        yaw = np.degrees(np.arctan2(-width[:,2],np.maximum(width[:,0],.05)))
        pitch = np.degrees(np.arctan2(axis[:,2],np.maximum(axis[:,1],.05)))
    else:
        yaw = pitch = np.zeros(len(p))
    return np.column_stack((local[:,6],local[:,5],local[:,4],
        -base[:,0],-base[:,1],bank,yaw,pitch,abs(local[:,10,0]-local[:,9,0])))


def aggregate(kind):
    tracks=[]
    for filename in sorted((HERE/"samples").glob("*_"+kind+"_*.csv")):
        with filename.open() as stream:
            rows=list(csv.reader(stream))[1:]
        if len(rows)!=30:
            continue
        raw=np.array([r[:-1] for r in rows],float).reshape(30,13,2)
        if not np.isfinite(raw).all():
            continue
        p=np.zeros((30,13,3))
        p[:,:,0]=raw[:,:,1]
        p[:,:,1]=-raw[:,:,0]
        # Orient camera-facing samples into the player's local right.
        if np.median(p[:,2,0]-p[:,1,0])<0:
            p[:,:,0]*=-1
        track=curves(smooth(p),False)
        if np.median(track[:,10])<.32 or np.median(track[:,10])>1.25:
            continue
        tracks.append(track)
    if len(tracks)<4:
        raise ValueError("Too few usable sequences")
    return np.median(tracks,axis=0),len(tracks)


def capture(args):
    import cv2
    import mediapipe as mp
    vision=mp.tasks.vision
    opts=vision.PoseLandmarkerOptions(
        base_options=mp.tasks.BaseOptions(model_asset_buffer=(HERE/"pose.task").read_bytes()),
        running_mode=vision.RunningMode.VIDEO,num_poses=1,
        min_pose_detection_confidence=.45, min_tracking_confidence=.45)
    cap=cv2.VideoCapture(str(args.video))
    fps=cap.get(cv2.CAP_PROP_FPS)
    if not cap.isOpened() or not 10<=fps<=240:
        raise ValueError("Cannot decode video or unsupported frame rate")
    start=max(0,int((args.contact-.60*args.slowmo)*fps))
    cap.set(cv2.CAP_PROP_POS_FRAMES,start)
    times,poses=[],[]
    with vision.PoseLandmarker.create_from_options(opts) as model:
        for i in range(start,int((args.contact+.53*args.slowmo)*fps)+1):
            ok,bgr=cap.read()
            if not ok:
                break
            if args.mirror:
                bgr=cv2.flip(bgr,1)
            rgb=cv2.cvtColor(bgr,cv2.COLOR_BGR2RGB)
            result=model.detect_for_video(mp.Image(image_format=mp.ImageFormat.SRGB,data=rgb),round(i*1000/fps))
            if not result.pose_world_landmarks:
                continue
            points=result.pose_world_landmarks[0]
            sample=[points[k] for k in (0,11,12,13,14,15,16,23,24,25,26,27,28)]
            if min(sample[k].visibility for k in (1,2,6,7,8,11,12))<.35:
                continue
            poses.append([[q.x,-q.y,q.z] for q in sample])
            times.append((i/fps-args.contact)/args.slowmo)
    cap.release()
    if len(times)<8 or times[0]>-.37 or times[-1]<.36 or max(np.diff(times))>.17:
        raise ValueError("Insufficient tracking. Use a full-body view, clear wrists and feet, and 0.5s before/after impact.")
    p=np.asarray(poses)
    # Remove fixed camera yaw from the hips but preserve the athlete's shoulder turn.
    across=np.median(p[:,8]-p[:,7],axis=0)
    across[1]=0
    if np.linalg.norm(across)<.08:
        raise ValueError("Cannot establish the player's orientation")
    right=across/np.linalg.norm(across)
    up=np.array([0,1,0])
    forward=np.cross(right,up)
    p=p@np.stack([right,up,forward],axis=1)
    frames=np.arange(-15,15)/30
    resampled=np.stack([np.interp(frames,times,c) for c in p.reshape(len(p),-1).T],axis=1)
    return curves(smooth(resampled.reshape(30,13,3)),True)


def save(path,kind,data,count,depth):
    if not np.isfinite(data).all():
        raise ValueError("Non-finite pose coordinates")
    data=smooth(data[:,:,None])[:,:,0]
    path.mkdir(parents=True,exist_ok=True)
    output=path/(kind+".json")
    temp=output.with_suffix(".tmp")
    temp.write_text(json.dumps(dict(version=1,depth=depth,count=count,values=data.round(5).flatten().tolist())),encoding="utf8")
    temp.replace(output)
    print(output, count,"source clips", "3D" if depth else "2D median")


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--aggregate",action="store_true")
    parser.add_argument("--video",type=Path)
    parser.add_argument("--contact",type=float,help="Impact time in seconds")
    parser.add_argument("--shot",choices=KINDS)
    parser.add_argument("--slowmo",type=float,default=1,help="Slow motion factor, e.g. 4 for 0.25x playback")
    parser.add_argument("--mirror",action="store_true")
    parser.add_argument("--out",type=Path,default=DEFAULT)
    args=parser.parse_args()
    if args.aggregate:
        for kind in KINDS[:3]:
            data,n=aggregate(kind)
            save(args.out,kind,data,n,False)
    elif args.video and args.shot and args.contact is not None and 1<=args.slowmo<=12 and args.contact>=.4*args.slowmo:
        save(args.out,args.shot,capture(args),1,True)
    else:
        parser.error("Provide --video, --shot, --contact (>=0.4 seconds) or --aggregate")


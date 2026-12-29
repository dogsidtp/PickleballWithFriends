import cv2,numpy as np,mediapipe as mp,sys
from pathlib import Path
here=Path(__file__).resolve().parent
ids=np.load(here/'keyframes.npy').tolist()
ids=[i for i in ids if 970<=i<=1980]
cap=cv2.VideoCapture(sys.argv[1])
cap.set(1,ids[0])
vision=mp.tasks.vision
options=vision.PoseLandmarkerOptions(base_options=mp.tasks.BaseOptions(model_asset_buffer=(here/'pose.task').read_bytes()),running_mode=vision.RunningMode.VIDEO,min_pose_detection_confidence=.35,min_tracking_confidence=.35)
out=[]
with vision.PoseLandmarker.create_from_options(options) as model:
 for i in range(ids[0],ids[-1]+1):
    if not cap.grab(): break
    if i not in ids: continue
    ok,img=cap.retrieve()
    rgb=cv2.cvtColor(img[245:979,406:1140],cv2.COLOR_BGR2RGB)
    result=model.detect_for_video(mp.Image(image_format=mp.ImageFormat.SRGB,data=rgb),len(out)*33)
    if not result.pose_world_landmarks:
        out.append(np.full((13,6),np.nan));continue
    points=result.pose_world_landmarks[0]
    px=result.pose_landmarks[0]
    out.append([[points[k].x,-points[k].y,points[k].z,points[k].visibility,px[k].x,px[k].y] for k in (0,11,12,13,14,15,16,23,24,25,26,27,28)])
np.savez(here/'serve_source.npz',ids=ids,points=out)
print(len(out),ids)

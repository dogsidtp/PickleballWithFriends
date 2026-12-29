"""Fit a contact-centred curve for the supplied annotated, stop-frame serve."""
import numpy as np
from capture import HERE, DEFAULT, curves, save, smooth

raw=np.load(HERE/"serve_source.npz")
keys=raw["ids"]
impact=keys.tolist().index(1522)
assert impact==28 and keys[impact+1]==1830
p=raw["points"][:,:,:3].copy()
# Compensate the elevated rear camera using ankle height disparity during the plant.
tilt=np.deg2rad(21)
c,s=np.cos(tilt),np.sin(tilt)
p=p@np.array([[1,0,0],[0,c,s],[0,-s,c]])
# Use court axes rather than hip axes, which turn over 90 degrees here.
p=smooth(p)
# Preserve the fast wrist crossing. Only the body needs full low pass filtering.
track=curves(p, True)
timing=np.interp(np.arange(30),[0,5,10,13,14,15,17,21,25,29],[6,13,20,25,26.6,28,30,34,39,46])
pose=np.stack([np.interp(timing,np.arange(len(track)),v) for v in track.T],axis=1)
# Limit side-on foreshortening and the late right wrist occlusion.
pose[:,12]=np.clip(pose[:,12]-.5*pose[15,12],-48,56)
pose[:,13]=np.clip(pose[:,13]+9,-7,30)
pose[:,10]=np.clip(pose[:,10]-.055,.51,.71)
pose[:,9]=np.clip(pose[:,9],-.14,.14)
pose[:,14]=np.clip(pose[:,14],.15,.44)
pose[24:,0:3]=pose[24:,0:3]*.45+pose[23,0:3]*.55
save(DEFAULT,"serve",pose,1,True)

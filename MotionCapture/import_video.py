"""Pick a local clip and mark the frame where the ball touches the paddle."""
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
import shutil
from pathlib import Path
from threading import Thread
from queue import Queue
from types import SimpleNamespace
import cv2
from PIL import Image, ImageTk
from capture import KINDS, DEFAULT, HERE, capture, save

BUILT=HERE.parent/"Builds/MatchpointServe3D/PickleballMatchpoint_Data/StreamingAssets/Mocap"
MAIN=HERE.parent/"Builds/PickleballMatchpoint_Data/StreamingAssets/Mocap"
root=tk.Tk()
root.title("Matchpoint • Motion Capture")
path=filedialog.askopenfilename(title="Chọn video toàn thân",filetypes=[("Video","*.mp4 *.mov *.avi *.mkv *.webm"),("Tất cả","*")])
if not path:
    raise SystemExit
cap=cv2.VideoCapture(path)
fps=cap.get(cv2.CAP_PROP_FPS)
n=int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
if not cap.isOpened() or n<10 or fps<=0:
    messagebox.showerror("Video","Không đọc được video")
    raise SystemExit
preview=ttk.Label(root)
preview.pack()
clock=tk.StringVar()
ttk.Label(root,textvariable=clock).pack()
def show(v):
    cap.set(cv2.CAP_PROP_POS_FRAMES,int(v))
    ok,frame=cap.read()
    if not ok: return
    im=Image.fromarray(cv2.cvtColor(frame,cv2.COLOR_BGR2RGB))
    im.thumbnail((760,410))
    preview.image=ImageTk.PhotoImage(im)
    preview.configure(image=preview.image)
    clock.set(f"Khung {v}  •  {int(v)/fps:.3f} giây")
slider=tk.Scale(root,from_=0,to=n-1,orient="horizontal",length=640,command=show,showvalue=False)
slider.pack()
slider.set(min(n-1,round(fps)))
root.bind("<Left>",lambda _:slider.set(slider.get()-1))
root.bind("<Right>",lambda _:slider.set(slider.get()+1))
ttk.Label(root,text="Chọn khung vợt chạm bóng. Dùng ← và → để chỉnh từng khung.").pack(pady=5)
panel=ttk.Frame(root)
panel.pack()
shot=ttk.Combobox(panel,values=KINDS,state="readonly",width=12)
shot.current(2)
shot.pack(side="left")
ttk.Label(panel,text="  Quay chậm bao nhiêu lần? ").pack(side="left")
speed=ttk.Combobox(panel,values=[1,2,3,4,5,6,8,10,12],state="readonly",width=4)
speed.current(0)
speed.pack(side="left")
mirror=tk.BooleanVar()
ttk.Checkbutton(panel,text="Lật ngang",variable=mirror).pack(side="left")
status=tk.StringVar(value="Chọn 1 nếu video chạy tốc độ thật. Cần thấy rõ hai chân và cổ tay.")
ttk.Label(root,textvariable=status).pack(pady=5)
q=Queue()
def work(args):
    try:
        data=capture(args)
        for dest in [DEFAULT,BUILT,MAIN]:
            if not dest.is_dir(): continue
            file=dest/(args.shot+".json")
            old=HERE/"backup"/args.shot
            if file.exists():
                old.mkdir(exist_ok=True,parents=True)
                shutil.copyfile(file,old/(str(file.stat().st_mtime_ns)+".json"))
            save(dest,args.shot,data,1,True)
        q.put("Đã lưu "+args.shot+". Mở lại Builds/PickleballMatchpoint.exe để áp dụng.")
    except Exception as exc:
        q.put("Không lưu được. "+str(exc))
def poll():
    if q.empty(): root.after(200,poll)
    else:
        status.set(q.get())
        button.configure(state="normal")
def run():
    args=SimpleNamespace(video=Path(path),shot=shot.get(),contact=slider.get()/fps,slowmo=float(speed.get()),mirror=mirror.get())
    button.configure(state="disabled")
    status.set("Đang trích chuyển động trên máy…")
    Thread(target=work,args=(args,)).start()
    poll()
button=ttk.Button(root,text="Trích chuyển động và lưu vào game",command=run)
button.pack(pady=10)
root.mainloop()
cap.release()



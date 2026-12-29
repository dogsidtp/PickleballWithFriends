using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PickleballGame.Core;
using PickleballGame.Gameplay;
using PickleballGame.UI;

[InitializeOnLoad]
public static class LiveSplit
{
    const string Flag="Court.LiveSplit";
    static int stage,frame;
    static double deadline;
    static PickleballRulesManager r;
    static Camera left,right;
    static Keyboard device;
    static LiveSplit()
    {
        if(SessionState.GetBool(Flag,false)) EditorApplication.update+=Tick;
    }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainPickleball.unity");
        SessionState.SetBool(Flag,true);
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static void Assert(bool ok,string name)
    {
        if(!ok) throw new System.Exception("Split check failed "+name);
        Debug.Log("SPLIT PASS "+name);
    }
    static void End(int code)
    {
        SessionState.EraseBool(Flag);
        EditorApplication.update-=Tick;
        if(device!=null) InputSystem.RemoveDevice(device);
        EditorApplication.Exit(code);
    }
    static void Tick()
    {
        try
        {
            if(deadline==0) deadline=EditorApplication.timeSinceStartup+70;
            if(EditorApplication.timeSinceStartup>deadline) { End(2);return; }
            if(!EditorApplication.isPlaying || Time.frameCount-frame<15) return;
            frame=Time.frameCount;
            switch(stage++)
            {
                case 0:
                    r=Object.FindFirstObjectByType<PickleballRulesManager>();
                    left=Camera.main;
                    r.StartMatch(GameMode.Local2P);
                    break;
                case 1:
                    right=GameObject.Find("P2 Court Camera")?.GetComponent<Camera>();
                    Assert(right && right.enabled && left.rect==new Rect(0,0,.5f,1) && right.rect==new Rect(.5f,0,.5f,1),"two viewports");
                    Assert(left.transform.forward.z>.7f && right.transform.forward.z<-.7f,"opposite views");
                    Assert(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length==1,"single listener");
                    Assert((left.cullingMask & 1<<29)==0 && (right.cullingMask & 1<<28)==0,"independent aim");
                    device=InputSystem.AddDevice<Keyboard>();
                    device.MakeCurrent();
                    InputState.Change(device,new KeyboardState(Key.RightArrow,Key.UpArrow,Key.W,Key.D));
                    Vector2 m=r.KeyboardP2.SampleInput(.016f).MoveDir;
                    Assert(m.x<0 && m.y<0 && r.KeyboardP1.SampleInput(.016f).MoveDir.x>0,"screen relative input");
                    InputState.Change(device,new KeyboardState());
                    r.PrepareServePoint();
                    break;
                case 2:
                    Render();
                    r.Player1.TeleportTo(new Vector3(-4.65f,0,-8.45f),0);
                    r.Player2.TeleportTo(new Vector3(4.65f,0,8.45f),180);
                    break;
                case 3:
                    CheckEdges();
                    r.Player1.TeleportTo(new Vector3(4.65f,0,-8.45f),0);
                    r.Player2.TeleportTo(new Vector3(-4.65f,0,8.45f),180);
                    break;
                case 4:
                    CheckEdges();
                    r.SetPaused(true);
                    break;
                case 5:
                    Assert(r.IsPaused && right.enabled,"pause");
                    r.SetPaused(false);
                    r.EnterMainMenu();
                    break;
                case 6:
                    Assert(left.rect.width==1 && !right.enabled,"menu full screen");
                    r.StartMatch(GameMode.Local2P);
                    break;
                case 7:
                    Assert(right.enabled && Camera.allCamerasCount==2,"repeat local");
                    r.StartMatch(GameMode.VsBotHard);
                    break;
                case 8:
                    Assert(left.rect.width==1 && !right.enabled && left.fieldOfView==44,"solo full screen");
                    End(0);
                    break;
            }
        }
        catch(System.Exception e){Debug.LogException(e);End(1);}
    }

    static void CheckEdges()
    {
        foreach(var c in new[]{left,right})
        {
            var p=c==left ? r.Player1 : r.Player2;
            var foot=c.WorldToViewportPoint(p.transform.position);
            var head=c.WorldToViewportPoint(p.transform.position+Vector3.up*1.85f);
            Assert(foot.x>.05f && foot.x<.95f && foot.y>.07f && head.x>.05f && head.x<.95f && head.y<.96f,
                $"corner {p.PlayerIndex} foot={foot} head={head}");
        }
    }

    static void Render()
    {
        var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        var rt=new RenderTexture(640,720,24);
        foreach(var c in new[]{left,right})
        {
            var rect=c.rect;
            c.targetTexture=rt;
            c.rect=new Rect(0,0,1,1);
            c.aspect=640f/720;
            c.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,640,720),c==left?0:640,0);
            RenderTexture.active=null;
            c.targetTexture=null;
            c.rect=rect;
            c.ResetAspect();
        }
        tex.Apply();
        System.IO.File.WriteAllBytes("../splitCourt.png",tex.EncodeToPNG());
        // Draw the shared overlay once over the pair of camera renders.
        var ui=Object.FindFirstObjectByType<PickleballUIManager>();
        var canvas=ui.HudPanel.GetComponentInParent<Canvas>();
        var panel=new GameObject("Preview Canvas Camera").AddComponent<Camera>();
        var combined=new RenderTexture(1280,720,24);
        panel.targetTexture=combined;
        panel.clearFlags=CameraClearFlags.Depth;
        panel.transform.position=Vector3.up*400;
        panel.orthographic=true;
        panel.orthographicSize=5;
        panel.farClipPlane=10;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=panel;
        canvas.planeDistance=2;
        var background=new GameObject("Preview court",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
        var bg=background.GetComponent<UnityEngine.UI.RawImage>();
        bg.texture=tex;
        bg.rectTransform.SetParent(canvas.transform,false);
        bg.rectTransform.SetAsFirstSibling();
        bg.rectTransform.anchorMin=Vector2.zero;
        bg.rectTransform.anchorMax=Vector2.one;
        bg.rectTransform.sizeDelta=Vector2.zero;
        Canvas.ForceUpdateCanvases();
        panel.Render();
        RenderTexture.active=combined;
        tex.ReadPixels(new Rect(0,0,1280,720),0,0);
        RenderTexture.active=null;
        tex.Apply();
        System.IO.File.WriteAllBytes("../splitHud.png",tex.EncodeToPNG());
        background.SetActive(false);
        Object.Destroy(background);
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        panel.targetTexture=null;
        Object.Destroy(panel.gameObject);
        combined.Release();
        Object.Destroy(combined);
        rt.Release();
        Object.Destroy(rt);
        Object.Destroy(tex);
    }
}

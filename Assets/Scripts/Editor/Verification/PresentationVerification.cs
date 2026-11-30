using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace OverMyDeadBody.Editor
{
    public static class PresentationVerification
    {
        public static string Verify()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Run in Play mode so checks cannot persist scene changes.");
            var stage=UnityEngine.Object.FindAnyObjectByType<IntroStage>();
            var camera=GameObject.Find("Demo Camera").GetComponent<Camera>();
            var frame=stage.blinkFrame;
            if(frame==null || stage.DialoguePlayer.View.Body.fontSize!=64)throw new Exception("Prefab presentation was not updated.");
            stage.keyboardControl=false;stage.Replay();
            stage.background.sprite=stage.shots[2];stage.background.rectTransform.localScale=Vector3.one;stage.background.rectTransform.anchoredPosition=Vector2.zero;
            stage.DialoguePlayer.View.Show("吉姆", "咦……奇怪……");
            stage.topBar.color=stage.bottomBar.color=Color.black;
            frame.targetCamera=camera;
            string output=Path.GetFullPath("../verification/presentation");Directory.CreateDirectory(output);
            int[,] sizes={{1920,1080},{1440,1080},{2560,1080},{720,1280}};
            for(int i=0;i<sizes.GetLength(0);i++)
            {
                var rt=new RenderTexture(sizes[i,0],sizes[i,1],24);
                var previous=camera.targetTexture;
                try
                {
                    camera.targetTexture=rt;
                    stage.transform.position=new Vector3(3,1,0);stage.transform.localScale=Vector3.one*1.2f;
                    frame.SetTime(8.75f);Canvas.ForceUpdateCanvases();
                    var pixels=Render(camera,rt);
                    try
                    {
                        foreach(var p in pixels.GetPixels32())if(p.r>3 || p.g>3 || p.b>3)throw new Exception("Closed blink leaked at "+rt.width+"x"+rt.height);
                    }
                    finally { UnityEngine.Object.Destroy(pixels); }
                    stage.transform.position=Vector3.zero;stage.transform.localScale=Vector3.one;
                    frame.SetTime(8);Canvas.ForceUpdateCanvases();
                    if(i==0 || i==3)Save(camera,rt,Path.Combine(output,"blink-"+rt.width+"x"+rt.height+".png"));
                    if(i==0) {frame.SetTime(5.5f);Canvas.ForceUpdateCanvases();Save(camera,rt,Path.Combine(output,"dialogue-1920x1080.png"));}
                }
                finally { camera.targetTexture=previous;rt.Release();UnityEngine.Object.Destroy(rt); }
            }
            if(frame.closure.Evaluate(6.5f)<.999f || frame.closure.Evaluate(7)>.05f || frame.closure.Evaluate(7.5f)<.999f || frame.closure.Evaluate(8)>.65f)
                throw new Exception("Reference blink timing mismatch.");
            stage.SkipToTitle();if(frame.Amount!=0)throw new Exception("Title retained blink.");
            stage.BeginGameplay();if(frame.Amount!=0)throw new Exception("Gameplay retained blink.");
            stage.Replay();stage.keyboardControl=true;
            return "PASS: 64px dialogue, reference blink timing, complete blackout at 16:9 / 4:3 / 21:9 / portrait with moved and scaled root, transition reset. Screenshots: "+output;
        }
        static Texture2D Render(Camera camera,RenderTexture rt)
        {
            camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
            try { var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();return image; }
            finally { RenderTexture.active=previous; }
        }
        static void Save(Camera camera,RenderTexture rt,string path)
        {
            var image=Render(camera,rt);
            try {File.WriteAllBytes(path,image.EncodeToPNG());}
            finally {UnityEngine.Object.Destroy(image);}
        }
    }
}

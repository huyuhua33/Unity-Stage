using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace OverMyDeadBody.Editor
{
    public static class IntroStageBuilder
    {
        const string Root = "Assets";
        static Sprite Art(string file)
        {
            string path = null;
            foreach (var p in Directory.GetFiles(Root+"/Art/Intro",file,SearchOption.AllDirectories)) { path = p.Replace('\\','/'); break; }
            if (path == null) throw new FileNotFoundException(file);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.maxTextureSize = 4096; importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        static Image Picture(Transform parent,string name,Sprite sprite,Vector2 size,Vector2 position)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            go.transform.SetParent(parent,false); var image = go.GetComponent<Image>(); image.sprite = sprite; image.raycastTarget = false;
            image.rectTransform.sizeDelta = size; image.rectTransform.anchoredPosition = position; return image;
        }
        static Text Label(Transform parent,string name,Font font,int size,Vector2 dimensions,Vector2 position)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));go.transform.SetParent(parent,false);
            var text=go.GetComponent<Text>();text.font=font;text.fontSize=size;text.color=Color.white;text.raycastTarget=false;
            text.rectTransform.sizeDelta=dimensions;text.rectTransform.anchoredPosition=position;return text;
        }
        [MenuItem("Over My Dead Body/Build Intro Prefab and Demo")]
        public static string Build()
        {
            var root = new GameObject("OMDB_InteractiveIntro");
            var canvasObject = new GameObject("Presentation",typeof(RectTransform),typeof(Canvas));
            canvasObject.transform.SetParent(root.transform,false);
            var canvas=canvasObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=0;
            var rect=canvasObject.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1920,1080);rect.localScale=Vector3.one*.01f;
            var stage=root.AddComponent<IntroStage>();
            CharacterAudioFxInstaller.AttachTo(root);
            stage.shots=new[]{Art("Scene 01.png"),Art("Scene 02.png"),Art("Scene 03.png"),Art("Scene 04.png"),Art("Scene 05.png")};
            stage.runFrames=new Sprite[7];for(int i=0;i<7;i++)stage.runFrames[i]=Art("run_"+(i+1)+".png");
            var t=canvasObject.transform;
            stage.background=Picture(t,"Office and Street",stage.shots[0],new Vector2(1920,1080),Vector2.zero);
            stage.title=Picture(t,"Title",Art("Title.png"),new Vector2(1250,703),new Vector2(0,100));
            stage.prompt=Picture(t,"Press Any Key",Art("Press Any Key.png"),new Vector2(600,90),new Vector2(0,-155));
            stage.actor=Picture(t,"Controllable Runner",stage.runFrames[0],new Vector2(512,512),new Vector2(-800,-285));
            stage.dialogueFrame=Picture(t,"Dialogue Frame",Art("Dialog.png"),new Vector2(1920,1080),Vector2.zero);
            Font font=null;
            foreach(var p in Directory.GetFiles("Assets","NaikaiFont-SemiBold.ttf",SearchOption.AllDirectories))font=AssetDatabase.LoadAssetAtPath<Font>(p.Replace('\\','/'));
            if(font==null)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            stage.dialogue=Label(t,"Dialogue",font,64,new Vector2(1640,110),new Vector2(-20,-399));
            stage.dialogue.alignment=TextAnchor.MiddleLeft;
            stage.dialogue.alignByGeometry=true;
            stage.arrow=Picture(t,"Continue Arrow",Art("Arrow.png"),new Vector2(70,70),new Vector2(850,-425));
            stage.help=Label(t,"Controls",Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),22,new Vector2(1800,40),new Vector2(0,505));
            stage.help.alignment=TextAnchor.MiddleCenter;
            stage.topBar=Picture(t,"Iris Top",null,new Vector2(1920,0),new Vector2(0,540));stage.topBar.color=Color.black;stage.topBar.rectTransform.pivot=new Vector2(.5f,1);
            stage.bottomBar=Picture(t,"Iris Bottom",null,new Vector2(1920,0),new Vector2(0,-540));stage.bottomBar.color=Color.black;stage.bottomBar.rectTransform.pivot=new Vector2(.5f,0);
            stage.fade=Picture(t,"Blackout",null,new Vector2(1920,1080),Vector2.zero);stage.fade.color=new Color(0,0,0,0);
            ConfigurePresentation(stage);
            stage.title.gameObject.SetActive(false);stage.prompt.gameObject.SetActive(false);stage.actor.gameObject.SetActive(false);
            Directory.CreateDirectory(Root+"/Prefabs");Directory.CreateDirectory(Root+"/Scenes");
            string prefabPath=Root+"/Prefabs/OMDB_InteractiveIntro.prefab";
            PrefabUtility.SaveAsPrefabAsset(root,prefabPath);Object.DestroyImmediate(root);
            var oldDemo=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Root+"/Scenes/IntroDemo.unity");
            if(oldDemo.IsValid() && oldDemo.isLoaded) EditorSceneManager.CloseScene(oldDemo,true);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath),scene);
            var cameraObject=new GameObject("Demo Camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.GetComponent<Camera>();camera.orthographic=true;camera.orthographicSize=5.65f;camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            cameraObject.AddComponent<RoomCameraController>().ConfigureFixedFrame(Vector2.zero,new Vector2(5.65f*2f*16f/9f,5.65f*2f));
            instance.GetComponentInChildren<Canvas>().worldCamera=camera;
            LevelMusicInstaller.EnsureScene(scene);
            EditorSceneManager.SaveScene(scene,Root+"/Scenes/IntroDemo.unity");
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            Selection.activeGameObject=instance;AssetDatabase.SaveAssets();
            return prefabPath;
        }
        public static void ConfigurePresentation(IntroStage stage)
        {
            stage.dialogue.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Import/字體/內海字體/NaikaiFont-SemiBold.ttf");
            stage.dialogue.fontSize=64;stage.dialogue.color=Color.white;stage.dialogue.resizeTextForBestFit=false;
            stage.dialogue.alignment=TextAnchor.MiddleLeft;
            stage.dialogue.rectTransform.sizeDelta=new Vector2(1640,110);
            stage.dialogue.rectTransform.anchoredPosition=new Vector2(-20,-399);
            stage.dialogue.alignByGeometry=true;
            var blink=stage.GetComponent<ResponsiveBlinkFrame>();
            if(blink==null)blink=stage.gameObject.AddComponent<ResponsiveBlinkFrame>();
            blink.top=stage.topBar;blink.bottom=stage.bottomBar;blink.blackout=stage.fade;
            stage.blinkFrame=blink;blink.SetClosure(0);
            EditorUtility.SetDirty(stage);EditorUtility.SetDirty(stage.dialogue);EditorUtility.SetDirty(blink);
        }
        [MenuItem("Over My Dead Body/Update Dialogue and Blink")]
        public static string UpdatePresentation()
        {
            string path=Root+"/Prefabs/OMDB_InteractiveIntro.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try { ConfigurePresentation(root.GetComponent<IntroStage>());PrefabUtility.SaveAsPrefabAsset(root,path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            // Bind only the demo camera; the portable prefab keeps no scene reference.
            var demo=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(Root+"/Scenes/IntroDemo.unity");
            if(demo.IsValid() && demo.isLoaded)
            {
                Camera camera=null;Canvas canvas=null;
                foreach(var go in demo.GetRootGameObjects())
                {
                    if(go.name=="Demo Camera")camera=go.GetComponent<Camera>();
                    if(go.GetComponent<IntroStage>()!=null)canvas=go.GetComponentInChildren<Canvas>();
                }
                if(canvas!=null && camera!=null) {canvas.worldCamera=camera;EditorUtility.SetDirty(canvas);EditorSceneManager.MarkSceneDirty(demo);EditorSceneManager.SaveScene(demo);}
            }
            AssetDatabase.SaveAssets();return path;
        }
    }
}

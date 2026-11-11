using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    // All presentation coordinates are local to the world-space Canvas.
    public class IntroStage : MonoBehaviour
    {
        public enum Phase { Intro, Title, Play, Complete }
        public Image background, dialogueFrame, arrow, title, prompt, actor, fade, topBar, bottomBar;
        public ResponsiveBlinkFrame blinkFrame;
        public Text dialogue, help;
        public Sprite[] shots, runFrames;
        public UnityEvent onTitle = new UnityEvent(), onGameplay = new UnityEvent(), onExit = new UnityEvent();
        public bool autoplay = true, keyboardControl = true;
        [SerializeField, Tooltip("Use the local runner demo after the title. Disable when On Gameplay loads a separate scene.")]
        private bool showGameplayPreview = true;
        public float walkSpeed = 350, jumpSpeed = 650, gravity = 1800;
        public float leftBound = -820, rightBound = 820, groundY = -200;
        public Phase CurrentPhase { get; private set; }
        float clock, phaseClock, titleClock, typeClock, x, y, velocity, externalMove;
        int lineIndex = -1;
        string fullLine = "";
        bool externalJump, externalAdvance;
        bool running;
        readonly float[] lineTimes = { 0, 2.7f, 4.8f };
        readonly string[] lines = { "連假前的最後一晚……", "真想快點回家睡覺。", "咦……奇怪……" };
        void Start() { Replay(); }
        public void Replay()
        {
            clock = phaseClock = typeClock = 0; lineIndex = -1;
            CurrentPhase = Phase.Intro; x = -800; y = groundY; velocity = 0; externalMove = 0; externalJump = externalAdvance = false;
            SetAlpha(fade, 0); SetAlpha(topBar, 0); SetAlpha(bottomBar, 0);
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            background.sprite = shots[0];
            title.gameObject.SetActive(false); prompt.gameObject.SetActive(false);
            actor.gameObject.SetActive(false); dialogueFrame.gameObject.SetActive(true);
            dialogue.gameObject.SetActive(true); arrow.gameObject.SetActive(true);
            dialogue.text = ""; help.text = "Enter / click: continue    Esc: skip intro    R: replay";
        }
        public void SetMove(float axis) { externalMove = Mathf.Clamp(axis, -1, 1); }
        public void Jump() { externalJump = true; }
        public void Advance() { externalAdvance = true; }
        public void SkipToTitle()
        {
            CurrentPhase = Phase.Title; phaseClock = titleClock = 0;
            SetTitleLights(false); ResetShot(); SetAlpha(fade, 0);
            SetAlpha(topBar, 0); SetAlpha(bottomBar, 0);
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            dialogueFrame.gameObject.SetActive(false); dialogue.text = "";
            fullLine = ""; dialogue.gameObject.SetActive(false); arrow.gameObject.SetActive(false);
            prompt.gameObject.SetActive(true);
            actor.gameObject.SetActive(true); actor.rectTransform.anchoredPosition = new Vector2(0,-350);
            actor.rectTransform.localScale = Vector3.one * .6f;
            help.text = "Press any key or click to begin"; onTitle.Invoke();
        }
        public void BeginGameplay()
        {
            if (!showGameplayPreview)
            {
                CurrentPhase = Phase.Complete;
                onGameplay.Invoke();
                return;
            }

            if (blinkFrame != null) blinkFrame.SetClosure(0);
            SetAlpha(fade, 0); SetAlpha(topBar, 0); SetAlpha(bottomBar, 0);
            CurrentPhase = Phase.Play; phaseClock = 0; x = -800; y = groundY; velocity = 0;
            background.sprite = shots[0]; ResetShot();
            title.gameObject.SetActive(false); prompt.gameObject.SetActive(false);
            dialogueFrame.gameObject.SetActive(true); actor.gameObject.SetActive(true);
            dialogue.gameObject.SetActive(true); arrow.gameObject.SetActive(true);
            actor.rectTransform.localScale = Vector3.one * .30f;
            actor.rectTransform.anchoredPosition = new Vector2(x,y);
            fullLine = "我怎麼睡著了？　要快點回家才行。"; typeClock = 0;
            help.text = "A / D or arrows: move    Space / W: jump    E at right edge: exit    R: replay";
            onGameplay.Invoke();
        }
        public void Complete()
        {
            if (CurrentPhase != Phase.Play) return;
            CurrentPhase = Phase.Complete; help.text = "Stage complete — connect On Exit to your scene flow. R: replay";
            onExit.Invoke();
        }
        void SetTitleLights(bool lit)
        {
            background.sprite = shots[lit ? 4 : 3]; // Scene 05 / Scene 04
            title.gameObject.SetActive(lit);
        }
        void ResetShot() { background.rectTransform.localScale = Vector3.one; background.rectTransform.anchoredPosition = Vector2.zero; }
        void Update()
        {
            float dt = Time.deltaTime; clock += dt; phaseClock += dt;
            var k = keyboardControl ? Keyboard.current : null;
            bool click = keyboardControl && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool advance = externalAdvance || click || (k != null && k.enterKey.wasPressedThisFrame);
            externalAdvance = false;
            if (k != null && k.rKey.wasPressedThisFrame) { Replay(); return; }
            if (CurrentPhase == Phase.Intro)
            {
                if (k != null && k.escapeKey.wasPressedThisFrame) { SkipToTitle(); return; }
                if (advance)
                {
                    if (dialogue.text.Length < fullLine.Length) typeClock = 100;
                    else phaseClock = phaseClock < 2.7f ? 2.7f : phaseClock < 4.8f ? 4.8f : 7.2f;
                }
                float t = phaseClock;
                int shot = t < 2.7f ? 0 : t < 4.8f ? 1 : 2;
                background.sprite = shots[shot];
                float z = shot == 0 ? Mathf.Lerp(1.65f,1.05f,Mathf.Clamp01(t/2.7f)) : 1 + .035f * Mathf.Sin(t);
                background.rectTransform.localScale = Vector3.one * z;
                background.rectTransform.anchoredPosition = shot == 0 ? Vector2.Lerp(new Vector2(-450,-270),Vector2.zero,t/2.7f) : new Vector2(Mathf.Sin(t*2)*3,0);
                int index = t < lineTimes[1] ? 0 : t < lineTimes[2] ? 1 : 2;
                if (lineIndex != index) { lineIndex = index; fullLine = lines[index]; typeClock = 0; }
                SetAlpha(topBar,1); SetAlpha(bottomBar,1);
                if (blinkFrame != null) blinkFrame.SetTime(t);
                SetAlpha(fade, 0);
                if (autoplay && t >= 9.3f || t >= 7.2f && advance) { SkipToTitle(); return; }
            }
            else if (CurrentPhase == Phase.Title)
            {
                titleClock += Time.unscaledDeltaTime;
                // At 24 fps the reference lights and lettering turn on at frames 8, 16, and 21.
                float frame = titleClock * 24f;
                SetTitleLights((frame >= 8 && frame < 11) || (frame >= 16 && frame < 18) || frame >= 21);
                float scale = Mathf.Lerp(.6f,1.25f,Mathf.Clamp01(phaseClock/3));
                actor.rectTransform.localScale = Vector3.one * scale;
                actor.rectTransform.anchoredPosition = new Vector2(540+Mathf.Sin(clock*2)*14,-300+Mathf.Abs(Mathf.Sin(clock*8))*10);
                SetAlpha(prompt,.45f+.55f*Mathf.Abs(Mathf.Sin(clock*2.5f)));
                if (phaseClock > .2f && (advance || k != null && k.anyKey.wasPressedThisFrame)) BeginGameplay();
            }
            else if (CurrentPhase == Phase.Play)
            {
                float move = externalMove;
                if (k != null) move += (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                move = Mathf.Clamp(move,-1,1); x = Mathf.Clamp(x+move*walkSpeed*dt,leftBound,rightBound);
                running = Mathf.Abs(move) > .01f;
                bool jump = externalJump || k != null && (k.spaceKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame);
                if (jump && y <= groundY+.01f) velocity = jumpSpeed;
                velocity -= gravity*dt; y = Mathf.Max(groundY,y+velocity*dt); if (y == groundY && velocity < 0) velocity = 0;
                actor.rectTransform.anchoredPosition = new Vector2(x,y);
                if (Mathf.Abs(move) > .01f) actor.rectTransform.localScale = new Vector3(Mathf.Sign(move)*.30f,.30f,1);
                if (x > rightBound-100) { help.text = "E / Enter / click: leave office"; if (advance || k != null && k.eKey.wasPressedThisFrame) Complete(); }
                else help.text = "A / D or arrows: move    Space / W: jump    E at right edge: exit    R: replay";
            }
            externalJump = false;
            if (runFrames.Length > 0) actor.sprite = runFrames[CurrentPhase == Phase.Play && !running ? 0 : (int)(clock*12)%runFrames.Length];
            typeClock += dt; dialogue.text = fullLine.Substring(0,Mathf.Min(fullLine.Length,(int)(typeClock*22)));
            arrow.rectTransform.anchoredPosition = new Vector2(850,-425+Mathf.Sin(clock*5)*6);
        }
        static void SetAlpha(Image image,float alpha) { var c = image.color; c.a = alpha; image.color = c; }
    }
}

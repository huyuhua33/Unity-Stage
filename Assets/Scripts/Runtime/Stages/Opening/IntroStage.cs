using System.Collections.Generic;
using DG.Tweening;
using DG.Tweening.Core;
using UniRx;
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
        [SerializeField] private NarrativeSequence openingDialogue;
        public float walkSpeed = 350, jumpSpeed = 650, gravity = 1800;
        public float leftBound = -820, rightBound = 820, groundY = -200;
        public Phase CurrentPhase => phase.Value;

        // Intro timeline (seconds). Shot and dialogue line change together.
        const float ShotTwoAt = 2.7f, ShotThreeAt = 4.8f, FinalLineAt = 6.8f, BlinkDelay = 2f, AutoTitleAt = 11.3f, BlinkEndsAt = 8.75f;
        const float CharsPerSecond = 22f, RunFramesPerSecond = 12f, TitleFramesPerSecond = 24f, TitleInputDelay = .2f;
        const float ActorTitleScale = .6f, ActorTitleZoom = 1.25f, ActorPlayScale = .30f;
        const string IntroHelp = "Enter / click: continue    Esc: skip intro    R: replay";
        const string TitleHelp = "Press any key or click to begin";
        const string PlayHelp = "A / D or arrows: move    Space / W: jump    E at right edge: exit    R: replay";
        const string ExitHelp = "E / Enter / click: leave office";
        const string CompleteHelp = "Stage complete — connect On Exit to your scene flow. R: replay";
        const string WakeLine = "我怎麼睡著了？　要快點回家才行。";
        static readonly string[] Lines = { "連假前的最後一晚⋯⋯", "真想快點回家睡覺。", "送出資料就能回家了，我一定要喝一杯慶祝", "咦？奇怪⋯⋯" };
        public NarrativeSequence OpeningDialogue => openingDialogue;

        readonly ReactiveProperty<Phase> phase = new ReactiveProperty<Phase>(Phase.Intro);
        readonly ReactiveProperty<bool> nearExit = new ReactiveProperty<bool>();
        readonly List<Tween> phaseTweens = new List<Tween>();
        Sequence intro;
        Tween typing, breathing;
        float clock, phaseStartedAt, x, y, velocity, externalMove;
        int shownShot = -1, shownLine = -1;
        bool externalJump, externalAdvance, running;
        private Abilities.CharacterAudioFx audioFx;

        void Awake() => audioFx = GetComponent<Abilities.CharacterAudioFx>();

        void Start()
        {
            phase.CombineLatest(nearExit, HelpFor)
                .DistinctUntilChanged()
                .Subscribe(text => help.text = text)
                .AddTo(this);
            RectTransform arrowRect = arrow.rectTransform;
            Wave(-431, -419, Mathf.PI / 5, Ease.InOutSine, v => arrowRect.anchoredPosition = new Vector2(850, v)).SetLink(gameObject);
            Replay();
        }

        public void Replay()
        {
            audioFx?.StopAllSounds();
            KillPhaseTweens();
            phase.Value = Phase.Intro; phaseStartedAt = Time.time;
            x = -800; y = groundY; velocity = 0; externalMove = 0; externalJump = externalAdvance = false;
            nearExit.Value = false;
            SetAlpha(fade, 0); SetAlpha(topBar, 1); SetAlpha(bottomBar, 1);
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            title.gameObject.SetActive(false); prompt.gameObject.SetActive(false);
            actor.gameObject.SetActive(false); dialogueFrame.gameObject.SetActive(true);
            dialogue.gameObject.SetActive(true); arrow.gameObject.SetActive(true);
            dialogue.text = "";
            BuildIntro();
            SyncShot();
        }

        public void SetMove(float axis) { externalMove = Mathf.Clamp(axis, -1, 1); }
        public void Jump() { externalJump = true; }
        public void Advance() { externalAdvance = true; }

        public void SkipToTitle()
        {
            KillPhaseTweens();
            phase.Value = Phase.Title; phaseStartedAt = Time.time;
            // Show the lettering with the prompt before continuing the title flicker.
            SetTitleLights(true); ResetShot(); SetAlpha(fade, 0);
            SetAlpha(topBar, 0); SetAlpha(bottomBar, 0);
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            dialogueFrame.gameObject.SetActive(false); dialogue.text = "";
            dialogue.gameObject.SetActive(false); arrow.gameObject.SetActive(false);
            prompt.gameObject.SetActive(true); actor.gameObject.SetActive(true);

            RectTransform actorRect = actor.rectTransform;
            actorRect.anchoredPosition = new Vector2(540, -300);
            actorRect.localScale = Vector3.one * ActorTitleScale;
            Track(DOTween.To(() => ActorTitleScale, s => actorRect.localScale = Vector3.one * s, ActorTitleZoom, 3f).SetEase(Ease.Linear));
            // sin and |sin| motions: an InOutSine yoyo is a sine, an OutSine yoyo is |sine|.
            Track(Wave(526, 554, Mathf.PI / 2, Ease.InOutSine, v => SetAnchoredAxis(actorRect, 0, v))).Goto(Mathf.PI / 4, true);
            Track(Wave(-300, -290, Mathf.PI / 16, Ease.OutSine, v => SetAnchoredAxis(actorRect, 1, v)));
            SetAlpha(prompt, .45f);
            Track(Wave(.45f, 1f, Mathf.PI / 5, Ease.OutSine, a => SetAlpha(prompt, a)));

            // At 24 fps the reference lights and lettering turn on at frames 8, 16, and 21.
            Track(DOTween.Sequence()
                .AppendInterval(8 / TitleFramesPerSecond).AppendCallback(() => SetTitleLights(true))
                .AppendInterval(3 / TitleFramesPerSecond).AppendCallback(() => SetTitleLights(false))
                .AppendInterval(5 / TitleFramesPerSecond).AppendCallback(() => SetTitleLights(true))
                .AppendInterval(2 / TitleFramesPerSecond).AppendCallback(() => SetTitleLights(false))
                .AppendInterval(3 / TitleFramesPerSecond).AppendCallback(() => SetTitleLights(true))
                .SetUpdate(true));
            onTitle.Invoke();
        }

        public void BeginGameplay()
        {
            if (!showGameplayPreview)
            {
                // Keep the title animating while the gameplay scene loads.
                phase.Value = Phase.Complete;
                onGameplay.Invoke();
                return;
            }

            KillPhaseTweens();
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            SetAlpha(fade, 0); SetAlpha(topBar, 0); SetAlpha(bottomBar, 0);
            phase.Value = Phase.Play; phaseStartedAt = Time.time;
            x = -800; y = groundY; velocity = 0; nearExit.Value = false;
            background.sprite = shots[0]; ResetShot();
            title.gameObject.SetActive(false); prompt.gameObject.SetActive(false);
            dialogueFrame.gameObject.SetActive(true); actor.gameObject.SetActive(true);
            dialogue.gameObject.SetActive(true); arrow.gameObject.SetActive(true);
            actor.rectTransform.localScale = Vector3.one * ActorPlayScale;
            actor.rectTransform.anchoredPosition = new Vector2(x, y);
            ShowLine(WakeLine);
            onGameplay.Invoke();
        }

        public void Complete()
        {
            if (CurrentPhase != Phase.Play) return;
            phase.Value = Phase.Complete;
            onExit.Invoke();
        }

        void BuildIntro()
        {
            RectTransform bg = background.rectTransform;
            bg.localScale = Vector3.one * 1.65f; bg.anchoredPosition = new Vector2(-450, -270);
            intro = Track(DOTween.Sequence()
                .Insert(0, DOTween.To(() => 1.65f, s => bg.localScale = Vector3.one * s, 1.05f, ShotTwoAt).SetEase(Ease.Linear))
                .Insert(0, DOTween.To(() => new Vector2(-450, -270), p => bg.anchoredPosition = p, Vector2.zero, ShotTwoAt).SetEase(Ease.Linear)));
            if (blinkFrame != null)
                intro.Insert(BlinkDelay, DOTween.To(() => 0f, blinkFrame.SetTime, BlinkEndsAt, BlinkEndsAt).SetEase(Ease.Linear));
            // Without autoplay the finished timeline must stay alive, so Elapsed() keeps reporting its end.
            intro.AppendInterval(Mathf.Max(0, AutoTitleAt - intro.Duration()))
                .SetAutoKill(false)
                .OnUpdate(SyncShot)
                .OnComplete(() => { if (autoplay) SkipToTitle(); });
        }

        // Derives the shot from the timeline position, so seeking with Goto stays consistent.
        void SyncShot()
        {
            if (intro == null) return;
            float t = intro.Elapsed();
            int shot = t < ShotTwoAt ? 0 : t < ShotThreeAt ? 1 : 2;
            int line = t < ShotTwoAt ? 0 : t < ShotThreeAt ? 1 : t < FinalLineAt ? 2 : 3;
            if (line == shownLine) return;
            shownLine = line;
            shownShot = shot;
            background.sprite = shots[shot];
            ShowLine(openingDialogue != null && line < openingDialogue.Count ? openingDialogue.GetStep(line).text : Lines[line]);
            if (shot > 0 && breathing == null)
            {
                RectTransform bg = background.rectTransform;
                // One 2π loop covers both sin(t) and sin(2t), so the loop is seamless.
                breathing = Track(DOTween.To(() => 0f, p =>
                {
                    float s = ShotTwoAt + p;
                    bg.localScale = Vector3.one * (1 + .035f * Mathf.Sin(s));
                    bg.anchoredPosition = new Vector2(Mathf.Sin(s * 2) * 3, 0);
                }, Mathf.PI * 2, Mathf.PI * 2).SetEase(Ease.Linear).SetLoops(-1));
            }
        }

        void AdvanceIntro()
        {
            if (typing.IsActive()) { typing.Complete(); return; }
            float t = intro.Elapsed();
            if (t >= FinalLineAt) { SkipToTitle(); return; }
            intro.Goto(t < ShotTwoAt ? ShotTwoAt : t < ShotThreeAt ? ShotThreeAt : FinalLineAt, true);
            SyncShot();
        }

        void ShowLine(string line)
        {
            if (typing.IsActive()) typing.Kill();
            dialogue.text = "";
            typing = Track(dialogue.DOText(line, line.Length / CharsPerSecond).SetEase(Ease.Linear));
        }

        void SetTitleLights(bool lit)
        {
            background.sprite = shots[lit ? 4 : 3]; // Scene 05 / Scene 04
            title.gameObject.SetActive(lit);
        }

        void ResetShot() { background.rectTransform.localScale = Vector3.one; background.rectTransform.anchoredPosition = Vector2.zero; }

        void Update()
        {
            float dt = Time.deltaTime; clock += dt;
            var k = keyboardControl ? Keyboard.current : null;
            bool click = keyboardControl && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool advance = externalAdvance || click || (k != null && k.enterKey.wasPressedThisFrame);
            externalAdvance = false;
            if (CurrentPhase != Phase.Title && k != null && k.rKey.wasPressedThisFrame) { Replay(); return; }
            switch (CurrentPhase)
            {
                case Phase.Intro:
                    if (k != null && k.escapeKey.wasPressedThisFrame) { SkipToTitle(); return; }
                    if (advance) AdvanceIntro();
                    break;
                case Phase.Title:
                    if (Time.time - phaseStartedAt > TitleInputDelay && (advance || (k != null && k.anyKey.wasPressedThisFrame)))
                        BeginGameplay();
                    break;
                case Phase.Play:
                    TickRunner(dt, k, advance);
                    break;
            }
            externalJump = false;
            if (runFrames.Length > 0)
                actor.sprite = runFrames[CurrentPhase == Phase.Play && !running ? 0 : (int)(clock * RunFramesPerSecond) % runFrames.Length];
        }

        void TickRunner(float dt, Keyboard k, bool advance)
        {
            float move = externalMove;
            if (k != null) move += (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
            move = Mathf.Clamp(move, -1, 1); x = Mathf.Clamp(x + move * walkSpeed * dt, leftBound, rightBound);
            running = Mathf.Abs(move) > .01f;
            bool jump = externalJump || (k != null && (k.spaceKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame));
            if (jump && y <= groundY + .01f)
            {
                velocity = jumpSpeed;
                audioFx?.PlayCue(Abilities.AbilityFxCues.Jump);
            }
            velocity -= gravity * dt; y = Mathf.Max(groundY, y + velocity * dt); if (y == groundY && velocity < 0) velocity = 0;
            actor.rectTransform.anchoredPosition = new Vector2(x, y);
            if (running) actor.rectTransform.localScale = new Vector3(Mathf.Sign(move) * ActorPlayScale, ActorPlayScale, 1);
            nearExit.Value = x > rightBound - 100;
            if (nearExit.Value && (advance || (k != null && k.eKey.wasPressedThisFrame))) Complete();
        }

        string HelpFor(Phase current, bool atExit) => current switch
        {
            Phase.Intro => IntroHelp,
            Phase.Title => TitleHelp,
            Phase.Play => atExit ? ExitHelp : PlayHelp,
            _ => showGameplayPreview ? CompleteHelp : TitleHelp,
        };

        T Track<T>(T tween) where T : Tween
        {
            tween.SetLink(gameObject);
            phaseTweens.Add(tween);
            return tween;
        }

        void KillPhaseTweens()
        {
            foreach (Tween tween in phaseTweens)
                if (tween.IsActive()) tween.Kill();
            phaseTweens.Clear();
            intro = null; typing = null; breathing = null; shownShot = shownLine = -1;
        }

        static Tweener Wave(float from, float to, float halfPeriod, Ease ease, DOSetter<float> setter) =>
            DOTween.To(() => from, setter, to, halfPeriod).SetEase(ease).SetLoops(-1, LoopType.Yoyo);

        static void SetAnchoredAxis(RectTransform rect, int axis, float value)
        {
            Vector2 p = rect.anchoredPosition; p[axis] = value; rect.anchoredPosition = p;
        }

        static void SetAlpha(Image image, float alpha) { var c = image.color; c.a = alpha; image.color = c; }
    }
}

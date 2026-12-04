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
        public Image background, title, prompt, actor, fade, topBar, bottomBar;
        public ResponsiveBlinkFrame blinkFrame;
        public Text help;
        public Sprite[] shots, runFrames;
        public UnityEvent onTitle = new UnityEvent(), onGameplay = new UnityEvent(), onExit = new UnityEvent();
        public bool keyboardControl = true;
        [SerializeField, Tooltip("Use the local runner demo after the title. Disable when On Gameplay loads a separate scene.")]
        private bool showGameplayPreview = true;
        [SerializeField] private NarrativeSequence openingDialogue;
        [SerializeField] private NarrativeSequence previewDialogue;
        [SerializeField] private NarrativePlayer narrativePlayer;
        [SerializeField] private LevelSelectionMap levelSelectionMap;
        public float walkSpeed = 350, jumpSpeed = 650, gravity = 1800;
        public float leftBound = -820, rightBound = 820, groundY = -200;
        public Phase CurrentPhase => phase.Value;

        const float OpeningZoomDuration = 2.7f, BlinkStartsAt = 6f, BlinkEndsAt = 8.75f;
        const float RunFramesPerSecond = 12f, TitleFramesPerSecond = 24f, TitleInputDelay = .2f;
        const float ActorTitleScale = .6f, ActorTitleZoom = 1.25f, ActorPlayScale = .30f;
        public NarrativeSequence OpeningDialogue => openingDialogue;
        public NarrativePlayer DialoguePlayer => narrativePlayer;

        readonly ReactiveProperty<Phase> phase = new ReactiveProperty<Phase>(Phase.Intro);
        readonly ReactiveProperty<bool> nearExit = new ReactiveProperty<bool>();
        readonly List<Tween> phaseTweens = new List<Tween>();
        Tween framing, breathing;
        float clock, phaseStartedAt, x, y, velocity, externalMove;
        int shownShot = -1;
        bool externalJump, externalAdvance, running, stoppingDialogue, started;
        NarrativeInput narrativeInput;
        InputAction moveAction, jumpAction, replayAction, resetAction, drinkAction, advanceAction, mapAction;
        private Abilities.CharacterAudioFx audioFx;

        Vector2 defaultHelpPosition;
        int defaultHelpSize;
        float defaultHelpHeight;

        void Awake()
        {
            defaultHelpPosition = help.rectTransform.anchoredPosition;
            defaultHelpSize = help.fontSize;
            defaultHelpHeight = help.rectTransform.rect.height;
            audioFx = GetComponent<Abilities.CharacterAudioFx>();
            if (narrativePlayer != null) narrativeInput = narrativePlayer.GetComponent<NarrativeInput>();
            moveAction = KeyboardBindings.Action("Player/Move");
            jumpAction = KeyboardBindings.Action("Player/Jump");
            replayAction = KeyboardBindings.Action("Player/Restart");
            resetAction = KeyboardBindings.Action("Player/ResetLevel");
            drinkAction = KeyboardBindings.Action("Player/Drink");
            advanceAction = KeyboardBindings.Action("Game/DialogueAdvance");
            mapAction = KeyboardBindings.Action("Game/LevelMap");
        }

        void OnEnable()
        {
            // The opening has a Canvas runner and no PlayerInput to activate the player map.
            moveAction.actionMap.Enable();
            ControlPrompts.Changed += RefreshHelp;
            if (narrativePlayer != null)
            {
                narrativePlayer.CueRequested += OnCue;
                narrativePlayer.Finished += OnDialogueFinished;
            }
            if (started) Replay();
        }

        void Start()
        {
            phase.CombineLatest(nearExit, HelpFor)
                .DistinctUntilChanged()
                .Subscribe(_ => RefreshHelp())
                .AddTo(this);
            started = true;
            if (SceneFlowManager.ConsumeTitleRequest()) SkipToTitle();
            else Replay();
        }

        public void Replay()
        {
            if (!showGameplayPreview) SimpleGameMenu.SetTitleLeaderboardAvailable(false);
            if (levelSelectionMap != null) levelSelectionMap.SetTitleAvailable(false);
            audioFx?.StopAllSounds();
            StopDialogue();
            KillPhaseTweens();
            phase.Value = Phase.Intro; phaseStartedAt = Time.time;
            x = -800; y = groundY; velocity = 0; externalMove = 0; externalJump = externalAdvance = false;
            nearExit.Value = false;
            SetAlpha(fade, 0); SetAlpha(topBar, 1); SetAlpha(bottomBar, 1);
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            title.gameObject.SetActive(false); prompt.gameObject.SetActive(false);
            actor.gameObject.SetActive(false);
            if (narrativeInput != null) narrativeInput.enabled = keyboardControl;
            ShowShot(0);
            if (narrativePlayer == null || !narrativePlayer.TryPlay(openingDialogue, owner: this))
            {
                Debug.LogError("Intro requires the shared Narrative System and a valid opening sequence.", this);
                SkipToTitle();
            }
        }

        public void SetMove(float axis) { externalMove = Mathf.Clamp(axis, -1, 1); }
        public void Jump() { externalJump = true; }
        public void Advance() { externalAdvance = true; }

        public void SkipToTitle()
        {
            StopDialogue();
            KillPhaseTweens();
            phase.Value = Phase.Title; phaseStartedAt = Time.time;
            // Show the lettering with the prompt before continuing the title flicker.
            SetTitleLights(true); ResetShot(); SetAlpha(fade, 0);
            SetAlpha(topBar, 0); SetAlpha(bottomBar, 0);
            if (blinkFrame != null) blinkFrame.SetClosure(0);
            RefreshHelp(); actor.gameObject.SetActive(true);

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
            if (levelSelectionMap != null) levelSelectionMap.SetTitleAvailable(true);
            if (!showGameplayPreview) SimpleGameMenu.SetTitleLeaderboardAvailable(true);
            onTitle.Invoke();
        }

        public void BeginGameplay()
        {
            if (!showGameplayPreview) SimpleGameMenu.SetTitleLeaderboardAvailable(false);
            if (levelSelectionMap != null) levelSelectionMap.SetTitleAvailable(false);
            StopDialogue();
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
            actor.gameObject.SetActive(true);
            actor.rectTransform.localScale = Vector3.one * ActorPlayScale;
            actor.rectTransform.anchoredPosition = new Vector2(x, y);
            if (previewDialogue != null) narrativePlayer.TryPlay(previewDialogue, owner: this);
            onGameplay.Invoke();
        }

        public void Complete()
        {
            if (CurrentPhase != Phase.Play) return;
            StopDialogue();
            phase.Value = Phase.Complete;
            onExit.Invoke();
        }

        void ShowShot(int shot)
        {
            if (shot == shownShot) return;
            shownShot = shot;
            background.sprite = shots[shot];
            RectTransform bg = background.rectTransform;
            if (framing.IsActive()) framing.Kill();
            if (shot == 0)
            {
                bg.localScale = Vector3.one * 1.65f;
                bg.anchoredPosition = new Vector2(-450, -270);
                framing = Track(DOTween.Sequence()
                    .Join(bg.DOScale(1.05f, OpeningZoomDuration).SetEase(Ease.Linear))
                    .Join(bg.DOAnchorPos(Vector2.zero, OpeningZoomDuration).SetEase(Ease.Linear)));
            }
            if (shot > 0 && breathing == null)
            {
                // One 2π loop covers both sin(t) and sin(2t), so the loop is seamless.
                breathing = Track(DOTween.To(() => 0f, p =>
                {
                    float s = OpeningZoomDuration + p;
                    bg.localScale = Vector3.one * (1 + .035f * Mathf.Sin(s));
                    bg.anchoredPosition = new Vector2(Mathf.Sin(s * 2) * 3, 0);
                }, Mathf.PI * 2, Mathf.PI * 2).SetEase(Ease.Linear).SetLoops(-1));
            }
        }

        void OnCue(string cue)
        {
            if (CurrentPhase != Phase.Intro || !ReferenceEquals(narrativePlayer.Owner, this)) return;
            switch (cue)
            {
                case "intro.shot.1": ShowShot(0); break;
                case "intro.shot.2": ShowShot(1); break;
                case "intro.shot.3": ShowShot(2); break;
                case "intro.blink":
                    if (blinkFrame == null) { narrativePlayer.CompleteCue(cue); break; }
                    Track(DOTween.To(() => BlinkStartsAt, blinkFrame.SetTime, BlinkEndsAt,
                        BlinkEndsAt - BlinkStartsAt).SetEase(Ease.Linear)
                        .OnComplete(() => narrativePlayer.CompleteCue(cue)));
                    break;
            }
        }

        void OnDialogueFinished(bool completed)
        {
            if (!stoppingDialogue && isActiveAndEnabled && CurrentPhase == Phase.Intro) SkipToTitle();
        }

        void StopDialogue()
        {
            stoppingDialogue = true;
            try { if (narrativePlayer != null) narrativePlayer.CancelOwned(this); }
            finally { stoppingDialogue = false; }
        }

        void OnDisable()
        {
            ControlPrompts.Changed -= RefreshHelp;
            StopDialogue();
            KillPhaseTweens();
            if (narrativePlayer != null)
            {
                narrativePlayer.CueRequested -= OnCue;
                narrativePlayer.Finished -= OnDialogueFinished;
            }
            if (narrativeInput != null) narrativeInput.enabled = false;
            if (blinkFrame != null) blinkFrame.SetClosure(0);
        }

        void SetTitleLights(bool lit)
        {
            background.sprite = shots[lit ? 4 : 3]; // Scene 05 / Scene 04
            title.gameObject.SetActive(lit);
        }

        void ResetShot() { background.rectTransform.localScale = Vector3.one; background.rectTransform.anchoredPosition = Vector2.zero; }

        void Update()
        {
            if (SceneFlowManager.IsLoading || SimpleGameMenu.BlocksGameplayInput
                || (levelSelectionMap != null && levelSelectionMap.BlocksTitleInput)) return;
            float dt = Time.deltaTime; clock += dt;
            if (narrativeInput != null && narrativeInput.enabled != keyboardControl) narrativeInput.enabled = keyboardControl;
            var k = keyboardControl ? Keyboard.current : null;
            bool click = keyboardControl && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool jump = keyboardControl && jumpAction.WasPressedThisFrame();
            bool advance = externalAdvance || click || (keyboardControl && (!jump || ControlPrompts.UsingGamepad) && advanceAction.WasPressedThisFrame());
            if (CurrentPhase != Phase.Title && keyboardControl
                && (replayAction.WasPressedThisFrame() || resetAction.WasPressedThisFrame())) { Replay(); return; }
            switch (CurrentPhase)
            {
                case Phase.Intro:
                    // Physical dialogue input belongs to NarrativeInput; external controls use the same player.
                    if (externalAdvance) narrativePlayer.Advance();
                    break;
                case Phase.Title:
                    if (levelSelectionMap != null && keyboardControl && mapAction.WasPressedThisFrame())
                    {
                        levelSelectionMap.Open();
                        break;
                    }
                    // The map button handles this click on release instead of starting the story on press.
                    if (click && (SimpleGameMenu.IsTitleLeaderboardPosition(Mouse.current.position.ReadValue())
                        || (levelSelectionMap != null && levelSelectionMap.IsLaunchPosition(Mouse.current.position.ReadValue())))) break;
                    if (Time.time - phaseStartedAt > TitleInputDelay && (advance || (k != null && k.anyKey.wasPressedThisFrame)))
                        BeginGameplay();
                    break;
                case Phase.Play:
                    if (narrativePlayer.IsPlaying)
                    {
                        if (externalAdvance) narrativePlayer.Advance();
                    }
                    else TickRunner(dt, jump, advance);
                    break;
            }
            externalAdvance = false;
            externalJump = false;
            if (runFrames.Length > 0)
                actor.sprite = runFrames[CurrentPhase == Phase.Play && !running ? 0 : (int)(clock * RunFramesPerSecond) % runFrames.Length];
        }

        void TickRunner(float dt, bool jump, bool advance)
        {
            float move = externalMove;
            if (keyboardControl) move += moveAction.ReadValue<Vector2>().x;
            move = Mathf.Clamp(move, -1, 1); x = Mathf.Clamp(x + move * walkSpeed * dt, leftBound, rightBound);
            running = Mathf.Abs(move) > .01f;
            if ((externalJump || jump) && (y <= groundY + .01f || PlatformerMotor.UnlimitedJumps))
            {
                velocity = jumpSpeed;
                audioFx?.PlayCue(Abilities.AbilityFxCues.Jump);
            }
            velocity -= gravity * dt; y = Mathf.Max(groundY, y + velocity * dt); if (y == groundY && velocity < 0) velocity = 0;
            actor.rectTransform.anchoredPosition = new Vector2(x, y);
            if (running) actor.rectTransform.localScale = new Vector3(Mathf.Sign(move) * ActorPlayScale, ActorPlayScale, 1);
            nearExit.Value = x > rightBound - 100;
            if (nearExit.Value && (advance || (keyboardControl && drinkAction.WasPressedThisFrame()))) Complete();
        }

        void RefreshHelp()
        {
            bool titlePad = CurrentPhase == Phase.Title && ControlPrompts.UsingGamepad;
            if (CurrentPhase == Phase.Title) prompt.gameObject.SetActive(!titlePad);
            help.rectTransform.anchoredPosition = titlePad ? prompt.rectTransform.anchoredPosition : defaultHelpPosition;
            help.fontSize = titlePad ? 66 : defaultHelpSize;
            help.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titlePad ? 96f : defaultHelpHeight);
            help.text = HelpFor(CurrentPhase, nearExit.Value);
        }

        string HelpFor(Phase current, bool atExit) => current switch
        {
            Phase.Play when ControlPrompts.UsingGamepad && atExit => $"按 {ControlPrompts.Label("Game/DialogueAdvance")} 離開辦公室",
            Phase.Play when ControlPrompts.UsingGamepad => $"左搖桿或十字鍵移動　{ControlPrompts.Label("Player/Jump")} 跳躍　{ControlPrompts.Label("Player/Restart")} 重播",
            Phase.Play when atExit => $"{ControlPrompts.Label("Player/Drink")} / {ControlPrompts.Label("Game/DialogueAdvance")} / click: leave office",
            Phase.Play => $"{ControlPrompts.Label("Player/Move", "left")} / {ControlPrompts.Label("Player/Move", "right")}: move    "
                + $"{ControlPrompts.Label("Player/Jump")}: jump    {ControlPrompts.Label("Player/Restart")}: replay",
            Phase.Complete when showGameplayPreview => $"Stage complete. {ControlPrompts.Label("Player/Restart")}: replay",
            _ => string.Empty,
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
            framing = breathing = null; shownShot = -1;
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

using System.Collections;
using OverMyDeadBody.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OverMyDeadBody
{
    // Scene-local first-use presentation; grade and the actual skill stay on the actor.
    [DefaultExecutionOrder(1100), DisallowMultipleComponent]
    public sealed class FirstDrinkTutorial : MonoBehaviour
    {
        public enum Phase { Idle, Focusing, Drinking, Changing, Straining, WaitingForSkill, Flying, Landing, Returning }
        private const string Cue = "actor.first-fart";
        [SerializeField] private NarrativePlayer player;
        [SerializeField] private NarrativeSequence sequence;
        [SerializeField] private PlatformerMotor actor;
        [SerializeField] private RunnerAnimator visual;
        [SerializeField] private RoomCameraController roomCamera;
        [SerializeField] private Collider2D landingPlatform;
        [SerializeField] private CanvasGroup prompt;
        [SerializeField] private TMP_Text promptText;
        [SerializeField] private GameObject keyPrompt;
        [SerializeField] private UnityEngine.UI.Text keyGlyph;
        [SerializeField, Min(0.1f)] private float focusSeconds = 0.65f;
        [SerializeField, Range(0.3f, 1f)] private float focusScale = 0.56f;
        [SerializeField, Min(0.1f)] private float changeSeconds = 1.1f;
        [SerializeField, Min(0.1f)] private float strainSeconds = 1.8f;
        [SerializeField, Min(0.1f)] private float landingClearance = 0.9f;
        [SerializeField, Min(0.1f)] private float returnSeconds = 0.65f;

        public Phase CurrentPhase { get; private set; }
        public bool WaitingForPress => CurrentPhase == Phase.WaitingForSkill;
        public Collider2D LandingPlatform => landingPlatform;

        private CharacterAbilityController character;
        private Rigidbody2D body;
        private Collider2D shape;
        private PlayerInput deviceInput;
        private InputAction skillAction;
        private SpriteRenderer sprite;
        private Coroutine routine;
        private Camera sceneCamera;
        private Vector3 cameraPosition, visualPosition, visualScale;
        private Quaternion visualRotation;
        private Color visualColor;
        private float cameraSize, focusStarted, savedGravity;
        private bool focused, cameraWasEnabled, skillPressed, guiding;
        private Vector3 returnPosition;
        private float returnSize, returningAt;

        private void Awake()
        {
            character = actor.GetComponent<CharacterAbilityController>();
            body = actor.GetComponent<Rigidbody2D>();
            shape = actor.GetComponent<Collider2D>();
            deviceInput = actor.GetComponent<PlayerInput>();
            sprite = visual.GetComponent<SpriteRenderer>();
            sceneCamera = roomCamera.GetComponent<Camera>();
            skillAction = deviceInput.actions.FindAction("Sober", true);
            HidePrompt();
        }

        private void OnEnable()
        {
            player.Started += OnStarted;
            player.CueRequested += OnCue;
            player.Finished += OnFinished;
            skillAction.performed += OnSkillPressed;
        }

        private void OnStarted()
        {
            if (player.Sequence != sequence) return;
            cameraPosition = sceneCamera.transform.position;
            cameraSize = sceneCamera.orthographicSize;
            cameraWasEnabled = roomCamera.enabled;
            roomCamera.enabled = false;
            visualPosition = visual.transform.localPosition;
            visualScale = visual.transform.localScale;
            visualRotation = visual.transform.localRotation;
            visualColor = sprite.color;
            focusStarted = Time.unscaledTime;
            focused = true;
            CurrentPhase = Phase.Focusing;
        }

        private void OnCue(string cue)
        {
            if (cue != Cue || player.Sequence != sequence || !focused) return;
            routine = StartCoroutine(Execute());
        }

        private void OnSkillPressed(InputAction.CallbackContext context)
        {
            if (WaitingForPress && Time.timeScale > 0f) skillPressed = true;
        }

        private IEnumerator Execute()
        {
            if (landingPlatform == null || !landingPlatform.gameObject.activeInHierarchy || character.Grade < 1)
            {
                Abort();
                yield break;
            }
            CurrentPhase = Phase.Drinking;
            yield return new WaitForSeconds(Mathf.Max(0.1f, visual.PlayDrinkPresentation()));
            CurrentPhase = Phase.Changing;
            ShowPrompt("身體好像怪怪的⋯⋯");
            yield return new WaitForSeconds(changeSeconds);
            CurrentPhase = Phase.Straining;
            visual.SetStrainPresentation(true);
            ShowPrompt("嗚⋯⋯憋不住了！");
            yield return new WaitForSeconds(strainSeconds);
            // Never buffer an earlier press or auto-advance this teaching moment.
            skillPressed = false;
            CurrentPhase = Phase.WaitingForSkill;
            while (!skillPressed)
            {
                ShowKeyPrompt();
                yield return null;
            }
            visual.SetStrainPresentation(false);
            RestoreVisual();
            HidePrompt();
            int gradeBefore = character.Grade;
            if (!player.TryYieldMotion(Cue) || !character.HandleAction(skillAction.name) || character.Grade >= gradeBefore)
            {
                Abort();
                yield break;
            }
            CurrentPhase = Phase.Flying;
            // The same K action supplies the real bottle cost, launch, animation, sound and FX.
            if (!player.TryResumeMotion(Cue))
            {
                Abort();
                yield break;
            }
            savedGravity = body.gravityScale;
            guiding = true;
            Bounds target = landingPlatform.bounds;
            float rise = Mathf.Max(0.1f, target.max.y - shape.bounds.min.y);
            float launch = body.linearVelocity.y;
            if (launch <= 0f) { Abort(); yield break; }
            // A gentle tutorial-only arc reaches the authored platform with normal 2D collisions.
            float gravity = Mathf.Min(Mathf.Abs(Physics2D.gravity.y * savedGravity), launch * launch / (2f * (rise + landingClearance)));
            gravity = Mathf.Max(0.1f, gravity);
            body.gravityScale = gravity / Mathf.Max(0.1f, Mathf.Abs(Physics2D.gravity.y));
            float flightSeconds = (launch + Mathf.Sqrt(Mathf.Max(0f, launch * launch - 2f * gravity * rise))) / gravity;
            float targetX = target.max.x - shape.bounds.extents.x - 0.45f;
            float horizontalSpeed = (targetX - body.position.x) / Mathf.Max(0.1f, flightSeconds);
            float until = Time.time + flightSeconds + 2f;
            bool airborne = false;
            while (Time.time < until)
            {
                airborne |= !actor.IsGrounded;
                if (airborne && actor.IsGrounded) break;
                float delta = targetX - body.position.x;
                float speed = Mathf.Sign(delta) == Mathf.Sign(horizontalSpeed)
                    ? Mathf.Sign(delta) * Mathf.Min(Mathf.Abs(horizontalSpeed), Mathf.Abs(delta) / Time.fixedDeltaTime) : 0f;
                body.linearVelocity = new Vector2(speed, body.linearVelocity.y);
                yield return new WaitForFixedUpdate();
            }
            bool landed = airborne && actor.IsGrounded && shape.bounds.max.x > target.min.x &&
                shape.bounds.min.x < target.max.x && Mathf.Abs(shape.bounds.min.y - target.max.y) < 0.15f;
            RestorePhysics();
            if (!landed) { Abort(); yield break; }
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            CurrentPhase = Phase.Landing;
            ShowPrompt("原來放屁可以飛起來！");
            yield return new WaitForSeconds(0.55f);
            HidePrompt();
            returnPosition = sceneCamera.transform.position;
            returnSize = sceneCamera.orthographicSize;
            returningAt = Time.unscaledTime;
            CurrentPhase = Phase.Returning;
            yield return new WaitForSecondsRealtime(returnSeconds);
            routine = null;
            Cleanup();
            player.CompleteCue(Cue);
        }

        private string BindingLabel()
        {
            string group = deviceInput.currentControlScheme;
            for (int i = 0; i < skillAction.bindings.Count; i++)
            {
                var binding = skillAction.bindings[i];
                if (!binding.isComposite && !binding.isPartOfComposite &&
                    binding.groups.Contains(string.IsNullOrEmpty(group) ? "Keyboard&Mouse" : group))
                    return skillAction.GetBindingDisplayString(i);
            }
            return skillAction.GetBindingDisplayString();
        }

        private void LateUpdate()
        {
            if (!focused) return;
            if (CurrentPhase == Phase.Returning)
            {
                float t = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - returningAt) / returnSeconds);
                sceneCamera.transform.position = Vector3.Lerp(returnPosition, cameraPosition, t);
                sceneCamera.orthographicSize = Mathf.Lerp(returnSize, cameraSize, t);
                return;
            }
            float focus = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - focusStarted) / focusSeconds);
            Vector3 point = actor.transform.position + Vector3.up * 0.35f;
            point.z = cameraPosition.z;
            Rect frame = roomCamera.CurrentRoomBounds;
            float halfHeight = cameraSize * focusScale;
            float halfWidth = halfHeight * sceneCamera.aspect;
            if (frame.width >= halfWidth * 2f) point.x = Mathf.Clamp(point.x, frame.xMin + halfWidth, frame.xMax - halfWidth);
            if (frame.height >= halfHeight * 2f) point.y = Mathf.Clamp(point.y, frame.yMin + halfHeight, frame.yMax - halfHeight);
            sceneCamera.transform.position = Vector3.Lerp(cameraPosition, point, focus);
            sceneCamera.orthographicSize = Mathf.Lerp(cameraSize, cameraSize * focusScale, focus);
            bool strain = CurrentPhase == Phase.Straining || WaitingForPress;
            if (CurrentPhase != Phase.Changing && !strain) return;
            float pulse = Mathf.Sin(Time.time * (strain ? 28f : 9f));
            visual.transform.localScale = Vector3.Scale(visualScale, new Vector3(1f + pulse * (strain ? 0.065f : 0.025f), 1f - pulse * (strain ? 0.065f : 0.025f), 1f));
            visual.transform.localRotation = visualRotation * Quaternion.Euler(0, 0, strain ? pulse * 1.5f : pulse * 4f);
            visual.transform.localPosition = visualPosition + Vector3.right * (strain ? pulse * 0.012f : 0f);
            sprite.color = Color.Lerp(visualColor, new Color(1f, 0.6f, 0.65f, visualColor.a), strain ? 0.5f : 0.25f);
            if (WaitingForPress && prompt != null) prompt.alpha = 0.88f + Mathf.Sin(Time.unscaledTime * 5f) * 0.12f;
        }

        private void ShowPrompt(string message)
        {
            if (keyPrompt != null) keyPrompt.SetActive(false);
            if (promptText != null) promptText.gameObject.SetActive(true);
            if (promptText != null) promptText.text = message;
            if (prompt != null) prompt.alpha = 1f;
        }
        private void ShowKeyPrompt()
        {
            if (keyPrompt == null || keyGlyph == null)
            {
                ShowPrompt("按一下  [ " + BindingLabel() + " ]  放屁！");
                return;
            }
            promptText.gameObject.SetActive(false);
            if (!keyPrompt.activeSelf) keyPrompt.SetActive(true);
            keyGlyph.text = BindingLabel();
            if (prompt != null) prompt.alpha = 1f;
        }
        private void HidePrompt()
        {
            if (keyPrompt != null) keyPrompt.SetActive(false);
            if (prompt != null) prompt.alpha = 0f;
        }
        private void RestoreVisual()
        {
            if (!focused) return;
            visual.SetStrainPresentation(false);
            visual.transform.localPosition = visualPosition;
            visual.transform.localScale = visualScale;
            visual.transform.localRotation = visualRotation;
            sprite.color = visualColor;
        }
        private void RestorePhysics()
        {
            if (!guiding) return;
            body.gravityScale = savedGravity;
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            guiding = false;
        }
        private void Abort()
        {
            routine = null;
            Cleanup();
            player.Cancel();
        }
        private void OnFinished(bool completed)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            Cleanup();
        }
        private void Cleanup()
        {
            RestorePhysics();
            RestoreVisual();
            HidePrompt();
            if (focused)
            {
                sceneCamera.transform.position = cameraPosition;
                sceneCamera.orthographicSize = cameraSize;
                roomCamera.enabled = cameraWasEnabled;
                roomCamera.RequestCut();
            }
            focused = skillPressed = false;
            CurrentPhase = Phase.Idle;
        }
        private void OnDisable()
        {
            player.Started -= OnStarted;
            player.CueRequested -= OnCue;
            player.Finished -= OnFinished;
            skillAction.performed -= OnSkillPressed;
            bool interrupted = focused;
            OnFinished(false);
            if (interrupted) player.Cancel();
        }
    }
}

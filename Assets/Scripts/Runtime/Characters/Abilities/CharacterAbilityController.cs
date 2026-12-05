using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    [RequireComponent(typeof(PlatformerMotor), typeof(PlatformerInput), typeof(Rigidbody2D))]
    public sealed class CharacterAbilityController : MonoBehaviour
    {
        [SerializeField] private CharacterLoadout initialLoadout;
        // K is a fart: it spends one bottle (one grade) and lifts the body like a flap, also mid-air (web fartHop 560 px/s).
        [SerializeField] private string fartAction = "Sober";
        [SerializeField, Min(0f)] private float fartHopSpeed = 8.75f;

        private sealed class SkillSlot
        {
            public SkillDefinition definition;
            public bool enabled = true;
        }

        private sealed class MechanicSlot
        {
            public MechanicDefinition definition;
            public CharacterMechanic runtime;
            public bool enabled = true;
        }

        private readonly Dictionary<string, SkillSlot> skills = new(StringComparer.Ordinal);
        private readonly Dictionary<string, MechanicSlot> mechanics = new(StringComparer.Ordinal);
        private readonly HashSet<object> worldDeferrals = new();
        private readonly CompositeDisposable subscriptions = new();
        private MechanicSlot[] mechanicSnapshot = Array.Empty<MechanicSlot>();
        private SkillExecution activeExecution;
        private PlatformerInput input;
        [NonSerialized] private bool initialized, previousAirJump, usedAirSkill, loadoutApplied, manageAirJump;
        [SerializeField, Range(0f, 0.15f)] private float airbornePickupBuffer = 0.08f;
        private double pickupPressUntil = double.NegativeInfinity;
        private float skillGravity;
        private string activeSkillId;
        private bool worldTimerPending;
        private int extraBottleCapacity;
        // A skill press that is refused (not drunk yet, combo still running) is retried this long, like the jump buffer.
        private const float SkillBuffer = 0.15f;
        private string bufferedAction;
        private float bufferLeft;

        public PlatformerMotor Motor { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public Collider2D Shape { get; private set; }
        public AbilityPhysics Physics { get; private set; }
        public float MoveInput => input.Move;
        public int Facing { get; private set; } = 1;
        public int Grade { get; private set; }
        internal int BaseMaximumGrade { get; private set; }
        internal int GradeLimit => BaseMaximumGrade > 0 ? BaseMaximumGrade + extraBottleCapacity : 0;
        // A drink already collected remains usable after the capacity bonus is removed.
        public int MaximumGrade => Mathf.Max(Grade, GradeLimit);
        public int WorldGrade { get; private set; }
        public bool IsWorldDelayPending => worldTimerPending;
        public int NextWorldGrade { get; private set; }
        public bool IsWorldPending => worldTimerPending || worldDeferrals.Count > 0;
        public string ActiveSkillId => activeSkillId;
        public bool IsGradeChangeBlocked => activeExecution?.BlocksGradeChange ?? false;
        public string LastDenial { get; private set; }
        public IEnumerable<string> SkillIds => skills.Keys;
        public IEnumerable<string> MechanicIds => mechanics.Keys;

        public event Action Changed;
        public event Action<int> GradeChanged;
        internal event Action GradeCapacityChanged;
        public event Action<int> WorldStageChanged;
        public event Action<string> SkillStarted;
        public event Action<string, bool> SkillEnded;
        public event Action<AbilityFxEvent> FxRequested;
        public event Action RuntimeReset;

        public void RequestFx(string cue, Vector2 position, Vector2 direction) =>
            FxRequested?.Invoke(new AbilityFxEvent(cue, position, direction));

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (initialized)
                return;

            Motor = GetComponent<PlatformerMotor>();
            input = GetComponent<PlatformerInput>();
            Body = GetComponent<Rigidbody2D>();
            Shape = GetComponent<Collider2D>();
            Physics = new AbilityPhysics(this);
            previousAirJump = Motor.AirJumpEnabled;
            initialized = true;
        }

        private void OnEnable()
        {
            Initialize();
            Motor.Respawned += ResetRuntime;
            Motor.MotionInterrupted += InterruptSkill;
            input.ActionPressed.Subscribe(OnActionPressed).AddTo(subscriptions);
            if (!loadoutApplied && initialLoadout != null)
            {
                ApplyLoadout(initialLoadout);
            }
            else
            {
                Motor.AirJumpEnabled = manageAirJump ? false : previousAirJump;
                foreach (MechanicSlot slot in mechanicSnapshot)
                {
                    if (slot.enabled && slot.runtime == null)
                        Attach(slot);
                }
            }
        }

        private void OnDisable()
        {
            subscriptions.Clear();
            Motor.Respawned -= ResetRuntime;
            Motor.MotionInterrupted -= InterruptSkill;
            InterruptSkill();
            foreach (MechanicSlot slot in mechanicSnapshot)
            {
                slot.runtime?.Dispose();
                slot.runtime = null;
            }
            pickupPressUntil = double.NegativeInfinity;
            usedAirSkill = false; bufferedAction = null;
            worldTimerPending = false;
            worldDeferrals.Clear();
            Motor.AirJumpEnabled = previousAirJump;
        }

        public void ApplyLoadout(CharacterLoadout loadout)
        {
            if (loadout == null)
                throw new ArgumentNullException(nameof(loadout));

            Initialize();
            ClearRuntime();
            loadoutApplied = true;
            manageAirJump = loadout.ManageAirJump;
            Motor.AirJumpEnabled = manageAirJump ? false : previousAirJump;
            foreach (MechanicDefinition mechanic in loadout.Mechanics)
                AddMechanic(mechanic);

            foreach (SkillDefinition skill in loadout.Skills)
                GrantSkill(skill);
        }

        public bool GrantSkill(SkillDefinition definition)
        {
            Initialize();
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id) || skills.ContainsKey(definition.Id))
                return false;

            // Two skills must not react to the same input action on one actor.
            foreach (SkillSlot slot in skills.Values)
            {
                if (!string.IsNullOrEmpty(definition.InputAction) && slot.definition.InputAction == definition.InputAction)
                    return false;
            }

            skills.Add(definition.Id, new SkillSlot { definition = definition });
            Changed?.Invoke();
            return true;
        }

        public bool RevokeSkill(string id)
        {
            if (id == null || !skills.Remove(id))
                return false;

            if (activeSkillId == id)
                InterruptSkill();

            Changed?.Invoke();
            return true;
        }

        public bool SetSkillEnabled(string id, bool value)
        {
            if (id == null || !skills.TryGetValue(id, out SkillSlot slot))
                return false;

            slot.enabled = value;
            if (!value && activeSkillId == id)
                InterruptSkill();

            Changed?.Invoke();
            return true;
        }

        public bool IsSkillEnabled(string id) => id != null && skills.TryGetValue(id, out SkillSlot slot) && slot.enabled;

        public bool TryUseSkill(string id)
        {
            if (!CanUseSkill(id, out string reason))
                return Deny(reason);

            SkillSlot slot = skills[id];
            SkillContext context = new(this);

            if (!Motor.TryAcquireMotion(this))
                return Deny("角色移動正由其他系統控制。");

            skillGravity = Body.gravityScale;
            activeSkillId = id;
            try
            {
                activeExecution = slot.definition.CreateExecution(context)
                    ?? throw new InvalidOperationException("A skill must create an execution.");
            }
            catch
            {
                InterruptSkill();
                throw;
            }

            usedAirSkill |= slot.definition.OncePerAirborne;
            LastDenial = null;
            SkillStarted?.Invoke(id);
            Changed?.Invoke();
            return true;
        }

        // Read-only availability for every HUD/level; using a skill goes through these same checks.
        public bool CanUseSkill(string id, out string reason)
        {
            if (!isActiveAndEnabled || Motor == null || !Motor.isActiveAndEnabled || Body == null || !Body.simulated)
            { reason = "角色目前不能使用技能。"; return false; }
            if (id == null || !skills.TryGetValue(id, out SkillSlot slot) || !slot.enabled)
            { reason = "尚未持有或已停用這項技能。"; return false; }
            if (activeExecution != null)
            { reason = "技能連段尚未結束。"; return false; }
            if (slot.definition.OncePerAirborne && usedAirSkill)
            { reason = "落地後才能再次使用。"; return false; }
            return slot.definition.CanStart(new SkillContext(this), out reason);
        }

        private bool Deny(string reason)
        {
            LastDenial = reason;
            return false;
        }

        public bool AddMechanic(MechanicDefinition definition)
        {
            Initialize();
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id) || mechanics.ContainsKey(definition.Id))
                return false;

            foreach (MechanicSlot other in mechanics.Values)
            {
                if (!string.IsNullOrEmpty(definition.ExclusiveChannel) &&
                    other.definition.ExclusiveChannel == definition.ExclusiveChannel)
                    return false;
            }

            MechanicSlot slot = new() { definition = definition };
            mechanics.Add(definition.Id, slot);
            RefreshSnapshot();
            try
            {
                if (isActiveAndEnabled)
                    Attach(slot);
            }
            catch
            {
                mechanics.Remove(definition.Id);
                RefreshSnapshot();
                slot.runtime?.Dispose();
                throw;
            }

            Changed?.Invoke();
            return true;
        }

        public bool RemoveMechanic(string id)
        {
            if (id == null || !mechanics.TryGetValue(id, out MechanicSlot slot))
                return false;

            mechanics.Remove(id);
            RefreshSnapshot();
            slot.runtime?.Dispose();
            slot.runtime = null;
            InterruptSkill();
            Changed?.Invoke();
            return true;
        }

        public bool SetMechanicEnabled(string id, bool value)
        {
            if (id == null || !mechanics.TryGetValue(id, out MechanicSlot slot))
                return false;

            if (slot.enabled == value)
                return true;

            slot.enabled = value;
            if (value && isActiveAndEnabled)
            {
                Attach(slot);
            }
            else if (!value)
            {
                slot.runtime?.Dispose();
                slot.runtime = null;
                InterruptSkill();
            }

            Changed?.Invoke();
            return true;
        }

        public bool IsMechanicEnabled(string id) => id != null && mechanics.TryGetValue(id, out MechanicSlot slot) && slot.enabled;

        // Route direct status controls through the same authority and locks as E/K input.
        public bool TrySetGrade(int grade)
        {
            if (!isActiveAndEnabled || !Motor.isActiveAndEnabled || !Body.simulated)
                return Deny("角色目前不能切換醉階。");

            foreach (MechanicSlot slot in mechanicSnapshot)
            {
                if (!IsLive(slot) || slot.runtime is not ICharacterGradeControl control)
                    continue;

                if (!control.TrySetGrade(grade, out string reason))
                    return Deny(reason);

                LastDenial = null;
                return true;
            }

            return Deny("角色尚未啟用醉階機制。");
        }

        public bool HandleAction(string action)
        {
            if (!isActiveAndEnabled || !Motor.isActiveAndEnabled || !Body.simulated)
                return false;

            UpdateFacing();

            int before = Grade;
            foreach (MechanicSlot slot in mechanicSnapshot)
            {
                if (!IsLive(slot) || !slot.runtime.HandleAction(action)) continue;
                if (action == fartAction && Grade < before) Fart();
                return true;
            }

            foreach (SkillSlot slot in skills.Values)
            {
                if (slot.definition.InputAction == action)
                    return TryUseSkill(slot.definition.Id);
            }

            return false;
        }

        private void OnActionPressed(string action)
        {
            if (action == fartAction || action == "Shadow")
            {
                pickupPressUntil = double.NegativeInfinity;
                bufferedAction = null;
            }
            if (action == fartAction && Grade == 0 && CanUsePickupBuffer())
                pickupPressUntil = Time.timeAsDouble + airbornePickupBuffer;
            if (!HandleAction(action)) BufferSkill(action);
        }

        private bool CanUsePickupBuffer() => Motor.isActiveAndEnabled && Body.simulated &&
            !Motor.IsGrounded && !Motor.HasMotionControl && !SimpleGameMenu.BlocksGameplayInput;

        public void CancelBufferedFart() => pickupPressUntil = double.NegativeInfinity;

        // Called only after a real pickup has committed its grade, anchor and story callbacks.
        public void CompleteBottlePickup()
        {
            bool spend = Time.timeAsDouble <= pickupPressUntil && Grade > 0 && CanUsePickupBuffer();
            pickupPressUntil = double.NegativeInfinity;
            if (spend) HandleAction(fartAction);
        }

        private void BufferSkill(string action)
        {
            foreach (SkillSlot slot in skills.Values)
                if (slot.definition.InputAction == action) { bufferedAction = action; bufferLeft = SkillBuffer; return; }
        }

        private void Fart()
        {
            // A skill that owns the body keeps its own motion; the bottle is still spent.
            if (!Motor.HasMotionControl) Motor.Launch(fartHopSpeed);
            RequestFx(AbilityFxCues.Fart, Body.position, Vector2.down);
        }

        private void FixedUpdate() => Tick(Time.fixedDeltaTime);

        // Explicit tick also lets deterministic verification exercise the same runtime as FixedUpdate.
        public void Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));

            if (seconds == 0f)
                return;

            if (!isActiveAndEnabled || !Motor.isActiveAndEnabled || !Body.simulated)
            {
                InterruptSkill();
                return;
            }

            if (Motor.IsGrounded || Motor.HasMotionControl) pickupPressUntil = double.NegativeInfinity;
            UpdateFacing();

            foreach (MechanicSlot slot in mechanicSnapshot)
            {
                if (IsLive(slot))
                    slot.runtime.Tick(seconds);
            }

            // A callback may cancel or replace the active skill during its tick.
            SkillExecution execution = activeExecution;
            execution?.Tick(seconds);
            if (execution != null && ReferenceEquals(execution, activeExecution) && execution.IsComplete)
                EndSkill(false);

            if (bufferedAction != null && (bufferLeft -= seconds) >= 0f)
            {
                if (HandleAction(bufferedAction)) bufferedAction = null;
            }
            else bufferedAction = null;

            if (activeExecution == null && Motor.IsGrounded && usedAirSkill)
            {
                usedAirSkill = false;
                Changed?.Invoke();
            }
        }

        private void UpdateFacing()
        {
            if (activeExecution == null && Mathf.Abs(input.Move) > 0.01f)
                Facing = input.Move > 0f ? 1 : -1;
        }

        private void Attach(MechanicSlot slot)
        {
            slot.runtime = slot.definition.CreateRuntime(this)
                ?? throw new InvalidOperationException("A mechanic must create a runtime.");
            slot.runtime.OnAdded();
        }

        private bool IsLive(MechanicSlot slot) =>
            slot.enabled && slot.runtime != null &&
            mechanics.TryGetValue(slot.definition.Id, out MechanicSlot current) && ReferenceEquals(current, slot);

        private void RefreshSnapshot()
        {
            // Mechanics may add/remove mechanics from callbacks while this snapshot is being read.
            mechanicSnapshot = new MechanicSlot[mechanics.Count];
            mechanics.Values.CopyTo(mechanicSnapshot, 0);
        }

        public void InterruptSkill()
        {
            pickupPressUntil = double.NegativeInfinity;
            EndSkill(true);
        }

        private void EndSkill(bool cancelled)
        {
            if (activeSkillId == null)
                return;

            string id = activeSkillId;
            SkillExecution execution = activeExecution;
            activeExecution = null;
            activeSkillId = null;
            try
            {
                execution?.Dispose();
            }
            finally
            {
                Body.gravityScale = skillGravity;
                Motor.ReleaseMotion(this);
                SkillEnded?.Invoke(id, cancelled);
                Changed?.Invoke();
            }
        }

        public void ResetRuntime()
        {
            InterruptSkill();
            pickupPressUntil = double.NegativeInfinity;
            usedAirSkill = false; bufferedAction = null;
            worldDeferrals.Clear();
            foreach (MechanicSlot slot in mechanicSnapshot)
            {
                if (IsLive(slot))
                    slot.runtime.Reset();
            }

            RuntimeReset?.Invoke();
            Changed?.Invoke();
        }

        private void ClearRuntime()
        {
            InterruptSkill();
            MechanicSlot[] previousMechanics = mechanicSnapshot;
            bufferedAction = null;
            pickupPressUntil = double.NegativeInfinity;
            mechanics.Clear();
            skills.Clear();
            RefreshSnapshot();
            foreach (MechanicSlot slot in previousMechanics)
            {
                slot.runtime?.Dispose();
                slot.runtime = null;
            }

            usedAirSkill = false;
            worldTimerPending = false;
            worldDeferrals.Clear();
            RuntimeReset?.Invoke();
        }

        internal void SetGrade(int grade, int maximum)
        {
            BaseMaximumGrade = maximum;
            Grade = Mathf.Clamp(grade, 0, GradeLimit);
            GradeChanged?.Invoke(Grade);
            Changed?.Invoke();
        }

        internal void SetExtraBottleCapacity(int extra)
        {
            if (extraBottleCapacity == extra) return;
            extraBottleCapacity = extra;
            GradeCapacityChanged?.Invoke();
            Changed?.Invoke();
        }

        internal void SetWorldPending(bool value, int nextGrade = 0)
        {
            if (worldTimerPending == value && (!value || NextWorldGrade == nextGrade)) return;
            NextWorldGrade = nextGrade;
            worldTimerPending = value;
            Changed?.Invoke();
        }

        internal void PublishWorldStage(int grade)
        {
            WorldGrade = grade;
            WorldStageChanged?.Invoke(grade);
            Changed?.Invoke();
        }

        public void SetWorldDeferred(object owner, bool value)
        {
            bool changed = value ? worldDeferrals.Add(owner) : worldDeferrals.Remove(owner);
            if (changed) Changed?.Invoke();
        }
    }
}

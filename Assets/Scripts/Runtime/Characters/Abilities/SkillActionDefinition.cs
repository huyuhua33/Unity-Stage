using System;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    public abstract class SkillActionDefinition : ScriptableObject
    {
        public virtual bool CanStart(SkillContext context, out string reason) { reason = null; return true; }
        public abstract SkillExecution CreateExecution(SkillContext context);
    }

    // Restores the gravity value present before this action, even when a skill is revoked mid-chain.
    public abstract class MotionActionExecution : SkillExecution
    {
        protected readonly SkillContext Context;
        protected readonly float OriginalGravity;
        protected float Elapsed;
        protected bool Complete;
        private bool disposed;
        public override bool IsComplete => Complete;

        protected MotionActionExecution(SkillContext context)
        {
            Context = context;
            OriginalGravity = context.Body.gravityScale;
        }

        public override void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (Context.Body != null) Context.Body.gravityScale = OriginalGravity;
        }
    }
}

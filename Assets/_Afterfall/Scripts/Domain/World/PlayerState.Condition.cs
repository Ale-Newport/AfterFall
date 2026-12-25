using Afterfall.Domain.Survival;

namespace Afterfall.Domain.World
{
    public sealed partial class PlayerState
    {
        /// <summary>Fatigue, nerves and the infection; null (older saves, bare test worlds) has no effect and is made on first use.</summary>
        public ConditionState Condition { get; set; }

        /// <summary>The survivor's condition, made if there is none yet.</summary>
        public ConditionState EnsureCondition() => Condition ?? (Condition = new ConditionState());
    }
}

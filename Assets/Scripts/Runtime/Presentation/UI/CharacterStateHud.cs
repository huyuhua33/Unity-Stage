using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DisallowMultipleComponent]
    public sealed class CharacterStateHud : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private UnityEngine.UI.Text label;
        [SerializeField] private bool showDetails = true;
        private CharacterAbilityController bound;
        private CharacterHazardResponse reaction;

        private void OnEnable()
        {
            ControlPrompts.Changed += Refresh;
            BindTarget(character != null ? character : LevelWorldState.FindSceneCharacter(gameObject.scene));
        }
        private void Start() { if (bound == null) BindTarget(LevelWorldState.FindSceneCharacter(gameObject.scene)); }
        private void OnDisable()
        {
            ControlPrompts.Changed -= Refresh;
            Unsubscribe();
        }

        public void BindTarget(CharacterAbilityController target)
        {
            Unsubscribe();
            character = target;
            if (TryGetComponent<WorldStateFeedback>(out var feedback)) feedback.BindTarget(target);
            if (character != null && isActiveAndEnabled)
            {
                bound = character;
                bound.Changed += Refresh;
                reaction = character.GetComponent<CharacterHazardResponse>();
                if (reaction != null) reaction.StateChanged += Refresh;
            }
            Refresh();
        }

        private void Unsubscribe()
        {
            if (bound != null) bound.Changed -= Refresh;
            if (reaction != null) reaction.StateChanged -= Refresh;
            reaction = null;
            bound = null;
        }

        private void Refresh()
        {
            if (label == null || character == null) return;
            bool hurt = reaction != null && reaction.IsReacting;
            string hazard = reaction?.CurrentState switch
            {
                CharacterHazardKind.Electricity => "觸電",
                CharacterHazardKind.Fall => "失足墜落",
                CharacterHazardKind.BrokenGlass => "踩到碎玻璃",
                CharacterHazardKind.Train => "被列車撞到",
                CharacterHazardKind.Bin => "被垃圾桶怪咬到",
                CharacterHazardKind.Drown => "掉進污水",
                _ => "受傷"
            };
            label.transform.parent.gameObject.SetActive(showDetails || hurt);
            if (hurt && reaction.CanSkip)
            {
                label.text = $"按 {ControlPrompts.Label("Player/Jump")} 回檢查點";
                label.color = Color.white;
                return;
            }
            if (!showDetails)
            {
                label.text = hurt ? $"{hazard}，返回檢查點⋯⋯" : string.Empty;
                label.color = Color.white;
                return;
            }
            string world = StateName(character.WorldGrade) + (character.IsWorldPending ? "（切換中）" : string.Empty);
            string skill;
            if (hurt) skill = "受傷中不可用";
            else if (!character.IsSkillEnabled("drunk-shadow")) skill = "未持有";
            else if (character.Grade == 0) skill = "清醒時不可用";
            else if (character.ActiveSkillId != null) skill = "施展中";
            else skill = "已解鎖";
            string actor = hurt ? hazard : $"{StateName(character.Grade)} {character.Grade}/{character.MaximumGrade}";
            string skillName = character.Grade == 1 ? "放屁" : "醉影";
            label.text = $"角色：{actor}　世界：{world}\n{ControlPrompts.Label("Player/Shadow")} {skillName}：{skill}　{ControlPrompts.Label("Player/Sober")} 放屁";
            label.color = character.IsWorldPending ? new Color(1f, 0.82f, 0.4f) : new Color(0.88f, 0.94f, 1f);
        }

        private static string StateName(int grade) => grade == 0 ? "清醒" : grade == 1 ? "微醺" : grade == 2 ? "酒醉" : "大醉";
    }
}

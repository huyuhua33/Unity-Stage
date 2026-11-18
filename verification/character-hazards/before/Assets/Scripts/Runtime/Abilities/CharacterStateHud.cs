using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    [DisallowMultipleComponent]
    public sealed class CharacterStateHud : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private UnityEngine.UI.Text label;
        private CharacterAbilityController bound;

        private void OnEnable() => BindTarget(character != null ? character : LevelWorldState.FindSceneCharacter(gameObject.scene));
        private void Start() { if (bound == null) BindTarget(LevelWorldState.FindSceneCharacter(gameObject.scene)); }
        private void OnDisable() => Unsubscribe();

        public void BindTarget(CharacterAbilityController target)
        {
            Unsubscribe();
            character = target;
            if (character != null && isActiveAndEnabled)
            {
                bound = character;
                bound.Changed += Refresh;
            }
            Refresh();
        }

        private void Unsubscribe()
        {
            if (bound != null) bound.Changed -= Refresh;
            bound = null;
        }

        private void Refresh()
        {
            if (label == null || character == null) return;
            string world = StateName(character.WorldGrade) + (character.IsWorldPending ? "（切換中）" : string.Empty);
            string skill;
            if (!character.IsSkillEnabled("drunk-shadow")) skill = "未持有";
            else if (character.Grade == 0) skill = "清醒時不可用";
            else if (character.ActiveSkillId != null) skill = "施展中";
            else skill = "已解鎖";
            label.text = $"角色：{StateName(character.Grade)} {character.Grade}/{character.MaximumGrade}　世界：{world}\nJ 醉影：{skill}　E 喝酒／K 清醒";
            label.color = character.IsWorldPending ? new Color(1f, 0.82f, 0.4f) : new Color(0.88f, 0.94f, 1f);
        }

        private static string StateName(int grade) => grade == 0 ? "清醒" : grade == 1 ? "微醺" : grade == 2 ? "酒醉" : "大醉";
    }
}

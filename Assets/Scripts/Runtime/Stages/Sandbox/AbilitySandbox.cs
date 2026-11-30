using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    public sealed class AbilitySandbox : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private SkillDefinition shadow;
        [SerializeField] private Transform spawn;
        [SerializeField] private SkillImpactTarget[] breakables;
        private GUIStyle label;
        private DrunkStatusManager status;

        private void Awake() => status = character.GetComponent<DrunkStatusManager>();

        private void Update()
        {
            if (character.Motor.Position.y < -5f)
            {
                character.RequestFx(AbilityFxCues.Death, character.Body.position, Vector2.zero);
                Restart();
            }
        }
        public void Restart()
        {
            character.Motor.Respawn(spawn.position);
            foreach (SkillImpactTarget target in breakables) if (target != null) target.Restore();
        }
        private void OnGUI()
        {
            if (SimpleGameMenu.BlocksGameplayInput) return;
            label ??= new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = Color.white } };
            label.fontSize = Mathf.Clamp(Screen.height / 45, 12, 18);
            GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(720, Screen.width - 32), 140), GUI.skin.box);
            string drink = KeyboardBindings.Label("Player/Drink");
            string sober = KeyboardBindings.Label("Player/Sober");
            string shadowKey = KeyboardBindings.Label("Player/Shadow");
            GUILayout.Label($"技能試驗場   {KeyboardBindings.Label("Player/Move", "left")}/{KeyboardBindings.Label("Player/Move", "right")} 移動 · "
                + $"{KeyboardBindings.Label("Player/Jump")} 跳 · {drink} 升階 · {sober} 降階 · {shadowKey} 一階放屁／高階醉影", label);
            GUILayout.Label($"醉階 {character.Grade}/{character.MaximumGrade}   世界 {character.WorldGrade} {(character.IsWorldPending ? "（切換中）" : "")}   技能 {character.ActiveSkillId ?? "待命"}", label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("新增醉影")) character.GrantSkill(shadow);
            if (GUILayout.Button("移除醉影")) character.RevokeSkill(shadow.Id);
            if (GUILayout.Button("重來")) Restart();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"{drink} 喝一口")) character.HandleAction("Drink");
            if (GUILayout.Button($"{sober} 降一階")) character.HandleAction("Sober");
            if (GUILayout.Button($"{shadowKey} 放屁／醉影")) character.HandleAction("Shadow");
            GUILayout.EndHorizontal();
            if (status != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Sober")) status.SetSober();
                if (GUILayout.Button("Drunk1")) status.SetDrunk1();
                if (GUILayout.Button("Drunk2")) status.SetDrunk2();
                if (GUILayout.Button("Drunk3")) status.SetDrunk3();
                GUILayout.EndHorizontal();
            }
            if (!string.IsNullOrEmpty(character.LastDenial)) GUILayout.Label(character.LastDenial, label);
            GUILayout.EndArea();
        }
    }
}

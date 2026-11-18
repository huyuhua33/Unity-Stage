using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.UI;

namespace OverMyDeadBody
{
    public sealed class Day2WorldStatus : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController character;
        [SerializeField] private Text label;
        private float refreshAt;

        private void Update()
        {
            if (character == null || label == null || Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + 0.1f;
            string actor = Name(character.Grade), world = Name(character.WorldGrade);
            label.text = character.IsWorldPending
                ? $"角色：{actor}　世界：{world} → 切換中（請稍候）"
                : $"角色：{actor}　世界：{world}　E 喝酒／K 清醒";
            label.color = character.IsWorldPending ? new Color(1f, 0.77f, 0.32f) : new Color(0.82f, 0.9f, 1f);
        }

        private static string Name(int grade) => grade == 0 ? "清醒" : grade == 1 ? "微醺" : "大醉";
    }
}

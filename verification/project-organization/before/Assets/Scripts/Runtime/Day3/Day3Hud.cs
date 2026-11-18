using UnityEngine;
using UnityEngine.UI;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    public sealed class Day3Hud : MonoBehaviour
    {
        [SerializeField] private CharacterAbilityController actor;
        [SerializeField] private Day3BodyController bodies;
        [SerializeField] private Text label;
        private string previous;
        private void Update()
        {
            string state = actor.Grade > 0 ? "微醺 · J 留身體" : bodies.BodyCount > 0 ? "清醒 · J 收回身體" : "清醒 · 尋找酒瓶";
            string text = $"{state}　身體 {bodies.BodyCount}\n世界：{(actor.WorldGrade > 0 ? "微醺" : "清醒")}{(actor.IsWorldPending ? " · 三秒後切換" : "")}";
            if (text == previous) return;
            previous = text;
            label.text = text;
        }
    }
}

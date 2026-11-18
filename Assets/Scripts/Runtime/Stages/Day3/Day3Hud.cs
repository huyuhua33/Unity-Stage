using UnityEngine;
using UnityEngine.UI;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    public sealed class Day3Hud : MonoBehaviour
    {
        public const string ControlsHint = "A / D 移動　Space 跳　J 一階放屁　B 留身體／收回　E 升醉度　K 降醉度　R 重來　G 飛行";
        [SerializeField] private CharacterAbilityController actor;
        [SerializeField] private Day3BodyController bodies;
        [SerializeField] private Text label;
        private string previous;
        private void Update()
        {
            string state = actor.Grade > 0 ? "微醺 · J 放屁" : "清醒 · J 不可用";
            string text = $"{state}　B 留身體／收回　身體 {bodies.BodyCount}\n世界：{(actor.WorldGrade > 0 ? "微醺" : "清醒")}{(actor.IsWorldPending ? " · 三秒後切換" : "")}";
            if (text == previous) return;
            previous = text;
            label.text = text;
        }
    }
}

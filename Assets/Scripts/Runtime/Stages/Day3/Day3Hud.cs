using UnityEngine;
using UnityEngine.UI;
using OverMyDeadBody.Abilities;

namespace OverMyDeadBody
{
    public sealed class Day3Hud : MonoBehaviour
    {
        public const string ControlsHint = "A / D 移動　Space 跳　J 留身體／收回　K 放屁（花一瓶）　R 重來　G 飛行";
        [SerializeField] private CharacterAbilityController actor;
        [SerializeField] private Day3BodyController bodies;
        [SerializeField] private Text label;
        private string previous;
        private void Update()
        {
            string state = actor.Grade > 0 ? "微醺 · K 放屁" : "清醒";
            string text = $"{state}　J 留身體／收回　身體 {bodies.BodyCount}\n世界：{(actor.WorldGrade > 0 ? "微醺" : "清醒")}{(actor.IsWorldPending ? " · 三秒後切換" : "")}";
            if (text == previous) return;
            previous = text;
            label.text = text;
        }
    }
}

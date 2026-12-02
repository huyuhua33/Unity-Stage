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
        private string fartButton;
        private void OnEnable()
        {
            ControlPrompts.Changed += RefreshButton;
            RefreshButton();
        }
        private void OnDisable() => ControlPrompts.Changed -= RefreshButton;
        private void RefreshButton() => fartButton = ControlPrompts.Label("Player/Sober");
        private void Update()
        {
            string state = actor.Grade > 0 ? $"微醺 · {fartButton} 放屁" : "清醒";
            string text = $"{state}　酒瓶 {actor.Grade}/{actor.MaximumGrade}　身體 {bodies.BodyCount}\n世界：{(actor.WorldGrade > 0 ? "微醺" : "清醒")}{(actor.IsWorldPending ? " · 切換中" : "")}";
            if (text == previous) return;
            previous = text;
            label.text = text;
        }
    }
}

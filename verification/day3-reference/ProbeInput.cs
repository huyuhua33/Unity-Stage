using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class ProbeInput
{
    public static async Task<string> Run()
    {
        var actor = UnityEngine.Object.FindAnyObjectByType<CharacterAbilityController>();
        var bodies = actor.GetComponent<Day3BodyController>();
        var player = actor.GetComponent<PlayerInput>();
        var bottle = UnityEngine.Object.FindObjectsByType<Day3AnchorBottle>().First(x => x.GetComponentInParent<Day3Room>().id == "L3-1");
        actor.Motor.Respawn(bottle.WakePosition);
        await Task.Delay(100);
        bodies.SetAnchor(bottle);
        actor.TrySetGrade(1);
        actor.Motor.Relocate(new Vector2(6.5f, 7.5f));
        var action = player.actions.FindAction("Shadow");
        int performed = 0;
        Action<InputAction.CallbackContext> handler = context => performed++;
        action.performed += handler;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); InputSystem.Update();
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.J)); InputSystem.Update();
        var immediate = new { actor.Grade, actor.ActiveSkillId, actor.LastDenial, performed, action.enabled,
            devices = player.devices.Select(d => d.displayName).ToArray(), bindings = action.bindings.Select(b => b.effectivePath).ToArray(), keys = Keyboard.current.jKey.isPressed };
        await Task.Delay(120);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); InputSystem.Update();
        action.performed -= handler;
        string result = JsonConvert.SerializeObject(new { passed = performed == 1 && bodies.BodyCount == 1, immediate,
            after = new { actor.Grade, actor.ActiveSkillId, actor.LastDenial, performed, bodies.BodyCount, bodies.HasAnchor, position = actor.Motor.Position.ToString() } }, Formatting.Indented);
        File.WriteAllText("verification/day3-reference/input-probe.json", result);
        return result;
    }
}

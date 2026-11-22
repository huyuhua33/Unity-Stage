using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEngine;

public static class MeasureJump
{
    private static async Task Wait(float seconds)
    {
        float until = Time.time + seconds;
        while (Time.time < until) await Task.Delay(8);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var original = UnityEngine.Object.FindAnyObjectByType<LevelProgressController>();
        var loadout = (CharacterLoadout)new SerializedObject(original.GetComponent<CharacterAbilityController>()).FindProperty("initialLoadout").objectReferenceValue;
        var floor = new GameObject("Difficulty probe floor");
        floor.transform.position = new Vector3(-200f, 99.5f);
        floor.AddComponent<BoxCollider2D>().size = new Vector2(80f, 1f);
        var runner = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab"), new Vector3(-220f, 101f), Quaternion.identity);
        runner.name = "Difficulty probe runner";
        var input = runner.GetComponent<PlatformerInput>();
        var motor = runner.GetComponent<PlatformerMotor>();
        var actor = runner.GetComponent<CharacterAbilityController>();
        actor.ApplyLoadout(loadout);
        input.SetOverride(true);
        try
        {
            input.Feed(1f, false);
            await Wait(0.5f);
            if (!motor.IsGrounded) throw new Exception("Probe did not settle on floor.");
            float startX = motor.Position.x, startFeet = runner.GetComponent<Collider2D>().bounds.min.y;
            float peak = 0f, clearStart = float.NaN, clearEnd = float.NaN;
            input.Feed(1f, true);
            input.Press("Jump");
            float until = Time.time + 2f;
            do
            {
                await Wait(0.015f);
                float height = runner.GetComponent<Collider2D>().bounds.min.y - startFeet;
                peak = Mathf.Max(peak, height);
                if (height >= 0.6f)
                {
                    if (float.IsNaN(clearStart)) clearStart = motor.Position.x;
                    clearEnd = motor.Position.x;
                }
            } while ((!motor.IsGrounded || peak < 0.1f) && Time.time < until);
            var result = new
            {
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                loadout = loadout.name, airJumpEnabled = motor.AirJumpEnabled,
                apex = peak, range = motor.Position.x - startX,
                rangeAboveGlass = clearEnd - clearStart,
                colliderWidth = runner.GetComponent<Collider2D>().bounds.size.x,
                maxGlassWidth = clearEnd - clearStart - runner.GetComponent<Collider2D>().bounds.size.x,
                fixedDeltaTime = Time.fixedDeltaTime
            };
            string json = JsonConvert.SerializeObject(result, Formatting.Indented);
            File.WriteAllText("verification/level-difficulty/" + result.scene + "-jump.json", json);
            return json;
        }
        finally
        {
            input.SetOverride(false);
            UnityEngine.Object.Destroy(runner);
            UnityEngine.Object.Destroy(floor);
        }
    }
}

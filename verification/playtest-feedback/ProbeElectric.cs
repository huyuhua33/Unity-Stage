using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Newtonsoft.Json;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using UnityEngine;
public static class ProbeElectric
{
    public static async Task<string> Run()
    {
        var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Assets/Scenes/Day2.unity");
        while (!op.isDone) await Task.Delay(15);
        var story = UnityEngine.Object.FindAnyObjectByType<Day2Narrative>(); story.enabled = false;
        var actor = story.Actor; var c = actor.GetComponent<CharacterAbilityController>();
        actor.Relocate(new Vector2(5, 2.1f)); c.TrySetGrade(1);
        while (c.IsWorldPending) await Task.Delay(15);
        var wire = UnityEngine.Object.FindObjectsByType<Day2ElectricHazard>(FindObjectsInactive.Include).Single(x=>x.name == "Raised Short Wire");
        var box = wire.GetComponent<BoxCollider2D>();
        var center = (Vector2)wire.transform.TransformPoint(box.offset);
        actor.Relocate(new Vector2(center.x, 2.02f)); Physics2D.SyncTransforms();
        await Task.Delay(200);
        var rows = new List<object>();
        var reaction = actor.GetComponent<CharacterHazardResponse>();
        rows.Add(new { setup = "before", center = center.ToString(), box = box.size.ToString(), offset = box.offset.ToString(), actor = actor.Position.ToString(), world = c.WorldGrade, accepted = c.TrySetGrade(0) });
        float begin = Time.time;
        while (Time.time < begin + 5)
        {
            rows.Add(new { t=Time.time-begin, p=actor.Position.ToString(), velocity=actor.Velocity.ToString(), c.Grade,c.WorldGrade,c.IsWorldPending,
                active=wire.gameObject.activeInHierarchy, powered=wire.IsPowered, hitbox=box.enabled, bounds=box.bounds.ToString(), actorBounds=c.Shape.bounds.ToString(), reacting=reaction.IsReacting, kind=reaction.CurrentState.ToString(), grounded=actor.IsGrounded });
            await Task.Delay(80);
        }
        File.WriteAllText("verification/playtest-feedback/electric-probe.json",JsonConvert.SerializeObject(rows,Formatting.Indented));
        return "Recorded electricity restoration.";
    }
}

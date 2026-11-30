using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using OverMyDeadBody;
using OverMyDeadBody.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class VerifyDay3Reset
{
    private const string BodySkill = "day3-body";

    public static async Task<string> Run()
    {
        var route = Object.FindAnyObjectByType<Day3Route>();
        Check(Application.isPlaying && route != null && route.CurrentRoom == "L3-0", "Start in a fresh Day3 Play Mode session.");

        var progress = route.GetComponent<LevelProgressController>();
        var actor = route.GetComponent<CharacterAbilityController>();
        var input = route.GetComponent<PlatformerInput>();
        var bodies = route.GetComponent<Day3BodyController>();
        var bottlesBeforeReset = GetBottles("L3-2");
        Check(bottlesBeforeReset.Length >= 2, "The second room provides two bottles to exercise the anchor stack.");

        route.EnterRoom("L3-2");
        var roomCheckpoint = progress.Checkpoint;
        Check(route.CurrentRoom == "L3-2", "Enter room 3-2 before retrying.");
        PickUp(bottlesBeforeReset[0], actor);
        PickUp(bottlesBeforeReset[1], actor);
        Check(actor.Grade == 2 && actor.IsWorldDelayPending, "Two bottle pickups queue Day3 world changes.");
        Check(actor.HandleAction("Shadow"), "J starts the first placement.");
        actor.Tick(0.02f);
        Check(bottlesBeforeReset[1].HoldsBody && bodies.BodyCount == 1 && actor.Grade == 1,
            "J places a body using the last bottle and preserves the earlier anchor.");
        var plank = Day3BodyPlank.Active.Single();
        Check(actor.HandleAction("Shadow"), "J starts the second placement.");
        Check(actor.ActiveSkillId == BodySkill && actor.Motor.HasMotionControl, "A second placement is queued when R is pressed.");

        input.SetOverride(true);
        try
        {
            input.Press("Restart");
            Check(route.CurrentRoom == "L3-2" && progress.Checkpoint == roomCheckpoint &&
                Vector2.Distance(actor.Motor.Position, roomCheckpoint.position) < 0.2f, "R returns to the currently saved room checkpoint.");
            CheckReset(actor, bodies);
            Check(!plank.gameObject.activeSelf && !bottlesBeforeReset[1].HoldsBody, "R immediately removes the old collider and releases its bottle.");
        }
        finally
        {
            input.SetOverride(false);
        }

        PickUp(bottlesBeforeReset[1], actor);
        Check(actor.Grade == 1 && bodies.HasAnchor, "The bottle that held a body can be collected again.");
        Check(actor.HandleAction("Shadow"), "J works again after collecting a bottle following R.");
        actor.Tick(0.02f);
        Check(bodies.BodyCount == 1 && actor.IsWorldDelayPending, "Body placement preserves the world queue.");
        Check(actor.HandleAction("Shadow"), "A sober player can queue a recall.");
        progress.Respawn();
        Check(route.CurrentRoom == "L3-2", "Checkpoint respawn stays in the current room.");
        CheckReset(actor, bodies);

        PickUp(bottlesBeforeReset[1], actor);
        Check(actor.HandleAction("Sober") && actor.Grade == 0 && actor.Motor.Velocity.y > 0f, "K works again after respawn.");
        PickUp(bottlesBeforeReset[0], actor);
        Check(actor.HandleAction("Shadow"), "J starts again before the pause-menu restart.");
        actor.Tick(0.02f);
        Check(bodies.BodyCount == 1 && actor.IsWorldDelayPending, "The menu restart starts with an active body and world queue.");
        Check(actor.HandleAction("Shadow"), "A recall is queued before restarting from the menu.");

        var menu = Object.FindAnyObjectByType<SimpleGameMenu>();
        float playTimeScale = Time.timeScale;
        menu.Open();
        menu.GetComponentsInChildren<Button>(true).Single(button => button.name == "Restart Button").onClick.Invoke();
        menu.Close();
        Check(menu.IsOpen && Time.timeScale == 0f, "The pause menu keeps the outgoing scene paused while it reloads.");
        var wait = Stopwatch.StartNew();
        while (route != null || SceneFlowManager.IsLoading)
        {
            Check(wait.Elapsed.TotalSeconds < 15, "The pause menu reloads Day3.");
            await Task.Delay(20);
        }

        route = Object.FindAnyObjectByType<Day3Route>();
        Check(route != null && route.CurrentRoom == "L3-0" && Time.timeScale == playTimeScale,
            "The pause menu restart returns to the first room and restores gameplay time.");
        actor = route.GetComponent<CharacterAbilityController>();
        bodies = route.GetComponent<Day3BodyController>();
        CheckReset(actor, bodies);
        var firstBottle = GetBottles("L3-1").First();
        route.EnterRoom("L3-1");
        PickUp(firstBottle, actor);
        Check(actor.HandleAction("Shadow"), "J works after the pause menu restarts Day3.");
        actor.Tick(0.02f);
        Check(bodies.BodyCount == 1 && firstBottle.HoldsBody, "A fresh body is created after reloading.");
        Check(actor.HandleAction("Shadow"), "J recalls the fresh body.");
        actor.Tick(0.02f);
        Check(bodies.BodyCount == 0 && !firstBottle.HoldsBody && actor.IsWorldDelayPending,
            "Recall releases the body and leaves the world timer running.");

        menu = Object.FindAnyObjectByType<SimpleGameMenu>();
        var controls = menu.transform.Find("Menu Overlay/Controls Panel/Content");
        Check(controls.Find("Use skill/Keys").GetComponent<TMP_Text>().text == "J" &&
              controls.Find("Use skill/Action").GetComponent<TMP_Text>().text == "Leave or recall body" &&
              controls.Find("Decrease drunkenness/Keys").GetComponent<TMP_Text>().text == "K" &&
              controls.Find("Decrease drunkenness/Action").GetComponent<TMP_Text>().text == "Fart / spend a bottle",
            "The menu shows the active Day3 controls.");
        return "PASS: Day3 R and checkpoint respawn return to the saved room. The pause menu restarts at 3-0. J and K remain usable afterward.";
    }

    private static Day3AnchorBottle[] GetBottles(string roomId) =>
        Object.FindObjectsByType<Day3Room>().Single(room => room.id == roomId).GetComponentsInChildren<Day3AnchorBottle>();

    private static void PickUp(Day3AnchorBottle bottle, CharacterAbilityController actor) =>
        bottle.SendMessage("OnTriggerEnter2D", actor.Shape);

    private static void CheckReset(CharacterAbilityController actor, Day3BodyController bodies)
    {
        Check(actor.ActiveSkillId == null && !actor.Motor.HasMotionControl && actor.Motor.enabled && actor.Body.simulated,
            "Reset cancels queued skills and restores normal movement.");
        Check(actor.Grade == 0 && actor.WorldGrade == 0 && !actor.IsWorldDelayPending,
            "Reset clears the bottle count and uncommitted world changes.");
        Check(!bodies.HasAnchor && bodies.BodyCount == 0 && Day3BodyPlank.Active.Count == 0,
            "Reset clears return anchors and body platforms.");
        actor.Tick(1f);
        Check(actor.WorldGrade == 0 && !actor.IsWorldDelayPending && bodies.BodyCount == 0,
            "Queued work does not resume after the original delay elapses.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

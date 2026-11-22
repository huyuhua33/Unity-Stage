using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyUpperBoundaries
{
    const string Folder = "verification/d2-reference-limits/";
    public static async Task<string> Run()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Day2") throw new Exception("Run in D2 Play Mode.");
        var checks = new List<string>();
        Action<bool, string> check = (value, message) => { if (!value) throw new Exception(message); checks.Add(message); };
        var actualScene = SceneManager.GetActiveScene();
        var actor = Object.FindAnyObjectByType<PlatformerMotor>();
        var shapeTemplate = actor.GetComponent<BoxCollider2D>();
        var layout = JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"));
        var fixture = SceneManager.CreateScene("D2 upper boundary probes", new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        var physics = fixture.GetPhysicsScene2D();
        try
        {
            foreach (var data in layout["ceiling_walls"].Children<JObject>())
            {
                string name = (string)data["name"];
                var placed = actualScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider2D>(true)).Single(c => c.name == name);
                check(placed.enabled && placed.gameObject.activeInHierarchy && !placed.isTrigger && !placed.usedByEffector,
                    name + ": saved scene inherits a full solid partition.");
                Physics2D.SyncTransforms();
                check(Mathf.Abs(placed.bounds.min.x - (float)data["x"] / 64f) < 0.001f &&
                    Mathf.Abs(placed.bounds.min.y - (float)data["bottom"] / 64f) < 0.001f &&
                    Mathf.Abs(placed.bounds.max.y - 11.25f) < 0.001f,
                    name + ": world position and open passage height match the reference.");
                var wall = new GameObject(name);
                SceneManager.MoveGameObjectToScene(wall, fixture);
                wall.transform.position = new Vector3(0f, 4f);
                var box = wall.AddComponent<BoxCollider2D>();
                box.size = placed.size; box.offset = placed.offset;
                var probe = new GameObject("Runner collider probe");
                SceneManager.MoveGameObjectToScene(probe, fixture);
                probe.transform.localScale = actor.transform.lossyScale;
                var body = probe.AddComponent<Rigidbody2D>(); body.gravityScale = 0f; body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                var shape = probe.AddComponent<BoxCollider2D>(); shape.size = shapeTemplate.size; shape.offset = shapeTemplate.offset;
                Physics2D.SyncTransforms();
                Bounds bounds = box.bounds;
                float halfWidth = shape.size.x * Mathf.Abs(probe.transform.lossyScale.x) * 0.5f;
                float halfHeight = shape.size.y * Mathf.Abs(probe.transform.lossyScale.y) * 0.5f;
                Vector2 offset = Vector2.Scale(shape.offset, probe.transform.lossyScale);
                Action<Vector2, Vector2> drive = (center, velocity) => {
                    body.position = center - offset; body.linearVelocity = Vector2.zero; Physics2D.SyncTransforms();
                    for (int step = 0; step < 50; step++) { body.linearVelocity = velocity; physics.Simulate(0.02f); }
                };
                drive(new Vector2(bounds.min.x - halfWidth - .12f, bounds.min.y + halfHeight + .03f), Vector2.right * 6f);
                check(shape.bounds.max.x <= bounds.min.x + .025f && body.IsTouching(box), name + ": upper side blocks passage.");
                drive(new Vector2(bounds.center.x, bounds.min.y - halfHeight - .12f), Vector2.up * 8f);
                check(shape.bounds.max.y <= bounds.min.y + .025f && body.IsTouching(box), name + ": jumping into the underside is blocked.");
                drive(new Vector2(bounds.min.x - halfWidth - .12f, bounds.min.y - halfHeight - .12f), Vector2.right * 6f);
                check(shape.bounds.min.x > bounds.max.x + .1f, name + ": the authored lower passage stays open to the Runner.");
                Object.Destroy(probe); Object.Destroy(wall); await Task.Delay(1);
            }
            string json = JsonConvert.SerializeObject(new { passed = true, count = checks.Count, checks,
                coverage = "Real D2 scene partitions and isolated Unity 2D collision probes using the saved Runner shape. Not a full-level traversal." }, Formatting.Indented);
            File.WriteAllText(Folder + "upper-boundaries-play.json", json); return json;
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "upper-boundaries-play.json", JsonConvert.SerializeObject(new { passed = false, checks, error = error.ToString() }, Formatting.Indented));
            throw;
        }
        finally { await SceneManager.UnloadSceneAsync(fixture); }
    }
}

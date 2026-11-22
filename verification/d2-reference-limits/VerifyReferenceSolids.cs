using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OverMyDeadBody;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class VerifyReferenceSolids
{
    const string Folder = "verification/d2-reference-limits/";
    static readonly List<string> checks = new();
    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        checks.Add(message);
    }

    public static async Task<string> Run()
    {
        checks.Clear();
        Check(Application.isPlaying && SceneManager.GetActiveScene().name == "Day2", "Runs in D2 Play Mode.");
        var probeScene = SceneManager.CreateScene("D2 wall collision probes", new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        var physics = probeScene.GetPhysicsScene2D();
        var layout = JObject.Parse(File.ReadAllText("Assets/Settings/Day2/Layout.json"));
        var actor = Object.FindAnyObjectByType<PlatformerMotor>();
        var actorBox = actor.GetComponent<BoxCollider2D>();
        int startFrame = Time.frameCount;
        try
        {
            foreach (var data in layout["props"].Children<JObject>())
            {
                string name = (string)data["name"];
                var placed = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider2D>(true))
                    .Single(c => c.name == name);
                Check(placed.enabled && placed.gameObject.activeInHierarchy && !placed.isTrigger && !placed.usedByEffector,
                    name + ": live scene instance is solid.");
                string path = "Assets/Prefabs/Day2/Props/" + name.Replace(' ', '_') + ".prefab";
                var wall = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), probeScene);
                wall.transform.position = new Vector3(checks.Count * 30f, 0f, 0f);
                var collider = wall.GetComponent<BoxCollider2D>();
                Physics2D.SyncTransforms();
                Bounds bounds = collider.bounds;
                var probe = new GameObject("Runner collider probe");
                SceneManager.MoveGameObjectToScene(probe, probeScene);
                probe.transform.localScale = actor.transform.lossyScale;
                var body = probe.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                var shape = probe.AddComponent<BoxCollider2D>();
                shape.size = actorBox.size;
                shape.offset = actorBox.offset;
                float halfWidth = shape.size.x * Mathf.Abs(probe.transform.lossyScale.x) * 0.5f;
                float halfHeight = shape.size.y * Mathf.Abs(probe.transform.lossyScale.y) * 0.5f;
                Vector2 centerOffset = Vector2.Scale(shape.offset, probe.transform.lossyScale);
                Action<Vector2, Vector2> drive = (center, velocity) =>
                {
                    body.position = center - centerOffset;
                    body.linearVelocity = Vector2.zero;
                    Physics2D.SyncTransforms();
                    for (int step = 0; step < 45; step++) { body.linearVelocity = velocity; physics.Simulate(0.02f); }
                };
                drive(new Vector2(bounds.min.x - halfWidth - 0.12f, bounds.min.y + halfHeight + 0.03f), Vector2.right * 6f);
                Check(shape.bounds.max.x <= bounds.min.x + 0.025f && body.IsTouching(collider), name + ": lower left side blocks walking underneath.");
                drive(new Vector2(bounds.max.x + halfWidth + 0.12f, bounds.min.y + halfHeight + 0.03f), Vector2.left * 6f);
                Check(shape.bounds.min.x >= bounds.max.x - 0.025f && body.IsTouching(collider), name + ": lower right side blocks walking underneath.");
                drive(new Vector2(bounds.center.x, bounds.min.y - halfHeight - 0.12f), Vector2.up * 8f);
                Check(shape.bounds.max.y <= bounds.min.y + 0.025f && body.IsTouching(collider), name + ": underside blocks upward passage.");
                drive(new Vector2(bounds.center.x, bounds.max.y + halfHeight + 0.12f), Vector2.down * 6f);
                Check(Mathf.Abs(shape.bounds.min.y - bounds.max.y) < 0.025f && body.IsTouching(collider), name + ": top still supports landing.");
                Object.Destroy(probe); Object.Destroy(wall);
                await Task.Delay(1);
            }
            var carts = Object.FindObjectsByType<ShuttlePlatform2D>().Where(c => c.gameObject.scene == SceneManager.GetActiveScene()).ToArray();
            Check(carts.Length == 4 && carts.All(c => c.GetComponent<BoxCollider2D>().usedByEffector && c.GetComponent<PlatformEffector2D>().enabled),
                "All four moving carts retain their authored one-way platforms.");
            Check(Object.FindObjectsByType<Day3Bottle>(FindObjectsInactive.Include)
                .Count(b => b.gameObject.scene == SceneManager.GetActiveScene()) == 10, "All ten beer pickups remain in D2.");
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new {
                passed = true, count = checks.Count, startFrame, endFrame = Time.frameCount, checks,
                coverage = "Real D2 instances plus isolated Unity 2D physics using the Runner collider and saved obstacle prefabs. This is not a full-level playthrough."
            }, Formatting.Indented));
            return JsonConvert.SerializeObject(new { passed = true, count = checks.Count });
        }
        catch (Exception error)
        {
            File.WriteAllText(Folder + "play-verification.json", JsonConvert.SerializeObject(new { passed = false, checks, error = error.ToString() }, Formatting.Indented));
            throw;
        }
        finally { await SceneManager.UnloadSceneAsync(probeScene); }
    }
}

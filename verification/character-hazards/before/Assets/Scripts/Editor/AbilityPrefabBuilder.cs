using System;
using System.IO;
using OverMyDeadBody.Abilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OverMyDeadBody.Editor
{
    public static class AbilityPrefabBuilder
    {
        public const string Root = "Assets/Prefabs/Abilities";
        public const string PoolPath = Root + "/AbilityFx.prefab";
        public const string RunnerPath = Root + "/RunnerAbilities.prefab";
        public const string ManagerPath = Root + "/DrunkStatusManager.prefab";

        public static AbilityFxPool EnsurePool(AbilityFxProfile profile)
        {
            Directory.CreateDirectory(Root);
            AssetDatabase.Refresh();
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PoolPath);
            if (existing != null)
            {
                var pool = existing.GetComponent<AbilityFxPool>();
                if (pool == null || !pool.IsValid) throw new InvalidOperationException("Fix the missing references in " + PoolPath);
                return pool;
            }
            WithTemporaryScene(scene =>
            {
                var root = new GameObject("AbilityFx");
                var pool = root.AddComponent<AbilityFxPool>();
                ParticleSystem sparks = CreateSparks(root.transform, profile);
                var ribbon = new GameObject("Energy Trail").AddComponent<TrailRenderer>();
                ribbon.transform.SetParent(root.transform, false);
                ribbon.sharedMaterial = profile.RibbonMaterial;
                ribbon.time = 0.22f;
                ribbon.startWidth = 0.55f;
                ribbon.endWidth = 0f;
                ribbon.minVertexDistance = 0.04f;
                ribbon.numCapVertices = 3;
                ribbon.emitting = false;
                ribbon.Clear();
                var circle = new Vector3[48];
                for (int i = 0; i < circle.Length; i++)
                {
                    float angle = i * Mathf.PI * 2f / circle.Length;
                    circle[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                }
                var pulses = new UnityEngine.Object[AbilityFxPool.RingCapacity];
                var ghosts = new UnityEngine.Object[AbilityFxPool.GhostCapacity];
                for (int i = 0; i < pulses.Length; i++)
                {
                    var line = new GameObject("Pulse " + i).AddComponent<LineRenderer>();
                    line.transform.SetParent(root.transform, false);
                    line.sharedMaterial = profile.RibbonMaterial;
                    line.useWorldSpace = false;
                    line.loop = true;
                    line.positionCount = circle.Length;
                    line.SetPositions(circle);
                    line.startWidth = line.endWidth = 0.065f;
                    line.enabled = false;
                    pulses[i] = line;
                    var sprite = new GameObject("Afterimage " + i).AddComponent<SpriteRenderer>();
                    sprite.transform.SetParent(root.transform, false);
                    sprite.enabled = false;
                    ghosts[i] = sprite;
                }
                var so = new SerializedObject(pool);
                so.FindProperty("sparks").objectReferenceValue = sparks;
                so.FindProperty("ribbon").objectReferenceValue = ribbon;
                SetReferences(so.FindProperty("pulses"), pulses);
                SetReferences(so.FindProperty("afterimages"), ghosts);
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PoolPath);
            });
            return AssetDatabase.LoadAssetAtPath<GameObject>(PoolPath).GetComponent<AbilityFxPool>();
        }

        public static void EnsurePackages(CharacterLoadout webLoadout, AbilityFxProfile profile)
        {
            WithTemporaryScene(scene =>
            {
                if (!File.Exists(ManagerPath))
                {
                    var manager = new GameObject("DrunkStatusManager");
                    manager.AddComponent<DrunkStatusManager>();
                    PrefabUtility.SaveAsPrefabAsset(manager, ManagerPath);
                }
                if (!File.Exists(RunnerPath))
                {
                    var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Runner.prefab");
                    var runner = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                    runner.name = "RunnerAbilities";
                    var so = new SerializedObject(runner.GetComponent<CharacterAbilityController>());
                    so.FindProperty("initialLoadout").objectReferenceValue = webLoadout;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    so = new SerializedObject(runner.GetComponent<PlatformerMotor>());
                    so.FindProperty("moveSpeed").floatValue = 370f / 64f;
                    so.FindProperty("acceleration").floatValue = 3200f / 64f;
                    so.FindProperty("groundJumpSpeed").floatValue = 660f / 64f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    runner.GetComponent<Rigidbody2D>().gravityScale = (2000f / 64f) / Mathf.Abs(Physics2D.gravity.y);
                    PrefabUtility.SaveAsPrefabAsset(runner, RunnerPath);
                }
                CreateBurstPrefab("FX_Throw", AbilityFxCues.Throw, profile);
                CreateBurstPrefab("FX_Charge", AbilityFxCues.Charge, profile);
                CreateBurstPrefab("FX_Ascend", AbilityFxCues.Ascend, profile);
            });
        }

        private static void CreateBurstPrefab(string name, string cue, AbilityFxProfile profile)
        {
            string path = Root + "/" + name + ".prefab";
            if (File.Exists(path)) return;
            AbilityFxProfile.Style style = profile.Find(cue) ?? throw new InvalidOperationException("Missing FX cue " + cue);
            var root = new GameObject(name);
            ParticleSystem particles = CreateSparks(root.transform, profile);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = Mathf.Max(0.1f, style.lifetime);
            main.startColor = style.color;
            main.startLifetime = style.lifetime;
            main.startSize = style.size;
            main.startSpeed = style.speed;
            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)style.particles) });
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 30f;
            shape.radius = 0.2f;
            shape.rotation = cue == AbilityFxCues.Ascend ? new Vector3(90f, 0f, 0f) : new Vector3(0f, -90f, 0f);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }

        private static ParticleSystem CreateSparks(Transform parent, AbilityFxProfile profile)
        {
            var particles = new GameObject("Sparks").AddComponent<ParticleSystem>();
            particles.transform.SetParent(parent, false);
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = AbilityFxPool.ParticleCapacity;
            main.gravityModifier = 0.18f;
            var emission = particles.emission; emission.enabled = false;
            var shape = particles.shape; shape.enabled = false;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.35f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var shrink = particles.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = profile.ParticleMaterial;
            renderer.sortingOrder = 17;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return particles;
        }

        private static void SetReferences(SerializedProperty array, UnityEngine.Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        private static void WithTemporaryScene(Action<Scene> build)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try { build(scene); }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            }
        }
    }
}

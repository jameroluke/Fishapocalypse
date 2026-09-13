#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Fishapocalypse.Fishing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingShootoutEffectsPlayModeTests
    {
        private GameObject root;
        private FishingRunConfig config;
        private FishingRunController run;
        private FishingHookMotor motor;
        private FishingAirborneShootoutController shootout;
        private Camera camera;
        private GameObject effects;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            root = new GameObject("Shootout Effects Test Root");
            root.SetActive(false);
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            FishingEconomyCatalog catalog = AssetDatabase.LoadAssetAtPath<FishingEconomyCatalog>(
                "Assets/Config/FishingEconomyCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            var store = new MemorySaveStore();
            var repository = new FishingSaveRepository(store, catalog);
            Assert.That(repository.TrySave(new FishingSaveData
            {
                walletBalance = 100000,
                unlockedWeaponIds = new List<string> { "pistol", "shotgun", "laser" }
            }, out string error), Is.True, error);
            FishingEconomyController economy = root.AddComponent<FishingEconomyController>();
            Assert.That(economy.Initialize(catalog, store), Is.True);

            GameObject surface = Child("Surface");
            motor = Child("Hook").AddComponent<FishingHookMotor>();
            run = root.AddComponent<FishingRunController>();
            run.Configure(config, motor, surface.transform);
            camera = Child("Effects Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.transform.position = new Vector3(0f, 5f, -10f);
            shootout = root.AddComponent<FishingAirborneShootoutController>();
            shootout.Configure(run, camera: camera);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Fishing/ShootoutEffects.prefab");
            Assert.That(prefab, Is.Not.Null, "The gameplay effects prefab must be available.");
            effects = Object.Instantiate(prefab, root.transform);
            var serialized = new SerializedObject(shootout);
            SerializedProperty property = serialized.FindProperty("shootoutEffects");
            Assert.That(property, Is.Not.Null);
            property.objectReferenceValue = effects.GetComponent<FishingShootoutEffects>();
            Assert.That(property.objectReferenceValue, Is.Not.Null);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(config);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MissEmitsShotSparklesAndReloadRejectedShotEmitsNothing()
        {
            yield return Launch(Fish(100));
            Vector2 miss = camera.WorldToScreenPoint(new Vector3(2f, 8f, 0f));
            Assert.That(shootout.TryShootScreenPosition(miss), Is.True);
            Assert.That(System("Shot Sparkles").particleCount, Is.GreaterThan(0));
            Assert.That(System("Hit Bubbles").particleCount, Is.Zero);
            Assert.That(System("Celebration Stars").particleCount, Is.Zero);
            Assert.That(System("Celebration Bubbles").particleCount, Is.Zero);
            for (int shot = 1; shot < shootout.MagazineCapacity; shot++)
                Assert.That(shootout.TryShootScreenPosition(miss), Is.True);

            Assert.That(shootout.IsReloading, Is.True);
            int particlesBefore = ParticleCount();
            Assert.That(shootout.TryShootScreenPosition(miss), Is.False);
            Assert.That(ParticleCount(), Is.EqualTo(particlesBefore));
        }

        [UnityTest]
        public IEnumerator DurableFishGetsHitBubblesWithoutEliminationCelebration()
        {
            FishingCollectible fish = Fish(100);
            yield return Launch(fish);
            Assert.That(shootout.TryShootScreenPosition(Aim), Is.True);
            Assert.That(fish.CurrentHealth, Is.EqualTo(99));
            Assert.That(System("Shot Sparkles").particleCount, Is.GreaterThan(0));
            Assert.That(System("Hit Bubbles").particleCount, Is.GreaterThan(0));
            Assert.That(System("Celebration Stars").particleCount, Is.Zero);
            Assert.That(System("Celebration Bubbles").particleCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RateLimitedLaserTickDoesNotEmitExtraParticles()
        {
            Assert.That(shootout.TryEquipWeapon("laser"), Is.True);
            FishingCollectible fish = Fish(100);
            yield return Launch(fish);
            Assert.That(shootout.TryShootScreenPosition(Aim), Is.True);
            Assert.That(System("Shot Sparkles").particleCount, Is.GreaterThan(0));
            int particlesBefore = ParticleCount();
            Assert.That(shootout.TryShootScreenPosition(Aim), Is.False);
            Assert.That(fish.CurrentHealth, Is.EqualTo(99));
            Assert.That(ParticleCount(), Is.EqualTo(particlesBefore));
        }

        [UnityTest]
        public IEnumerator LastFishCelebrationSurvivesRunResetAtHitPositionThenFades()
        {
            FishingCollectible fish = Fish(1);
            yield return Launch(fish);
            Vector3 hitPosition = fish.transform.position;
            Assert.That(shootout.TryShootCollectible(fish), Is.True);
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(Vector3.Distance(fish.transform.position, hitPosition), Is.GreaterThan(1f),
                "This case must exercise the fish being reset to its original position.");

            ParticleSystem stars = System("Celebration Stars");
            ParticleSystem bubbles = System("Celebration Bubbles");
            Assert.That(stars.particleCount, Is.GreaterThan(0));
            Assert.That(bubbles.particleCount, Is.GreaterThan(0));
            Assert.That(stars.gameObject.activeInHierarchy, Is.True);
            Assert.That(stars.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
            var particles = new ParticleSystem.Particle[stars.main.maxParticles];
            int count = stars.GetParticles(particles);
            Vector3 center = Vector3.zero;
            for (int i = 0; i < count; i++) center += particles[i].position;
            center /= count;
            Assert.That(Vector2.Distance(center, hitPosition), Is.LessThan(0.5f),
                "The final burst must remain where the airborne fish was hit after the fish resets.");

            yield return null;
            Assert.That(stars.particleCount, Is.GreaterThan(0), "Completion must not immediately clear the celebration.");
            yield return new WaitForSeconds(1.5f);
            Assert.That(ParticleCount(), Is.Zero, "All emitted particles must expire after the short celebration.");
        }

        private Vector2 Aim => camera.WorldToScreenPoint(new Vector3(0f, 5f, 0f));

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform);
            return child;
        }

        private FishingCollectible Fish(int health)
        {
            GameObject fishObject = Child("Effects Fish");
            fishObject.AddComponent<CircleCollider2D>().radius = 0.1f;
            FishingCollectible fish = fishObject.AddComponent<FishingCollectible>();
            fish.Configure(FishingCollectibleKind.Fish, "Effects Fish", 1f);
            fish.ConfigureCombat(health, 0, 0);
            return fish;
        }

        private IEnumerator Launch(FishingCollectible fish)
        {
            Assert.That(run.TryCast(), Is.True);
            Assert.That(run.TryCollect(fish), Is.True);
            Assert.That(run.HitHardObstacle(Child("Launch Trigger").AddComponent<FishingHardObstacle>()), Is.True);
            motor.Body.position = new Vector2(0f, run.SurfaceY);
            yield return null;
            Assert.That(shootout.IsActive, Is.True);
            fish.AirborneBody.constraints = RigidbodyConstraints2D.FreezeAll;
            fish.AirborneBody.linearVelocity = Vector2.zero;
            fish.AirborneBody.angularVelocity = 0f;
            fish.AirborneBody.interpolation = RigidbodyInterpolation2D.None;
            fish.AirborneBody.position = new Vector2(0f, 5f);
            fish.transform.position = new Vector3(0f, 5f, 0f);
            Physics2D.SyncTransforms();
        }

        private ParticleSystem System(string name)
        {
            foreach (ParticleSystem candidate in effects.GetComponentsInChildren<ParticleSystem>(true))
                if (candidate.name == name) return candidate;
            Assert.Fail("Missing particle system: " + name);
            return null;
        }

        private int ParticleCount()
        {
            int count = 0;
            foreach (ParticleSystem particles in effects.GetComponentsInChildren<ParticleSystem>(true))
                count += particles.particleCount;
            return count;
        }

        private sealed class MemorySaveStore : IFishingSaveStore
        {
            private string primary;
            public bool TryReadPrimary(out string snapshot)
            {
                snapshot = primary;
                return !string.IsNullOrEmpty(snapshot);
            }
            public bool TryReadBackup(out string snapshot) { snapshot = null; return false; }
            public void SetLastKnownGood(string snapshot) { }
            public bool TryCommit(string snapshot, out string error)
            {
                primary = snapshot;
                error = string.Empty;
                return true;
            }
        }
    }
}
#endif

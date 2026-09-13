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
    public sealed class FishingEncounterAnimationPlayModeTests
    {
        private const string PrefabFolder = "Assets/Prefabs/Fishing/Encounters";
        private GameObject testRoot;
        private FishingRunConfig config;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            testRoot = new GameObject("Encounter Animation Test Root");
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(testRoot);
            Object.Destroy(config);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryEncounterPlaysSixDistinctAtlasFramesAndLoopsWithoutMovingItsCollider()
        {
            List<GameObject> instances = InstantiateEncounters();
            yield return null;

            foreach (GameObject instance in instances)
            {
                Transform visual = instance.transform.Find("Animated Visual");
                Assert.That(visual, Is.Not.Null, instance.name);
                SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
                Animator animator = visual.GetComponent<Animator>();
                Assert.That(renderer, Is.Not.Null, instance.name);
                Assert.That(animator, Is.Not.Null, instance.name);
                Assert.That(instance.GetComponentsInChildren<Collider2D>(true).Length,
                    Is.EqualTo(1), instance.name);
                Assert.That(instance.GetComponent<Collider2D>(), Is.Not.Null, instance.name);
                Assert.That(instance.GetComponentsInChildren<LineRenderer>(true), Is.Empty, instance.name);
                Assert.That(animator.runtimeAnimatorController, Is.Not.Null, instance.name);

                AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
                Assert.That(clips.Length, Is.EqualTo(1), instance.name);
                Assert.That(clips[0].isLooping, Is.True, instance.name);
                Assert.That(AnimationUtility.GetCurveBindings(clips[0]), Is.Empty,
                    instance.name + " animation must not move or scale the encounter");
                EditorCurveBinding[] bindings = AnimationUtility.GetObjectReferenceCurveBindings(clips[0]);
                Assert.That(bindings.Length, Is.EqualTo(1), instance.name);
                Assert.That(bindings[0].type, Is.EqualTo(typeof(SpriteRenderer)), instance.name);
                Assert.That(bindings[0].propertyName, Is.EqualTo("m_Sprite"), instance.name);

                Vector3 position = instance.transform.position;
                Quaternion rotation = instance.transform.rotation;
                Vector3 scale = instance.transform.localScale;
                Bounds colliderBounds = instance.GetComponent<Collider2D>().bounds;
                var frames = new HashSet<Sprite>();
                Sprite first = null;
                for (int frame = 0; frame < 6; frame++)
                {
                    Sample(animator, (frame + 0.25f) / 6f);
                    Assert.That(renderer.sprite, Is.Not.Null, instance.name);
                    Assert.That(renderer.sprite.rect.size, Is.EqualTo(new Vector2(320f, 320f)), instance.name);
                    Assert.That(AssetDatabase.GetAssetPath(renderer.sprite),
                        Does.StartWith("Assets/Art/"), instance.name);
                    frames.Add(renderer.sprite);
                    if (frame == 0) first = renderer.sprite;
                }

                Assert.That(frames.Count, Is.EqualTo(6), instance.name);
                Sample(animator, 1f + 0.25f / 6f);
                Assert.That(renderer.sprite, Is.SameAs(first), instance.name + " should loop");
                Assert.That(instance.transform.position, Is.EqualTo(position), instance.name);
                Assert.That(instance.transform.rotation, Is.EqualTo(rotation), instance.name);
                Assert.That(instance.transform.localScale, Is.EqualTo(scale), instance.name);
                Assert.That(instance.GetComponent<Collider2D>().bounds, Is.EqualTo(colliderBounds), instance.name);
            }
        }

        [UnityTest]
        public IEnumerator ReturningAnEncounterToThePoolRestartsItsAnimation()
        {
            List<GameObject> instances = InstantiateEncounters();
            yield return null;

            foreach (GameObject instance in instances)
            {
                Animator animator = instance.GetComponentInChildren<Animator>();
                SpriteRenderer renderer = instance.GetComponentInChildren<SpriteRenderer>();
                Assert.That(animator, Is.Not.Null, instance.name);
                Assert.That(renderer, Is.Not.Null, instance.name);
                Sample(animator, 0f);
                Sprite first = renderer.sprite;
                Sample(animator, 0.6f);
                Assert.That(renderer.sprite, Is.Not.SameAs(first), instance.name);

                instance.SetActive(false);
                instance.SetActive(true);
                animator.Update(0f);

                Assert.That(renderer.sprite, Is.SameAs(first), instance.name + " retained a pooled frame");
                Sample(animator, 0.6f);
                Assert.That(renderer.sprite, Is.Not.SameAs(first), instance.name + " stopped animating after reuse");
            }
        }

        [UnityTest]
        public IEnumerator FishAnimationPreservesFacingAndPresentationThroughCatchAndLaunch()
        {
            List<GameObject> instances = InstantiateEncounters();
            var attachment = new GameObject("Catch Attachment");
            attachment.transform.SetParent(testRoot.transform, false);
            yield return null;
            int fishCount = 0;

            foreach (GameObject instance in instances)
            {
                FishingFishMovement movement = instance.GetComponent<FishingFishMovement>();
                if (movement == null) continue;
                fishCount++;
                FishingCollectible fish = instance.GetComponent<FishingCollectible>();
                Transform visual = instance.transform.Find("Animated Visual");
                Animator animator = visual.GetComponent<Animator>();
                SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
                Vector3 visualScale = visual.localScale;
                Vector3 visualPosition = visual.localPosition;

                movement.BeginMovement(-10f, 10f, -1f);
                Assert.That(instance.transform.localScale.x, Is.LessThan(0f), instance.name);
                Sample(animator, 0.3f);
                Assert.That(instance.transform.localScale.x, Is.LessThan(0f), instance.name);
                movement.BeginMovement(-10f, 10f, 1f);
                Assert.That(instance.transform.localScale.x, Is.GreaterThan(0f), instance.name);
                Assert.That(renderer.flipX, Is.False, instance.name + " source fish already face right");
                Vector3 swimmingScale = instance.transform.localScale;

                Assert.That(fish.TryAttach(attachment.transform, 0, config), Is.True, instance.name);
                Assert.That(movement.IsMovementActive, Is.False, instance.name);
                Assert.That(instance.GetComponent<Collider2D>().enabled, Is.False, instance.name);
                Vector3 caughtPosition = instance.transform.localPosition;
                Sample(animator, 0.6f);
                Assert.That(instance.transform.localPosition, Is.EqualTo(caughtPosition), instance.name);
                Assert.That(instance.transform.localScale,
                    Is.EqualTo(Vector3.one * config.CaughtItemScale), instance.name);
                Assert.That(visual.localScale, Is.EqualTo(visualScale), instance.name);
                Assert.That(visual.localPosition, Is.EqualTo(visualPosition), instance.name);

                Assert.That(fish.TryLaunch(testRoot.transform, new Vector2(1f, 5f), 0f, 30f),
                    Is.True, instance.name);
                Vector3 launchedPosition = instance.transform.position;
                Quaternion launchedRotation = instance.transform.rotation;
                Sprite before = renderer.sprite;
                Sample(animator, 0.9f);
                Assert.That(renderer.sprite, Is.Not.SameAs(before), instance.name);
                Assert.That(fish.IsAirborne, Is.True, instance.name);
                Assert.That(movement.IsMovementActive, Is.False, instance.name);
                Assert.That(instance.GetComponent<Collider2D>().enabled, Is.True, instance.name);
                Assert.That(instance.transform.position, Is.EqualTo(launchedPosition), instance.name);
                Assert.That(instance.transform.rotation, Is.EqualTo(launchedRotation), instance.name);
                Assert.That(instance.transform.localScale, Is.EqualTo(swimmingScale), instance.name);
                Assert.That(visual.localScale, Is.EqualTo(visualScale), instance.name);
                Assert.That(visual.localPosition, Is.EqualTo(visualPosition), instance.name);
            }

            Assert.That(fishCount, Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator OverlappingCatchKeepsDistinctDepthsThroughReelLaunchAndPoolReuse()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabFolder + "/Fish/Small Fry A.prefab");
            var attachment = new GameObject("Catch Attachment");
            attachment.transform.SetParent(testRoot.transform, false);
            var fish = new List<FishingCollectible>();
            var originalPositions = new List<Vector3>();
            for (int i = 0; i < 50; i++)
            {
                var item = Object.Instantiate(prefab, testRoot.transform).GetComponent<FishingCollectible>();
                originalPositions.Add(item.transform.position);
                Assert.That(item.TryAttach(attachment.transform, i, config), Is.True);
                fish.Add(item);
            }

            AssertDistinctDepths(fish);
            foreach (FishingCollectible item in fish) item.BeginReelPresentation();
            for (int frame = 0; frame < 30; frame++)
            {
                attachment.transform.position += new Vector3(0.02f, 0.1f, 0f);
                yield return null;
                AssertDistinctDepths(fish);
            }

            foreach (FishingCollectible item in fish)
            {
                Assert.That(item.TryLaunch(testRoot.transform, Vector2.up * 5f, 0f, 30f), Is.True);
            }
            yield return new WaitForFixedUpdate();
            yield return null;
            AssertDistinctDepths(fish);

            for (int i = 0; i < fish.Count; i++)
            {
                fish[i].ResetCollection();
                Assert.That(fish[i].transform.position, Is.EqualTo(originalPositions[i]));
                Assert.That(fish[i].TryAttach(attachment.transform, fish.Count - 1 - i, config), Is.True);
            }
            fish.Reverse();
            AssertDistinctDepths(fish);
        }

        private static void AssertDistinctDepths(List<FishingCollectible> fish)
        {
            for (int i = 1; i < fish.Count; i++)
            {
                float separation = fish[i].transform.position.z - fish[i - 1].transform.position.z;
                Assert.That(separation, Is.GreaterThan(0.0005f),
                    "Overlapping animated catches must retain a stable depth order, including during reel sway.");
            }
        }

        private List<GameObject> InstantiateEncounters()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
            Assert.That(guids.Length, Is.EqualTo(15));
            var instances = new List<GameObject>(guids.Length);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab, Is.Not.Null, path);
                GameObject instance = Object.Instantiate(prefab, testRoot.transform);
                instance.name = prefab.name;
                instances.Add(instance);
            }
            return instances;
        }

        private static void Sample(Animator animator, float normalizedTime)
        {
            animator.Update(0f);
            int state = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            Assert.That(state, Is.Not.EqualTo(0), animator.name);
            animator.Play(state, 0, normalizedTime);
            animator.Update(0f);
        }
    }
}
#endif

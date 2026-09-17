using System;
using System.Collections;
using System.Collections.Generic;
using Fishapocalypse.Fishing;
using Fishapocalypse.Platform;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingPokiServicePlayModeTests
    {
        private GameObject root;
        private FishingRunConfig config;
        private FishingRunController run;
        private FishingHookMotor motor;
        private FishingPokiService service;
        private FakeClient client;
        private float originalTimeScale;
        private bool originalAudioPause;
        private readonly List<InputDevice> testDevices = new List<InputDevice>();

        [SetUp]
        public void SetUp()
        {
            originalTimeScale = Time.timeScale;
            originalAudioPause = AudioListener.pause;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            root = new GameObject("Poki Service Test Root");
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            var surface = new GameObject("Surface");
            surface.transform.SetParent(root.transform);
            var hook = new GameObject("Hook");
            hook.transform.SetParent(root.transform);
            motor = hook.AddComponent<FishingHookMotor>();
            run = root.AddComponent<FishingRunController>();
            run.Configure(config, motor, surface.transform);
            service = root.AddComponent<FishingPokiService>();
            client = new FakeClient();
            service.Initialize(client);
            service.Bind(run);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(config);
            yield return null;
            foreach (InputDevice device in testDevices)
                if (device.added) InputSystem.RemoveDevice(device);
            testDevices.Clear();
            Time.timeScale = originalTimeScale;
            AudioListener.pause = originalAudioPause;
        }

        [UnityTest]
        public IEnumerator LoadingWaitsForReadinessAndIsSentOnlyOnce()
        {
            service.MarkLoadingFinished();
            service.MarkLoadingFinished();
            FishingPokiService.Measure("button", "cast", "visible");
            Assert.That(client.Events, Is.Empty);
            client.Ready();
            client.Ready();
            service.MarkLoadingFinished();
            yield return null;
            Assert.That(client.LoadingCount, Is.EqualTo(1));
            Assert.That(client.StartCount, Is.Zero);
            Assert.That(client.Events[0], Is.EqualTo("loading"));
            Assert.That(client.Measurements, Does.Contain("button|cast|visible"));
        }

        [UnityTest]
        public IEnumerator FirstCastStartsGameplayAndResultsStopItOnce()
        {
            MakeReady();
            Assert.That(run.TryCast(), Is.True);
            Assert.That(run.TryCast(), Is.False);
            Assert.That(client.CommercialCount, Is.Zero);
            Assert.That(client.StartCount, Is.EqualTo(1));

            var obstacle = root.AddComponent<FishingHardObstacle>();
            Assert.That(run.HitHardObstacle(obstacle), Is.True);
            motor.Body.position = Vector2.zero;
            yield return null;
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.SurfaceLaunch));
            Assert.That(run.EnterAirborneShootout(), Is.True);
            Assert.That(client.StartCount, Is.EqualTo(1), "Reeling and shootout are one continuous gameplay.");
            run.FinalizeCurrentRun();
            run.FinalizeCurrentRun();
            yield return null;
            Assert.That(client.StopCount, Is.EqualTo(1));
            Assert.That(client.Events, Is.EqualTo(new[] { "loading", "start", "stop" }));
        }

        [UnityTest]
        public IEnumerator SubsequentCastWaitsForOneAdAndRestoresInputAudioAndTime()
        {
            MakeReady();
            Assert.That(run.TryCast(), Is.True);
            run.PrepareRun();
            var eventHost = new GameObject("Ad Test EventSystem");
            eventHost.transform.SetParent(root.transform);
            EventSystem eventSystem = eventHost.AddComponent<EventSystem>();
            InputDevice enabledDevice = InputSystem.AddDevice<Gamepad>();
            InputDevice disabledDevice = InputSystem.AddDevice<Gamepad>();
            testDevices.Add(enabledDevice);
            testDevices.Add(disabledDevice);
            InputSystem.DisableDevice(disabledDevice);
            Time.timeScale = 0.5f;
            AudioListener.pause = true;

            run.TryCast();
            run.TryCast();
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(FishingPokiService.InputBlocked, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            yield return null;
            yield return null;
            Assert.That(client.CommercialCount, Is.EqualTo(1));
            Assert.That(enabledDevice.enabled, Is.False);
            Assert.That(eventSystem.enabled, Is.False);
            Action completion = client.CommercialCompleted;
            completion();
            completion();

            Assert.That(run.Phase, Is.EqualTo(FishingPhase.Descending));
            Assert.That(client.StartCount, Is.EqualTo(2));
            Assert.That(FishingPokiService.InputBlocked, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0.5f));
            Assert.That(AudioListener.pause, Is.True, "Preserve an existing mute.");
            Assert.That(enabledDevice.enabled, Is.True);
            Assert.That(disabledDevice.enabled, Is.False);
            Assert.That(eventSystem.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator RewardedResultsAreDeliveredOnceAndOnlyTrueGrantsReward()
        {
            MakeReady();
            int callbacks = 0;
            int rewards = 0;
            Action<bool> apply = granted => { callbacks++; if (granted) rewards++; };
            Assert.That(FishingPokiService.RequestRewardedBreak(apply), Is.True);
            Assert.That(FishingPokiService.RequestRewardedBreak(apply), Is.False);
            yield return null;
            yield return null;
            Action<bool> rejected = client.RewardedCompleted;
            rejected(false);
            rejected(true);
            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(rewards, Is.Zero);
            Assert.That(FishingPokiService.RequestRewardedBreak(apply), Is.True);
            yield return null;
            yield return null;
            Action<bool> accepted = client.RewardedCompleted;
            rejected(true);
            Assert.That(callbacks, Is.EqualTo(1), "A stale callback cannot complete a newer ad.");
            Assert.That(FishingPokiService.InputBlocked, Is.True);
            accepted(true);
            accepted(true);
            Assert.That(callbacks, Is.EqualTo(2));
            Assert.That(rewards, Is.EqualTo(1));
            Assert.That(client.RewardedCount, Is.EqualTo(2));
            Assert.That(client.StartCount, Is.Zero, "A menu reward must not create gameplay.");
            Assert.That(client.StopCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FocusAndApplicationPauseResumeOnlyWhenBothClear()
        {
            MakeReady();
            Assert.That(run.TryCast(), Is.True);
            Time.timeScale = 0.75f;
            service.SendMessage("OnApplicationFocus", false);
            service.SendMessage("OnApplicationPause", true);
            Assert.That(client.StopCount, Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
            service.SendMessage("OnApplicationFocus", true);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(client.StartCount, Is.EqualTo(1));
            service.SendMessage("OnApplicationPause", false);
            Assert.That(Time.timeScale, Is.EqualTo(0.75f));
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(client.StartCount, Is.EqualTo(2));
            yield return null;
        }

        [UnityTest]
        public IEnumerator AdCompletionWhileUnfocusedKeepsGameSuspended()
        {
            MakeReady();
            Assert.That(FishingPokiService.RequestRewardedBreak(_ => { }), Is.True);
            yield return null;
            yield return null;
            service.SendMessage("OnApplicationFocus", false);
            client.RewardedCompleted(false);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
            service.SendMessage("OnApplicationFocus", true);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(AudioListener.pause, Is.False);
        }

        [UnityTest]
        public IEnumerator CommercialCompletionWhileUnfocusedCastsOnceAfterFocusReturns()
        {
            MakeReady();
            Assert.That(run.TryCast(), Is.True);
            run.PrepareRun();
            Assert.That(run.TryCast(), Is.False);
            yield return null;
            yield return null;
            Assert.That(client.CommercialCount, Is.EqualTo(1));
            service.SendMessage("OnApplicationFocus", false);
            Action completed = client.CommercialCompleted;
            completed();
            completed();
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
            service.SendMessage("OnApplicationFocus", true);
            yield return null;
            yield return null;
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.Descending));
            Assert.That(client.StartCount, Is.EqualTo(2));
            Assert.That(client.CommercialCount, Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(AudioListener.pause, Is.False);
            service.SendMessage("OnApplicationFocus", true);
            completed();
            yield return null;
            Assert.That(client.StartCount, Is.EqualTo(2));
            Assert.That(client.CommercialCount, Is.EqualTo(1));
        }

        private void MakeReady()
        {
            service.MarkLoadingFinished();
            client.Ready();
        }

        private sealed class FakeClient : IFishingPokiClient
        {
            public readonly List<string> Events = new List<string>();
            public readonly List<string> Measurements = new List<string>();
            public Action Ready;
            public Action CommercialCompleted;
            public Action<bool> RewardedCompleted;
            public int LoadingCount, StartCount, StopCount, CommercialCount, RewardedCount;
            public void Initialize(Action ready) => Ready = ready;
            public void LoadingFinished() { LoadingCount++; Events.Add("loading"); }
            public void GameplayStart() { StartCount++; Events.Add("start"); }
            public void GameplayStop() { StopCount++; Events.Add("stop"); }
            public void CommercialBreak(Action completed) { CommercialCount++; CommercialCompleted = completed; }
            public void RewardedBreak(Action<bool> completed) { RewardedCount++; RewardedCompleted = completed; }
            public void Measure(string category, string what, string action) =>
                Measurements.Add(category + "|" + what + "|" + action);
        }
    }
}

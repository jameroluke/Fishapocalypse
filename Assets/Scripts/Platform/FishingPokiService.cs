using System;
using System.Collections;
using System.Collections.Generic;
using Fishapocalypse.Fishing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Fishapocalypse.Platform
{
    public interface IFishingPokiClient
    {
        void Initialize(Action ready);
        void LoadingFinished();
        void GameplayStart();
        void GameplayStop();
        void CommercialBreak(Action completed);
        void RewardedBreak(Action<bool> completed);
        void Measure(string category, string what, string action);
    }

    /// <summary>Owns platform lifecycle; ordinary editor and native play never call browser imports.</summary>
    public sealed class FishingPokiService : MonoBehaviour
    {
        private static FishingPokiService instance;
        public static event Action<string, string, string> EventMeasured;
        public static bool InputBlocked => instance != null &&
            (instance.adPending || !instance.focused || instance.applicationPaused || Time.timeScale <= 0f);

        private readonly Queue<Action> pendingEvents = new Queue<Action>();
        private readonly List<InputDevice> disabledDevices = new List<InputDevice>();
        private readonly List<EventSystem> disabledEventSystems = new List<EventSystem>();
        private IFishingPokiClient client;
        private FishingRunController run;
        private FishingRunController approvedCast;
        private FishingRunController pendingCast;
        private string pendingCastRunId;
        private bool ready, loaded, loadingSent, gameplaySent, adPending;
        private bool hasStartedGameplay;
        private bool focused = true, applicationPaused, suspended;
        private float previousTimeScale;
        private bool previousAudioPause;
        private int adSequence;
        private Action<bool> adCompletion;
#if UNITY_WEBGL && !UNITY_EDITOR
        private bool previousKeyboardCapture;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            EventMeasured = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var host = new GameObject("Poki Integration");
            DontDestroyOnLoad(host);
            host.AddComponent<FishingPokiService>().Initialize(new UnityPokiClient());
#endif
        }

        public void Initialize(IFishingPokiClient pokiClient)
        {
            if (client != null) return;
            if (instance != null && instance != this)
                throw new InvalidOperationException("Only one Poki integration may be active.");
            instance = this;
            client = pokiClient ?? throw new ArgumentNullException(nameof(pokiClient));
            SceneManager.sceneLoaded += OnSceneLoaded;
            client.Initialize(() => { ready = true; Synchronize(); });
        }

        private IEnumerator Start()
        {
            // All scene Awake/Start work (including encounter generation and HUD binding) must finish.
            yield return null;
            if (run == null) Bind(FindFirstObjectByType<FishingRunController>());
            while (run == null || run.Config == null) yield return null;
            MarkLoadingFinished();
        }

        public void Bind(FishingRunController controller)
        {
            if (run != controller) pendingCast = null;
            if (run != null) run.PhaseChanged -= OnPhaseChanged;
            run = controller;
            if (run != null) run.PhaseChanged += OnPhaseChanged;
            Synchronize();
        }

        public void MarkLoadingFinished()
        {
            loaded = true;
            Synchronize();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Bind(FindFirstObjectByType<FishingRunController>());
        private void OnPhaseChanged(FishingPhase phase) => Synchronize();
        private void Update() { TryResumeCast(); Synchronize(); }
        private void OnApplicationFocus(bool hasFocus) { focused = hasFocus; RefreshSuspension(); Synchronize(); }
        private void OnApplicationPause(bool paused) { applicationPaused = paused; RefreshSuspension(); Synchronize(); }

        private bool IsPlaying => run != null && run.isActiveAndEnabled &&
            run.Phase != FishingPhase.PreDive && run.Phase != FishingPhase.Results;

        private void Synchronize()
        {
            if (!ready || client == null) return;
            if (loaded && !loadingSent)
            {
                loadingSent = true;
                client.LoadingFinished();
            }
            bool playing = loadingSent && IsPlaying && focused && !applicationPaused && !adPending && Time.timeScale > 0f;
            if (playing != gameplaySent)
            {
                gameplaySent = playing;
                if (playing) { hasStartedGameplay = true; client.GameplayStart(); }
                else client.GameplayStop();
            }
            if (loadingSent)
                while (pendingEvents.Count > 0) pendingEvents.Dequeue().Invoke();
        }

        public static void Measure(string category, string what, string action)
        {
            if (!ValidValue(category) || !ValidValue(what) || !ValidValue(action)) return;
            EventMeasured?.Invoke(category, what, action);
            if (instance == null || instance.client == null) return;
            var service = instance;
            service.Synchronize();
            if (service.ready && service.loadingSent) service.client.Measure(category, what, action);
            else if (service.pendingEvents.Count < 256)
                service.pendingEvents.Enqueue(() => service.client.Measure(category, what, action));
        }

        private static bool ValidValue(string value) => !string.IsNullOrEmpty(value) &&
            value.IndexOf('/') < 0 && value.IndexOf('^') < 0;

        public static bool TryDeferCast(FishingRunController controller)
        {
            if (instance == null) return false;
            if (instance.approvedCast == controller)
            {
                instance.approvedCast = null;
                return false;
            }
            if (instance.adPending) return true;
            if (instance.pendingCast != null) return true;
            if (!instance.hasStartedGameplay) return false;
            if (!instance.ready || !instance.loadingSent) return false;
            var service = instance;
            string requestedRunId = controller.CurrentRunId;
            service.BeginAd(false, _ =>
            {
                service.pendingCast = controller;
                service.pendingCastRunId = requestedRunId;
                service.TryResumeCast();
            });
            return true;
        }

        private void TryResumeCast()
        {
            if (pendingCast == null || InputBlocked) return;
            FishingRunController controller = pendingCast;
            pendingCast = null;
            if (controller != run || !controller.isActiveAndEnabled || !controller.CanCast ||
                controller.CurrentRunId != pendingCastRunId) return;
            approvedCast = controller;
            try { controller.TryCast(); }
            finally { approvedCast = null; }
        }

        /// <summary>Call only from an explicitly labelled, player-selected watch-ad offer.</summary>
        public static bool RequestRewardedBreak(Action<bool> completed)
        {
            if (completed == null || instance == null || !instance.ready ||
                !instance.loadingSent || instance.adPending) return false;
            instance.BeginAd(true, completed);
            return true;
        }

        private void BeginAd(bool rewarded, Action<bool> completed)
        {
            adPending = true;
            adCompletion = completed;
            Synchronize();
            RefreshSuspension();
            foreach (var eventSystem in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            {
                if (!eventSystem.enabled) continue;
                disabledEventSystems.Add(eventSystem);
                eventSystem.enabled = false;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            previousKeyboardCapture = WebGLInput.captureAllKeyboardInput;
            WebGLInput.captureAllKeyboardInput = false;
#endif
            // Leave the Input System callback before disabling its devices.
            StartCoroutine(RequestAd(rewarded, ++adSequence));
        }

        private IEnumerator RequestAd(bool rewarded, int sequence)
        {
            yield return null;
            foreach (var device in InputSystem.devices)
            {
                if (!device.enabled) continue;
                disabledDevices.Add(device);
                InputSystem.DisableDevice(device);
            }
            if (rewarded) client.RewardedBreak(value => { if (sequence == adSequence) CompleteAd(value); });
            else client.CommercialBreak(() => { if (sequence == adSequence) CompleteAd(false); });
        }

        private void CompleteAd(bool rewarded)
        {
            if (!adPending) return;
            RestoreInput();
            adPending = false;
            RefreshSuspension();
            Action<bool> completed = adCompletion;
            adCompletion = null;
            completed?.Invoke(rewarded);
            Synchronize();
        }

        private void RefreshSuspension()
        {
            bool shouldSuspend = adPending || !focused || applicationPaused;
            if (shouldSuspend == suspended) return;
            suspended = shouldSuspend;
            if (suspended)
            {
                previousTimeScale = Time.timeScale;
                previousAudioPause = AudioListener.pause;
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
            else
            {
                Time.timeScale = previousTimeScale;
                AudioListener.pause = previousAudioPause;
            }
        }

        private void RestoreInput()
        {
            foreach (var device in disabledDevices)
                if (device.added) InputSystem.EnableDevice(device);
            disabledDevices.Clear();
            foreach (var eventSystem in disabledEventSystems)
                if (eventSystem != null) eventSystem.enabled = true;
            disabledEventSystems.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = previousKeyboardCapture;
#endif
        }

        private void OnDestroy()
        {
            if (run != null) run.PhaseChanged -= OnPhaseChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (gameplaySent) client?.GameplayStop();
            if (adPending) RestoreInput();
            adPending = false;
            focused = true;
            applicationPaused = false;
            RefreshSuspension();
            if (instance == this) instance = null;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private sealed class UnityPokiClient : IFishingPokiClient
        {
            private PokiUnitySDK sdk;
            public void Initialize(Action ready)
            {
                sdk = PokiUnitySDK.Instance;
                sdk.sdkInitializedCallback = () => ready();
                sdk.init();
            }
            public void LoadingFinished() => sdk.gameLoadingFinished();
            public void GameplayStart() => sdk.gameplayStart();
            public void GameplayStop() => sdk.gameplayStop();
            public void Measure(string category, string what, string action) => sdk.measure(category, what, action);
            public void CommercialBreak(Action completed)
            {
                sdk.commercialBreakCallBack = () => completed();
                sdk.commercialBreak();
            }
            public void RewardedBreak(Action<bool> completed)
            {
                sdk.rewardedBreakCallBack = value => completed(value);
                sdk.rewardedBreak();
            }
        }
#endif
    }
}

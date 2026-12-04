using System;
using System.Collections;
using Fishapocalypse.Fishing;
using Fishapocalypse.Platform;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Fishapocalypse.Tests.PlayMode
{
    public sealed class FishingFirstTimeTutorialPlayModeTests
    {
        private GameObject root;
        private FishingRunConfig config;
        private FishingRunController run;
        private FishingHookMotor motor;
        private FishingFirstTimeTutorial tutorial;
        private FishingTutorialHighlight fishHighlight;
        private FishingTutorialHighlight obstacleHighlight;
        private FishingTutorialHighlight hardObstacleHighlight;
        private CanvasGroup backdrop;
        private Image backdropImage;
        private TextMeshProUGUI title;
        private TextMeshProUGUI instruction;
        private Button continueButton;
        private FishingAirborneShootoutController shootout;
        private FishingCollectible fish;
        private FishingCollectible airborneHazard;
        private Camera worldCamera;
        private RenderTexture cameraTexture;
        private InputActionAsset inputActions;
        private Keyboard keyboard;
        private Mouse mouse;
        private InputSettings originalInputSettings;

        private void RouteSyntheticInputToGame()
        {
            // In an unattended PlayMode run the editor may own keyboard/pointer focus.
            // Configure a temporary settings object, never the player's Input System asset.
            originalInputSettings = InputSystem.settings;
            var settings = Object.Instantiate(originalInputSettings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = settings;
        }
        private string progressKey;
        private float originalTimeScale;
        private bool originalAudioPause;

        [SetUp]
        public void SetUp()
        {
            originalTimeScale = Time.timeScale;
            originalAudioPause = AudioListener.pause;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            progressKey = "Fishapocalypse.Tests.VisualTutorial.v3." + Guid.NewGuid().ToString("N");
            root = new GameObject("Visual Tutorial Test Root");
            root.SetActive(false);
            config = ScriptableObject.CreateInstance<FishingRunConfig>();
            var surface = Child("Surface");
            motor = Child("Hook").AddComponent<FishingHookMotor>();
            run = root.AddComponent<FishingRunController>();
            run.Configure(config, motor, surface.transform);
            worldCamera = Child("World Camera").AddComponent<Camera>();
            worldCamera.enabled = false;
            worldCamera.orthographic = true;
            worldCamera.orthographicSize = 5f;
            worldCamera.transform.position = new Vector3(0f, 0f, -10f);
            cameraTexture = new RenderTexture(360, 640, 0);
            worldCamera.targetTexture = cameraTexture;
            worldCamera.aspect = 9f / 16f;
            shootout = root.AddComponent<FishingAirborneShootoutController>();
            shootout.Configure(run, root.transform, camera: worldCamera);
            var canvasObject = new GameObject("Tutorial Canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(root.transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var backdropObject = new GameObject("Tutorial Backdrop", typeof(RectTransform),
                typeof(CanvasGroup), typeof(Image));
            backdropObject.transform.SetParent(canvasObject.transform, false);
            backdrop = backdropObject.GetComponent<CanvasGroup>();
            backdropImage = backdropObject.GetComponent<Image>();
            backdropImage.color = new Color(0f, 0f, 0f, 0.6f);
            backdropImage.rectTransform.anchorMin = Vector2.zero;
            backdropImage.rectTransform.anchorMax = Vector2.one;
            backdropImage.rectTransform.sizeDelta = Vector2.zero;
            title = Label("Title", backdropObject.transform);
            instruction = Label("Instruction", backdropObject.transform);
            var buttonObject = new GameObject("Got it", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(backdropObject.transform, false);
            continueButton = buttonObject.GetComponent<Button>();
            fishHighlight = Highlight("Fish Circle", canvasObject.transform);
            obstacleHighlight = Highlight("Obstacle Warning", canvasObject.transform);
            hardObstacleHighlight = Highlight("Hard Obstacle Warning", canvasObject.transform);
            obstacleHighlight.SetWarning(true);
            hardObstacleHighlight.SetWarning(true);
            AddTutorial();
            root.SetActive(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(config);
            if (inputActions != null) Object.Destroy(inputActions);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (originalInputSettings != null)
            {
                var temporarySettings = InputSystem.settings;
                InputSystem.settings = originalInputSettings;
                originalInputSettings = null;
                Object.Destroy(temporarySettings);
            }
            Object.Destroy(cameraTexture);
            yield return null;
            foreach (FishingTutorialStep step in Enum.GetValues(typeof(FishingTutorialStep)))
                PlayerPrefs.DeleteKey(progressKey + "." + step);
            PlayerPrefs.Save();
            Time.timeScale = originalTimeScale;
            AudioListener.pause = originalAudioPause;
        }

        [UnityTest]
        public IEnumerator CastingWaitsForAnUncaughtVisibleFishBelowTheHook()
        {
            FishAt("Offscreen Fish", new Vector2(20f, -2f));
            FishAt("Fish Above Hook", new Vector2(0f, 1f));
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            fish = FishAt("Reachable Fish", new Vector2(0.6f, -1.6f));
            yield return WaitForScan();
            Assert.That(tutorial.TargetFish, Is.SameAs(fish));
            Assert.That(tutorial.IsShowing, Is.True);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(fishHighlight.raycastTarget, Is.False,
                "Circle graphics must not intercept the tutorial's own input.");
        }

        [UnityTest]
        public IEnumerator FishingInstructionDimsTheSceneAndPausesUntilGotItIsPressed()
        {
            Time.timeScale = 0.65f;
            yield return ShowFishingGuide();
            AssertModal(FishingTutorialStep.FishingFish, "Drag left or right to catch fish.");
            Assert.That(instruction.text, Does.Contain("A / D"));
            Assert.That(continueButton.gameObject.activeInHierarchy, Is.True);
            Vector2 frozenPosition = motor.Body.position;
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
            Assert.That(FishingPokiService.InputBlocked, Is.True);
            Assert.That(run.SetSteering(1f), Is.False);
            yield return new WaitForSecondsRealtime(0.06f);
            Assert.That(motor.Body.position, Is.EqualTo(frozenPosition));
            Assert.That(tutorial.TryHandleGuidedInput(Vector2.zero, false, 1f), Is.False);
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.False);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            continueButton.onClick.Invoke();
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(backdrop.alpha, Is.Zero);
            Assert.That(backdrop.blocksRaycasts, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0.65f));
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(PlayerPrefs.GetInt(progressKey + ".FishingFish"), Is.EqualTo(1));
            Assert.That(run.SetSteering(1f), Is.True);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(motor.Body.position.y, Is.LessThan(frozenPosition.y));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutFish"), Is.False);
        }

        [UnityTest]
        public IEnumerator SoftHazardAppearingBeforeAnyFishHasItsOwnPausedInstruction()
        {
            FishingCollectible trash = FishAt("Trash", new Vector2(0f, -1.6f),
                FishingCollectibleKind.SoftHazard);
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.FishingSoftHazard, "Avoid trash. It gets caught on your line.");
            Assert.That(tutorial.SoftHazardTarget, Is.SameAs(trash));
            Assert.That(tutorial.TargetFish, Is.Null);
            Assert.That(obstacleHighlight.enabled, Is.True);
            Assert.That(fishHighlight.enabled, Is.False);
            continueButton.onClick.Invoke();
            Assert.That(PlayerPrefs.GetInt(progressKey + ".FishingSoftHazard"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingHardObstacle"), Is.False);
        }

        [UnityTest]
        public IEnumerator HeldNewInputSystemSteeringAndPointerCannotDismissReadableInstructions()
        {
            RouteSyntheticInputToGame();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            inputActions = ScriptableObject.CreateInstance<InputActionAsset>();
            inputActions.devices = new InputDevice[] { keyboard, mouse };
            var map = new InputActionMap("Fishing");
            inputActions.AddActionMap(map);
            InputAction steer = map.AddAction("Steer", InputActionType.Value);
            steer.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            map.AddAction("PointerPosition", InputActionType.PassThrough).AddBinding("<Mouse>/position");
            InputAction press = map.AddAction("PointerPress", InputActionType.Button);
            press.AddBinding("<Mouse>/leftButton");
            steer.Enable(); // The gameplay input component owns steering, not the tutorial.
            Object.DestroyImmediate(tutorial);
            AddTutorial();
            yield return ShowFishingGuide();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
            InputSystem.QueueStateEvent(mouse,
                new MouseState { position = FishScreenPosition() }.WithButton(MouseButton.Left));
            InputSystem.Update();
            yield return null;
            yield return null;
            Assert.That(steer.ReadValue<float>(), Is.EqualTo(1f));
            Assert.That(press.IsPressed(), Is.True);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(tutorial.IsShowing, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            continueButton.onClick.Invoke();
            Assert.That(tutorial.IsPaused, Is.False);
        }

        [UnityTest]
        public IEnumerator HardObstacleAppearingBeforeAnyFishHasItsOwnPausedInstruction()
        {
            FishingHardObstacle rock = RockAt(new Vector2(-0.5f, -1.6f));
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.FishingHardObstacle, "Avoid rocks and mines. They end your dive.");
            Assert.That(tutorial.HardObstacleTarget, Is.SameAs(rock));
            Assert.That(tutorial.ObstacleTarget, Is.SameAs(rock.transform));
            Assert.That(tutorial.TargetFish, Is.Null);
            Assert.That(hardObstacleHighlight.enabled, Is.True);
            continueButton.onClick.Invoke();
            Assert.That(PlayerPrefs.GetInt(progressKey + ".FishingHardObstacle"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingSoftHazard"), Is.False);
        }

        [UnityTest]
        public IEnumerator LosingTheInstructionTargetReleasesPauseWithoutSavingItsLesson()
        {
            yield return ShowFishingGuide();
            fish.transform.position = new Vector2(20f, -2f);
            yield return WaitForScan();
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            fish.transform.position = new Vector2(0.6f, -1.6f);
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.FishingFish, "Drag left or right to catch fish.");
        }

        [UnityTest]
        public IEnumerator FishingFishSoftHazardAndHardObstaclePersistAsIndependentLessons()
        {
            yield return ShowFishingGuide();
            continueButton.onClick.Invoke();
            Assert.That(PlayerPrefs.GetInt(progressKey + ".FishingFish"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingSoftHazard"), Is.False);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingHardObstacle"), Is.False);

            FishingCollectible trash = FishAt("First Trash", new Vector2(-0.8f, -1.65f),
                FishingCollectibleKind.SoftHazard);
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.FishingSoftHazard, "Avoid trash.");
            Assert.That(tutorial.SoftHazardTarget, Is.SameAs(trash));
            continueButton.onClick.Invoke();
            Assert.That(PlayerPrefs.GetInt(progressKey + ".FishingSoftHazard"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingHardObstacle"), Is.False);

            FishingHardObstacle rock = RockAt(new Vector2(0.9f, -1.8f));
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.FishingHardObstacle, "Avoid rocks and mines.");
            Assert.That(tutorial.HardObstacleTarget, Is.SameAs(rock));
            continueButton.onClick.Invoke();
            Assert.That(PlayerPrefs.GetInt(progressKey + ".FishingHardObstacle"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutFish"), Is.False);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutHazard"), Is.False);

            Object.DestroyImmediate(tutorial);
            run.PrepareRun();
            AddTutorial();
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            Assert.That(tutorial.IsShowing, Is.False,
                "The same visible targets must not repeat acknowledged lessons after recreation.");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ShootoutWaitsUntilTheFishIsVisiblyInTheAir()
        {
            yield return LaunchFish(0.2f);
            Assert.That(fish.IsAirborne, Is.True);
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            PositionAirborneFish(new Vector2(0f, 1.5f));
            yield return WaitForScan();
            Assert.That(tutorial.TargetFish, Is.SameAs(fish));
            Assert.That(tutorial.IsShowing, Is.True);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            AssertModal(FishingTutorialStep.ShootoutFish,
                "Press on the fish to shoot them and earn coins.");
            Assert.That(continueButton.gameObject.activeInHierarchy, Is.False,
                "The fish lesson must teach a real shot rather than offer a skip button.");
        }

        [UnityTest]
        public IEnumerator AirborneFishAndHazardAreHighlightedBeforeTheHazardWarningIsAcknowledged()
        {
            yield return LaunchFish(includeHazard: true);
            AssertModal(FishingTutorialStep.ShootoutHazard, "Do not shoot hazards. They cost coins.");
            Assert.That(tutorial.TargetFish, Is.SameAs(fish));
            Assert.That(tutorial.SoftHazardTarget, Is.SameAs(airborneHazard));
            Assert.That(fishHighlight.enabled, Is.True);
            Assert.That(obstacleHighlight.enabled, Is.True);
            int rounds = shootout.CurrentRounds;
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.False);
            Assert.That(tutorial.TryHandleGuidedInput(
                worldCamera.WorldToScreenPoint(airborneHazard.transform.position), true, 0f), Is.False);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutHazard"), Is.False);

            continueButton.onClick.Invoke();
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutHazard"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutFish"), Is.False);
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.ShootoutFish, "Press on the fish to shoot them and earn coins.");
            Assert.That(fishHighlight.enabled, Is.True);
            Assert.That(obstacleHighlight.enabled, Is.True);
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.True);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds - 1));
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutFish"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator LaterAirborneHazardStillPausesAfterTheFishLessonIsComplete()
        {
            yield return LaunchFish(includeHazard: true, hazardHeight: 0.2f);
            Assert.That(tutorial.ActiveStep, Is.EqualTo(FishingTutorialStep.ShootoutFish));
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.True);
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutFish"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutHazard"), Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            PositionAirborneItem(airborneHazard, new Vector2(-1.5f, 1.5f));
            yield return WaitForScan();
            AssertModal(FishingTutorialStep.ShootoutHazard, "Do not shoot hazards. They cost coins.");
            Assert.That(tutorial.SoftHazardTarget, Is.SameAs(airborneHazard));
            continueButton.onClick.Invoke();
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutHazard"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SavedShootoutFishLessonDoesNotSkipAnUnseenHazardInTheNextRun()
        {
            yield return LaunchFish();
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.True);
            Object.DestroyImmediate(tutorial);
            run.PrepareRun();
            AddTutorial();
            yield return LaunchFish(includeHazard: true);
            AssertModal(FishingTutorialStep.ShootoutHazard, "Do not shoot hazards. They cost coins.");
            continueButton.onClick.Invoke();
            yield return WaitForScan();
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutFish"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutHazard"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ShootoutMissesAndBlockedGameplayShotsCannotSpendAmmunition()
        {
            yield return LaunchFish();
            int rounds = shootout.CurrentRounds;
            Vector2 frozenPosition = fish.AirborneBody.position;
            Assert.That(shootout.TryShootCollectible(fish), Is.False);
            Assert.That(tutorial.TryHandleGuidedInput(new Vector2(-1000f, -1000f), true, 0f), Is.False);
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), false, 1f), Is.False);
            yield return new WaitForSecondsRealtime(0.06f);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds));
            Assert.That(fish.CurrentHealth, Is.EqualTo(fish.MaxHealth));
            Assert.That(fish.AirborneBody.position, Is.EqualTo(frozenPosition));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutFish"), Is.False);
        }

        [UnityTest]
        public IEnumerator PressingTheFishUsesExactlyOneNormalDamageShot()
        {
            yield return LaunchFish();
            int rounds = shootout.CurrentRounds;
            int shots = 0;
            shootout.ShotFired += () => shots++;
            Vector2 screenPosition = FishScreenPosition();
            Assert.That(tutorial.TryHandleGuidedInput(screenPosition, true, 0f), Is.True);
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds - 1));
            Assert.That(fish.CurrentHealth, Is.EqualTo(fish.MaxHealth - shootout.EffectiveDamage));
            Assert.That(fish.IsEliminated, Is.False);
            Assert.That(run.RunCash, Is.Zero);
            Assert.That(shots, Is.EqualTo(1));
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutFish"), Is.EqualTo(1));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            Assert.That(tutorial.TryHandleGuidedInput(screenPosition, true, 0f), Is.False);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds - 1));
            Assert.That(shots, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewInputSystemPointerPressFiresExactlyOnceThroughTheGuide()
        {
            yield return LaunchFish();
            RouteSyntheticInputToGame();
            mouse = InputSystem.AddDevice<Mouse>();
            inputActions = ScriptableObject.CreateInstance<InputActionAsset>();
            inputActions.devices = new InputDevice[] { mouse };
            var map = new InputActionMap("Fishing");
            inputActions.AddActionMap(map);
            map.AddAction("PointerPosition", InputActionType.PassThrough)
                .AddBinding("<Mouse>/position");
            map.AddAction("PointerPress", InputActionType.Button)
                .AddBinding("<Mouse>/leftButton");
            // Start has already run: these actions bind the real gameplay callback
            // and the tutorial to the same press without creating an unrelated HUD.
            shootout.Configure(run, root.transform, camera: worldCamera, actions: inputActions);
            tutorial.Configure(run, shootout, worldCamera, fishHighlight, obstacleHighlight,
                inputActions, progressKey: progressKey, hardObstacleHighlight: hardObstacleHighlight,
                backdrop: backdrop, title: title, instruction: instruction, continueButton: continueButton);
            yield return WaitForScan();
            Assert.That(tutorial.IsPaused, Is.True);
            int rounds = shootout.CurrentRounds;
            int shots = 0;
            shootout.ShotFired += () => shots++;

            InputSystem.QueueStateEvent(mouse,
                new MouseState { position = FishScreenPosition() }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;

            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds - 1));
            Assert.That(fish.CurrentHealth, Is.EqualTo(fish.MaxHealth - shootout.EffectiveDamage));
            Assert.That(shots, Is.EqualTo(1),
                "The gameplay callback and tutorial must not both forward the same click.");
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutFish"), Is.EqualTo(1));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = FishScreenPosition() });
            yield return null;
        }

        [UnityTest]
        public IEnumerator GuidedLethalShotAwardsTheNormalFishReward()
        {
            run.RegisterResultsPresenter();
            yield return LaunchFish(1.5f, 1);
            int rounds = shootout.CurrentRounds;
            int reward = fish.FishReward;
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.True);
            Assert.That(fish.IsEliminated, Is.True);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds - 1));
            Assert.That(run.RunCash, Is.EqualTo(reward));
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.Results));
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(PlayerPrefs.GetInt(progressKey + ".ShootoutFish"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CompletedFishingPersistsAcrossRecreationWithoutSkippingShootout()
        {
            yield return ShowFishingGuide();
            continueButton.onClick.Invoke();
            Object.DestroyImmediate(tutorial);
            run.PrepareRun();
            AddTutorial();
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            yield return LaunchFish();
            Assert.That(tutorial.IsShowing, Is.True);
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.True);
            Object.DestroyImmediate(tutorial);
            run.PrepareRun();
            AddTutorial();
            yield return LaunchFish();
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator DisablingOrAbandoningTheTutorialReleasesPauseWithoutSaving()
        {
            Time.timeScale = 0.75f;
            yield return ShowFishingGuide();
            tutorial.enabled = false;
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0.75f));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
            run.PrepareRun();
            tutorial.enabled = true;
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            Assert.That(tutorial.IsPaused, Is.True);
            run.PrepareRun();
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0.75f));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
        }

        [UnityTest]
        public IEnumerator EmptyCatchDoesNotPauseOrCompleteTheShootoutLesson()
        {
            Assert.That(run.TryCast(), Is.True);
            Assert.That(run.HitHardObstacle(Child("Empty Reef").AddComponent<FishingHardObstacle>()), Is.True);
            motor.Body.position = Vector2.zero;
            yield return WaitForScan();
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.PreDive));
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(tutorial.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutFish"), Is.False);
            yield return LaunchFish();
            Assert.That(tutorial.IsShowing, Is.True);
        }

        [UnityTest]
        public IEnumerator ReturningFocusDoesNotResumeAnOpenFishGuide()
        {
            FishingPokiService service = AddPlatformService();
            Time.timeScale = 0.5f;
            yield return ShowFishingGuide();
            service.SendMessage("OnApplicationFocus", false);
            service.SendMessage("OnApplicationFocus", true);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(FishingPokiService.InputBlocked, Is.True);
            continueButton.onClick.Invoke();
            Assert.That(Time.timeScale, Is.EqualTo(0.5f));
            Assert.That(FishingPokiService.InputBlocked, Is.False);
        }

        [UnityTest]
        public IEnumerator DisablingTheGuideDuringFocusLossPreservesThePlatformPause()
        {
            FishingPokiService service = AddPlatformService();
            Time.timeScale = 0.4f;
            yield return ShowFishingGuide();
            service.SendMessage("OnApplicationFocus", false);
            tutorial.enabled = false;
            Assert.That(tutorial.IsShowing, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(FishingPokiService.InputBlocked, Is.True);
            service.SendMessage("OnApplicationFocus", true);
            Assert.That(Time.timeScale, Is.EqualTo(0.4f));
            Assert.That(FishingPokiService.InputBlocked, Is.False);
            Assert.That(PlayerPrefs.HasKey(progressKey + ".FishingFish"), Is.False);
        }

        [UnityTest]
        public IEnumerator AnotherPauseOwnerPreventsTheGuidedShotWithoutCompletingIt()
        {
            yield return LaunchFish();
            int rounds = shootout.CurrentRounds;
            using (FishingGameplayPause.Pause())
            {
                Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.False);
                Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds));
                Assert.That(PlayerPrefs.HasKey(progressKey + ".ShootoutFish"), Is.False);
                Assert.That(tutorial.IsShowing, Is.True);
                Assert.That(tutorial.IsPaused, Is.True);
            }
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(tutorial.TryHandleGuidedInput(FishScreenPosition(), true, 0f), Is.True);
            Assert.That(shootout.CurrentRounds, Is.EqualTo(rounds - 1));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        private void AddTutorial()
        {
            tutorial = root.AddComponent<FishingFirstTimeTutorial>();
            tutorial.Configure(run, shootout, worldCamera, fishHighlight, obstacleHighlight,
                inputActions, progressKey: progressKey, hardObstacleHighlight: hardObstacleHighlight,
                backdrop: backdrop, title: title, instruction: instruction, continueButton: continueButton);
        }

        private IEnumerator ShowFishingGuide()
        {
            fish = FishAt("Tutorial Fish", new Vector2(0.6f, -1.6f));
            Assert.That(run.TryCast(), Is.True);
            yield return WaitForScan();
            Assert.That(tutorial.TargetFish, Is.SameAs(fish));
            Assert.That(tutorial.IsPaused, Is.True);
        }

        private IEnumerator LaunchFish(float height = 1.5f, int health = 3,
            bool includeHazard = false, float hazardHeight = 1.5f)
        {
            // Launch through the gameplay controllers, then hold a known height so
            // airborne eligibility is checked independently of launch speed/frame rate.
            tutorial.enabled = false;
            if (run.Phase == FishingPhase.PreDive) Assert.That(run.TryCast(), Is.True);
            fish = FishAt("Airborne Tutorial Fish", new Vector2(0f, -1.6f));
            fish.ConfigureCombat(health, 10, 0);
            Assert.That(run.TryCollect(fish), Is.True);
            airborneHazard = null;
            if (includeHazard)
            {
                airborneHazard = FishAt("Airborne Trash", new Vector2(-0.8f, -1.6f),
                    FishingCollectibleKind.SoftHazard);
                Assert.That(run.TryCollect(airborneHazard), Is.True);
            }
            Assert.That(run.HitHardObstacle(Child("Reef").AddComponent<FishingHardObstacle>()), Is.True);
            motor.Body.position = Vector2.zero;
            for (int frame = 0; frame < 5 && run.Phase != FishingPhase.AirborneShootout; frame++)
                yield return null;
            Assert.That(run.Phase, Is.EqualTo(FishingPhase.AirborneShootout));
            Assert.That(shootout.IsActive, Is.True);
            PositionAirborneFish(new Vector2(0f, height));
            if (airborneHazard != null) PositionAirborneItem(airborneHazard, new Vector2(-1.5f, hazardHeight));
            tutorial.enabled = true;
            yield return WaitForScan();
        }

        private void PositionAirborneFish(Vector2 position)
        {
            PositionAirborneItem(fish, position);
        }

        private static void PositionAirborneItem(FishingCollectible item, Vector2 position)
        {
            item.AirborneBody.linearVelocity = Vector2.zero;
            item.AirborneBody.angularVelocity = 0f;
            item.AirborneBody.gravityScale = 0f;
            item.AirborneBody.position = position;
            item.transform.position = position;
            Physics2D.SyncTransforms();
        }

        private Vector2 FishScreenPosition() => worldCamera.WorldToScreenPoint(fish.transform.position);

        private FishingCollectible FishAt(string name, Vector2 position,
            FishingCollectibleKind kind = FishingCollectibleKind.Fish)
        {
            GameObject child = Child(name);
            child.transform.position = position;
            child.AddComponent<CircleCollider2D>().radius = 0.25f;
            FishingCollectible item = child.AddComponent<FishingCollectible>();
            item.Configure(kind, name, 0.5f);
            return item;
        }

        private static IEnumerator WaitForScan()
        {
            yield return new WaitForSecondsRealtime(0.25f);
            yield return null;
        }

        private void AssertModal(FishingTutorialStep step, string expectedInstruction)
        {
            Assert.That(tutorial.ActiveStep, Is.EqualTo(step));
            Assert.That(tutorial.IsShowing, Is.True);
            Assert.That(tutorial.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(backdrop.alpha, Is.GreaterThan(0f));
            Assert.That(backdrop.alpha * backdropImage.color.a, Is.InRange(0.1f, 0.95f),
                "The black backdrop must leave the highlighted gameplay target visible.");
            Assert.That(backdrop.blocksRaycasts, Is.True);
            Assert.That(backdropImage.raycastTarget, Is.True);
            Assert.That(title.text, Is.Not.Empty);
            Assert.That(instruction.text, Does.Contain(expectedInstruction));
        }

        private FishingHardObstacle RockAt(Vector2 position)
        {
            GameObject rock = Child("Rock");
            rock.transform.position = position;
            rock.AddComponent<BoxCollider2D>().size = Vector2.one * 0.5f;
            return rock.AddComponent<FishingHardObstacle>();
        }

        private FishingPokiService AddPlatformService()
        {
            var service = root.AddComponent<FishingPokiService>();
            service.Initialize(new ReadyPokiClient());
            service.Bind(run);
            service.MarkLoadingFinished();
            return service;
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child;
        }

        private static FishingTutorialHighlight Highlight(string name, Transform parent)
        {
            var highlight = new GameObject(name, typeof(RectTransform));
            highlight.transform.SetParent(parent, false);
            return highlight.AddComponent<FishingTutorialHighlight>();
        }

        private static TextMeshProUGUI Label(string name, Transform parent)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(parent, false);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            return text;
        }

        private sealed class ReadyPokiClient : IFishingPokiClient
        {
            public void Initialize(Action ready) => ready();
            public void LoadingFinished() { }
            public void GameplayStart() { }
            public void GameplayStop() { }
            public void CommercialBreak(Action completed) => completed();
            public void RewardedBreak(Action<bool> completed) => completed(false);
            public void Measure(string category, string what, string action) { }
        }
    }
}


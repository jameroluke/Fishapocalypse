using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    /// <summary>Pre-dive modal. The cards are views of the run's ordered catalog, not a second map list.</summary>
    [DisallowMultipleComponent]
    public sealed class FishingMapSelection : MonoBehaviour
    {
        [Serializable]
        public sealed class Card
        {
            public Button button;
            public TextMeshProUGUI level, title, difficulty, depth, fishHealth, obstacles, status;
            public Image waterTint, difficultyPill, statusBadge, statusIcon;
            public GameObject selectionGlow, lockMarker;

            public void Present(FishingMapDefinition map, int index, bool unlocked, bool completed,
                bool selected, int prerequisite, Sprite badgeIcon)
            {
                level.text = $"LEVEL {index + 1}";
                title.text = map.DisplayName;
                difficulty.text = (map.Difficulty ?? string.Empty).ToUpperInvariant();
                Color pill = map.DifficultyColor;
                pill.a = 1f;
                difficultyPill.color = pill;
                Color linear = pill.linear;
                float luminance = .2126f * linear.r + .7152f * linear.g + .0722f * linear.b;
                difficulty.color = luminance > .22f ? (Color)new Color32(7, 25, 41, 255) : Color.white;
                depth.text = $"{map.MaxDepthMeters} m";
                fishHealth.text = map.FishHealthMultiplier.ToString("0.0##", CultureInfo.InvariantCulture) + "x";
                obstacles.text = map.ObstacleTarget.ToString(CultureInfo.InvariantCulture);
                Color water = map.UnderwaterTint;
                water.a = .15f;
                waterTint.color = water;

                button.interactable = unlocked;
                selectionGlow.SetActive(selected);
                lockMarker.SetActive(!unlocked);
                status.text = !unlocked ? (prerequisite > 0 ? $"LOCKED / CLEAR LV {prerequisite}" : "LOCKED")
                    : completed ? "COMPLETED" : selected ? "SELECTED" : "AVAILABLE";
                statusIcon.sprite = badgeIcon;
                statusBadge.color = !unlocked ? new Color32(12, 26, 49, 241)
                    : completed ? new Color32(14, 83, 61, 246) : new Color32(5, 68, 88, 246);
            }
        }

        // The portrait page is the actual authored hierarchy. Only these sections move on wide screens.
        [Serializable]
        public sealed class WidePlacement
        {
            public RectTransform section;
            public Vector2 topLeft;
            [Min(.1f)] public float scale = 1f;
            [NonSerialized] internal Vector2 portraitPosition;
            [NonSerialized] internal Vector3 portraitScale;
        }

        [Header("Scene bindings")]
        [SerializeField] private FishingRunController runController;
        [SerializeField] private CanvasGroup setupGroup;
        [SerializeField] private Button setupButton;
        [SerializeField] private GameObject shopOverlay, resultsOverlay;
        [SerializeField] private FishingFirstTimeTutorial tutorial;
        [SerializeField] private InputSystemUIInputModule uiInput;

        [Header("Chart")]
        [SerializeField] private GameObject screen;
        [SerializeField] private Button backButton, playButton;
        [SerializeField] private Card[] cards;
        [SerializeField] private TextMeshProUGUI completionLabel;
        [SerializeField] private Sprite lockIcon, availableIcon, completedIcon;

        [Header("Safe-area layout")]
        [SerializeField] private RectTransform page;
        [SerializeField] private Vector2 landscapeSize = new Vector2(1152f, 760f);
        [SerializeField] private WidePlacement[] wideLayout;

        private readonly List<Button> navigation = new List<Button>(5);
        private Vector2 portraitSize, lastSafeSize;
        private GameObject previousSelection;
        private float previousAlpha;
        private bool previousInteraction, previousRaycasts;
        private int selectedIndex = -1, openedFrame = -1, closedFrame = -1;
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            screen.SetActive(false);
            portraitSize = page.sizeDelta;
            foreach (WidePlacement slot in wideLayout)
            {
                slot.portraitPosition = slot.section.anchoredPosition;
                slot.portraitScale = slot.section.localScale;
            }
        }

        private void OnEnable()
        {
            if (runController == null) return;
            runController.MapSelectionRequested += Open;
            runController.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            if (runController != null)
            {
                runController.MapSelectionRequested -= Open;
                runController.PhaseChanged -= OnPhaseChanged;
            }
            if (IsOpen) Close(runController != null && runController.Phase == FishingPhase.PreDive);
        }

        private bool OtherOverlayOpen => (shopOverlay != null && shopOverlay.activeInHierarchy) ||
            (resultsOverlay != null && resultsOverlay.activeInHierarchy) || (tutorial != null && tutorial.IsShowing);

        private void Open()
        {
            if (IsOpen || closedFrame == Time.frameCount || !runController.CanCast || OtherOverlayOpen ||
                setupGroup == null || !setupGroup.isActiveAndEnabled || !setupGroup.interactable || !setupGroup.blocksRaycasts ||
                setupGroup.alpha <= 0f || setupButton == null || !setupButton.isActiveAndEnabled || !setupButton.IsInteractable() ||
                runController.Config == null || runController.Config.Maps.Count == 0) return;

            var events = EventSystem.current;
            var focused = events != null ? events.currentSelectedGameObject : null;
            // Fishing/Cast shares gamepad South with UI/Submit. A focused equipment/shop button owns that submit.
            if (focused != null && focused != setupButton.gameObject && focused.TryGetComponent(out Selectable control) &&
                control.IsInteractable() && IsSubmitting(uiInput != null ? uiInput.submit?.action : null)) return;

            openedFrame = Time.frameCount;
            IsOpen = true;
            previousSelection = focused;
            previousAlpha = setupGroup.alpha;
            previousInteraction = setupGroup.interactable;
            previousRaycasts = setupGroup.blocksRaycasts;
            setupGroup.alpha = 0f;
            setupGroup.interactable = setupGroup.blocksRaycasts = false;
            screen.SetActive(true);
            FitPage();
            selectedIndex = -1;
            for (int i = 0; i < cards.Length; i++)
            {
                var map = MapAt(i);
                if (map != null && runController.IsMapUnlocked(map) && (selectedIndex < 0 || map == runController.ActiveMap))
                    selectedIndex = i;
            }
            RefreshCards();
            FocusDefault();
        }

        private static bool IsSubmitting(InputAction submit)
        {
            if (submit == null || !submit.enabled) return false;
            if (submit.WasPerformedThisFrame()) return true;
            // Cast can be notified before Submit for the same low-level input event.
            foreach (var control in submit.controls)
                if (control is ButtonControl button && button.isPressed) return true;
            return false;
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            FitPage();
            if (!runController.CanCast) return; // Includes the platform's deferred-cast break.
            if (OtherOverlayOpen)
            {
                // An externally opened shop/results overlay owns focus; never leave it behind this modal.
                Close(false);
                return;
            }
            if (CancelRequested)
            {
                // Cancel wins even if it arrives alongside the submit which opened the chooser.
                Close(true);
                return;
            }
            // A tap on the backdrop can clear uGUI selection. Keep the next navigation event inside the modal.
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (current == null || !current.transform.IsChildOf(screen.transform) ||
                !current.TryGetComponent(out Selectable focus) || !focus.IsInteractable()) FocusDefault();
        }

        private bool CancelRequested => uiInput != null && uiInput.cancel?.action?.WasPerformedThisFrame() == true;
        private bool CanActivate => IsOpen && Time.frameCount != openedFrame && runController.CanCast && !OtherOverlayOpen && !CancelRequested;

        // Persistent uGUI button events: the same path handles touch, mouse and navigation submit.
        public void SelectCard(int index)
        {
            if (!CanActivate) return;
            var map = MapAt(index);
            if (map == null || !runController.IsMapUnlocked(map)) return;
            selectedIndex = index;
            RefreshCards();
        }

        public void Back()
        {
            if (CanActivate) Close(true);
        }

        public void PlaySelected()
        {
            if (!CanActivate) return;
            var map = MapAt(selectedIndex);
            if (map == null || !runController.IsMapUnlocked(map) || !runController.TrySelectMap(map)) return;
            // A Poki break can defer this request. Keep the modal up until the run actually leaves setup.
            runController.TryCast();
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            if (IsOpen && phase != FishingPhase.PreDive) Close(false);
        }

        private void Close(bool restoreFocus)
        {
            IsOpen = false;
            closedFrame = Time.frameCount;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null &&
                events.currentSelectedGameObject.transform.IsChildOf(screen.transform)) events.SetSelectedGameObject(null);
            screen.SetActive(false);
            if (setupGroup != null)
            {
                setupGroup.alpha = previousAlpha;
                setupGroup.interactable = previousInteraction;
                setupGroup.blocksRaycasts = previousRaycasts;
            }
            if (restoreFocus && events != null)
            {
                var previous = previousSelection != null ? previousSelection.GetComponent<Selectable>() : null;
                var target = previous != null && previous.isActiveAndEnabled && previous.IsInteractable() ? previous : setupButton;
                if (target != null && target.isActiveAndEnabled && target.IsInteractable()) target.Select();
            }
            previousSelection = null;
        }

        private FishingMapDefinition MapAt(int index)
        {
            var maps = runController.Config.Maps;
            return index >= 0 && index < cards.Length && index < maps.Count ? maps[index] : null;
        }

        public static int PrerequisiteLevel(IReadOnlyList<FishingMapDefinition> maps, FishingMapDefinition map)
        {
            if (!string.IsNullOrEmpty(map.RequiredCompletedMapId))
                for (int i = 0; i < maps.Count; i++)
                    if (maps[i] != null && maps[i].Id == map.RequiredCompletedMapId) return i + 1;
            return 0;
        }

        private void RefreshCards()
        {
            var maps = runController.Config.Maps;
            int completedCount = 0, total = 0;
            navigation.Clear();
            navigation.Add(backButton);
            for (int i = 0; i < cards.Length; i++)
            {
                var map = MapAt(i);
                var card = cards[i];
                card.button.gameObject.SetActive(map != null);
                if (map == null) continue;
                bool unlocked = runController.IsMapUnlocked(map), completed = runController.IsMapCompleted(map);
                total++;
                if (completed) completedCount++;
                card.Present(map, i, unlocked, completed, unlocked && i == selectedIndex, PrerequisiteLevel(maps, map),
                    !unlocked ? lockIcon : completed ? completedIcon : availableIcon);
                if (unlocked) navigation.Add(card.button);
            }
            completionLabel.text = $"{completedCount} / {total} MAPS COMPLETED";
            var selected = MapAt(selectedIndex);
            playButton.interactable = selected != null && runController.IsMapUnlocked(selected);
            if (playButton.interactable) navigation.Add(playButton);
            for (int i = 0; i < navigation.Count; i++)
            {
                Button prev = navigation[(i + navigation.Count - 1) % navigation.Count];
                Button next = navigation[(i + 1) % navigation.Count];
                navigation[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = prev, selectOnDown = next,
                    selectOnLeft = prev, selectOnRight = next
                };
            }
        }

        private void FocusDefault()
        {
            if (EventSystem.current == null) return;
            var target = selectedIndex >= 0 && cards[selectedIndex].button.IsInteractable() ? cards[selectedIndex].button : backButton;
            target.Select();
        }

        private void FitPage()
        {
            Vector2 safeSize = ((RectTransform)page.parent).rect.size;
            if (safeSize == lastSafeSize || safeSize.x <= 0f || safeSize.y <= 0f) return;
            lastSafeSize = safeSize;
            bool wide = safeSize.x > safeSize.y;
            Vector2 size = wide ? landscapeSize : portraitSize;
            page.sizeDelta = size;
            float scale = Mathf.Min(safeSize.x / size.x, safeSize.y / size.y);
            page.localScale = Vector3.one * scale;
            foreach (WidePlacement slot in wideLayout)
            {
                slot.section.anchoredPosition = wide ? new Vector2(slot.topLeft.x, -slot.topLeft.y) : slot.portraitPosition;
                slot.section.localScale = slot.portraitScale * (wide ? slot.scale : 1f);
            }
            // The chart can have gutters; Back belongs at the actual safe-area corner, not at a gutter's edge.
            Vector2 gutter = (safeSize / scale - size) * .5f;
            ((RectTransform)backButton.transform).anchoredPosition += new Vector2(-gutter.x, gutter.y);
        }
    }
}

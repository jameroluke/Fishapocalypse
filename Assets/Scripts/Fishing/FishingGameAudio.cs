using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FishingRunController), typeof(FishingAirborneShootoutController), typeof(FishingEconomyController))]
    public sealed class FishingGameAudio : MonoBehaviour
    {
        [Header("Mix (adjust volume on each source)")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource effectsSource;

        [Header("UI")]
        [SerializeField] private Canvas uiCanvas;
        [SerializeField] private AudioClip buttonClick;
        private readonly List<Button> buttons = new List<Button>();

        [Header("Fishing")]
        [SerializeField] private AudioClip cast;
        [SerializeField] private AudioClip fishCatch;
        [SerializeField] private AudioClip hazard;
        [SerializeField] private AudioClip reel;
        [SerializeField] private AudioClip surfaceSplash;

        [Header("Shootout")]
        [SerializeField] private AudioClip pistol;
        [SerializeField] private AudioClip shotgun;
        [SerializeField] private AudioClip laser;
        [SerializeField] private AudioClip reload;

        [Header("Rewards")]
        [SerializeField] private AudioClip results;
        [SerializeField] private AudioClip coins;

        private FishingRunController run;
        private FishingAirborneShootoutController shootout;
        private FishingEconomyController economy;
        private bool musicStarted;
        private int lastRewardFrame = -1;
        private int lastPenaltyFrame = -1;

        private void Awake()
        {
            run = GetComponent<FishingRunController>();
            shootout = GetComponent<FishingAirborneShootoutController>();
            economy = GetComponent<FishingEconomyController>();
        }

        private void OnEnable()
        {
            run.PhaseChanged += OnPhaseChanged;
            run.CatchChanged += OnCatchChanged;
            shootout.ShotFired += OnShotFired;
            shootout.AmmunitionChanged += OnAmmunitionChanged;
            shootout.CurrencyFeedbackRequested += OnShootoutFeedback;
            economy.TransactionCommitted += OnWalletTransaction;
            if (uiCanvas != null)
            {
                // Shop and tutorial buttons may be hidden when the scene opens.
                uiCanvas.GetComponentsInChildren(true, buttons);
                foreach (Button button in buttons) button.onClick.AddListener(OnButtonClick);
            }
            if (run.Phase != FishingPhase.PreDive) StartMusic();
        }

        private void OnDisable()
        {
            run.PhaseChanged -= OnPhaseChanged;
            run.CatchChanged -= OnCatchChanged;
            shootout.ShotFired -= OnShotFired;
            shootout.AmmunitionChanged -= OnAmmunitionChanged;
            shootout.CurrencyFeedbackRequested -= OnShootoutFeedback;
            economy.TransactionCommitted -= OnWalletTransaction;
            foreach (Button button in buttons)
            {
                if (button != null) button.onClick.RemoveListener(OnButtonClick);
            }
            buttons.Clear();
            if (musicSource != null) musicSource.Stop();
            if (effectsSource != null) effectsSource.Stop();
            musicStarted = false;
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            switch (phase)
            {
                case FishingPhase.Descending:
                    StartMusic();
                    Play(cast);
                    break;
                case FishingPhase.Reeling:
                    if (run.ReelReason == FishingReelReason.HardObstacle) Play(hazard);
                    Play(reel);
                    break;
                case FishingPhase.SurfaceLaunch:
                    Play(surfaceSplash);
                    break;
                case FishingPhase.Results:
                    Play(results);
                    break;
            }
        }

        private void StartMusic()
        {
            // Start on the first cast, not on scene load. Keep the loop across runs and listener pauses.
            if (musicStarted || musicSource == null || musicSource.clip == null) return;
            musicSource.Play();
            musicStarted = true;
        }

        private void OnCatchChanged()
        {
            // PrepareRun also raises CatchChanged, with an empty hook.
            var items = run.CaughtItems;
            if (run.Phase != FishingPhase.Descending || items.Count == 0) return;
            Play(items[items.Count - 1].Kind == FishingCollectibleKind.Fish ? fishCatch : hazard);
        }

        private void OnShotFired()
        {
            switch (shootout.EquippedWeaponId)
            {
                case "shotgun": Play(shotgun); break;
                case "laser": Play(laser); break;
                default: Play(pistol); break;
            }
        }

        private void OnAmmunitionChanged(int rounds)
        {
            if (rounds > 0 && rounds == shootout.MagazineCapacity) Play(reload);
        }

        private void OnShootoutFeedback(FishingCollectible target, FishingCurrencyTransaction transaction)
        {
            // An area shot may resolve several targets together. Don't stack identical transients.
            if (transaction.Reason == FishingCurrencyTransactionReason.FishElimination && lastRewardFrame != Time.frameCount)
            {
                lastRewardFrame = Time.frameCount;
                Play(coins);
            }
            else if (transaction.Reason == FishingCurrencyTransactionReason.SoftHazardPenalty && lastPenaltyFrame != Time.frameCount)
            {
                lastPenaltyFrame = Time.frameCount;
                Play(hazard);
            }
        }

        private void OnWalletTransaction(FishingCurrencyTransaction transaction)
        {
            if (transaction.AppliedAmount != 0 && (transaction.Reason == FishingCurrencyTransactionReason.RunSettlement ||
                transaction.Reason == FishingCurrencyTransactionReason.ShopPurchase)) Play(coins);
        }

        private void OnButtonClick() => Play(buttonClick);

        private void Play(AudioClip clip)
        {
            if (clip != null && effectsSource != null) effectsSource.PlayOneShot(clip);
        }
    }
}

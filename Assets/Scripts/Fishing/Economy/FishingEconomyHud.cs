using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using Fishapocalypse.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    public sealed class FishingEconomyHud : MonoBehaviour
    {
        [Header("Controllers")]
        [SerializeField] private FishingRunController runController;
        [SerializeField] private FishingAirborneShootoutController shootoutController;
        [SerializeField] private FishingEconomyController economyController;
        [SerializeField] private Camera worldCamera;

        [Header("In-Run")]
        [SerializeField] private TextMeshProUGUI runBalanceLabel;
        [SerializeField] private CanvasGroup transactionFeedback;
        [SerializeField] private TextMeshProUGUI transactionFeedbackLabel;

        [Header("Results")]
        [SerializeField] private GameObject resultsPanel;
        [SerializeField] private TextMeshProUGUI rewardsLabel;
        [SerializeField] private TextMeshProUGUI penaltiesLabel;
        [SerializeField] private TextMeshProUGUI finalBalanceLabel;
        [SerializeField] private TextMeshProUGUI multiplierLabel;
        [SerializeField] private TextMeshProUGUI settledPayoutLabel;
        [SerializeField] private TextMeshProUGUI resultsStatusLabel;
        [SerializeField] private Button settleButton;
        [SerializeField] private Button nextRunButton;
        [SerializeField] private Button openShopButton;
        [SerializeField] private Button resultsShopButton;


        [Header("Harbor Shop")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private TextMeshProUGUI walletBalanceLabel;
        [SerializeField] private TextMeshProUGUI shopStatusLabel;
        [SerializeField] private RectTransform shopContent;
        [SerializeField] private Button closeShopButton;

        private readonly List<FishingShopProductRow> productRows = new List<FishingShopProductRow>();
        private FishingRunSummary currentSummary;
        private Coroutine feedbackRoutine;
        private int payoutMultiplier = 1;
        private bool settlementStarted;
        private bool settled;
        private readonly HashSet<string> visibleTelemetryButtons = new HashSet<string>();

        private void LateUpdate()
        {
            TrackButtonVisibility(openShopButton, "shop-predive");
            TrackButtonVisibility(resultsShopButton, "shop-results");
            TrackButtonVisibility(settleButton, "settle-payout");
            TrackButtonVisibility(nextRunButton, "next-run");
            TrackButtonVisibility(closeShopButton, "close-shop");
        }

        private void TrackButtonVisibility(Button button, string placement)
        {
            bool coveredByShop = shopPanel != null && shopPanel.activeInHierarchy &&
                button != closeShopButton;
            bool visible = !coveredByShop && FishingPokiTelemetry.IsVisible(button);
            if (visible && visibleTelemetryButtons.Add(placement))
                FishingPokiService.Measure("button", placement, "visible");
            else if (!visible) visibleTelemetryButtons.Remove(placement);
        }

        private void TrackButtonInteraction(Button button, string placement)
        {
            TrackButtonVisibility(button, placement);
            if (visibleTelemetryButtons.Contains(placement) && button.IsInteractable())
                FishingPokiService.Measure("button", placement, "interact");
        }

        private void Awake()
        {
            if (runController == null) runController = FindFirstObjectByType<FishingRunController>();
            if (economyController == null && runController != null)
                economyController = runController.EconomyController;
            if (shootoutController == null && runController != null)
                shootoutController = runController.GetComponent<FishingAirborneShootoutController>();
            if (worldCamera == null) worldCamera = Camera.main;

            settleButton?.onClick.AddListener(OnSettleClicked);
            nextRunButton?.onClick.AddListener(OnNextRunClicked);
            openShopButton?.onClick.AddListener(OnOpenShopClicked);
            resultsShopButton?.onClick.AddListener(OnOpenShopClicked);

            closeShopButton?.onClick.AddListener(OnCloseShopClicked);
            if (resultsPanel != null) resultsPanel.SetActive(false);
            if (shopPanel != null) shopPanel.SetActive(false);
            SetFeedbackVisible(false);
        }

        private void OnEnable()
        {
            if (runController != null)
            {
                runController.RegisterResultsPresenter();
                runController.RunBalanceChanged += OnRunBalanceChanged;
                runController.RunFinalized += OnRunFinalized;
                runController.PhaseChanged += OnPhaseChanged;
            }
            if (shootoutController != null)
                shootoutController.CurrencyFeedbackRequested += OnCurrencyFeedbackRequested;
            if (economyController != null)
            {
                economyController.WalletBalanceChanged += OnWalletBalanceChanged;
                economyController.OwnershipChanged += OnOwnershipChanged;
            }

            BindProductRows();
            RefreshRunBalance(runController != null ? runController.RunCash : 0);
            RefreshWalletAndShop();
            RefreshNavigation();
        }

        private void OnDisable()
        {
            visibleTelemetryButtons.Clear();
            if (runController != null)
            {
                runController.UnregisterResultsPresenter();
                runController.RunBalanceChanged -= OnRunBalanceChanged;
                runController.RunFinalized -= OnRunFinalized;
                runController.PhaseChanged -= OnPhaseChanged;
            }
            if (shootoutController != null)
                shootoutController.CurrencyFeedbackRequested -= OnCurrencyFeedbackRequested;
            if (economyController != null)
            {
                economyController.WalletBalanceChanged -= OnWalletBalanceChanged;
                economyController.OwnershipChanged -= OnOwnershipChanged;
            }
        }

        private void OnDestroy()
        {
            settleButton?.onClick.RemoveListener(OnSettleClicked);
            nextRunButton?.onClick.RemoveListener(OnNextRunClicked);
            openShopButton?.onClick.RemoveListener(OnOpenShopClicked);
            resultsShopButton?.onClick.RemoveListener(OnOpenShopClicked);

            closeShopButton?.onClick.RemoveListener(OnCloseShopClicked);
        }

        public bool TryApplyValidatedDoublePayout()
        {
            if (currentSummary == null || settlementStarted || settled || payoutMultiplier == 2) return false;
            payoutMultiplier = 2;
            RefreshResultsValues();
            return true;
        }

        private void OnRunBalanceChanged(FishingRunBalanceChangedEvent balanceEvent)
        {
            RefreshRunBalance(balanceEvent.Balance);
        }

        private void OnRunFinalized(FishingRunSummary summary)
        {
            currentSummary = summary;
            payoutMultiplier = 1;
            settlementStarted = false;
            settled = false;
            if (resultsPanel != null) resultsPanel.SetActive(true);
            if (shopPanel != null) shopPanel.SetActive(false);
            if (resultsStatusLabel != null)
            {
                if (string.IsNullOrEmpty(summary.MapId))
                    resultsStatusLabel.text = "Review payout, then settle to your wallet.";
                else if (!summary.ReachedMapBottom)
                    resultsStatusLabel.text = $"{runController.ActiveMap.DisplayName}: bottom not reached. Settle your haul to retry.";
                else if (!runController.IsMapCompleted(runController.ActiveMap))
                    resultsStatusLabel.text = "Map cleared. Progress not saved yet; settle to retry.";
                else
                    resultsStatusLabel.text = $"{runController.ActiveMap.DisplayName} complete. {GetMapProgressMessage()}";
            }
            RefreshResultsValues();
            RefreshNavigation();
        }

        private string GetMapProgressMessage()
        {
            var maps = runController.Config.Maps;
            foreach (var map in maps)
                if (map.RequiredCompletedMapId == runController.ActiveMap.Id && !runController.IsMapCompleted(map))
                    return $"{map.DisplayName} is open.";
            foreach (var map in maps)
                if (!runController.IsMapCompleted(map)) return "Settle your haul to play again.";
            return $"All {maps.Count} maps cleared.";
        }

        private void OnPhaseChanged(FishingPhase phase)
        {
            RefreshNavigation();
        }

        private void OnCurrencyFeedbackRequested(
            FishingCollectible target,
            FishingCurrencyTransaction transaction)
        {
            if (transactionFeedbackLabel == null || transaction == null) return;
            if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);

            if (transaction.WasProtected)
            {
                transactionFeedbackLabel.text = "PENALTY PROTECTED";
                transactionFeedbackLabel.color = new Color(0.35f, 0.9f, 1f);
            }
            else
            {
                transactionFeedbackLabel.text = FishingCurrencyFormatter.FormatSigned(transaction.AppliedAmount);
                transactionFeedbackLabel.color = transaction.Reason ==
                    FishingCurrencyTransactionReason.SoftHazardPenalty
                        ? new Color(1f, 0.35f, 0.3f)
                        : new Color(0.35f, 1f, 0.5f);
            }

            if (target != null && transactionFeedbackLabel.rectTransform != null)
            {
                Camera camera = worldCamera != null ? worldCamera : Camera.main;
                transactionFeedbackLabel.rectTransform.position =
                    RectTransformUtility.WorldToScreenPoint(camera, target.transform.position);
            }
            feedbackRoutine = StartCoroutine(ShowFeedback());
        }

        private IEnumerator ShowFeedback()
        {
            SetFeedbackVisible(true);
            yield return new WaitForSecondsRealtime(0.8f);
            SetFeedbackVisible(false);
            feedbackRoutine = null;
        }

        private void OnSettleClicked()
        {
            if (settlementStarted || settled || currentSummary == null || economyController == null) return;
            TrackButtonInteraction(settleButton, "settle-payout");
            settlementStarted = true;
            RefreshNavigation();
            if (resultsStatusLabel != null) resultsStatusLabel.text = "Saving payout...";

            // A results-screen retry must not settle cash while the qualifying map write is still failing.
            if (runController != null && !runController.TrySaveMapCompletion(out string error))
            {
                settlementStarted = false;
                if (resultsStatusLabel != null) resultsStatusLabel.text = $"Map save failed: {error} Safe to retry.";
                RefreshNavigation();
                return;
            }
            FishingSettlementResult result = economyController.TrySettle(currentSummary, payoutMultiplier);
            if (result.Succeeded)
            {
                settled = true;
                if (resultsStatusLabel != null)
                    resultsStatusLabel.text = $"Settled {FishingCurrencyFormatter.Format(result.SettledPayout)}. Wallet: " +
                        FishingCurrencyFormatter.Format(result.WalletBalance);
            }
            else
            {
                settlementStarted = false;
                if (resultsStatusLabel != null)
                    resultsStatusLabel.text = $"Settlement failed: {result.Message} Safe to retry.";
            }
            RefreshNavigation();
        }

        private void OnNextRunClicked()
        {
            if (!settled || runController == null) return;
            TrackButtonInteraction(nextRunButton, "next-run");
            currentSummary = null;
            settled = false;
            settlementStarted = false;
            payoutMultiplier = 1;
            if (resultsPanel != null) resultsPanel.SetActive(false);
            if (shopPanel != null) shopPanel.SetActive(false);
            runController.PrepareRun();
        }

        private void OnOpenShopClicked()
        {
            if (runController != null && runController.Phase == FishingPhase.Results && !settled) return;
            bool fromResults = runController != null && runController.Phase == FishingPhase.Results;
            TrackButtonInteraction(fromResults ? resultsShopButton : openShopButton,
                fromResults ? "shop-results" : "shop-predive");
            if (shopPanel != null) shopPanel.SetActive(true);
            if (shopStatusLabel != null) shopStatusLabel.text = string.Empty;
            RefreshWalletAndShop();
            RefreshNavigation();
        }

        private void OnCloseShopClicked()
        {
            TrackButtonInteraction(closeShopButton, "close-shop");
            if (shopPanel != null) shopPanel.SetActive(false);
            RefreshNavigation();
        }

        private void OnWalletBalanceChanged(int balance)
        {
            RefreshWalletAndShop();
        }

        private void OnOwnershipChanged()
        {
            RefreshWalletAndShop();
        }

        private void OnPurchaseCompleted(FishingPurchaseResult result)
        {
            if (shopStatusLabel == null) return;
            shopStatusLabel.text = result.Succeeded
                ? $"Purchased {result.ProductId}. Wallet: {FishingCurrencyFormatter.Format(result.WalletBalance)}"
                : $"Purchase failed: {result.Message}";
        }

        private void BindProductRows()
        {
            productRows.Clear();
            if (shopContent == null || economyController == null || economyController.Catalog == null) return;
            shopContent.GetComponentsInChildren(true, productRows);
            for (int i = 0; i < productRows.Count; i++)
            {
                FishingShopProductRow row = productRows[i];
                if (!economyController.Catalog.TryGetProduct(row.ProductId, out FishingEconomyProduct product))
                {
                    Debug.LogError($"Harbor Shop row references unknown product '{row.ProductId}'.", row);
                    continue;
                }
                row.Bind(economyController, product, OnPurchaseCompleted);
            }
        }

        private void RefreshRunBalance(int balance)
        {
            if (runBalanceLabel != null) runBalanceLabel.text = FishingCurrencyFormatter.Format(Mathf.Max(0, balance));
        }

        private void RefreshResultsValues()
        {
            if (currentSummary == null) return;
            if (rewardsLabel != null)
                rewardsLabel.text = "FISH REWARDS     " + FishingCurrencyFormatter.Format(currentSummary.EarnedRewards);
            if (penaltiesLabel != null)
                penaltiesLabel.text = "HAZARD PENALTIES     -" + FishingCurrencyFormatter.Format(currentSummary.HazardPenalties);
            if (finalBalanceLabel != null)
                finalBalanceLabel.text = "FINAL RUN BALANCE     " + FishingCurrencyFormatter.Format(currentSummary.FinalBalance);
            if (multiplierLabel != null) multiplierLabel.text = $"PAYOUT MULTIPLIER     x{payoutMultiplier}";
            if (settledPayoutLabel != null)
            {
                try
                {
                    int payout = checked(currentSummary.FinalBalance * payoutMultiplier);
                    settledPayoutLabel.text = "SETTLED PAYOUT     " + FishingCurrencyFormatter.Format(payout);
                }
                catch (OverflowException)
                {
                    settledPayoutLabel.text = "SETTLED PAYOUT     OVERFLOW";
                }
            }
        }

        private void RefreshWalletAndShop()
        {
            if (walletBalanceLabel != null)
                walletBalanceLabel.text = "WALLET     " + FishingCurrencyFormatter.Format(
                    economyController != null ? economyController.WalletBalance : 0);
            for (int i = 0; i < productRows.Count; i++) productRows[i]?.Refresh();
        }

        private void RefreshNavigation()
        {
            if (settleButton != null)
                settleButton.interactable = currentSummary != null && !settlementStarted && !settled;
            if (nextRunButton != null) nextRunButton.interactable = settled;
            if (openShopButton != null)
            {
                bool preDive = runController != null && runController.Phase == FishingPhase.PreDive;
                bool shopOpen = shopPanel != null && shopPanel.activeSelf;
                openShopButton.gameObject.SetActive(preDive && !shopOpen);
                openShopButton.interactable = preDive && !shopOpen;
            }
            if (resultsShopButton != null)
            {
                bool shopOpen = shopPanel != null && shopPanel.activeSelf;
                resultsShopButton.interactable = settled && !shopOpen;
            }
        }

        private void SetFeedbackVisible(bool visible)
        {
            if (transactionFeedback == null) return;
            transactionFeedback.alpha = visible ? 1f : 0f;
            transactionFeedback.interactable = false;
            transactionFeedback.blocksRaycasts = false;
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingWeaponHud : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private FishingAirborneShootoutController shootoutController;
        [SerializeField] private FishingEconomyController economyController;
        [SerializeField] private CanvasGroup selectionPanel;
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private Button pistolButton;
        [SerializeField] private Button shotgunButton;
        [SerializeField] private Button laserButton;

        private void Awake()
        {
            pistolButton?.onClick.AddListener(EquipPistol);
            shotgunButton?.onClick.AddListener(EquipShotgun);
            laserButton?.onClick.AddListener(EquipLaser);
        }

        private void OnDestroy()
        {
            pistolButton?.onClick.RemoveListener(EquipPistol);
            shotgunButton?.onClick.RemoveListener(EquipShotgun);
            laserButton?.onClick.RemoveListener(EquipLaser);
        }

        private void Update()
        {
            bool visible = runController != null && runController.Phase == FishingPhase.PreDive &&
                (shopPanel == null || !shopPanel.activeInHierarchy);
            if (selectionPanel != null)
            {
                selectionPanel.alpha = visible ? 1f : 0f;
                selectionPanel.interactable = visible;
                selectionPanel.blocksRaycasts = visible;
            }
            RefreshButton(pistolButton, "pistol", "PISTOL");
            RefreshButton(shotgunButton, "shotgun", "SHOTGUN");
            RefreshButton(laserButton, "laser", "LASER");
        }

        private void RefreshButton(Button button, string id, string title)
        {
            if (button == null) return;
            bool unlocked = economyController == null ? id == "pistol" : economyController.IsWeaponUnlocked(id);
            bool equipped = shootoutController != null && shootoutController.EquippedWeaponId == id;
            button.interactable = unlocked && !equipped;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.text = title + (equipped ? "  EQUIPPED" : unlocked ? "" : "  LOCKED");
        }

        private void EquipPistol() => shootoutController?.TryEquipWeapon("pistol");
        private void EquipShotgun() => shootoutController?.TryEquipWeapon("shotgun");
        private void EquipLaser() => shootoutController?.TryEquipWeapon("laser");
    }
}

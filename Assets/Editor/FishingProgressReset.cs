using Fishapocalypse.Fishing;
using UnityEditor;
using UnityEngine;

namespace Fishapocalypse.Fishing.Editor
{
    public static class FishingProgressReset
    {
        private const string MenuPath = "Fishapocalypse/Reset Player Progress";
        private const string EconomyKeyPrefix = "Fishapocalypse.Fishing.Economy";
        private const string TutorialKeyPrefix = "Fishapocalypse.Tutorial.v3";

        [MenuItem(MenuPath)]
        public static void ResetPlayerProgress()
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Reset Player Progress?",
                "This will permanently reset Fish Bucks, upgrades, weapon unlocks, map progress, and all tutorial completion. Tutorials will appear again the next time you play.",
                "Reset Everything",
                "Cancel");
            if (!confirmed) return;

            PlayerPrefs.DeleteKey(EconomyKeyPrefix + ".Primary");
            PlayerPrefs.DeleteKey(EconomyKeyPrefix + ".Backup");

            foreach (FishingTutorialStep step in System.Enum.GetValues(typeof(FishingTutorialStep)))
            {
                if (step != FishingTutorialStep.None)
                    PlayerPrefs.DeleteKey(TutorialKeyPrefix + "." + step);
            }

            PlayerPrefs.Save();
            Debug.Log("Player progress reset. Fish Bucks, upgrades, unlocks, map progress, and tutorial completion were cleared.");
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateResetPlayerProgress()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}

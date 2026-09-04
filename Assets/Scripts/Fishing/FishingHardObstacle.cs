using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [DisallowMultipleComponent]
    public sealed class FishingHardObstacle : MonoBehaviour
    {
        [SerializeField] private string displayName = "Rock";

        public string DisplayName => displayName;

        public void Configure(string obstacleName)
        {
            displayName = obstacleName;
        }
    }
}

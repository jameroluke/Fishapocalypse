using UnityEngine;

namespace Fishapocalypse.Fishing
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class FishingHookCollector : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;

        public void Configure(FishingRunController controller)
        {
            runController = controller;
        }

        public bool ResolveContact(Collider2D other)
        {
            if (runController == null || other == null)
            {
                return false;
            }

            FishingHardObstacle obstacle = other.GetComponentInParent<FishingHardObstacle>();
            if (obstacle != null)
            {
                return runController.HitHardObstacle(obstacle);
            }

            FishingCollectible collectible = other.GetComponentInParent<FishingCollectible>();
            return collectible != null && runController.TryCollect(collectible);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            ResolveContact(other);
        }
    }
}

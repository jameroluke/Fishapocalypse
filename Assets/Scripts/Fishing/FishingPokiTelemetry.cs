using UnityEngine;
using UnityEngine.UI;

namespace Fishapocalypse.Fishing
{
    // Keep event values bounded: never send save IDs, run IDs, or raw currency totals.
    internal static class FishingPokiTelemetry
    {
        public static string CountBucket(int count)
        {
            return count <= 0 ? "0" : count <= 5 ? "1-5" : count <= 15 ? "6-15" : "16-plus";
        }

        public static string CurrencyBucket(int amount)
        {
            return amount <= 0 ? "0" : amount < 100 ? "1-99"
                : amount < 500 ? "100-499" : amount < 2000 ? "500-1999" : "2000-plus";
        }

        public static bool IsVisible(Behaviour element)
        {
            if (element == null || !element.isActiveAndEnabled) return false;
            Canvas canvas = element.GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.isActiveAndEnabled) return false;
            foreach (CanvasGroup group in element.GetComponentsInParent<CanvasGroup>())
            {
                if (group.alpha <= 0f) return false;
                if (group.ignoreParentGroups) break;
            }

            // Product cards in a scroll view are exposed only once they enter its viewport.
            ScrollRect scroll = element.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.viewport == null) return true;
            RectTransform rect = element.transform as RectTransform;
            if (rect == null) return true;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, rect);
            Rect viewport = scroll.viewport.rect;
            return bounds.max.x > viewport.xMin && bounds.min.x < viewport.xMax &&
                bounds.max.y > viewport.yMin && bounds.min.y < viewport.yMax;
        }
    }
}

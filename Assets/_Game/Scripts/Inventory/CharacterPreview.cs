using UnityEngine;
using UnityEngine.EventSystems;
using Survival2D.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Handles interactive mouse-drag rotation and scroll-wheel zoom on the 3D character preview RawImage.
    /// </summary>
    public class CharacterPreview : MonoBehaviour, IDragHandler, IScrollHandler
    {
        private HeroPreviewStudio studio;

        public void Bind(HeroPreviewStudio targetStudio)
        {
            studio = targetStudio;
        }

        public void RotateBy(float degrees)
        {
            studio?.RotatePreview(degrees);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (studio == null) return;
            studio.RotatePreview(-eventData.delta.x * 0.65f);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (studio == null) return;
            float scroll = Mathf.Sign(eventData.scrollDelta.y);
            if (Mathf.Abs(eventData.scrollDelta.y) > 0.01f)
            {
                studio.AdjustZoom(scroll);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectEcho
{
    /// <summary>Giữ dòng đang focus (điều hướng bằng phím) luôn nằm trong vùng nhìn thấy của danh sách dropdown.</summary>
    internal sealed class DropdownFollow : MonoBehaviour
    {
        private ScrollRect scroll;
        private RectTransform content;
        private EventSystem events;
        private GameObject last;

        public void Setup(ScrollRect scrollRect, RectTransform contentRect, EventSystem eventSystem)
        {
            scroll = scrollRect;
            content = contentRect;
            events = eventSystem;
        }

        private void LateUpdate()
        {
            if (events == null || events.currentSelectedGameObject == last) return;
            last = events.currentSelectedGameObject;
            if (last != null && last.transform.parent == content) Reveal(scroll, content, (RectTransform)last.transform);
        }

        public static void Reveal(ScrollRect scroll, RectTransform content, RectTransform item)
        {
            if (!scroll.vertical) return;
            float view = scroll.viewport.rect.height;
            float top = -item.anchoredPosition.y - item.rect.height * 0.5f - 6;
            float bottom = -item.anchoredPosition.y + item.rect.height * 0.5f + 6;
            float y = content.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + view) y = bottom - view;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0, Mathf.Max(0, content.rect.height - view)));
        }
    }
}

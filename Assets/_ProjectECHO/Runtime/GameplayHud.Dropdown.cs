using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectEcho
{
    /// <summary>
    /// Dropdown thật cho Cài đặt (UI Design Full tr. 31–33, 38): ô hiện giá trị đang chọn và mũi tên; bấm (chuột, Enter) mở danh
    /// sách các dòng có viền, dòng đang chọn viền cam kèm dấu ✓, hover/focus sáng lên. Mũi tên lên/xuống đi trong danh sách
    /// (không thoát ra control phía sau), danh sách dài thì cuộn được và tự cuộn theo dòng đang focus. Esc hoặc bấm ra ngoài
    /// đóng danh sách mà không đổi giá trị; lớp chắn trong suốt phủ cả màn hình nên không bấm xuyên xuống control khác.
    /// </summary>
    public sealed partial class GameplayHud
    {
        private const int DropdownVisibleRows = 6;
        private RectTransform dropdownLayer;
        private Selectable dropdownOwner;

        /// <summary>Dropdown đang mở (cho kiểm thử và để Esc đóng nó trước khi đóng màn).</summary>
        internal bool DropdownOpen => dropdownLayer != null;

        private Button AddDropdown(RectTransform parent, Vector2 position, string name, string[] options, System.Func<int> current, System.Action<int> pick)
        {
            var size = new Vector2(503, 52);
            var rect = Rect(name, parent, TopLeft, position, size);
            var fill = Image(rect, Color.white);
            fill.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            Skin(button, fill, UiKit.Style.Field, size);
            var text = Mono(Label(rect, new Vector2(0, 0.5f), new Vector2(222, 0), new Vector2(400, 46), OptionText(options, current()), 22, ink, TextAnchor.MiddleLeft, true));
            Sprite(Rect("Chevron", rect, new Vector2(1, 0.5f), new Vector2(-30, 0), Vector2.one * 28), UiArt.Icon("chevron-down"), cyan);
            button.onClick.AddListener(() => OpenDropdown(rect, button, options, current(), index =>
            {
                pick(index);
                text.text = OptionText(options, current());
            }));
            return button;
        }

        private static string OptionText(string[] options, int index) => index >= 0 && index < options.Length ? options[index] : "—";

        private void OpenDropdown(RectTransform field, Selectable owner, string[] options, int selected, System.Action<int> pick)
        {
            CloseDropdown();
            dropdownOwner = owner;
            // Lớp chắn: phủ rộng hơn cả màn hình, bấm vào đó là đóng danh sách và không chạm control nào phía sau.
            var layer = Stretched("Dropdown", menu);
            layer.offsetMin = new Vector2(-4000, -4000);
            layer.offsetMax = new Vector2(4000, 4000);
            Image(layer, Color.clear).raycastTarget = true;
            var shield = layer.gameObject.AddComponent<Button>();
            shield.transition = Selectable.Transition.None;
            shield.navigation = new Navigation { mode = Navigation.Mode.None };
            shield.onClick.AddListener(() => CloseDropdown());
            dropdownLayer = layer;

            const float row = 48, gap = 6;
            int visible = Mathf.Min(options.Length, DropdownVisibleRows);
            float height = visible * (row + gap) + gap;
            float width = field.rect.width;
            // Mở xuống dưới ô; sát đáy khung thì mở lên trên.
            Vector3 below = field.TransformPoint(new Vector3(0, -field.rect.height * 0.5f - 6, 0));
            Vector3 above = field.TransformPoint(new Vector3(0, field.rect.height * 0.5f + 6, 0));
            bool up = menu.InverseTransformPoint(below).y - height < -DesignSize.y * 0.5f + 20;
            var list = Rect("List", layer, Center, Vector2.zero, new Vector2(width, height));
            list.pivot = new Vector2(0.5f, up ? 0 : 1);
            list.position = up ? above : below;
            // Nền đặc (Full tr. 33, 38): không để thanh trượt/chữ phía sau hiện xuyên qua các dòng lựa chọn.
            Plate(list, UiKit.InsetSolid).raycastTarget = true;

            var viewport = Stretched("Viewport", list);
            viewport.offsetMax = new Vector2(options.Length > visible ? -14 : 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport, Top, Vector2.zero, new Vector2(0, options.Length * (row + gap) + gap));
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, options.Length * (row + gap) + gap);
            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = options.Length > visible;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = row;
            if (options.Length > visible)
            {
                var bar = Rect("Scrollbar", list, new Vector2(1, 0.5f), new Vector2(-7, 0), new Vector2(6, height - 12));
                Image(bar, new Color(cyan.r, cyan.g, cyan.b, 0.15f)).raycastTarget = true;
                var handle = Stretched("Handle", bar);
                var handleImage = Image(handle, new Color(cyan.r, cyan.g, cyan.b, 0.8f));
                var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
                scrollbar.handleRect = handle;
                scrollbar.targetGraphic = handleImage;
                scrollbar.direction = Scrollbar.Direction.BottomToTop;
                scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
                scroll.verticalScrollbar = scrollbar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            }

            var buttons = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                bool chosen = i == selected;
                var size = new Vector2(width - (options.Length > visible ? 30 : 16), row);
                var item = Rect(options[i], content, Top, new Vector2(options.Length > visible ? -1 : 0, -(gap + i * (row + gap) + row * 0.5f)), size);
                var fill = Image(item, Color.white);
                fill.raycastTarget = true;
                var button = item.gameObject.AddComponent<Button>();
                Skin(button, fill, chosen ? UiKit.Style.OptionActive : UiKit.Style.Option, size);
                Mono(Label(item, new Vector2(0, 0.5f), new Vector2(20 + (size.x - 80) * 0.5f, 0), new Vector2(size.x - 80, 44), options[i], 21, chosen ? gold : ink, TextAnchor.MiddleLeft, true));
                if (chosen) Sprite(Rect("Check", item, new Vector2(1, 0.5f), new Vector2(-28, 0), Vector2.one * 22), UiArt.Icon("check"), gold);
                button.onClick.AddListener(() =>
                {
                    pick(index);
                    CloseDropdown();
                });
                buttons[i] = button;
            }
            // Điều hướng bàn phím chỉ trong danh sách.
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? buttons[i - 1] : null,
                    selectOnDown = i < buttons.Length - 1 ? buttons[i + 1] : null
                };
            list.gameObject.AddComponent<DropdownFollow>().Setup(scroll, content, eventSystem);
            var focus = buttons[Mathf.Clamp(selected, 0, buttons.Length - 1)];
            eventSystem.SetSelectedGameObject(focus.gameObject);
            DropdownFollow.Reveal(scroll, content, (RectTransform)focus.transform);
        }

        /// <summary>Đóng danh sách đang mở (không đổi giá trị), trả focus về ô dropdown. Trả về false nếu không có danh sách nào mở.</summary>
        private bool CloseDropdown()
        {
            if (dropdownLayer == null) return false;
            Destroy(dropdownLayer.gameObject);
            dropdownLayer = null;
            if (dropdownOwner != null && eventSystem != null) eventSystem.SetSelectedGameObject(dropdownOwner.gameObject);
            dropdownOwner = null;
            return true;
        }
    }
}

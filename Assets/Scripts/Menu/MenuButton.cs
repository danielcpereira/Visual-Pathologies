using System;
using UnityEngine;
using UnityEngine.UI;

namespace VisualPathologies.Menu
{
    // Clickable menu element. A BoxCollider covers its rect so the controller ray
    // (or the mouse in the editor) can hit it. See XRPointers.
    public class MenuButton : MonoBehaviour
    {
        public Image background;
        public Image selectionOutline;  // optional
        public Text label;              // optional

        public Color normalColor = new Color(1f, 1f, 1f, 0.07f);
        public Color hoverColor = new Color(1f, 1f, 1f, 0.14f);
        public Color selectedColor = new Color(0.37f, 0.93f, 0.84f, 0.18f);
        public Color labelColor = Color.white;
        public Color labelSelectedColor = Color.white;

        public bool Selected { get; set; }
        public bool Interactable { get; set; } = true;

        public event Action Clicked;

        private bool hovered;

        public void AddCollider()
        {
            RectTransform rt = (RectTransform)transform;
            BoxCollider col = gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(rt.rect.width, rt.rect.height, 10f);
            col.center = rt.rect.center;
        }

        public void SetHovered() => hovered = true;

        public void Click()
        {
            if (Interactable)
                Clicked?.Invoke();
        }

        private void LateUpdate()
        {
            Color bg = Selected ? selectedColor : (hovered && Interactable ? hoverColor : normalColor);
            if (!Interactable) bg.a *= 0.4f;
            if (background != null) background.color = bg;

            if (selectionOutline != null) selectionOutline.enabled = Selected;

            if (label != null)
            {
                Color c = Selected ? labelSelectedColor : labelColor;
                if (!Interactable) c.a *= 0.4f;
                label.color = c;
            }

            hovered = false; // set again every frame by the pointer
        }
    }
}

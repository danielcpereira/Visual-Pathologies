using UnityEngine;
using UnityEngine.UI;

namespace VisualPathologies.Menu
{
    // Shows an image only while its MenuButton is selected.
    public class SelectionIndicator : MonoBehaviour
    {
        private MenuButton button;
        private Image image;

        public void Init(MenuButton b, Image img)
        {
            button = b;
            image = img;
        }

        private void LateUpdate()
        {
            if (image != null && button != null)
                image.enabled = button.Selected;
        }
    }
}

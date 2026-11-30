using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>Sprite pair for a title row. The Button retains its normal input and callbacks.</summary>
    public sealed class TitleButtonArtwork : MonoBehaviour
    {
        public MainMenuSelectionController controller;
        public Image image, hitArea;
        public Sprite selected, unselected;

        public void Show(bool available, bool highlighted, bool pressed)
        {
            if (image == null) return;
            image.sprite = available && highlighted ? selected : unselected;
            image.color = !available ? new Color(1f, 1f, 1f, 0.46f) :
                pressed ? new Color(0.82f, 0.73f, 0.68f) : Color.white;
            if (hitArea != null) hitArea.raycastTarget = available;
        }
    }
}

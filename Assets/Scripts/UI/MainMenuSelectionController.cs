using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skp.UI
{
    [DisallowMultipleComponent]
    public sealed class MainMenuSelectionController : MonoBehaviour
    {
        PixelButton _selected;

        public void Configure(PixelButton[] rows, bool canContinue)
        {
            var continueRow = rows[1];
            var events = Application.isPlaying ? EventSystem.current : null;
            bool restoreFocus = !canContinue && events != null &&
                events.currentSelectedGameObject == continueRow.gameObject;
            continueRow.Interactable = canContinue;

            PixelButton previous = null;
            foreach (var row in rows)
            {
                var navigation = new Navigation { mode = Navigation.Mode.Explicit };
                if (row.Interactable)
                {
                    navigation.selectOnUp = previous != null ? previous.button : null;
                    if (previous != null)
                    {
                        var previousNavigation = previous.button.navigation;
                        previousNavigation.selectOnDown = row.button;
                        previous.button.navigation = previousNavigation;
                    }
                    previous = row;
                }
                row.button.navigation = navigation;
                row.SetHighlighted(false);
            }

            Select(rows[0]);
            if (restoreFocus) events.SetSelectedGameObject(rows[0].gameObject);
        }

        // Unity's existing input module raises OnSelect for both hover focus and navigation.
        public void Select(PixelButton row)
        {
            if (!row.Interactable) return;
            if (_selected != null && _selected != row) _selected.SetHighlighted(false);
            _selected = row;
            _selected.SetHighlighted(true);
        }
    }
}

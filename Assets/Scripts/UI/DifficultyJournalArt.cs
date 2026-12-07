using Skp.Core;
using TMPro;
using UnityEngine;

namespace Skp.UI
{
    internal sealed class DifficultyJournalArt : ScriptableObject
    {
        internal const string ResourcePath = "UI/DifficultyJournal";

        public TMP_FontAsset font;
        public DifficultyTable difficulties;
        public Sprite parchment, doorway, gutter, diamond;
        public Sprite selected, pressed;
        public Sprite story, standard, nightmare, endless, locked;
    }
}

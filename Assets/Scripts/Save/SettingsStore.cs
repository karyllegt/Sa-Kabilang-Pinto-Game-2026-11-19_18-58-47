using System;
using System.IO;
using UnityEngine;

namespace Skp.Save
{
    public enum TouchMode { Auto, On, Off }
    public enum TouchHudButton { Jump, Ward, Veil, Bolt, Door, Dash, Left, Right, Down }

    [Serializable]
    public struct TouchHudPosition
    {
        public bool customized;
        public Vector2 position;
        public int sizePercent, opacityPercent;

        public int SizePercent => sizePercent == 0 ? 100 : Mathf.Clamp(sizePercent, 75, 140);
        public int OpacityPercent => opacityPercent == 0 ? 100 : Mathf.Clamp(opacityPercent, 25, 100);
    }

    /// <summary>Saved positions as fractions of each button's available travel inside the safe area.</summary>
    [Serializable]
    public struct TouchHudLayout
    {
        public TouchHudPosition jump, ward, veil, bolt, door, dash, left, right, down;

        // Keep the responsive corner anchors until the player actually moves a button.
        public static TouchHudLayout Default
        {
            get
            {
                var light = new TouchHudPosition { sizePercent = 75, opacityPercent = 80 };
                var solid = new TouchHudPosition { sizePercent = 75, opacityPercent = 100 };
                return new TouchHudLayout
                {
                    jump = light, left = light, right = light, door = light, down = light,
                    ward = solid, veil = solid, bolt = solid, dash = solid
                };
            }
        }

        public TouchHudPosition Get(TouchHudButton button) => button switch
        {
            TouchHudButton.Jump => jump,
            TouchHudButton.Ward => ward,
            TouchHudButton.Veil => veil,
            TouchHudButton.Bolt => bolt,
            TouchHudButton.Door => door,
            TouchHudButton.Dash => dash,
            TouchHudButton.Left => left,
            TouchHudButton.Right => right,
            TouchHudButton.Down => down,
            _ => default,
        };

        public void Set(TouchHudButton button, Vector2 position)
        {
            var placement = Get(button);
            placement.customized = true;
            placement.position = position;
            Set(button, placement);
        }

        public void Set(TouchHudButton button, TouchHudPosition placement)
        {
            switch (button)
            {
                case TouchHudButton.Jump: jump = placement; break;
                case TouchHudButton.Ward: ward = placement; break;
                case TouchHudButton.Veil: veil = placement; break;
                case TouchHudButton.Bolt: bolt = placement; break;
                case TouchHudButton.Door: door = placement; break;
                case TouchHudButton.Dash: dash = placement; break;
                case TouchHudButton.Left: left = placement; break;
                case TouchHudButton.Right: right = placement; break;
                case TouchHudButton.Down: down = placement; break;
            }
        }
    }

    /// <summary>Player options (the prototype's settings object plus high contrast). Kept apart from progress:
    /// deleting the save resets the journey, not the options.</summary>
    [Serializable]
    public class GameSettings
    {
        public bool music = true;
        public bool sfx = true;
        public bool vibration = true;
        public bool shake = true;
        public bool reducedFlash;
        public bool highContrast;
        public bool leftHanded; // Preserve the layout of players who enabled mirroring before Edit HUD.
        // Old saves had dashButton=false for the Swift-only control. Start with basic Dash visible too.
        [SerializeField] bool hideDashButton;
        public bool dashButton { get => !hideDashButton; set => hideDashButton = !value; }
        public TouchMode touch = TouchMode.Auto;
        // Retain the legacy layout in existing saves. The new controls have different sizes and spacing.
        [SerializeField] TouchHudLayout touchHud;
        public TouchHudLayout obsidianHud = TouchHudLayout.Default;

        public GameSettings Clone() => (GameSettings)MemberwiseClone();
    }

    /// <summary>settings.json next to the save, written atomically; unreadable files fall back to defaults.</summary>
    public class SettingsStore
    {
        public const string FileName = "skp_settings.json";
        public string Directory { get; }
        public string PathOnDisk => Path.Combine(Directory, FileName);
        public GameSettings Data { get; private set; } = new GameSettings();

        /// <summary>Raised after any change is applied (touch layout, high contrast and audio listen to it).</summary>
        public event Action<GameSettings> Changed;

        public SettingsStore(string directory) { Directory = directory; }

        public GameSettings Load()
        {
            try
            {
                Data = File.Exists(PathOnDisk) ? JsonUtility.FromJson<GameSettings>(File.ReadAllText(PathOnDisk)) ?? new GameSettings() : new GameSettings();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Settings] unreadable settings file, using defaults: " + e.Message);
                Data = new GameSettings();
            }
            // Earlier versions serialized an untouched HUD as an all-zero struct.
            if (Data.obsidianHud.Equals(default(TouchHudLayout))) Data.obsidianHud = TouchHudLayout.Default;
            return Data;
        }

        public void Save()
        {
            System.IO.Directory.CreateDirectory(Directory);
            var tmp = PathOnDisk + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
            if (File.Exists(PathOnDisk)) File.Delete(PathOnDisk);
            File.Move(tmp, PathOnDisk);
            Changed?.Invoke(Data);
        }
    }
}

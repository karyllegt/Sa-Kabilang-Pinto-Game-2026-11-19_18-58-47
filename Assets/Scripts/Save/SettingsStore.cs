using System;
using System.IO;
using UnityEngine;

namespace Skp.Save
{
    public enum TouchMode { Auto, On, Off }
    public enum TouchHudButton { Jump, Ward, Veil, Bolt, Door, Dash }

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
        public TouchHudPosition jump, ward, veil, bolt, door, dash;

        public TouchHudPosition Get(TouchHudButton button) => button switch
        {
            TouchHudButton.Jump => jump,
            TouchHudButton.Ward => ward,
            TouchHudButton.Veil => veil,
            TouchHudButton.Bolt => bolt,
            TouchHudButton.Door => door,
            TouchHudButton.Dash => dash,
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
        public bool dashButton;
        public TouchMode touch = TouchMode.Auto;
        public TouchHudLayout touchHud;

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

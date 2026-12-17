using UnityEngine;

namespace Skp.Skills
{
    /// <summary>Defaults used to create the SkillDefinition assets.</summary>
    public static class SkillCatalog
    {
        public struct Entry
        {
            public string id, name, filipino, description, tag, shortLabel, keyHint, cue;
            public Color32 color;
            public SkillType type;
        }

        public static readonly Entry[] Defaults =
        {
            new Entry { id = "dj", name = "DOUBLE JUMP", filipino = "Hakbang ng Hangin", description = "Tap the JUMP button again in mid-air to jump a second time.", tag = "PASSIVE", color = new Color32(0x8f, 0xd3, 0xff, 0xff), type = SkillType.Passive , shortLabel = "2J", keyHint = "", cue = "skill_dj" },
            new Entry { id = "veil", name = "LAMBONG VEIL", filipino = "Lambong", description = "Tap the purple VEIL button to block damage for 3 seconds.", tag = "VEIL", color = new Color32(0xc0, 0x7d, 0xff, 0xff), type = SkillType.Active , shortLabel = "VEIL", keyHint = "VEIL", cue = "skill_veil" },
            new Entry { id = "bolt", name = "LIWANAG BOLT", filipino = "Sinag", description = "Tap the fiery BOLT button to fire straight ahead. Spend flame to stun creatures and burn roots.", tag = "BOLT", color = new Color32(0xff, 0xd3, 0x6a, 0xff), type = SkillType.Active , shortLabel = "BOLT", keyHint = "BOLT", cue = "skill_bolt" },
            new Entry { id = "swift", name = "SWIFT DASH", filipino = "Dali", description = "Tap the DASH button with the running figure to rush forward. It now costs less flame and recharges faster.", tag = "PASSIVE UPGRADE", color = new Color32(0xff, 0x9a, 0x5a, 0xff), type = SkillType.Upgrade , shortLabel = "DSH", keyHint = "", cue = "" },
            new Entry { id = "heart", name = "HEART CHARM", filipino = "Puso", description = "Gain one extra heart automatically. It absorbs damage without changing your retries.", tag = "PASSIVE UPGRADE", color = new Color32(0xff, 0x6b, 0x7d, 0xff), type = SkillType.Upgrade , shortLabel = "+1", keyHint = "", cue = "" },
            new Entry { id = "spread", name = "TRIPLE BOLT", filipino = "Tatlong Sinag", description = "Tap the BOLT button to fire three rays in a fan.", tag = "UPGRADE", color = new Color32(0xff, 0xd3, 0x6a, 0xff), type = SkillType.Upgrade , shortLabel = "3X", keyHint = "", cue = "skill_bolt3" },
            new Entry { id = "veil2", name = "GREATER VEIL", filipino = "Malaking Lambong", description = "Tap the VEIL button for 5 seconds of protection. It now recharges faster.", tag = "UPGRADE", color = new Color32(0xc0, 0x7d, 0xff, 0xff), type = SkillType.Upgrade , shortLabel = "V+", keyHint = "", cue = "" },
            new Entry { id = "glide", name = "PAKPAK GLIDE", filipino = "Pakpak", description = "Hold the JUMP button while falling to glide slowly down.", tag = "PASSIVE", color = new Color32(0x8f, 0xd3, 0xff, 0xff), type = SkillType.Passive , shortLabel = "GL", keyHint = "", cue = "skill_glide" },
        };
    }
}

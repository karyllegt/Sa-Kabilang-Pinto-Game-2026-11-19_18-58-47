using Skp.Core;
using Skp.Save;
using UnityEngine;

namespace Skp.UI
{
    public static class RealmTutorial
    {
        public static bool ShouldShow(SaveData save, int level, int checkpoint) =>
            checkpoint == 0 && ((level == 0 && !save.seenSpiritGuide) ||
                                 (level == 2 && !save.seenInvertedGuide));

        public static DialogLine[] Pages(int level)
        {
            bool inverted = level == 2;
            string realm = inverted ? "inverted" : "spirit";
            string key = "realm." + realm;
            var pieces = Resources.Load<CampaignArt>(CampaignArt.ResourcePath).ui.GuidePieces;
            DialogLine Page(int step, string section) => new DialogLine
            {
                Who = Speaker.RealmGuide,
                Illustration = realm,
                StepNumber = step,
                Sub = Loc.Format("guide.progress", step, 2, Loc.Get(key)),
                Name = Loc.Get(key + section),
                Text = Loc.Get(key + section + ".text"),
                Portrait = (inverted ? pieces.doorInverted : pieces.doorSpirit).main.sprite,
                Button = Loc.Get("skill.banner.continue")
            };
            return new[] { Page(1, ".enter"), Page(2, ".cross") };
        }
    }
}

using System.Collections.Generic;
using Skp.Skills;

namespace Skp.UI
{
    /// <summary>Shared by the first pickup and the map's learned skill tiles.</summary>
    public static class SkillTutorial
    {
        public static List<DialogLine> Pages(SkillDefinition skill)
        {
            var tuning = SkillLibrary.Tuning;
            var pages = new List<DialogLine>(3);
            string key = "guide." + skill.id;
            void Step(params object[] args)
            {
                int number = pages.Count + 1;
                string page = $"{key}.{number}";
                pages.Add(new DialogLine
                {
                    Who = Speaker.SkillGuide,
                    Illustration = skill.id,
                    StepNumber = number,
                    Sub = Loc.Format("guide.progress", number, 3, skill.displayName),
                    Name = Loc.Get(page + ".title"),
                    Text = Loc.Format(page, args),
                    Portrait = skill.icon,
                    Button = Loc.Get("skill.banner.continue")
                });
            }

            switch (skill.id)
            {
                case SkillIds.Veil:
                    Step();
                    Step(tuning.veilDuration);
                    Step(tuning.veilCooldown);
                    break;
                case SkillIds.Bolt:
                    Step();
                    Step(tuning.boltFlameCost);
                    Step(tuning.thornBurnTime);
                    break;
                case SkillIds.Swift:
                    Step();
                    Step(tuning.swiftDashFlameCost);
                    Step(tuning.swiftDashCooldown);
                    break;
                case SkillIds.DoubleJump:
                case SkillIds.Glide:
                case SkillIds.Heart:
                    Step();
                    Step();
                    Step();
                    break;
                case SkillIds.TripleBolt:
                    Step();
                    Step(tuning.tripleBoltFlameCost);
                    Step();
                    break;
                case SkillIds.GreaterVeil:
                    Step();
                    Step(tuning.greaterVeilDuration);
                    Step(tuning.greaterVeilCooldown);
                    break;
            }
            return pages;
        }
    }
}

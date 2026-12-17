using UnityEngine;

namespace Skp.Core
{
    /// <summary>Lives in the Boot scene: once GameRoot is up, go to the Title screen.</summary>
    public class BootLoader : MonoBehaviour
    {
        void Start()
        {
            Application.targetFrameRate = 60;
#if UNITY_EDITOR
            int stage = UnityEditor.SessionState.GetInt("Skp.DesignStage", -1);
            if (stage >= 0)
            {
                int checkpoint = UnityEditor.SessionState.GetInt("Skp.DesignRoom", 0);
                bool hasClue = UnityEditor.SessionState.GetBool("Skp.DesignClue", false);
                UnityEditor.SessionState.EraseInt("Skp.DesignStage");
                UnityEditor.SessionState.EraseInt("Skp.DesignRoom");
                UnityEditor.SessionState.EraseBool("Skp.DesignClue");
                var save = new Save.SaveService(ActIReview.NewSaveDirectory());
                save.Load();
                GameRoot.Instance.UseSave(save);
                save.Data.unlocked = stage + 1;
                save.Data.skills = Skills.SkillIds.All[..stage];
                GameSession.Pending = new LevelRequest
                {
                    Level = stage,
                    Resume = new Save.ResumeState { active = true, cp = checkpoint, vit = 8, flame = 100,
                        clue = hasClue }
                };
                GameRoot.Instance.Loader.Load(SceneNames.Level);
                return;
            }
#endif
            GameRoot.Instance.Loader.Load(SceneNames.Title);
        }
    }
}

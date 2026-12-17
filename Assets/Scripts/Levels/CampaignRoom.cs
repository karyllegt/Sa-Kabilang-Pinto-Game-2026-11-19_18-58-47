#if UNITY_EDITOR
using UnityEngine;

namespace Skp.Levels
{
    public sealed class CampaignRoom : MonoBehaviour
    {
        [HideInInspector] public int index, initialCount;
        [HideInInspector] public LevelConfig config;
    }
}
#endif

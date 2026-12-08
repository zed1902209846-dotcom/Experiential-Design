using System;
using UnityEngine;

namespace SolarSystemAR
{
    /// 剖开模型的登记表，放在 Resources/Cutaway 下，运行时按行星 id 取用素材包里的 *Nucleus 预制体。
    [CreateAssetMenu(menuName = "Solar System/Planet Cutaway Library")]
    public class PlanetCutawayLibrary : ScriptableObject
    {
        public const string ResourcePath = "Cutaway/PlanetCutaways";

        [Serializable]
        public class Entry
        {
            public string id;
            public GameObject prefab;
        }

        public Entry[] entries = new Entry[0];
        [Tooltip("URP Unlit、双面渲染的材质；切面贴图在运行时生成后替换进去。")]
        public Material faceMaterial;

        public GameObject Find(string id)
        {
            foreach (var entry in entries)
                if (entry != null && entry.id == id) return entry.prefab;
            return null;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown.UI
{
    [Serializable]
    public class NamedSprite
    {
        public string key;
        public Sprite sprite;
    }

    /// <summary>
    /// Реестр спрайтов для боя, портретов и фонов (гарантирует включение всех ассетов в финальную сборку).
    /// </summary>
    public class SpriteLibrary : MonoBehaviour
    {
        public static SpriteLibrary Instance { get; private set; }

        public Sprite heroPortraitNormal;
        public Sprite heroPortraitHurt;
        public Sprite[] battleBackgrounds; // index 0..3 -> Loc 1..4
        public Sprite[] vfxSlash;
        public Sprite[] vfxImpact;
        public Sprite[] vfxFire;
        public Sprite[] vfxDark;
        public Sprite[] vfxGun;
        public Sprite[] vfxHeal;
        public List<NamedSprite> sprites = new List<NamedSprite>();

        private Dictionary<string, Sprite> lookup;

        void Awake()
        {
            Instance = this;
            lookup = new Dictionary<string, Sprite>();
            foreach (var ns in sprites)
            {
                if (!string.IsNullOrEmpty(ns.key) && ns.sprite != null)
                {
                    lookup[ns.key] = ns.sprite;
                }
            }
        }

        public Sprite GetSprite(string key)
        {
            if (lookup != null && lookup.TryGetValue(key, out var sp)) return sp;
            return null;
        }

        public Sprite GetBattleBackground(int locIndex)
        {
            int idx = Mathf.Clamp(locIndex - 1, 0, battleBackgrounds != null ? battleBackgrounds.Length - 1 : 0);
            if (battleBackgrounds != null && idx < battleBackgrounds.Length) return battleBackgrounds[idx];
            return null;
        }

        public Sprite[] GetVfxFrames(string kind)
        {
            switch (kind)
            {
                case "Gun": return vfxGun;
                case "Fire": return vfxFire;
                case "Dark": return vfxDark;
                case "Heal": return vfxHeal;
                case "Impact": return vfxImpact;
                default: return vfxSlash;
            }
        }
    }
}

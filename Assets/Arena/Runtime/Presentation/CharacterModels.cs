using UnityEngine;

namespace RiftRail
{
    /// <summary>可选角色：三个不同模型，跑图和菜单共用同一套资源。没有等级，只有定位和数值。</summary>
    public static class CharacterModels
    {
        private const string PrefsKey = "RiftRail.Character";

        /// <summary>当前选中的角色，跟着 PlayerPrefs 走，跑图和菜单读同一个值。</summary>
        public static string ActiveId
        {
            get
            {
                string id = PlayerPrefs.GetString(PrefsKey, "lin");
                foreach (string known in Ids)
                    if (known == id)
                        return id;
                return "lin";
            }
        }

        public static void SetActive(string id)
        {
            foreach (string known in Ids)
            {
                if (known != id)
                    continue;
                PlayerPrefs.SetString(PrefsKey, id);
                PlayerPrefs.Save();
                return;
            }
        }

        public static readonly string[] Ids = { "lin", "ying", "lan" };

        public enum BurstKind { Pulse, ShadowStrike, WindGuard }

        public sealed class Profile
        {
            public string Id;
            public string Name;
            public string Tagline;
            public string ResourcePath;
            public Color Accent;
            public float Scale = 1f;
            public float Lift;
            public float PortraitHeight = 1.9f;
            public int Attack;
            public int Health;
            public int ScoreBonus;
            public BurstKind Burst;
            public string[] SkillNames;
            public string[] SkillKeys;
            public string[] SkillNotes;
        }

        public static Profile Get(string id)
        {
            switch (id)
            {
                case "ying":
                    return new Profile
                    {
                        Id = "ying", Name = "影", Tagline = "刺客 / 高攻低血", ResourcePath = "Characters/anim_hood",
                        Accent = new Color(0.69f, 0.55f, 0.89f), Scale = 0.931f, Lift = 0.029f, PortraitHeight = 1.95f,
                        Attack = 2410, Health = 330, ScoreBonus = 705,
                        Burst = BurstKind.ShadowStrike,
                        SkillNames = new[] { "回旋刃", "影袭" }, SkillKeys = new[] { "J", "K" },
                        SkillNotes = new[] { "掷刃打落飞镖或命中弱点", "短程斩击，刷新回旋刃冷却" }
                    };
                case "lan":
                    return new Profile
                    {
                        Id = "lan", Name = "岚", Tagline = "游侠 / 高血续航", ResourcePath = "Characters/anim_soldier",
                        Accent = new Color(0.47f, 0.78f, 0.85f), Scale = 0.937f, Lift = 0.065f, PortraitHeight = 1.95f,
                        Attack = 1860, Health = 590, ScoreBonus = 612,
                        Burst = BurstKind.WindGuard,
                        SkillNames = new[] { "回旋刃", "护风" }, SkillKeys = new[] { "J", "K" },
                        SkillNotes = new[] { "掷刃打落飞镖或命中弱点", "短程风刃，4 秒内抵挡一次伤害" }
                    };
                default:
                    return new Profile
                    {
                        Id = "lin", Name = "林", Tagline = "初始角色 / 均衡", ResourcePath = "Characters/anim_knight",
                        Accent = new Color(0.94f, 0.81f, 0.47f), Scale = 0.596f, Lift = 0.052f, PortraitHeight = 1.9f,
                        Attack = 2023, Health = 432, ScoreBonus = 641,
                        SkillNames = new[] { "回旋刃", "脉冲" }, SkillKeys = new[] { "J", "K" },
                        SkillNotes = new[] { "掷刃打落飞镖或命中弱点", "脉冲清除前方飞镖和小怪" }
                    };
            }
        }

        /// <summary>从模型的动画里挑一段：先找名字里带关键字的，再退回第一段。</summary>
        public static AnimationClip FindClip(string resourcePath, params string[] keywords)
        {
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>(resourcePath);
            if (clips == null || clips.Length == 0)
                return null;

            foreach (string keyword in keywords)
            {
                AnimationClip best = null;
                foreach (AnimationClip clip in clips)
                {
                    if (clip == null || clip.name.StartsWith("__preview"))
                        continue;
                    if (clip.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    if (best == null || clip.name.Length < best.name.Length)
                        best = clip;
                }

                if (best != null)
                    return best;
            }

            return null;
        }
    }
}

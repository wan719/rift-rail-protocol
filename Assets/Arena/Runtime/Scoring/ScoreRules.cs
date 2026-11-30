using System;
using UnityEngine;

namespace RiftRail.Scoring
{
    /// <summary>《忍者必须死3》竞技场里的忍币种类。</summary>
    public enum CoinKind
    {
        /// <summary>金忍币（散落金币）：2 × 40 × 得分加成。</summary>
        Gold,

        /// <summary>红忍币：2 × 50 × 得分加成。</summary>
        Red,

        /// <summary>大金币：得分加成 × 100 × 2。</summary>
        Big,

        /// <summary>整排金忍币：2 × 10 × 得分加成 × 枚数。</summary>
        GoldRow
    }

    /// <summary>小怪、弹幕和大怪的击杀分。</summary>
    public enum MobKind
    {
        /// <summary>小怪：得分加成 × 100 × 2。</summary>
        Small,

        /// <summary>弹幕：与得分加成 × 100 × 2 同口径。</summary>
        Barrage,

        /// <summary>大怪：得分加成 × 1000 × 2。</summary>
        Big
    }

    /// <summary>
    /// 单人竞技场的计分公式。系数照抄 README 第 2.2 节，不做解释；
    /// 计算全程用 decimal，保证同样的输入永远得到同一个整数。
    /// 得分加成是百分比：100 表示 1.0 倍，1295 表示 12.95 倍。
    /// </summary>
    [Serializable]
    public sealed class ScoreRules
    {
        [SerializeField, Min(0)] private int scoreBonusPercent = 100;

        public int ScoreBonusPercent
        {
            get => scoreBonusPercent;
            set => scoreBonusPercent = Mathf.Max(0, value);
        }

        /// <summary>攻击类公式用的倍率（1295% → 12.95）。</summary>
        public decimal Bonus => scoreBonusPercent / 100m;

        /// <summary>Boss 时间分用的整数倍率（1295% → 12，1300% → 13）。</summary>
        public int BonusSteps => scoreBonusPercent / 100;

        /// <summary>距离分 = 距离 × 得分加成 × 100。</summary>
        public long DistanceScore(float metres)
            => Floor((decimal)Mathf.Max(0f, metres) * scoreBonusPercent);

        /// <summary>忍币分；<paramref name="count"/> 是这一组吃到的枚数。</summary>
        public long CoinScore(CoinKind kind, int count = 1)
        {
            if (count <= 0)
                return 0;

            decimal unit = kind switch
            {
                CoinKind.Gold => 2m * 40m * Bonus,
                CoinKind.Red => 2m * 50m * Bonus,
                CoinKind.Big => Bonus * 100m * 2m,
                CoinKind.GoldRow => 2m * 10m * Bonus,
                _ => 0m
            };
            return Floor(unit * count);
        }

        /// <summary>Boss 时间分 = 剩余秒数（取整）× 得分加成（取整）× 500 × 2。</summary>
        public long BossTimeScore(float secondsLeft)
            => Mathf.Max(0, Mathf.FloorToInt(secondsLeft)) * (long)BonusSteps * 1000L;

        /// <summary>Boss 换血条分 = 0.2 × Boss 血量 × 得分加成。</summary>
        public long BossHealthBreakScore(int bossHealth)
            => Floor(Math.Max(0, bossHealth) * 0.2m * Bonus);

        /// <summary>Boss 全血击破分 = 0.4 × Boss 血量 × 得分加成。</summary>
        public long BossFullBreakScore(int bossHealth)
            => Floor(Math.Max(0, bossHealth) * 0.4m * Bonus);

        /// <summary>Boss 伤害分 = 伤害量 × 积分加成 × 2。</summary>
        public long BossDamageScore(long damage)
            => Floor(Math.Max(0L, damage) * Bonus * 2m);

        /// <summary>小怪 / 弹幕 / 大怪的击杀分。</summary>
        public long MobScore(MobKind kind, int count = 1)
        {
            if (count <= 0)
                return 0;

            decimal unit = kind switch
            {
                MobKind.Small => Bonus * 100m * 2m,
                MobKind.Barrage => Bonus * 100m * 2m,
                MobKind.Big => Bonus * 1000m * 2m,
                _ => 0m
            };
            return Floor(unit * count);
        }

        private static long Floor(decimal value) => (long)decimal.Floor(value);
    }
}

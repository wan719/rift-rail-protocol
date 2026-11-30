using System;

namespace RiftRail.Scoring
{
    /// <summary>
    /// 一局的分数账本。竞技场分只走原作四段（距离 / 忍币 / Boss / 杀怪），
    /// 课程自创段（守卫、飞行奖励）单独记在 <see cref="Course"/>，不混进竞技场分。
    /// </summary>
    [Serializable]
    public sealed class ScoreLedger
    {
        public long Distance { get; private set; }
        public long Coins { get; private set; }
        public long Boss { get; private set; }
        public long Mobs { get; private set; }
        public long Course { get; private set; }

        public long ArenaScore => Distance + Coins + Boss + Mobs;
        public long Total => ArenaScore + Course;
        public bool IsEmpty => Total == 0;

        public void Reset()
        {
            Distance = Coins = Boss = Mobs = Course = 0;
        }

        public void AddDistance(long value) => Distance += Math.Max(0L, value);
        public void AddCoins(long value) => Coins += Math.Max(0L, value);
        public void AddBoss(long value) => Boss += Math.Max(0L, value);
        public void AddMobs(long value) => Mobs += Math.Max(0L, value);
        public void AddCourse(long value) => Course += Math.Max(0L, value);
    }
}

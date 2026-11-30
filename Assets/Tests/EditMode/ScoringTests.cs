using NUnit.Framework;
using RiftRail.Scoring;

namespace RiftRail.Tests
{
    /// <summary>
    /// 计分公式的纯计算测试：不加载场景，几毫秒跑完。
    /// 期望值全部来自 README 第 2.2 节那张表，手算见每个断言后面的注释。
    /// </summary>
    public sealed class ScoringTests
    {
        private static ScoreRules At(int percent) => new ScoreRules { ScoreBonusPercent = percent };

        private static readonly ScoreRules Plain = At(100);
        private static readonly ScoreRules Farmed = At(1295);

        [Test]
        public void DistanceScoreIsDistanceTimesBonusTimesHundred()
        {
            Assert.That(Plain.DistanceScore(1000f), Is.EqualTo(100_000L));
            Assert.That(Farmed.DistanceScore(1000f), Is.EqualTo(1_295_000L));
            Assert.That(Plain.DistanceScore(0f), Is.Zero);
            Assert.That(Plain.DistanceScore(-5f), Is.Zero);
        }

        [Test]
        public void CoinsFollowTheFourOriginalTypes()
        {
            Assert.That(Plain.CoinScore(CoinKind.Gold), Is.EqualTo(80L));           // 2 * 40 * 1.0
            Assert.That(Plain.CoinScore(CoinKind.Red), Is.EqualTo(100L));           // 2 * 50 * 1.0
            Assert.That(Plain.CoinScore(CoinKind.Big), Is.EqualTo(200L));           // 1.0 * 100 * 2
            Assert.That(Plain.CoinScore(CoinKind.GoldRow, 8), Is.EqualTo(160L));    // 2 * 10 * 1.0 * 8
            Assert.That(Farmed.CoinScore(CoinKind.Gold), Is.EqualTo(1_036L));       // 2 * 40 * 12.95
        }

        [Test]
        public void BossTimeScoreFloorsSecondsAndBonusSteps()
        {
            Assert.That(Plain.BossTimeScore(12.6f), Is.EqualTo(12_000L));           // 12 * 1 * 1000
            Assert.That(Farmed.BossTimeScore(12.6f), Is.EqualTo(144_000L));         // 12 * 12 * 1000
            Assert.That(At(1300).BossTimeScore(12.6f), Is.EqualTo(156_000L));       // 12 * 13 * 1000
        }

        [Test]
        public void BossHealthAndDamageScoresFollowTheTable()
        {
            Assert.That(Farmed.BossHealthBreakScore(1000), Is.EqualTo(2_590L));     // 0.2 * 1000 * 12.95
            Assert.That(Farmed.BossFullBreakScore(1000), Is.EqualTo(5_180L));       // 0.4 * 1000 * 12.95
            Assert.That(Farmed.BossDamageScore(500), Is.EqualTo(12_950L));          // 500 * 12.95 * 2
        }

        [Test]
        public void MobScoresUseTheSameBonus()
        {
            Assert.That(Farmed.MobScore(MobKind.Small), Is.EqualTo(2_590L));        // 12.95 * 100 * 2
            Assert.That(Farmed.MobScore(MobKind.Barrage), Is.EqualTo(2_590L));
            Assert.That(Farmed.MobScore(MobKind.Big), Is.EqualTo(25_900L));         // 12.95 * 1000 * 2
            Assert.That(Farmed.MobScore(MobKind.Big, 2), Is.EqualTo(51_800L));
        }

        [Test]
        public void LedgerKeepsTheArenaScoreApartFromTheCourseSegment()
        {
            var ledger = new ScoreLedger();
            ledger.AddDistance(1_295_000);
            ledger.AddCoins(1_036);
            ledger.AddBoss(12_950);
            ledger.AddMobs(2_590);
            ledger.AddCourse(30_000);

            Assert.That(ledger.ArenaScore, Is.EqualTo(1_311_576L));
            Assert.That(ledger.Total, Is.EqualTo(1_341_576L));

            ledger.Reset();
            Assert.That(ledger.IsEmpty, Is.True);
        }
    }
}

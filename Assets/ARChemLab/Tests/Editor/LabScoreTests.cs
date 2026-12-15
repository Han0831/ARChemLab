using System;
using NUnit.Framework;

namespace ARChemLab.Tests
{
    public sealed class LabScoreTests
    {
        [Test]
        public void PerfectRunInTimeScoresFull()
            => Assert.That(LabScore.Compute(0, 0, 90f, 120f), Is.EqualTo(1000));

        [Test]
        public void MistakesDropsAndTimeCostPoints()
        {
            Assert.That(LabScore.Compute(2, 0, 0f, 120f), Is.EqualTo(900));
            Assert.That(LabScore.Compute(0, 3, 0f, 120f), Is.EqualTo(700));
            Assert.That(LabScore.Compute(0, 0, 150.9f, 120f), Is.EqualTo(970), "30 whole seconds late");
            Assert.That(LabScore.Compute(0, 0, 9999f, 120f), Is.EqualTo(800), "time costs at most 200");
            Assert.That(LabScore.Compute(30, 3, 9999f, 120f), Is.EqualTo(0), "never below zero");
        }

        [Test]
        public void BoardKeepsThisRunOnItEvenWhenLow()
        {
            var history = new ScoreHistory();
            var now = new DateTime(2026, 11, 28);
            foreach (var (name, score) in new[] { ("Maya", 960), ("Leo", 910), ("Ari", 880), ("Sam", 870) })
                history.Add("01", name, score, now, false, true);
            history.Add("02", "You", 999, now, false);
            var run = history.Add("01", "You", 500, now, false);
            var board = history.Board("01", run, 4);
            Assert.That(board.Count, Is.EqualTo(4));
            Assert.That(board[0].player, Is.EqualTo("Maya"));
            Assert.That(board[3].mine, Is.True);
            Assert.That(board[3].rank, Is.EqualTo(5), "shown with its real rank");
        }

        [Test]
        public void BestScoresAndRoundTrip()
        {
            var history = new ScoreHistory();
            var day = new DateTime(2026, 11, 20);
            history.Add("01", "You", 700, day, false);
            history.Add("01", "You", 820, day.AddDays(2), false);
            history.Add("01", "Maya", 960, day.AddDays(1), true, true);
            var copy = ScoreHistory.FromJson(history.ToJson());
            Assert.That(copy.HighScore("01"), Is.EqualTo(960));
            Assert.That(copy.Best("01", "You"), Is.EqualTo(820));
            Assert.That(copy.FriendsBest("01", "You"), Is.EqualTo(960));
            Assert.That(copy.LastPlayed("01"), Is.EqualTo(day.AddDays(2)));
            Assert.That(copy.HighScore("04"), Is.EqualTo(-1));
            Assert.That(ScoreHistory.FromJson("not json").entries, Is.Empty);
        }
    }
}

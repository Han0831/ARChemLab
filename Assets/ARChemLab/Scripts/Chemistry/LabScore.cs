using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ARChemLab
{
    // Each run starts at 1000. A wrong move costs 50, each drop past the endpoint costs 100, and every second
    // beyond the experiment's par time costs 1 (at most 200). At a shared table each learner loses points only
    // for their own mistakes.
    public static class LabScore
    {
        public const int Full = 1000;
        public const int MistakePoints = 50;
        public const int OvershootPoints = 100;
        public const int MaxTimePenalty = 200;

        public static int Compute(int mistakes, int overshootDrops, float seconds, float parSeconds)
        {
            int time = Mathf.Clamp(Mathf.FloorToInt(seconds - parSeconds), 0, MaxTimePenalty);
            return Mathf.Max(0, Full - MistakePoints * mistakes - OvershootPoints * overshootDrops - time);
        }

        public static int TimePenalty(float seconds, float parSeconds)
            => Mathf.Clamp(Mathf.FloorToInt(seconds - parSeconds), 0, MaxTimePenalty);
    }

    [Serializable]
    public sealed class ScoreEntry
    {
        public string experiment = "";
        public string player = "";
        public int score;
        public long ticks;
        public bool shared;
        // Scores from a shared table that another learner earned (they count as friends' scores).
        public bool friend;
    }

    // Every finished run on this device, kept as JSON (PlayerPrefs on the phone).
    [Serializable]
    public sealed class ScoreHistory
    {
        public List<ScoreEntry> entries = new List<ScoreEntry>();
        private const int Limit = 300;

        public ScoreEntry Add(string experiment, string player, int score, DateTime when, bool shared, bool friend = false)
        {
            var entry = new ScoreEntry { experiment = experiment, player = player, score = score, ticks = when.Ticks, shared = shared, friend = friend };
            entries.Add(entry);
            if (entries.Count > Limit) entries.RemoveRange(0, entries.Count - Limit);
            return entry;
        }

        public IEnumerable<ScoreEntry> For(string experiment) => entries.Where(e => e.experiment == experiment);

        public int HighScore(string experiment) => For(experiment).Select(e => e.score).DefaultIfEmpty(-1).Max();

        public int Best(string experiment, string player)
            => For(experiment).Where(e => !e.friend && e.player == player).Select(e => e.score).DefaultIfEmpty(-1).Max();

        public int FriendsBest(string experiment, string player)
            => For(experiment).Where(e => e.friend || e.player != player).Select(e => e.score).DefaultIfEmpty(-1).Max();

        public DateTime? LastPlayed(string experiment)
        {
            var last = For(experiment).Select(e => e.ticks).DefaultIfEmpty(0).Max();
            return last > 0 ? new DateTime(last) : (DateTime?)null;
        }

        // The leaderboard for one run: the best scores on this device for the experiment, one row per player
        // (their best), with the run just played always on the board and marked.
        public List<(int rank, string player, int score, bool mine)> Board(string experiment, ScoreEntry current, int rows)
        {
            var best = For(experiment)
                .Where(e => e != current)
                .GroupBy(e => e.player)
                .Select(g => g.OrderByDescending(e => e.score).First())
                .Where(e => e.player != current.player || e.score > current.score)
                .Select(e => (e.player, e.score, mine: false))
                .Append((current.player, current.score, mine: true))
                .OrderByDescending(e => e.score).ThenBy(e => e.mine ? 0 : 1)
                .ToList();
            var board = new List<(int, string, int, bool)>();
            for (int i = 0; i < best.Count; i++)
                board.Add((i + 1, best[i].player, best[i].score, best[i].mine));
            if (board.Count <= rows) return board;
            var top = board.Take(rows).ToList();
            if (!top.Any(r => r.Item4))
                top[rows - 1] = board.First(r => r.Item4);
            return top;
        }

        public string ToJson() => JsonUtility.ToJson(this);

        public static ScoreHistory FromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return new ScoreHistory();
            try { return JsonUtility.FromJson<ScoreHistory>(json) ?? new ScoreHistory(); }
            catch (ArgumentException) { return new ScoreHistory(); }
        }
    }
}

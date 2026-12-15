using UnityEngine;

namespace ARChemLab
{
    // The learner's name on this device (shown to lab partners and on the leaderboards) and their score
    // history, both kept in PlayerPrefs.
    public static class PlayerProfile
    {
        private const string NameKey = "ARChemLab.PlayerName";
        private const string HistoryKey = "ARChemLab.ScoreHistory";
        private static ScoreHistory history;

        public static string Name
        {
            get
            {
                string saved = PlayerPrefs.GetString(NameKey, "");
                if (!string.IsNullOrWhiteSpace(saved)) return saved;
                saved = "Player " + Random.Range(10, 100);
                PlayerPrefs.SetString(NameKey, saved);
                PlayerPrefs.Save();
                return saved;
            }
            set
            {
                string name = (value ?? "").Trim();
                if (name.Length > 16) name = name.Substring(0, 16);
                if (name.Length == 0) return;
                PlayerPrefs.SetString(NameKey, name);
                PlayerPrefs.Save();
            }
        }

        public static ScoreHistory History => history ??= ScoreHistory.FromJson(PlayerPrefs.GetString(HistoryKey, ""));

        public static void Save()
        {
            PlayerPrefs.SetString(HistoryKey, History.ToJson());
            PlayerPrefs.Save();
        }
    }
}

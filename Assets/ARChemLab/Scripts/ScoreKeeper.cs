using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARChemLab
{
    // Keeps the score of the run in progress: the learner's own mistakes, drops past the endpoint and the time
    // from the moment the lab is on the table until the reaction starts. When the reaction is done the score is
    // saved on this device and, at a shared table, sent to everyone else.
    public sealed class ScoreKeeper : MonoBehaviour
    {
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private SharedLab shared;

        private float started = -1f, stopped = -1f;

        public int Mistakes { get; private set; }
        public int OvershootDrops { get; private set; }
        public float Seconds { get; private set; }
        public float Par { get; private set; }
        public int Score { get; private set; }
        public ScoreEntry Last { get; private set; }
        public ExperimentDefinition Experiment { get; private set; }
        // This run's scores at a shared table, by player (this learner included once they finish).
        public readonly Dictionary<string, int> Table = new Dictionary<string, int>();
        public event Action Changed;

        public string Me => shared != null && shared.Sharing && !string.IsNullOrEmpty(shared.Me) ? shared.Me : PlayerProfile.Name;
        public bool Shared => shared != null && shared.Sharing;

        public void Wire(LabAtoms labAtoms, SharedLab sharedLab)
        {
            atoms = labAtoms;
            shared = sharedLab;
        }

        private void OnEnable()
        {
            if (atoms != null)
            {
                atoms.Mistake += OnMistake;
                atoms.Overshoot += OnOvershoot;
                atoms.Reacted += Finish;
                atoms.Cleared += Restart;
                atoms.ExperimentChanged += OnExperiment;
            }
            if (shared != null) shared.ScoreShared += Received;
        }

        private void OnDisable()
        {
            if (atoms != null)
            {
                atoms.Mistake -= OnMistake;
                atoms.Overshoot -= OnOvershoot;
                atoms.Reacted -= Finish;
                atoms.Cleared -= Restart;
                atoms.ExperimentChanged -= OnExperiment;
            }
            if (shared != null) shared.ScoreShared -= Received;
        }

        private void OnExperiment(ExperimentDefinition experiment) => Restart();

        private void Restart()
        {
            Mistakes = OvershootDrops = 0;
            started = stopped = -1f;
            Last = null;
            Table.Clear();
            Changed?.Invoke();
        }

        private void OnMistake()
        {
            // A wrong move counts until the run is over (leaving out the soap shows only once the catalyst is in).
            if (atoms.Phase != LabPhase.Done) Mistakes++;
        }

        private void OnOvershoot() => OvershootDrops++;

        private void Update()
        {
            if (atoms == null || atoms.Experiment == null) return;
            if (started < 0f && atoms.Bench != null && atoms.Bench.IsReady && atoms.Phase == LabPhase.Building)
                started = Time.unscaledTime;
            if (started >= 0f && stopped < 0f && atoms.Phase != LabPhase.Building)
                stopped = Time.unscaledTime;
        }

        private void Finish()
        {
            Experiment = atoms.Experiment;
            if (Experiment == null) return;
            float now = Time.unscaledTime;
            Seconds = started < 0f ? 0f : (stopped >= 0f ? stopped : now) - started;
            Par = Experiment.parSeconds > 0f ? Experiment.parSeconds : 150f;
            Score = LabScore.Compute(Mistakes, OvershootDrops, Seconds, Par);
            Last = PlayerProfile.History.Add(Experiment.number, Me, Score, DateTime.Now, Shared);
            PlayerProfile.Save();
            Table[Me] = Score;
            if (shared != null) shared.ShareScore(Score);
            Changed?.Invoke();
        }

        private void Received(string who, int score)
        {
            if (string.IsNullOrEmpty(who) || who == Me) return;
            Table[who] = score;
            if (atoms.Experiment != null)
            {
                PlayerProfile.History.Add(atoms.Experiment.number, who, score, DateTime.Now, true, true);
                PlayerProfile.Save();
            }
            Changed?.Invoke();
        }
    }
}

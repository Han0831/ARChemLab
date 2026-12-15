using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARChemLab
{
    // One thing a learner did in the lab. Every phone carries out the same actions in the same order, so every
    // phone's experiment is in the same state.
    [Serializable]
    public sealed class LabAction
    {
        public string kind;
        public string name = "";
        public int piece, index, seq, epoch;
        public Vector3 at;
        // These start the lab afresh, so nothing waiting before them matters any more.
        public bool Clears => kind == "Choose" || kind == "Back" || kind == "Reset";

        public LabAction() { }
        public LabAction(string kind, string name = "") { this.kind = kind; this.name = name ?? ""; }
    }

    [Serializable]
    public sealed class LabSnapshot
    {
        public int epoch, next;
        public string controller = "";
        public List<LabAction> log = new List<LabAction>();
    }

    // Numbers actions and hands them out in order, whichever phone they come from. The history since the
    // experiment was chosen is kept, so someone who joins late (or missed something) can catch up.
    public sealed class ActionLog
    {
        private readonly List<LabAction> history = new List<LabAction>();
        private readonly SortedDictionary<int, LabAction> pending = new SortedDictionary<int, LabAction>();
        public int Next { get; private set; }
        public int Epoch { get; private set; }
        public bool HasGap => pending.Count > 0;

        public LabAction Append(LabAction action)
        {
            action.seq = Next;
            action.epoch = Epoch;
            Record(action);
            return action;
        }

        public List<LabAction> Receive(LabAction action)
        {
            if (action.epoch >= Epoch && action.seq >= Next)
                pending[action.seq] = action;
            return Flush();
        }

        // The host took control: anything an earlier controller sends after this no longer counts.
        public bool BeginEpoch(int epoch, int next)
        {
            if (epoch < Epoch) return true;
            Epoch = epoch;
            var stale = new List<int>();
            foreach (var entry in pending)
                if (entry.Value.epoch < epoch) stale.Add(entry.Key);
            foreach (int seq in stale) pending.Remove(seq);
            return Next == next;
        }

        public LabSnapshot Snapshot(string controller)
            => new LabSnapshot { epoch = Epoch, next = Next, controller = controller, log = new List<LabAction>(history) };

        // Returns the actions still to carry out; reset says the lab must be cleared first.
        public List<LabAction> Load(LabSnapshot snapshot, out bool reset)
        {
            var todo = new List<LabAction>();
            bool joins = snapshot.epoch == Epoch && Next <= snapshot.next && snapshot.log.Count > 0
                && Next > 0 && snapshot.log[0].seq <= Next;
            bool same = snapshot.epoch == Epoch && Next == snapshot.next && Next > 0;
            reset = !joins && !same;
            if (same) return todo;
            foreach (var action in snapshot.log)
                if (reset || action.seq >= Next) todo.Add(action);
            history.Clear();
            history.AddRange(snapshot.log);
            Next = snapshot.next;
            Epoch = snapshot.epoch;
            foreach (int seq in new List<int>(pending.Keys))
                if (seq < Next || pending[seq].epoch < Epoch) pending.Remove(seq);
            todo.AddRange(Flush());
            return todo;
        }

        private List<LabAction> Flush()
        {
            var ready = new List<LabAction>();
            while (pending.TryGetValue(Next, out var action))
            {
                pending.Remove(Next);
                Record(action);
                ready.Add(action);
            }
            return ready;
        }

        private void Record(LabAction action)
        {
            if (action.kind == "Choose" || action.kind == "Back") history.Clear();
            history.Add(action);
            Next = action.seq + 1;
        }
    }
}

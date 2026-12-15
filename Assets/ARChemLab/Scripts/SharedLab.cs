using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace ARChemLab
{
    // One lab bench on one real table, seen by several phones. The host locks the table as usual; ARKit's
    // collaborative session shares its map, so guests find the host's anchor by looking at the same table.
    // One person operates at a time (and can hand over); everyone else watches the same actions happen.
    public sealed class SharedLab : MonoBehaviour
    {
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private LabBench bench;
        [SerializeField] private LabConditions conditions;
        [SerializeField] private ExperimentFlow flow;
        [SerializeField] private LabSurfaceScanner scanner;
        [SerializeField] private ChemicalLibrary library;
        [SerializeField] private ExperimentDefinition[] experiments;
        [SerializeField] private ConditionDefinition[] allConditions;
        [SerializeField] private Material glow;
        [SerializeField] private TMP_FontAsset font;
        [Header("Experiment list")]
        [SerializeField] private Button hostButton;
        [SerializeField] private TMP_Text hostLabel;
        [SerializeField] private Button joinButton;
        [SerializeField] private TMP_Text joinLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private GameObject roomsPanel;
        [SerializeField] private Button[] roomButtons;
        [SerializeField] private TMP_Text[] roomLabels;
        [SerializeField] private TMP_Text roomsNote;
        [Header("In the lab")]
        [SerializeField] private TMP_Text tagline;
        [SerializeField] private RectTransform badge;
        [SerializeField] private Button controlButton;
        [SerializeField] private TMP_Text controlLabel;

        [Serializable]
        private sealed class Message
        {
            public string type;
            public LabAction action;
            public LabSnapshot snapshot;
            public string who = "", anchor = "", condition = "";
            public int epoch, next, kind, index;
            public bool finger, carrying;
            public Vector3 at, fingerAt;
        }

        private enum Role { Alone, Host, Finding, Guest }
        private Role role;
        private string me = "", host = "", controller = "", asking = "", hostAnchor = "", sentAnchor = "";
        private ActionLog log = new ActionLog();
        private readonly List<LabAction> inbox = new List<LabAction>();
        private readonly HashSet<string> present = new HashSet<string>();
        private float lastLive, lastAction, gapSince = -1f, blockedSince = -1f, joinedAt, askedAt = -99f, fingerSeen = -99f, carrySeen = -99f;
        private int carriedKind, carriedIndex;
        private bool ready, sentStop = true;
        private Transform finger;
        private TMP_Text fingerName;
        private Material fingerMaterial;
        private string baseTagline;
        private Vector2 badgeHome;
        private ARSession session;
        // A fresh anchor at the bench, made after each newcomer arrives: ARKit sends a new anchor's details only
        // once, so one made before someone joined never reaches them.
        private ARAnchor shareAnchor;
        private bool reshare, anchoring;
        private int remoteAnchors;

        private void Start()
        {
            session = FindFirstObjectByType<ARSession>();
            baseTagline = tagline.text;
            badgeHome = badge.anchoredPosition;
            hostButton.onClick.AddListener(HostOrLeave);
            joinButton.onClick.AddListener(Find);
            controlButton.onClick.AddListener(Control);
            for (int i = 0; i < roomButtons.Length; i++)
            {
                int slot = i;
                roomButtons[i].onClick.AddListener(() => Join(slot));
            }
            atoms.Acted += Acted;
            atoms.WatchingWhom = Watching;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Refresh();
        }

        private void OnDestroy()
        {
            atoms.Acted -= Acted;
            if (role != Role.Alone) LabPeers.Stop();
            if (fingerMaterial != null) Destroy(fingerMaterial);
        }

        // ---- For the lobby and the scoreboard -------------------------------------------------------------------

        public bool Sharing => role == Role.Host || role == Role.Guest;
        public bool Hosting => role == Role.Host;
        public bool Looking => role == Role.Finding;
        public string Me => me;
        public string HostName => host;
        // Who picks and runs the experiment right now.
        public string Operator => controller;
        public IReadOnlyCollection<string> Present => present;
        // Someone at the table finished a run and shared their score (who, score).
        public event Action<string, int> ScoreShared;

        // The lobby page is built at run time; it hands its controls over before Start.
        public void UseLobby(Button host, TMP_Text hostText, Button join, TMP_Text joinText, TMP_Text status,
            GameObject rooms, Button[] roomsButtons, TMP_Text[] roomsLabels, TMP_Text roomsText)
        {
            hostButton = host; hostLabel = hostText;
            joinButton = join; joinLabel = joinText;
            statusLabel = status;
            roomsPanel = rooms; roomButtons = roomsButtons; roomLabels = roomsLabels; roomsNote = roomsText;
        }

        public void ShareScore(int score)
        {
            if (Sharing) Send(new Message { type = "score", who = me, index = score });
        }

        public void LeaveTable()
        {
            if (role != Role.Alone) Leave("");
        }

        // What a watcher's main button offers instead of acting; null while this phone may act (or plays alone).
        public string AskPrompt
        {
            get
            {
                if (!Sharing || controller == me || controller == "") return null;
                if (role == Role.Host) return "Take back control";
                return Time.unscaledTime - askedAt < 8f ? "Asked..." : "Ask for control";
            }
        }

        // Someone asking the operator (this phone) for a turn, or "".
        public string Requesting => Sharing && controller == me ? asking : "";

        public void GiveControl()
        {
            if (controller == me && asking != "") Control();
        }

        public void DeclineRequest()
        {
            if (controller != me || asking == "") return;
            Send(new Message { type = "decline" }, true, asking);
            asking = "";
        }

        // The watcher's main button: the host takes the table back, a guest asks the operator.
        public void AskForControl()
        {
            if (!Sharing || controller == me) return;
            if (role == Role.Host)
            {
                TakeBack();
                return;
            }
            if (Time.unscaledTime - askedAt < 8f) return;
            askedAt = Time.unscaledTime;
            Send(new Message { type = "ask" }, true, controller);
        }

        private bool Operating => role == Role.Host || role == Role.Guest ? controller == me : true;

        // Who this learner is watching; empty while they may act themselves.
        private string Watching()
        {
            if (role == Role.Alone || role == Role.Finding) return "";
            if (role == Role.Guest && !ready) return host;
            if (controller != me) return controller;
            return inbox.Count > 0 || log.HasGap ? "the last step" : "";
        }

        // ---- Opening, finding and leaving a table -------------------------------------------------------------

        private void HostOrLeave()
        {
            if (role != Role.Alone)
            {
                Leave("");
                return;
            }
            if (!Begin(true)) return;
            role = Role.Host;
            host = controller = me;
            ready = true;
            Refresh();
        }

        private void Find()
        {
            if (role == Role.Finding)
            {
                Leave("");
                return;
            }
            if (!Begin(false)) return;
            role = Role.Finding;
            joinedAt = -1f;
            Refresh();
        }

        private bool Begin(bool asHost)
        {
            if (!LabPeers.Available || !UnityEngine.XR.ARKit.ARKitSessionSubsystem.supportsCollaboration)
            {
                statusLabel.text = "A shared table needs an iPhone or iPad.";
                return false;
            }
            me = PlayerProfile.Name;
            if (string.IsNullOrWhiteSpace(me)) me = $"{LabPeers.Model} {UnityEngine.Random.Range(10, 100)}";
            log = new ActionLog();
            inbox.Clear();
            present.Clear();
            controller = host = asking = hostAnchor = sentAnchor = "";
            ready = false;
            gapSince = blockedSince = -1f;
            atoms.ResetLab();
            if (scanner.LockedAnchor != null) scanner.Follow(null); // a fresh spot, shared from the start
            Collaborate(true);
            LabPeers.Start(me, asHost);
            return true;
        }

        private void Join(int slot)
        {
            var rooms = LabPeers.Rooms();
            if (slot >= rooms.Length) return;
            host = rooms[slot];
            joinedAt = Time.unscaledTime;
            LabPeers.Join(host);
        }

        private void Leave(string why)
        {
            LabPeers.Stop();
            Collaborate(false);
            bool guest = role == Role.Guest;
            if (role == Role.Host) RemoveShareAnchor();
            role = Role.Alone;
            inbox.Clear();
            present.Clear();
            controller = asking = "";
            HideFinger();
            StopCarried();
            if (guest) scanner.Follow(null);
            atoms.Remotely(() => flow.BackToChooser());
            statusLabel.text = why;
            Refresh();
        }

        private void Collaborate(bool on)
        {
            if (session != null && session.subsystem is UnityEngine.XR.ARKit.ARKitSessionSubsystem arkit)
                arkit.collaborationRequested = on;
        }

        // ---- Messages --------------------------------------------------------------------------------------------

        private void Send(Message message, bool reliable = true, string to = "")
        {
            var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
            var data = new byte[json.Length + 1];
            data[0] = (byte)'M';
            json.CopyTo(data, 1);
            LabPeers.Send(data, reliable, to);
        }

        private void Acted(LabAction action)
        {
            if (role != Role.Host && role != Role.Guest) return;
            log.Append(action);
            lastAction = Time.unscaledTime;
            Send(new Message { type = "act", action = action });
        }

        private void Update()
        {
            if (role == Role.Alone) return;
            while (LabPeers.Take(out string from, out var data))
            {
                if (data.Length < 2) continue;
                if (data[0] == (byte)'C') ReceiveMap(data);
                else if (data[0] == (byte)'M')
                {
                    Message message = null;
                    try { message = JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(data, 1, data.Length - 1)); }
                    catch (ArgumentException) { }
                    if (message != null) Receive(from, message);
                }
                if (role == Role.Alone) return;
            }
            SendMap();
            Roster();
            if (role == Role.Alone) return;
            if (role == Role.Finding) ShowRooms();
            CarryOut();
            ShareAnchor();
            if (Operating && role != Role.Finding) SendLive();
            if (Time.unscaledTime - carrySeen > 1f) StopCarried();
            if (Time.unscaledTime - fingerSeen > 0.6f) HideFinger();
            FaceFinger();
            Recover();
            Refresh();
        }

        // ARKit's map of the table goes to everyone nearby, and theirs comes back.
        private void SendMap()
        {
            if (session == null || !(session.subsystem is UnityEngine.XR.ARKit.ARKitSessionSubsystem arkit)) return;
            while (arkit.collaborationDataCount > 0)
                using (var map = arkit.DequeueCollaborationData())
                {
                    if (present.Count == 0) continue;
                    bool critical = map.priority == UnityEngine.XR.ARKit.ARCollaborationDataPriority.Critical;
                    using (var serialized = map.ToSerialized())
                    {
                        var bytes = serialized.bytes;
                        var data = new byte[bytes.Length + 1];
                        data[0] = (byte)'C';
                        for (int i = 0; i < bytes.Length; i++) data[i + 1] = bytes[i];
                        LabPeers.Send(data, critical);
                    }
                }
        }

        private void ReceiveMap(byte[] data)
        {
            if (session == null || !(session.subsystem is UnityEngine.XR.ARKit.ARKitSessionSubsystem arkit)) return;
            var bytes = new byte[data.Length - 1];
            Buffer.BlockCopy(data, 1, bytes, 0, bytes.Length);
            using (var map = new UnityEngine.XR.ARKit.ARCollaborationData(bytes))
                if (map.valid) arkit.UpdateWithCollaborationData(map);
        }

        // Who is here: greet newcomers, and cope with people leaving.
        private void Roster()
        {
            var now = new HashSet<string>(LabPeers.Connected());
            foreach (var name in now)
                if (present.Add(name) && role == Role.Host)
                {
                    SendSnapshot(name);
                    reshare = true;
                }
            if (role == Role.Finding && host != "" && now.Contains(host))
                BecomeGuest();
            var gone = new List<string>();
            foreach (var name in present)
                if (!now.Contains(name)) gone.Add(name);
            foreach (var name in gone)
            {
                present.Remove(name);
                if (asking == name) asking = "";
                if (role == Role.Guest && name == host)
                {
                    Leave("The host has left the table.");
                    return;
                }
                if (role == Role.Host && controller == name) TakeBack();
            }
            if (LabPeers.Failed)
                Leave("Could not reach the local network. Allow it for AR ChemLab in Settings.");
        }

        private void BecomeGuest()
        {
            if (role == Role.Guest) return;
            role = Role.Guest;
            scanner.Follow(HostSpot);
        }

        private void SendSnapshot(string to)
            => Send(new Message { type = "snap", snapshot = log.Snapshot(controller), anchor = hostAnchor }, true, to);

        private void Receive(string from, Message m)
        {
            switch (m.type)
            {
                case "act":
                    Queue(log.Receive(m.action));
                    break;
                case "snap" when from == host && (role == Role.Guest || role == Role.Finding):
                    BecomeGuest();
                    Queue(log.Load(m.snapshot, out bool reset), reset);
                    controller = m.snapshot.controller;
                    if (!string.IsNullOrEmpty(m.anchor)) hostAnchor = m.anchor;
                    ready = true;
                    gapSince = -1f;
                    break;
                case "resend" when role == Role.Host:
                    SendSnapshot(from);
                    break;
                case "ask" when controller == me:
                    asking = from;
                    break;
                case "decline" when from == controller:
                    askedAt = -99f;
                    atoms.Say($"{from} wants to keep going for now. Ask again later.");
                    break;
                // The operator hands over; m.next says which action the new operator must have seen first.
                case "give" when from == controller && m.epoch == log.Epoch:
                    controller = m.who;
                    asking = "";
                    if (controller == me && log.Next < m.next) Send(new Message { type = "resend" }, true, host);
                    break;
                case "take" when from == host:
                    controller = host;
                    asking = "";
                    if (!log.BeginEpoch(m.epoch, m.next)) Send(new Message { type = "resend" }, true, host);
                    break;
                case "anchor" when from == host:
                    hostAnchor = m.anchor;
                    break;
                case "score":
                    ScoreShared?.Invoke(string.IsNullOrEmpty(m.who) ? from : m.who, m.index);
                    break;
                case "live" when from == controller && m.epoch == log.Epoch:
                    ShowLive(from, m);
                    break;
            }
        }

        // ---- Carrying out other people's actions, in order -----------------------------------------------------

        private void Queue(List<LabAction> actions, bool reset = false)
        {
            if (reset)
            {
                inbox.Clear();
                atoms.Remotely(atoms.ResetLab);
            }
            foreach (var action in actions)
            {
                // Starting over: whatever was still waiting before it no longer matters (except the choice itself).
                if (action.Clears) inbox.RemoveAll(a => a.kind != "Choose" || action.kind != "Reset");
                inbox.Add(action);
            }
        }

        private void CarryOut()
        {
            while (inbox.Count > 0)
            {
                var action = inbox[0];
                if (!atoms.CanCarryOut(action))
                {
                    if (blockedSince < 0f || !bench.IsReady) blockedSince = Time.unscaledTime;
                    // Something went out of step: start again from the host's record.
                    if (Time.unscaledTime - blockedSince > 15f)
                    {
                        blockedSince = -1f;
                        inbox.Clear();
                        if (role == Role.Guest)
                        {
                            log = new ActionLog();
                            ready = false;
                            Send(new Message { type = "resend" }, true, host);
                        }
                        else
                        {
                            // The host's own record is the reference: replay it from the choice of experiment.
                            atoms.Remotely(atoms.ResetLab);
                            inbox.AddRange(log.Snapshot(controller).log);
                        }
                    }
                    return;
                }
                blockedSince = -1f;
                inbox.RemoveAt(0);
                StopCarried();
                lastAction = Time.unscaledTime;
                atoms.Remotely(() => Perform(action));
            }
        }

        private void Perform(LabAction action)
        {
            string said = "";
            switch (action.kind)
            {
                case "Choose":
                    var experiment = Array.Find(experiments, e => e.name == action.name);
                    atoms.ResetLab();
                    if (experiment != null) flow.Choose(experiment);
                    break;
                case "Back": flow.BackToChooser(); break;
                case "Reset": atoms.ResetLab(); break;
                case "Add": said = atoms.Add(Array.Find(library.elements, e => e.name == action.name)); break;
                case "Pour": said = atoms.Pour(); break;
                case "Use": said = atoms.UseSubstance(Array.Find(library.substances, s => s.name == action.name)); break;
                case "Record": said = atoms.RecordMass(); break;
                case "DropPiece": said = atoms.DropPiece(); break;
                case "Drip": said = atoms.AddDrop(); break;
                case "Finish": said = atoms.FinishTitration(); break;
                case "Test": said = atoms.TestGas(); break;
                case "Operate": atoms.OperateTool(); break;
                case "Drag": atoms.SetDownRemotely(action); break;
                case "Undock": conditions.Undock(); break;
                case "Dock": conditions.DockRemotely(Array.Find(allConditions, c => c.name == action.name)); break;
            }
            if (!string.IsNullOrEmpty(said)) atoms.Say(said);
        }

        // A message from a third phone can overtake the hand-over it depends on; if it never arrives, ask again.
        private void Recover()
        {
            bool gap = log.HasGap || role == Role.Guest && !ready;
            if (!gap) gapSince = -1f;
            else if (gapSince < 0f) gapSince = Time.unscaledTime;
            else if (Time.unscaledTime - gapSince > 2f)
            {
                gapSince = Time.unscaledTime;
                if (role == Role.Guest) Send(new Message { type = "resend" }, true, host);
            }
        }

        // ---- Whose turn it is --------------------------------------------------------------------------------------

        private void Control()
        {
            if (controller == me)
            {
                if (asking == "" || inbox.Count > 0) return;
                Send(new Message { type = "give", who = asking, epoch = log.Epoch, next = log.Next });
                controller = asking;
                asking = "";
            }
            else if (role == Role.Host)
                TakeBack();
            else
            {
                askedAt = Time.unscaledTime;
                Send(new Message { type = "ask" }, true, controller);
            }
        }

        private void TakeBack()
        {
            controller = me;
            asking = "";
            log.BeginEpoch(log.Epoch + 1, log.Next);
            Send(new Message { type = "take", epoch = log.Epoch, next = log.Next });
        }

        // ---- The shared spot on the table ----------------------------------------------------------------------------

        private void ShareAnchor()
        {
            if (role != Role.Host) return;
            var locked = scanner.LockedAnchor;
            if (locked == null)
            {
                RemoveShareAnchor();
                hostAnchor = "";
            }
            else if (!anchoring && (reshare || shareAnchor == null
                || Vector3.Distance(shareAnchor.transform.position, locked.transform.position) > 0.01f))
            {
                reshare = false;
                MakeShareAnchor(new Pose(locked.transform.position, locked.transform.rotation));
            }
            if (shareAnchor != null && shareAnchor.trackableId != UnityEngine.XR.ARSubsystems.TrackableId.invalidId)
                hostAnchor = shareAnchor.trackableId.ToString();
            if (hostAnchor == sentAnchor) return;
            sentAnchor = hostAnchor;
            Send(new Message { type = "anchor", anchor = hostAnchor });
        }

        private async void MakeShareAnchor(Pose pose)
        {
            anchoring = true;
            try
            {
                var result = await scanner.Anchors.TryAddAnchorAsync(pose);
                if (!result.status.IsSuccess() || result.value == null || role != Role.Host) return;
                RemoveShareAnchor();
                shareAnchor = result.value;
                shareAnchor.name = "Shared lab anchor";
            }
            finally { anchoring = false; }
        }

        private void RemoveShareAnchor()
        {
            if (shareAnchor != null && !scanner.Anchors.TryRemoveAnchor(shareAnchor))
                Destroy(shareAnchor.gameObject);
            shareAnchor = null;
        }

        // The host's anchor as this phone's ARKit has found it; null until the two maps have been joined.
        private Transform HostSpot()
        {
            if (scanner.Anchors == null || session == null || session.subsystem == null) return null;
            ARAnchor other = null;
            remoteAnchors = 0;
            foreach (var anchor in scanner.Anchors.trackables)
            {
                if (anchor.sessionId == session.subsystem.sessionId || anchor.sessionId == Guid.Empty) continue;
                remoteAnchors++;
                if (anchor.trackableId.ToString() == hostAnchor) return anchor.transform;
                other = anchor;
            }
            return other != null ? other.transform : null;
        }

        // ---- Seeing the other person's hand -----------------------------------------------------------------------------

        private void SendLive()
        {
            if (Time.unscaledTime - lastLive < 0.066f || present.Count == 0 || !bench.IsReady) return;
            lastLive = Time.unscaledTime;
            var message = new Message { type = "live", epoch = log.Epoch, next = log.Next };
            message.carrying = atoms.Carrying(out message.kind, out message.index, out message.at);
            if (!message.carrying && conditions.Carrying(out message.condition, out message.at))
            {
                message.carrying = true;
                message.kind = 4;
            }
            var touch = Touchscreen.current?.primaryTouch;
            var cam = Camera.main;
            if (touch != null && cam != null && touch.press.isPressed)
            {
                var position = touch.position.ReadValue();
                var ray = cam.ScreenPointToRay(position);
                var top = new Plane(bench.transform.up, bench.transform.TransformPoint(Vector3.up * LabBench.Thickness));
                if ((message.carrying || !ScreenInput.IsOverUI(position)) && top.Raycast(ray, out float enter) && enter < 3f)
                {
                    message.finger = true;
                    message.fingerAt = bench.transform.InverseTransformPoint(ray.GetPoint(enter));
                }
            }
            bool idle = !message.finger && !message.carrying;
            if (idle && sentStop) return;
            sentStop = idle;
            Send(message, false);
        }

        private void ShowLive(string from, Message m)
        {
            if (m.finger) ShowFinger(from, m.fingerAt);
            else HideFinger();
            // Only while this phone is at the same point in the experiment.
            if (!m.carrying || m.next != log.Next || inbox.Count > 0 || !bench.IsReady)
            {
                StopCarried();
                return;
            }
            carrySeen = Time.unscaledTime;
            if (m.kind == 4)
            {
                var condition = Array.Find(allConditions, c => c.name == m.condition);
                if (condition == null) return;
                carriedKind = 4;
                conditions.ShowCarried(condition, m.at);
                return;
            }
            carriedKind = m.kind;
            carriedIndex = m.index;
            atoms.ShowCarried(m.kind, m.index, m.at);
        }

        private void StopCarried()
        {
            if (carriedKind == 4) conditions.StopCarried();
            else if (carriedKind != 0) atoms.StopCarried(carriedKind, carriedIndex);
            carriedKind = 0;
        }

        private void ShowFinger(string who, Vector3 local)
        {
            if (finger == null)
            {
                fingerMaterial = new Material(glow);
                fingerMaterial.SetColor("_BaseColor", LabTheme.Alpha(LabTheme.Orange, 0.9f));
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(sphere.GetComponent<Collider>());
                sphere.GetComponent<MeshRenderer>().sharedMaterial = fingerMaterial;
                finger = sphere.transform;
                finger.name = "Other learner's finger";
                finger.SetParent(bench.transform, false);
                finger.localScale = Vector3.one * 0.011f;
                fingerName = new GameObject("Name", typeof(RectTransform), typeof(TextMeshPro)).GetComponent<TextMeshPro>();
                fingerName.transform.SetParent(bench.transform, false);
                fingerName.font = font;
                fingerName.fontSize = 0.09f;
                fingerName.fontStyle = FontStyles.Bold;
                fingerName.alignment = TextAlignmentOptions.Center;
                fingerName.color = LabTheme.Orange;
                fingerName.rectTransform.sizeDelta = new Vector2(0.16f, 0.02f);
            }
            finger.gameObject.SetActive(true);
            fingerName.gameObject.SetActive(true);
            fingerName.text = who;
            finger.localPosition = fingerSeen < 0f ? local : Vector3.Lerp(finger.localPosition, local, 0.7f);
            fingerSeen = Time.unscaledTime;
        }

        private void HideFinger()
        {
            if (finger == null) return;
            finger.gameObject.SetActive(false);
            fingerName.gameObject.SetActive(false);
        }

        private void FaceFinger()
        {
            var cam = Camera.main;
            if (finger == null || !finger.gameObject.activeSelf || cam == null) return;
            fingerName.transform.position = finger.position + bench.transform.up * 0.022f;
            fingerName.transform.rotation = Quaternion.LookRotation(fingerName.transform.position - cam.transform.position, cam.transform.up);
        }

        // ---- Interface ----------------------------------------------------------------------------------------------------

        private void ShowRooms()
        {
            var rooms = LabPeers.Rooms();
            for (int i = 0; i < roomButtons.Length; i++)
            {
                roomButtons[i].gameObject.SetActive(i < rooms.Length);
                if (i < rooms.Length) roomLabels[i].text = "Join " + rooms[i] + "'s table";
            }
            if (joinedAt >= 0f && Time.unscaledTime - joinedAt > 16f)
            {
                joinedAt = -1f;
                host = "";
            }
            roomsNote.text = $"<size=75%><color=#8C7B6B>[{LabPeers.Status}]</color></size>\n" + (joinedAt >= 0f ? $"Joining {host}..." : rooms.Length == 0
                ? "Looking for a host nearby. Keep Wi-Fi and Bluetooth on, and allow Local Network."
                : "Pick the name shown on the host's screen.");
        }

        private void Refresh()
        {
            bool sharing = role == Role.Host || role == Role.Guest;
            hostLabel.text = role == Role.Alone ? "Host a table" : "Leave the table";
            joinLabel.text = role == Role.Finding ? "Cancel" : "Join a table";
            joinButton.gameObject.SetActive(!sharing);
            hostButton.gameObject.SetActive(role != Role.Finding);
            roomsPanel.SetActive(role == Role.Finding);
            if (role == Role.Host)
                statusLabel.text = $"Your table is open   ·   {present.Count} joined   <color=#8C7B6B>[{LabPeers.Status}]</color>";
            else if (role == Role.Guest)
                statusLabel.text = $"At {host}'s table   ·   {controller} is operating";
            // Watchers ask from the tray's main button; this one is only for the operator's hand-over.
            controlButton.gameObject.SetActive(sharing && controller == me);
            if (!sharing)
            {
                tagline.text = baseTagline;
                return;
            }
            bool mine = controller == me;
            tagline.text = role == Role.Guest && ready && !bench.IsReady && flow.Current != null
                ? $"Finding the host's lab: scan the same table   \u00B7   {remoteAnchors} received"
                : role == Role.Guest && !ready || inbox.Count > 1 ? "Catching up with the table..."
                : (mine ? "You are operating" : controller + " is operating") + $"   ·   {present.Count + 1} here";
            controlButton.interactable = !mine || asking != "";
            controlLabel.text = mine ? (asking != "" ? "Give to " + asking : "Your turn")
                : role == Role.Host ? "Take back" : Time.unscaledTime - askedAt < 8f ? "Asked..." : "Ask for control";
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARChemLab
{
    // The pages around the lab: Home, the reaction carousel, lab partners (a shared table), the score after a
    // run and previous scores. They are built here at start-up in the app's warm colours. The lab itself (the
    // camera view, tray and result card) lives on the same canvas underneath.
    [DefaultExecutionOrder(-100)]
    public sealed class AppScreens : MonoBehaviour
    {
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite rounded;
        [SerializeField] private Sprite disc;
        [SerializeField] private ExperimentDefinition[] experiments;
        [SerializeField] private ExperimentFlow flow;
        [SerializeField] private LabAtoms atoms;
        [SerializeField] private SharedLab shared;
        [SerializeField] private ScoreKeeper scores;
        [SerializeField] private ReactionResultUI result;

        private const float Column = 1080f;
        private GameObject home, choose, players, results, history;
        private Carousel chooseCarousel, historyCarousel;
        private TMP_Text chooseBlurb, chooseNote, chooseStatus;
        private TMP_InputField nameField;
        private TMP_Text partnersTitle;
        private Button doneButton;
        // The operator's card when someone at the table asks for a turn.
        private GameObject handOver;
        private TMP_Text handOverTitle;
        private TMP_Text doneLabel;
        private readonly List<(GameObject row, TMP_Text name, TMP_Text tag)> partnerRows = new List<(GameObject, TMP_Text, TMP_Text)>();
        private TMP_Text resultsCaption, resultsTitle, resultsScore, resultsBreakdown, resultsAgain;
        private GameObject resultsScorePill;
        private Image resultsBadge;
        private TMP_Text resultsBadgeText;
        private readonly List<(Image row, TMP_Text rank, TMP_Text name, TMP_Text score)> boardRows = new List<(Image, TMP_Text, TMP_Text, TMP_Text)>();
        private TMP_Text highScore, yourBest, friendsBest, lastPlayed;
        private bool resultsShared;

        private void Awake()
        {
            var playable = experiments.Where(e => e != null).ToArray();
            BuildChoose(playable);
            BuildPlayers();
            BuildHistory(playable);
            BuildResults();
            BuildHome();
            BuildHandOver();
            flow.UseChooser(choose, chooseNote);
            flow.ChooserShown += OnChooser;
            atoms.ExperimentChanged += OnExperiment;
            atoms.Cleared += OnCleared;
            if (scores != null) scores.Changed += RefreshResults;
            Show(home, false);
        }

        private void OnDestroy()
        {
            if (flow != null) flow.ChooserShown -= OnChooser;
            if (atoms != null)
            {
                atoms.ExperimentChanged -= OnExperiment;
                atoms.Cleared -= OnCleared;
            }
            if (scores != null) scores.Changed -= RefreshResults;
        }

        // ---- Navigation -----------------------------------------------------------------------------------

        private void Show(GameObject page, bool sound = true)
        {
            foreach (var p in new[] { home, players, results, history })
                p.SetActive(p == page);
            if (sound && page != null) LabAudio.Play(LabSound.Click);
            if (page == players) RefreshPlayers();
            if (page == history) RefreshHistory();
        }

        private void OnChooser(bool shown)
        {
            if (!shown) Show(null);
        }

        // An experiment opened (here, or by the host at a shared table): every page makes way for the lab.
        private void OnExperiment(ExperimentDefinition experiment) => Show(null);

        private void OnCleared()
        {
            if (results.activeSelf) results.SetActive(false);
        }

        public void ShowResults()
        {
            if (scores == null || scores.Last == null) return;
            resultsShared = scores.Shared;
            RefreshResults();
            results.SetActive(true);
            LabAudio.Play(LabSound.Click);
        }

        private void PlaySolo()
        {
            if (shared != null && shared.Sharing) shared.LeaveTable();
            Show(null);
        }

        private void PlayAgain()
        {
            results.SetActive(false);
            if (result != null) result.TryAgain();
        }

        private void Finish()
        {
            results.SetActive(false);
            if (result != null) result.BackToExperiments();
            if (shared == null || !shared.Sharing) Show(home);
        }

        private void ChooseBack()
        {
            Show(shared != null && shared.Sharing ? players : home);
        }

        private void StartReaction()
        {
            var experiment = chooseCarousel.Current;
            if (experiment != null) flow.Choose(experiment);
        }

        private void Update()
        {
            if (choose.activeSelf) RefreshChoose();
            if (players.activeSelf) RefreshPlayers();
            if (results.activeSelf && resultsShared) RefreshResults();
            RefreshHandOver();
        }

        // ---- Someone asks for a turn -------------------------------------------------------------------------------

        private void BuildHandOver()
        {
            var layer = Box(safeArea, "Hand-over page", 0, 0, 0, 0, Color.clear, false);
            Stretch(layer.rectTransform);
            var card = Box(layer.transform, "Request card", 90, 410, 900, 330, LabTheme.Card);
            Round(card, 44f);
            Border(card);
            card.raycastTarget = true;
            Text(card.transform, "Caption", "CONTROL REQUEST", 48, 36, 804, 36, 24, LabTheme.OrangeText, FontStyles.Bold);
            handOverTitle = Text(card.transform, "Title", "", 48, 76, 804, 60, 42, LabTheme.Ink, FontStyles.Bold);
            var note = Text(card.transform, "Note", "They run the experiment from here. You can ask for it back any time.",
                48, 142, 804, 40, 26, LabTheme.Muted, FontStyles.Normal);
            note.textWrappingMode = TextWrappingModes.NoWrap;
            note.enableAutoSizing = true;
            note.fontSizeMin = 18;
            note.fontSizeMax = 26;
            Pill(card.transform, "Not now", "Not now", 48, 214, 300, 84, false, false).onClick.AddListener(() => shared?.DeclineRequest());
            Pill(card.transform, "Give control", "Give control", 372, 214, 480, 84, true, false).onClick.AddListener(() => shared?.GiveControl());
            handOver = card.gameObject;
            handOver.SetActive(false);
        }

        private void RefreshHandOver()
        {
            string who = shared != null ? shared.Requesting : "";
            bool on = !string.IsNullOrEmpty(who) && !home.activeSelf && !players.activeSelf && !results.activeSelf && !history.activeSelf;
            if (on != handOver.activeSelf)
            {
                handOver.SetActive(on);
                if (on) LabAudio.Play(LabSound.Click);
            }
            if (on) handOverTitle.text = $"{who} wants a turn";
        }

        // ---- Home --------------------------------------------------------------------------------------------

        private void BuildHome()
        {
            home = Page("Home page");
            var brand = Text(home.transform, "Brand", $"AR {LabTheme.OrangeTag}ChemLab</color>", 0, 120, Column, 80, 60, LabTheme.Ink, FontStyles.Bold);
            brand.alignment = TextAlignmentOptions.Center;
            var headline = Text(home.transform, "Headline", "A little curiosity.\nA new reaction.", 60, 230, Column - 120, 230, 84, LabTheme.Ink, FontStyles.Bold);
            headline.alignment = TextAlignmentOptions.Center;
            headline.lineSpacing = -8f;

            // The molecule sits in the middle of the space left between the headline and the buttons.
            var well = Box(home.transform, "Molecule well", 170, 0, 740, 500, LabTheme.Well);
            well.rectTransform.anchorMin = well.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            well.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            well.rectTransform.anchoredPosition = new Vector2(0f, 45f);
            Round(well, 80f);
            // A water molecule: two hydrogens on a bent oxygen, with a little sparkle.
            var centre = new Vector2(370f, 300f);
            var left = centre + new Vector2(-175f, -115f);
            var right = centre + new Vector2(175f, -115f);
            Bond(well.transform, centre, left);
            Bond(well.transform, centre, right);
            Atom(well.transform, left, 120f, LabTheme.Card);
            Atom(well.transform, right, 120f, LabTheme.Card);
            Atom(well.transform, centre, 190f, LabTheme.Orange);
            foreach (var (offset, angle) in new[] { (new Vector2(170f, 120f), 30f), (new Vector2(205f, 85f), 0f), (new Vector2(190f, 160f), 60f) })
            {
                var spark = Box(well.transform, "Sparkle", 0, 0, 34, 9, LabTheme.Blue);
                Round(spark, 4.5f);
                Centre(spark.rectTransform, well.rectTransform, centre + offset);
                spark.rectTransform.localEulerAngles = new Vector3(0, 0, angle);
            }
            var formula = Text(well.transform, "Formula", "H<sub>2</sub>O", 0, 420, 740, 56, 40, LabTheme.Muted, FontStyles.Bold);
            formula.alignment = TextAlignmentOptions.Center;

            Pill(home.transform, "Play solo", "Play solo", 160, 430, 760, 120, true, true).onClick.AddListener(PlaySolo);
            Pill(home.transform, "Multiplayer", "Multiplayer", 160, 285, 760, 110, false, true).onClick.AddListener(() => Show(players));
            Pill(home.transform, "Previous scores", "Previous scores", 160, 150, 760, 110, false, true).onClick.AddListener(() => Show(history));
        }

        private void Bond(Transform parent, Vector2 from, Vector2 to)
        {
            var bond = Box(parent, "Bond", 0, 0, (to - from).magnitude, 22, LabTheme.Alpha(LabTheme.Muted, 0.55f), false);
            Centre(bond.rectTransform, (RectTransform)parent, (from + to) * 0.5f);
            float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
            bond.rectTransform.localEulerAngles = new Vector3(0, 0, angle);
        }

        private void Atom(Transform parent, Vector2 at, float size, Color colour)
        {
            var shadow = Box(parent, "Atom shadow", 0, 0, size, size, LabTheme.Alpha(LabTheme.Ink, 0.08f), false);
            shadow.sprite = disc;
            Centre(shadow.rectTransform, (RectTransform)parent, at + new Vector2(6f, -10f));
            var atom = Box(parent, "Atom", 0, 0, size, size, colour, false);
            atom.sprite = disc;
            Centre(atom.rectTransform, (RectTransform)parent, at);
            var shine = Box(atom.transform, "Shine", 0, 0, size * 0.28f, size * 0.28f, LabTheme.Alpha(Color.white, 0.6f), false);
            shine.sprite = disc;
            Centre(shine.rectTransform, atom.rectTransform, new Vector2(size * 0.3f, size * 0.68f));
        }

        // ---- Choose a reaction ------------------------------------------------------------------------------

        private void BuildChoose(ExperimentDefinition[] list)
        {
            choose = Page("Choose page");
            BackButton(choose.transform).onClick.AddListener(ChooseBack);
            var title = Text(choose.transform, "Title", "Choose a reaction", 140, 92, Column - 280, 90, 58, LabTheme.Ink, FontStyles.Bold);
            title.alignment = TextAlignmentOptions.Center;
            chooseStatus = Text(choose.transform, "Table status", "", 60, 186, Column - 120, 44, 28, LabTheme.Muted, FontStyles.Normal);
            chooseStatus.alignment = TextAlignmentOptions.Center;
            chooseCarousel = Carousel.Create(this, choose.transform, list, 250, 600, 560);
            // Carousel, dots and blurb sit together in the middle of the space between the title and the button.
            var area = (RectTransform)chooseCarousel.transform;
            area.sizeDelta = new Vector2(Column, 860f);
            area.anchorMin = area.anchorMax = new Vector2(0.5f, 0.5f);
            area.pivot = new Vector2(0.5f, 0.5f);
            area.anchoredPosition = new Vector2(0f, 55f);
            chooseBlurb = Text(area, "Blurb", "", 110, 690, Column - 220, 170, 34, LabTheme.Muted, FontStyles.Normal);
            chooseBlurb.alignment = TextAlignmentOptions.Top;
            chooseBlurb.textWrappingMode = TextWrappingModes.Normal;
            chooseNote = Text(choose.transform, "Note", "", 60, 0, Column - 120, 70, 28, LabTheme.OrangeText, FontStyles.Normal);
            Bottom(chooseNote.rectTransform, 60, 270, Column - 120, 70);
            chooseNote.alignment = TextAlignmentOptions.Center;
            Pill(choose.transform, "Start reaction", "Start reaction", 160, 140, 760, 120, true, true).onClick.AddListener(StartReaction);
        }

        private void RefreshChoose()
        {
            var experiment = chooseCarousel.Current;
            chooseBlurb.text = experiment == null ? ""
                : !string.IsNullOrEmpty(experiment.blurb) ? experiment.blurb : experiment.takeaway;
            chooseStatus.text = shared != null && shared.Sharing
                ? (shared.Hosting ? $"You host this table   ·   {shared.Present.Count + 1} here" : $"At {shared.HostName}'s table: the operator picks")
                : "";
        }

        // ---- Lab partners -------------------------------------------------------------------------------------

        private void BuildPlayers()
        {
            players = Page("Players page");
            BackButton(players.transform).onClick.AddListener(() => Show(home));
            var title = Text(players.transform, "Title", "Your lab partners", 140, 92, Column - 280, 90, 58, LabTheme.Ink, FontStyles.Bold);
            title.alignment = TextAlignmentOptions.Center;

            Text(players.transform, "Name caption", "Your name", 90, 230, 600, 44, 30, LabTheme.Muted, FontStyles.Bold);
            nameField = NameField(players.transform, 90, 280, 900, 110);

            partnersTitle = Text(players.transform, "Partners caption", "At this table", 90, 430, 900, 44, 30, LabTheme.Muted, FontStyles.Bold);
            for (int i = 0; i < 4; i++)
            {
                var row = Box(players.transform, "Partner " + i, 90, 484 + i * 112, 900, 96, LabTheme.Card);
                Round(row, 28f);
                var name = Text(row.transform, "Name", "", 36, 0, 560, 96, 36, LabTheme.Ink, FontStyles.Bold);
                name.alignment = TextAlignmentOptions.MidlineLeft;
                var tag = Text(row.transform, "Tag", "", 560, 0, 310, 96, 26, LabTheme.Muted, FontStyles.Normal);
                tag.alignment = TextAlignmentOptions.MidlineRight;
                partnerRows.Add((row.gameObject, name, tag));
            }

            // Nearby tables, shown while looking for one: the controls are handed to the shared table.
            var rooms = Box(players.transform, "Nearby tables", 90, 430, 900, 560, LabTheme.Well);
            Round(rooms, 40f);
            Text(rooms.transform, "Title", "Nearby tables", 40, 28, 820, 50, 36, LabTheme.Ink, FontStyles.Bold);
            var roomButtons = new Button[4];
            var roomLabels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                roomButtons[i] = Pill(rooms.transform, "Room " + i, "Room", 40, 96 + i * 100, 820, 86, false, false);
                roomLabels[i] = roomButtons[i].GetComponentInChildren<TMP_Text>();
            }
            var roomsNote = Text(rooms.transform, "Note", "", 40, 0, 820, 90, 24, LabTheme.Muted, FontStyles.Normal);
            Bottom(roomsNote.rectTransform, 40, 14, 820, 90);
            roomsNote.textWrappingMode = TextWrappingModes.Normal;
            roomsNote.alignment = TextAlignmentOptions.Bottom;
            rooms.gameObject.SetActive(false);

            var status = Text(players.transform, "Status", "", 90, 0, 900, 80, 26, LabTheme.Muted, FontStyles.Normal);
            Bottom(status.rectTransform, 90, 410, 900, 80);
            status.alignment = TextAlignmentOptions.Center;
            status.textWrappingMode = TextWrappingModes.Normal;
            var hostButton = Pill(players.transform, "Host a table", "Host a table", 90, 290, 440, 104, false, true);
            var joinButton = Pill(players.transform, "Join a table", "Join a table", 550, 290, 440, 104, false, true);
            // At someone else's table there is nothing to do here but wait: the operator's choice opens the lab.
            doneButton = Pill(players.transform, "Done", "Done", 160, 140, 760, 120, true, true);
            doneButton.onClick.AddListener(() => Show(null));
            doneLabel = doneButton.GetComponentInChildren<TMP_Text>();
            doneLabel.enableAutoSizing = true;
            doneLabel.fontSizeMax = doneLabel.fontSize;
            doneLabel.fontSizeMin = 24;
            if (shared != null)
                shared.UseLobby(hostButton, hostButton.GetComponentInChildren<TMP_Text>(), joinButton, joinButton.GetComponentInChildren<TMP_Text>(),
                    status, rooms.gameObject, roomButtons, roomLabels, roomsNote);
        }

        private void RefreshPlayers()
        {
            if (!nameField.isFocused && nameField.text != PlayerProfile.Name) nameField.text = PlayerProfile.Name;
            nameField.interactable = shared == null || (!shared.Sharing && !shared.Looking);
            var people = new List<(string name, string tag)>();
            if (shared != null && shared.Sharing)
            {
                people.Add((shared.Me, shared.Hosting ? "you  ·  host" : "you"));
                foreach (var name in shared.Present.OrderBy(n => n))
                    people.Add((name, name == shared.HostName ? "host" : ""));
            }
            else
                people.Add((PlayerProfile.Name, "you"));
            partnersTitle.text = shared != null && shared.Sharing ? $"At this table   ·   {people.Count}" : "Host a table, or join one nearby";
            bool looking = shared != null && shared.Looking;
            bool waiting = shared != null && shared.Sharing && shared.Operator != shared.Me;
            doneButton.interactable = !waiting;
            doneLabel.text = waiting ? $"Waiting for {shared.Operator} to choose a reaction..." : "Done";
            for (int i = 0; i < partnerRows.Count; i++)
            {
                bool on = !looking && i < people.Count;
                partnerRows[i].row.SetActive(on);
                if (!on) continue;
                partnerRows[i].name.text = people[i].name;
                partnerRows[i].tag.text = people[i].tag;
            }
        }

        private TMP_InputField NameField(Transform parent, float x, float y, float width, float height)
        {
            var box = Box(parent, "Name field", x, y, width, height, LabTheme.Card);
            Round(box, 32f);
            Border(box);
            box.raycastTarget = true;
            var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            area.SetParent(box.transform, false);
            area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(36, 8); area.offsetMax = new Vector2(-120, -8);
            var placeholder = Text(area, "Placeholder", "Type your name", 0, 0, 0, 0, 38, LabTheme.Alpha(LabTheme.Muted, 0.7f), FontStyles.Normal);
            Stretch(placeholder.rectTransform);
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            var value = Text(area, "Text", "", 0, 0, 0, 0, 38, LabTheme.Ink, FontStyles.Bold);
            Stretch(value.rectTransform);
            value.alignment = TextAlignmentOptions.MidlineLeft;
            var edit = Text(box.transform, "Edit", "edit", width - 120, 0, 90, height, 26, LabTheme.OrangeText, FontStyles.Bold);
            edit.alignment = TextAlignmentOptions.MidlineRight;
            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = box;
            field.textViewport = area;
            field.textComponent = value;
            field.placeholder = placeholder;
            field.fontAsset = font;
            field.pointSize = 38;
            field.characterLimit = 16;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.text = PlayerProfile.Name;
            field.onEndEdit.AddListener(text =>
            {
                PlayerProfile.Name = text;
                field.text = PlayerProfile.Name;
            });
            return field;
        }

        // ---- Results --------------------------------------------------------------------------------------------

        private void BuildResults()
        {
            results = Page("Results page");
            resultsBadge = Box(results.transform, "Badge", 450, 110, 180, 180, LabTheme.Well, false);
            resultsBadge.sprite = disc;
            resultsBadgeText = Text(resultsBadge.transform, "Formula", "", 0, 0, 180, 180, 52, LabTheme.OrangeText, FontStyles.Bold);
            resultsBadgeText.alignment = TextAlignmentOptions.Center;
            resultsCaption = Text(results.transform, "Caption", "Reaction complete", 0, 316, Column, 50, 32, LabTheme.Muted, FontStyles.Normal);
            resultsCaption.alignment = TextAlignmentOptions.Center;
            resultsTitle = Text(results.transform, "Title", "Your score", 0, 366, Column, 90, 64, LabTheme.Ink, FontStyles.Bold);
            resultsTitle.alignment = TextAlignmentOptions.Center;
            var pill = Box(results.transform, "Score pill", 270, 476, 540, 170, LabTheme.Butter);
            Round(pill, 60f);
            resultsScorePill = pill.gameObject;
            resultsScore = Text(pill.transform, "Score", "", 0, 0, 540, 170, 120, LabTheme.Ink, FontStyles.Bold);
            resultsScore.alignment = TextAlignmentOptions.Center;
            resultsBreakdown = Text(results.transform, "Breakdown", "", 60, 660, Column - 120, 46, 26, LabTheme.Muted, FontStyles.Normal);
            resultsBreakdown.alignment = TextAlignmentOptions.Center;
            for (int i = 0; i < 5; i++)
            {
                var row = Box(results.transform, "Row " + i, 120, 0, 840, 96, LabTheme.Card);
                Round(row, 28f);
                var rank = Text(row.transform, "Rank", "", 36, 0, 70, 96, 34, LabTheme.Muted, FontStyles.Bold);
                rank.alignment = TextAlignmentOptions.MidlineLeft;
                var name = Text(row.transform, "Name", "", 110, 0, 500, 96, 34, LabTheme.Ink, FontStyles.Bold);
                name.alignment = TextAlignmentOptions.MidlineLeft;
                var score = Text(row.transform, "Score", "", 560, 0, 244, 96, 36, LabTheme.Ink, FontStyles.Bold);
                score.alignment = TextAlignmentOptions.MidlineRight;
                boardRows.Add((row, rank, name, score));
            }
            var again = Pill(results.transform, "Play again", "Play again", 160, 160, 760, 120, true, true);
            again.onClick.AddListener(PlayAgain);
            resultsAgain = again.GetComponentInChildren<TMP_Text>();
            var finish = Pill(results.transform, "Finish", "Finish", 360, 40, 360, 96, false, true);
            finish.GetComponent<Image>().color = Color.clear;
            Destroy(finish.GetComponent<Outline>());
            finish.GetComponentInChildren<TMP_Text>().color = LabTheme.Muted;
            finish.onClick.AddListener(Finish);
        }

        private void RefreshResults()
        {
            if (scores == null || scores.Last == null || results == null) return;
            var experiment = scores.Experiment;
            resultsBadgeText.text = Badge(experiment);
            resultsAgain.text = resultsShared ? "Rematch" : "Play again";
            resultsCaption.text = resultsShared ? "Session complete" : "Reaction complete";
            resultsTitle.text = resultsShared ? "Scoreboard" : "Your score";
            resultsScorePill.SetActive(!resultsShared);
            resultsScore.text = scores.Score.ToString();
            var parts = new List<string>();
            if (scores.Mistakes > 0) parts.Add($"{scores.Mistakes} mistake{(scores.Mistakes == 1 ? "" : "s")}  −{scores.Mistakes * LabScore.MistakePoints}");
            if (scores.OvershootDrops > 0) parts.Add($"{scores.OvershootDrops} drop{(scores.OvershootDrops == 1 ? "" : "s")} too many  −{scores.OvershootDrops * LabScore.OvershootPoints}");
            int late = LabScore.TimePenalty(scores.Seconds, scores.Par);
            parts.Add(late > 0 ? $"{Mathf.RoundToInt(scores.Seconds)} s  −{late}" : $"{Mathf.RoundToInt(scores.Seconds)} s, in time");
            resultsBreakdown.text = string.Join("     ·     ", parts);
            resultsBreakdown.gameObject.SetActive(!resultsShared);

            var rows = new List<(string rank, string name, string score, bool mine)>();
            if (resultsShared)
            {
                var everyone = new List<string> { scores.Me };
                if (shared != null) everyone.AddRange(shared.Present.Where(n => n != scores.Me));
                foreach (var name in scores.Table.Keys)
                    if (!everyone.Contains(name)) everyone.Add(name);
                var ranked = everyone
                    .Select(n => (name: n, score: scores.Table.TryGetValue(n, out int s) ? s : -1))
                    .OrderByDescending(p => p.score).ToList();
                for (int i = 0; i < ranked.Count && i < boardRows.Count; i++)
                    rows.Add(((i + 1).ToString(), ranked[i].name, ranked[i].score < 0 ? "playing…" : ranked[i].score.ToString(), ranked[i].name == scores.Me));
            }
            else
            {
                foreach (var (rank, player, score, mine) in PlayerProfile.History.Board(experiment.number, scores.Last, 4))
                    rows.Add((rank.ToString(), mine ? player + "  (this run)" : player, score.ToString(), mine));
            }
            float top = resultsShared ? 500f : 730f;
            for (int i = 0; i < boardRows.Count; i++)
            {
                var (row, rank, name, score) = boardRows[i];
                bool on = i < rows.Count;
                row.gameObject.SetActive(on);
                if (!on) continue;
                row.rectTransform.anchoredPosition = new Vector2(120f - Column / 2f, -(top + i * 108f));
                row.color = rows[i].mine ? LabTheme.Butter : LabTheme.Card;
                rank.text = rows[i].rank;
                name.text = rows[i].name;
                score.text = rows[i].score;
            }
        }

        // ---- Previous scores -------------------------------------------------------------------------------------

        private void BuildHistory(ExperimentDefinition[] list)
        {
            history = Page("History page");
            BackButton(history.transform).onClick.AddListener(() => Show(home));
            var title = Text(history.transform, "Title", "Previous scores", 140, 92, Column - 280, 90, 58, LabTheme.Ink, FontStyles.Bold);
            title.alignment = TextAlignmentOptions.Center;
            historyCarousel = Carousel.Create(this, history.transform, list, 230, 470, 440);
            historyCarousel.Changed += RefreshHistory;
            highScore = StatRow(history.transform, 0, "High score");
            yourBest = StatRow(history.transform, 1, "Your best");
            friendsBest = StatRow(history.transform, 2, "Friends' best");
            lastPlayed = Text(history.transform, "Last played", "", 90, 1150, 900, 50, 28, LabTheme.Muted, FontStyles.Normal);
            lastPlayed.alignment = TextAlignmentOptions.Center;
        }

        private TMP_Text StatRow(Transform parent, int index, string label)
        {
            var row = Box(parent, label, 120, 790 + index * 116, 840, 100, LabTheme.Card);
            Round(row, 30f);
            var caption = Text(row.transform, "Label", label, 40, 0, 500, 100, 34, LabTheme.Ink, FontStyles.Bold);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            var value = Text(row.transform, "Value", "", 500, 0, 300, 100, 38, LabTheme.Ink, FontStyles.Bold);
            value.alignment = TextAlignmentOptions.MidlineRight;
            return value;
        }

        private void RefreshHistory()
        {
            var experiment = historyCarousel != null ? historyCarousel.Current : null;
            if (experiment == null) return;
            var scoresSaved = PlayerProfile.History;
            string Show(int value) => value < 0 ? "—" : value.ToString();
            highScore.text = Show(scoresSaved.HighScore(experiment.number));
            yourBest.text = Show(scoresSaved.Best(experiment.number, PlayerProfile.Name));
            friendsBest.text = Show(scoresSaved.FriendsBest(experiment.number, PlayerProfile.Name));
            var last = scoresSaved.LastPlayed(experiment.number);
            lastPlayed.text = last.HasValue ? "Last played: " + last.Value.ToString("d MMM yyyy") : "Not played yet";
        }

        // ---- Building blocks -----------------------------------------------------------------------------------

        // The product's formula, the experiment's picture on cards and badges.
        internal static string Badge(ExperimentDefinition experiment)
        {
            if (experiment == null) return "";
            if (experiment.products != null && experiment.products.Length > 0 && experiment.products[0].molecule != null)
                return experiment.products[0].molecule.formula;
            return experiment.number;
        }

        internal static string Equation(ExperimentDefinition experiment)
            => experiment == null ? "" : (experiment.equation ?? "").Replace("  ", " ");

        // A full-screen cream page above the lab. Its content is laid out in a 1080-wide column centred on it
        // (see Top and Bottom); the page built first (the carousel) lies under the later ones.
        private GameObject Page(string name)
        {
            var page = Box(safeArea, name, 0, 0, 0, 0, LabTheme.Cream, false);
            Stretch(page.rectTransform);
            page.raycastTarget = true;
            page.transform.SetAsLastSibling();
            page.gameObject.SetActive(false);
            return page.gameObject;
        }

        private Button BackButton(Transform page)
        {
            var button = Pill(page, "Back", "←", 40, 80, 100, 100, false, false);
            var label = button.GetComponentInChildren<TMP_Text>();
            label.fontSize = 50;
            return button;
        }

        // A rounded button. Primary is orange with white text; secondary is cream with a thin border.
        internal Button Pill(Transform parent, string name, string text, float x, float y, float width, float height, bool primary, bool fromBottom)
        {
            var image = Box(parent, name, x, y, width, height, primary ? LabTheme.Orange : LabTheme.Card);
            if (fromBottom) Bottom(image.rectTransform, x, y, width, height);
            Round(image, height / 2f);
            if (!primary) Border(image);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colours = button.colors;
            colours.pressedColor = new Color(0.9f, 0.9f, 0.9f);
            button.colors = colours;
            var label = Text(image.transform, "Label", text, 0, 0, width, height, Mathf.Min(40f, height * 0.36f), primary ? Color.white : LabTheme.Ink, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private static bool IsPage(Transform parent) => parent.name.EndsWith(" page");

        internal Image Box(Transform parent, string name, float x, float y, float width, float height, Color colour, bool roundedSprite = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Top(rect, parent, x, y, width, height);
            var image = go.GetComponent<Image>();
            image.color = colour;
            image.sprite = roundedSprite ? rounded : null;
            image.type = roundedSprite ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        internal TextMeshProUGUI Text(Transform parent, string name, string value, float x, float y, float width, float height, float size, Color colour, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var label = go.GetComponent<TextMeshProUGUI>();
            Top(label.rectTransform, parent, x, y, width, height);
            label.font = font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = colour;
            label.text = value;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        // Pages lay their content out in a 1080-wide column centred on the screen, from the top.
        private static void Top(RectTransform rect, Transform parent, float x, float y, float width, float height)
        {
            rect.SetParent(parent, false);
            bool page = IsPage(parent);
            rect.anchorMin = rect.anchorMax = page ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(page ? x - Column / 2f : x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // ...or from the bottom, so the main buttons stay within reach on any screen height.
        private static void Bottom(RectTransform rect, float x, float y, float width, float height)
        {
            bool page = IsPage(rect.parent);
            rect.anchorMin = rect.anchorMax = page ? new Vector2(0.5f, 0f) : new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(page ? x - Column / 2f : x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // Places a child by its centre, in the parent's own units from its bottom-left corner.
        private static void Centre(RectTransform rect, RectTransform parent, Vector2 at)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = at;
        }

        // Rounded corners of a given radius from the shared 24-pixel rounded sprite.
        internal static void Round(Image image, float radius)
        {
            if (image.sprite == null) return;
            image.pixelsPerUnitMultiplier = Mathf.Max(0.01f, image.sprite.border.x / Mathf.Max(1f, radius));
        }

        // A thin warm-grey border around a light card or button.
        internal static void Border(Graphic graphic)
        {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = LabTheme.Line;
            outline.effectDistance = new Vector2(3f, -3f);
        }

        // ---- The experiment carousel ---------------------------------------------------------------------------

        // One card per experiment: the one in the middle is large and butter-yellow, its neighbours peek in at the
        // sides. Swipe, or tap a side card, to move; the dots show where you are.
        private sealed class Carousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            private AppScreens app;
            private ExperimentDefinition[] list;
            private readonly List<(RectTransform rect, Image fill, Image border, CanvasGroup group, TMP_Text equation)> cards
                = new List<(RectTransform, Image, Image, CanvasGroup, TMP_Text)>();
            private readonly List<Image> dots = new List<Image>();
            private float width, height, position, drag;
            private int index;

            public ExperimentDefinition Current => list.Length > 0 ? list[index] : null;
            public event Action Changed;

            public static Carousel Create(AppScreens app, Transform page, ExperimentDefinition[] list, float y, float height, float width)
            {
                var area = app.Box(page, "Carousel", 0, y, Column, height + 70f, Color.clear, false);
                area.raycastTarget = true;
                var carousel = area.gameObject.AddComponent<Carousel>();
                carousel.app = app;
                carousel.list = list;
                carousel.width = width;
                carousel.height = height;
                carousel.Build();
                return carousel;
            }

            private void Build()
            {
                for (int i = 0; i < list.Length; i++)
                {
                    var experiment = list[i];
                    int at = i;
                    var border = app.Box(transform, "Card border " + experiment.number, 0, 0, width + 8, height + 8, LabTheme.Orange);
                    Round(border, 56f);
                    var fill = app.Box(border.transform, "Card", 4, 4, width, height, LabTheme.Butter);
                    Round(fill, 52f);
                    fill.raycastTarget = true;
                    var button = fill.gameObject.AddComponent<Button>();
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(() => { if (at != index) Go(at); });
                    float size = Mathf.Min(260f, height * 0.44f), top = height * 0.085f;
                    var badge = app.Box(fill.transform, "Badge", width / 2f - size / 2f, top, size, size, LabTheme.Card, false);
                    badge.sprite = app.disc;
                    var formula = app.Text(badge.transform, "Formula", Badge(experiment), 10, 0, size - 20, size, 76, LabTheme.OrangeText, FontStyles.Bold);
                    formula.alignment = TextAlignmentOptions.Center;
                    formula.enableAutoSizing = true;
                    formula.fontSizeMin = 30;
                    formula.fontSizeMax = 76;
                    var title = app.Text(fill.transform, "Title", experiment.title, 20, top + size + 22f, width - 40, 64, 44, LabTheme.Ink, FontStyles.Bold);
                    title.alignment = TextAlignmentOptions.Center;
                    title.enableAutoSizing = true;
                    title.fontSizeMin = 26;
                    title.fontSizeMax = 44;
                    var pill = app.Box(fill.transform, "Equation pill", 30, height - 118f, width - 60, 84, LabTheme.Alpha(LabTheme.Card, 0.9f));
                    Round(pill, 42f);
                    var equation = app.Text(pill.transform, "Equation", Equation(experiment), 16, 0, width - 92, 84, 30, LabTheme.Ink, FontStyles.Bold);
                    equation.alignment = TextAlignmentOptions.Center;
                    equation.enableAutoSizing = true;
                    equation.fontSizeMin = 16;
                    equation.fontSizeMax = 30;
                    var number = app.Text(fill.transform, "Number", experiment.number, 28, 22, 100, 40, 26, LabTheme.Muted, FontStyles.Bold);
                    var rect = border.rectTransform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                    rect.pivot = new Vector2(0.5f, 1f);
                    cards.Add((rect, fill, border, border.gameObject.AddComponent<CanvasGroup>(), equation));
                }
                float dotsWidth = list.Length * 34f;
                for (int i = 0; i < list.Length; i++)
                {
                    var dot = app.Box(transform, "Dot", Column / 2f - dotsWidth / 2f + i * 34f + 8f, height + 40f, 18, 18, LabTheme.Line, false);
                    dot.sprite = app.disc;
                    dots.Add(dot);
                }
                Layout(true);
            }

            public void Go(int to)
            {
                int next = Mathf.Clamp(to, 0, list.Length - 1);
                if (next == index) return;
                index = next;
                LabAudio.Play(LabSound.Click);
                Changed?.Invoke();
            }

            private void Update() => Layout(false);

            private void Layout(bool snap)
            {
                float target = index - drag;
                position = snap ? target : Mathf.Lerp(position, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                for (int i = 0; i < cards.Count; i++)
                {
                    float offset = i - position;
                    float near = Mathf.Clamp01(1f - Mathf.Abs(offset));
                    float scale = Mathf.Lerp(0.62f, 1f, near);
                    var (rect, fill, border, group, equation) = cards[i];
                    rect.anchoredPosition = new Vector2(offset * (width * 0.62f + 60f), -(1f - scale) * height * 0.35f);
                    rect.localScale = Vector3.one * scale;
                    fill.color = Color.Lerp(LabTheme.Card, LabTheme.Butter, near);
                    border.color = Color.Lerp(LabTheme.Line, LabTheme.Orange, near);
                    group.alpha = Mathf.Abs(offset) > 1.6f ? 0f : Mathf.Lerp(0.7f, 1f, near);
                    equation.transform.parent.gameObject.SetActive(near > 0.5f);
                }
                // The middle card draws on top.
                foreach (var i in Enumerable.Range(0, cards.Count).OrderByDescending(i => Mathf.Abs(i - position)))
                    cards[i].rect.SetAsLastSibling();
                for (int i = 0; i < dots.Count; i++)
                {
                    dots[i].color = i == index ? LabTheme.Orange : LabTheme.Line;
                    dots[i].transform.SetAsLastSibling();
                }
            }

            public void OnBeginDrag(PointerEventData eventData) => drag = 0f;

            public void OnDrag(PointerEventData eventData)
            {
                var canvas = GetComponentInParent<Canvas>();
                float scale = canvas != null ? canvas.scaleFactor : 1f;
                drag += eventData.delta.x / scale / (width * 0.62f + 60f);
                drag = Mathf.Clamp(drag, index - list.Length + 1 - 0.3f, index + 0.3f);
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                int to = Mathf.RoundToInt(index - drag);
                if (to == index && Mathf.Abs(drag) > 0.15f) to = index - (int)Mathf.Sign(drag);
                position = index - drag;
                drag = 0f;
                Go(to);
            }
        }
    }
}

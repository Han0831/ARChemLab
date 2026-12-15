using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARChemLab
{
    // A chemical equation written the textbook way: the reaction condition sits above the arrow,
    //            ignite
    //   2H2 + O2 ——————► 2H2O
    // The host TMP label shows the left side; the arrow, condition and right side are laid out after it.
    [RequireComponent(typeof(TMP_Text))]
    public sealed class EquationView : MonoBehaviour
    {
        [SerializeField] private string left;
        [SerializeField] private string condition;
        [SerializeField] private string right;
        [SerializeField] private Color conditionColor = new Color(0.851f, 0.376f, 0.227f);

        private TMP_Text label;
        private RectTransform arrow;
        private Image bar;
        private TMP_Text head;
        private TMP_Text conditionLabel;
        private TMP_Text rightLabel;

        private void Start() => Apply();

        // Uses the experiment's equation ("left → right") and its condition (e.g. "Ignite").
        public void Set(ExperimentDefinition experiment)
        {
            var parts = experiment.equation.Split('→');
            Set(parts[0].Trim(), experiment.condition, parts.Length > 1 ? parts[1].Trim() : "");
        }

        public void Set(string leftSide, string reactionCondition, string rightSide)
        {
            left = leftSide;
            condition = reactionCondition;
            right = rightSide;
            Apply();
        }

        // Flashes the condition above the arrow red a few times: look, this is the condition it needs.
        public void FlashCondition()
        {
            if (label == null)
                Build();
            StopAllCoroutines();
            StartCoroutine(Flash());
        }

        private System.Collections.IEnumerator Flash()
        {
            var resting = conditionLabel.color;
            for (int i = 0; i < 3; i++)
            {
                conditionLabel.color = LabTheme.Red;
                yield return new WaitForSecondsRealtime(0.25f);
                conditionLabel.color = resting;
                yield return new WaitForSecondsRealtime(0.2f);
            }
        }

        // Lights the condition above the arrow once its tool is connected: the condition is met.
        public void SetConditionMet(bool met)
        {
            if (label == null)
                Build();
            conditionLabel.color = met ? LabTheme.Good : conditionColor;
            conditionLabel.text = string.IsNullOrEmpty(condition) ? "" : condition.ToLowerInvariant();
        }

        private void Apply()
        {
            if (label == null)
                Build();
            float size = label.fontSize;
            label.text = left;
            float leftWidth = label.GetPreferredValues(left).x;
            string conditionText = string.IsNullOrEmpty(condition) ? "" : condition.ToLowerInvariant();
            conditionLabel.text = conditionText;
            float conditionWidth = conditionText.Length > 0 ? conditionLabel.GetPreferredValues(conditionText).x : 0f;
            float gap = size * 0.35f;
            float arrowWidth = Mathf.Max(conditionWidth + size * 0.5f, size * 1.6f);
            float height = label.rectTransform.rect.height;
            // Bars sit on the text's middle line; the label is middle-aligned.
            float axis = -height * 0.5f + size * 0.06f;

            arrow.anchoredPosition = new Vector2(leftWidth + gap, 0f);
            arrow.sizeDelta = new Vector2(arrowWidth, height);
            float headSize = size * 0.42f;
            bar.rectTransform.anchoredPosition = new Vector2(0f, axis + size * 0.035f);
            bar.rectTransform.sizeDelta = new Vector2(arrowWidth - headSize * 0.5f, Mathf.Max(2f, size * 0.07f));
            head.fontSize = headSize;
            head.rectTransform.anchoredPosition = new Vector2(arrowWidth - headSize * 0.95f, axis + headSize * 0.62f);
            head.rectTransform.sizeDelta = new Vector2(headSize * 1.2f, headSize * 1.2f);
            conditionLabel.fontSize = size * 0.52f;
            conditionLabel.rectTransform.anchoredPosition = new Vector2(0f, axis + size * 0.12f + size * 0.6f);
            conditionLabel.rectTransform.sizeDelta = new Vector2(arrowWidth, size * 0.6f);

            rightLabel.text = right;
            rightLabel.rectTransform.anchoredPosition = new Vector2(leftWidth + gap + arrowWidth + gap, 0f);
            rightLabel.rectTransform.sizeDelta = new Vector2(Mathf.Max(10f, label.rectTransform.rect.width - leftWidth - arrowWidth - gap * 2f), height);
        }

        private void Build()
        {
            label = GetComponent<TMP_Text>();
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            arrow = Child("Arrow", transform);
            bar = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Place(bar.rectTransform, arrow);
            bar.color = label.color;
            bar.raycastTarget = false;
            head = Text("Head", arrow, "►", label.color, TextAlignmentOptions.Center);
            conditionLabel = Text("Condition", arrow, "", conditionColor, TextAlignmentOptions.Bottom);
            conditionLabel.fontStyle = FontStyles.Bold;
            rightLabel = Text("Right side", transform, "", label.color, TextAlignmentOptions.Left);
            rightLabel.fontSize = label.fontSize;
            rightLabel.fontStyle = label.fontStyle;
            rightLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private TMP_Text Text(string name, Transform parent, string text, Color color, TextAlignmentOptions alignment)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            Place(t.rectTransform, parent);
            t.font = label.font;
            t.color = color;
            t.alignment = alignment;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            Place(rect, parent);
            return rect;
        }

        // Every part is laid out from its parent's top-left corner.
        private static void Place(RectTransform rect, Transform parent)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
        }
    }
}

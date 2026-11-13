using TMPro;
using UnityEngine;

namespace ARChemLab
{
    // A small "SOUND ON / MUTED" pill for quiet classrooms; the choice is remembered.
    public sealed class SoundToggle : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;

        private void Start() => Refresh();

        public void Toggle()
        {
            LabAudio.Muted = !LabAudio.Muted;
            Refresh();
            LabAudio.Play(LabSound.Click);
        }

        private void Refresh()
        {
            label.text = LabAudio.Muted ? "MUTED" : "SOUND ON";
            label.color = LabAudio.Muted ? new Color(0.6f, 0.69f, 0.73f) : new Color(0.51f, 0.92f, 0.77f);
        }
    }
}

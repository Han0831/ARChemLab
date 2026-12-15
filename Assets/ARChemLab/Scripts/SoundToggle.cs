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
            label.text = LabAudio.Muted ? "Muted" : "Sound";
            label.color = LabAudio.Muted ? LabTheme.Muted : LabTheme.Ink;
        }
    }
}

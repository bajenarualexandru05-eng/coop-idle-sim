using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Small coop tile on the Farm view: coloured coop, chicken count, and a wobble while laying.</summary>
    public sealed class CoopBadgeView : MonoBehaviour
    {
        [SerializeField] private Image coopImage;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text countLabel;

        private float phase;
        private bool laying;

        public void Render(string breedName, string count, Color color, bool unlocked, bool isLaying)
        {
            if (nameLabel != null && nameLabel.text != breedName) nameLabel.text = breedName;
            if (countLabel != null && countLabel.text != count) countLabel.text = count;
            if (coopImage != null) coopImage.color = unlocked ? color : new Color(0.6f, 0.6f, 0.6f, 0.5f);
            laying = isLaying;
        }

        private void Update()
        {
            if (!laying) { transform.localRotation = Quaternion.identity; return; }
            phase += Time.unscaledDeltaTime * 6f;
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(phase) * 2.5f);
        }
    }
}

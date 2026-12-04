using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Customer order card on the Farm tab: request, progress, timer, Deliver and Rush (rewarded ad) buttons.</summary>
    public sealed class OrderCardView : MonoBehaviour
    {
        [SerializeField] private TMP_Text customerLabel;
        [SerializeField] private TMP_Text requestLabel;
        [SerializeField] private TMP_Text rewardLabel;
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private Image progressFill;
        [SerializeField] private Button deliverButton;
        [SerializeField] private TMP_Text deliverLabel;
        [SerializeField] private Button rushButton;
        [SerializeField] private TMP_Text rushLabel;

        private Action onDeliver;
        private Action onRush;

        private void Awake()
        {
            if (deliverButton != null) deliverButton.onClick.AddListener(() => onDeliver?.Invoke());
            if (rushButton != null) rushButton.onClick.AddListener(() => onRush?.Invoke());
        }

        public void Bind(Action deliver, Action rush)
        {
            onDeliver = deliver;
            onRush = rush;
        }

        public void Render(string customer, string request, string reward, string timer, float progress, bool ready, bool rushAvailable, string rushText)
        {
            Set(customerLabel, customer);
            Set(requestLabel, request);
            Set(rewardLabel, reward);
            Set(timerLabel, timer);
            if (progressFill != null) progressFill.fillAmount = Mathf.Clamp01(progress);
            if (deliverButton != null)
            {
                deliverButton.interactable = ready;
                Set(deliverLabel, ready ? "Deliver!" : "Filling...");
            }
            if (rushButton != null)
            {
                rushButton.gameObject.SetActive(!ready);
                rushButton.interactable = rushAvailable;
                Set(rushLabel, rushText);
            }
        }

        private static void Set(TMP_Text label, string value)
        {
            if (label != null && label.text != value) label.text = value;
        }
    }
}

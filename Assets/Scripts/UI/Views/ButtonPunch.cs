using UnityEngine;
using UnityEngine.EventSystems;

namespace GoldenCoop.UI
{
    /// <summary>Tiny tactile "punch" scale on press, for tap buttons. Add to any Button.</summary>
    public sealed class ButtonPunch : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] private float punch = 0.12f;
        [SerializeField] private float recoverSpeed = 10f;
        private Vector3 baseScale = Vector3.one;
        private float amount;

        private void Awake() => baseScale = transform.localScale;

        public void OnPointerDown(PointerEventData eventData) => amount = punch;

        private void Update()
        {
            if (amount <= 0f) return;
            amount = Mathf.MoveTowards(amount, 0f, Time.unscaledDeltaTime * recoverSpeed * punch);
            transform.localScale = baseScale * (1f - amount);
        }
    }
}

using GoldenCoop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Bottom tab bar: Farm, Coops & Upgrades, Prestige & Ascend, Shop. Shows "!" badges when something needs attention.</summary>
    public sealed class BottomNavigation : MonoBehaviour
    {
        [SerializeField] private Button[] tabButtons = new Button[4];
        [SerializeField] private Image[] tabBackgrounds = new Image[4];
        [SerializeField] private GameObject[] tabBadges = new GameObject[4];
        [SerializeField] private TMP_Text[] tabLabels = new TMP_Text[4];
        [SerializeField] private Color selectedColor = new Color(0.98f, 0.8f, 0.35f);
        [SerializeField] private Color normalColor = new Color(0.45f, 0.3f, 0.2f);

        private UIPanel[] tabs;
        private GameContext ctx;
        public int Current { get; private set; } = -1;

        private static readonly string[] Labels = { "Farm", "Coops", "Prestige", "Shop" };

        public void Initialize(GameContext context, UIPanel[] tabPanels)
        {
            ctx = context;
            tabs = tabPanels;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int index = i;
                if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => Select(index));
                if (i < tabLabels.Length && tabLabels[i] != null) tabLabels[i].text = Labels[i];
            }
            Select(0);
        }

        public void Select(int index)
        {
            if (tabs == null || index < 0 || index >= tabs.Length) return;
            Current = index;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                if (i == index) tabs[i].Show(); else tabs[i].Hide();
                if (i < tabBackgrounds.Length && tabBackgrounds[i] != null)
                    tabBackgrounds[i].color = i == index ? selectedColor : normalColor;
            }
        }

        public void RefreshBadges()
        {
            if (ctx == null) return;
            var s = ctx.Session;
            bool orderReady = s.State.Run.Orders.Exists(o => o.IsReady);
            bool canPrestige = s.Progression.CanPrestige || s.Progression.CanAscend;
            SetBadge(0, orderReady && Current != 0);
            SetBadge(2, canPrestige && Current != 2);
        }

        private void SetBadge(int i, bool on)
        {
            if (i < tabBadges.Length && tabBadges[i] != null && tabBadges[i].activeSelf != on) tabBadges[i].SetActive(on);
        }
    }
}

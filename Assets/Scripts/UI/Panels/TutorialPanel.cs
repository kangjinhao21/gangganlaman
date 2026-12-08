using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace Kurumi.UI
{
    /// <summary>
    /// 新手教程：一页一条规则，左右翻页，关掉之后记成"看过了"。
    /// 主菜单第一次进入时用 <see cref="ShowFirstRunHint"/> 冒一条提示。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialPanel : MonoBehaviour
    {
        private const string SeenKey = "tutorial_seen";

        private struct Page
        {
            public string title;
            public string body;
            public string art;

            public Page(string title, string body, string art)
            {
                this.title = title;
                this.body = body;
                this.art = art;
            }
        }

        private static readonly Page[] Pages =
        {
            new Page(
                "① 游戏目标",
                "喵喵手上只有一点点现金，却背着一笔还不完的债。\n\n" +
                "在还债截止日之前赚到足够的钱、把债还清，才算翻盘。\n" +
                "还不上的话……就等着破产吧。",
                "EndingCG/end_rich"),
            new Page(
                "② 股票交易",
                "低买高卖，赚差价。\n\n" +
                "每翻开一张牌，股价就会涨或跌一次。\n" +
                "买入和卖出不消耗时间，但钱是有数的——\n" +
                "砸多少、什么时候跑，自己拿主意。",
                "Character/期待开奖_透明"),
            new Page(
                "③ 事件与情报",
                "事件会改变股票涨跌的概率和幅度。\n\n" +
                "新闻、群聊、邮件、私聊都能拿到情报，\n" +
                "读完再判断这次是更可能涨还是更可能跌。\n\n" +
                "注意：消息不一定全是真的，市场也一直在变。",
                "Events/短事件/程序员惊讶图"),
            new Page(
                "④ 时间管理",
                "每天的行动时间是有限的。\n\n" +
                "翻牌、看情报、进商店、打工都要花时间，\n" +
                "只有买卖股票不花。\n\n" +
                "时间用完了就只能结算，所以别把时间花在没用的地方。",
                "Character/大赚_透明"),
            new Page(
                "⑤ 打工与道具",
                "打工来钱稳，但很花时间。\n\n" +
                "商店里可以买道具：咖啡加时间、网络和会员给情报优惠、\n" +
                "保险/杠杆/止损是投资用的，谣言鉴别器用来辨真假。\n\n" +
                "老实打工很枯燥吧？还不完的。",
                "Events/长事件/大肥鱼认真工作图"),
            new Page(
                "⑥ 每日结算",
                "一天结束时会自动卖掉你手上剩下的股票，\n" +
                "扣掉当天生活费，剩下的钱带进下一天。\n\n" +
                "几天之后，是一夜暴富还是负债累累？\n" +
                "是梭哈，还是畏畏缩缩？\n" +
                "未来想闯出怎样的喵生，看你自己了。",
                "EndingCG/end_normal"),
        };

        [Header("场景引用（生成器会自动挂）")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text pageText;
        [SerializeField] private Image artImage;
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject firstRunHint;

        private int index;

        private void Awake()
        {
            if (prevButton != null) prevButton.onClick.AddListener(() => Show(index - 1));
            if (nextButton != null) nextButton.onClick.AddListener(() => Show(index + 1));
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            SetChildrenActive(false);
        }

        private void Start()
        {
            RefreshFirstRunHint();
        }

        /// <summary>整块显隐都靠子物体，根节点始终 active，避免被引用时调用不到。</summary>
        private void SetChildrenActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }

        public void Open()
        {
            index = 0;
            SetChildrenActive(true);
            transform.SetAsLastSibling();
            Show(0);
        }

        public void Close()
        {
            SetChildrenActive(false);
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            RefreshFirstRunHint();
        }

        private void RefreshFirstRunHint()
        {
            if (firstRunHint != null)
            {
                firstRunHint.SetActive(PlayerPrefs.GetInt(SeenKey, 0) == 0);
            }
        }

        private void Show(int page)
        {
            index = Mathf.Clamp(page, 0, Pages.Length - 1);
            var data = Pages[index];

            if (titleText != null) titleText.text = data.title;
            if (bodyText != null) bodyText.text = data.body;
            if (pageText != null) pageText.text = (index + 1) + " / " + Pages.Length;

            if (artImage != null)
            {
                Sprite sprite = Resources.Load<Sprite>(data.art);
                artImage.sprite = sprite;
                artImage.enabled = sprite != null;
                artImage.preserveAspect = true;
            }

            if (prevButton != null) prevButton.interactable = index > 0;
            if (nextButton != null) nextButton.interactable = index < Pages.Length - 1;
        }
    }
}

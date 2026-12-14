using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 市场 v0.1 的原型面板：挂在地图界面的 Canvas 上，右侧一竖条。
/// 数据、规则全在 MarketSystem 里，这里只负责把数字摆出来、把点击翻译成调用。
/// 之所以先做面板再谈美术：面板能验证"打什么怪 → 什么跌 → 赚多少"这条链走不走得通，
/// 皮肤是最后一步的事。
/// </summary>
public class MarketPanel : MonoBehaviour
{
    /// <summary>面板宽度。地图那边要靠它把节点整体往左让开，不然右边缘的格子会被盖住点不到。</summary>
    public const float Width = 420f;
    private const float PanelW = Width;
    private const float PanelH = 500f;
    private const float RowGap = 96f;

    private TextMeshProUGUI titleText;
    private TextMeshProUGUI announceText;
    private TextMeshProUGUI footText;
    private TextMeshProUGUI hintText;
    private readonly System.Collections.Generic.List<Row> rows = new System.Collections.Generic.List<Row>();

    private class Row
    {
        public string assetId;
        public TextMeshProUGUI line;
    }

    /// <summary>在地图上造一块市场面板。同名旧面板会先被拆掉，反复刷地图不会叠出一摞。</summary>
    public static MarketPanel Create(Transform canvas)
    {
        if (canvas == null) return null;

        Transform old = canvas.Find("MarketPanel");
        if (old != null) Object.Destroy(old.gameObject);

        GameObject go = new GameObject("MarketPanel", typeof(RectTransform), typeof(Image), typeof(MarketPanel));
        go.transform.SetParent(canvas, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-24f, -30f);
        rt.sizeDelta = new Vector2(PanelW, PanelH);
        rt.localScale = Vector3.one;

        Image bg = go.GetComponent<Image>();
        bg.color = new Color(0.04f, 0.05f, 0.07f, 0.82f);
        bg.raycastTarget = true;   // 挡住面板后面的地图格，避免隔着面板点错格子
        UiSkin.Outline(bg, new Color(0.72f, 0.90f, 0.86f, 0.35f), 2f);

        MarketPanel panel = go.GetComponent<MarketPanel>();
        panel.Build(go.transform);
        panel.Refresh();
        return panel;
    }

    private void Build(Transform root)
    {
        titleText = UiSkin.CreateText(root, "Title", "市场", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -16f), new Vector2(PanelW - 40f, 30f), 24f, UiSkin.Mint, TextAlignmentOptions.Left);

        announceText = UiSkin.CreateText(root, "Announce", "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -50f), new Vector2(PanelW - 40f, 40f), 15f,
            new Color(0.86f, 0.82f, 0.62f, 1f), TextAlignmentOptions.Left);
        announceText.enableWordWrapping = true;

        if (!MarketSystem.Ready) return;

        System.Collections.Generic.List<MarketAsset> assets = MarketSystem.Assets;
        for (int i = 0; i < assets.Count; i++)
        {
            MarketAsset a = assets[i];
            float y = -104f - RowGap * i;

            Row row = new Row();
            row.assetId = a.id;
            row.line = UiSkin.CreateText(root, "Line_" + a.id, "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(PanelW - 40f, 26f), 17f, UiSkin.Ink, TextAlignmentOptions.Left);
            rows.Add(row);

            string id = a.id;
            Button sell = UiSkin.CreateButton(root, "Sell_" + id, "卖 1 手", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-126f, y - 36f), new Vector2(112f, 30f), 15f);
            sell.onClick.AddListener(delegate { Trade(id, 1, true); });

            Button buy = UiSkin.CreateButton(root, "Buy_" + id, "买 1 手", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y - 36f), new Vector2(112f, 30f), 15f);
            buy.onClick.AddListener(delegate { Trade(id, 1, false); });

            Button close = UiSkin.CreateButton(root, "Close_" + id, "全部平仓", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(126f, y - 36f), new Vector2(112f, 30f), 15f);
            close.onClick.AddListener(delegate { CloseAll(id); });
        }

        footText = UiSkin.CreateText(root, "Foot", "", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 54f), new Vector2(PanelW - 40f, 26f), 16f, UiSkin.Ink, TextAlignmentOptions.Left);

        hintText = UiSkin.CreateText(root, "Hint", DefaultHint, new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(PanelW - 40f, 30f), 12f, UiSkin.Dim,
            TextAlignmentOptions.Left);
        hintText.enableWordWrapping = true;
    }

    // ---------------- 交互 ----------------

    private void Trade(string id, int units, bool sell)
    {
        bool ok = sell ? MarketSystem.TrySell(id, units) : MarketSystem.TryBuy(id, units);
        if (!ok) SetHint(sell ? ExplainSell(id, units) : ExplainBuy(id));
        else SetHint(DefaultHint);
        Refresh();
    }

    private void CloseAll(string id)
    {
        if (!MarketSystem.TryClose(id)) SetHint("没有持仓，或补给点不足以买回空单");
        else SetHint(DefaultHint);
        Refresh();
    }

    private const string DefaultHint = "击败对应族群，价格下跌。超出持仓卖出即为卖空。\n空单下层开市自动买回，补给点不足时扣至 0。";

    private string ExplainBuy(string id)
    {
        MarketAsset a = MarketSystem.Find(id);
        GameManager gm = GameManager.Instance;
        if (a == null || gm == null) return "市场未开市";
        if (a.units >= MarketSystem.MaxLongUnits) return "已达持仓上限 " + MarketSystem.MaxLongUnits + " 手";
        if (gm.currentGold < a.price) return "买入 1 手需要 " + a.price + " 补给点";
        return "暂时无法买入";
    }

    private string ExplainSell(string id, int units)
    {
        MarketAsset a = MarketSystem.Find(id);
        if (a == null) return "市场未开市";
        if (a.units - units < -MarketSystem.MaxShortUnits)
            return "最多可卖空 " + MarketSystem.MaxShortUnits + " 手";
        return "暂时无法卖出";
    }

    private void SetHint(string text)
    {
        if (hintText != null) hintText.text = text;
    }

    // ---------------- 刷新 ----------------

    public void Refresh()
    {
        if (!MarketSystem.Ready)
        {
            if (titleText != null) titleText.text = "市场 · 未开市";
            return;
        }

        GameManager gm = GameManager.Instance;

        if (titleText != null)
            titleText.text = "市场 · 第 " + MarketSystem.Layer + " 层";

        if (announceText != null)
        {
            MarketAnnounce an = MarketSystem.Announce;
            announceText.text = (an != null && !string.IsNullOrEmpty(an.text)) ? ("公告：" + an.text) : "本层暂无公告";
            announceText.color = (an != null && an.deltaPct < 0)
                ? new Color(0.92f, 0.66f, 0.62f, 1f)
                : new Color(0.86f, 0.82f, 0.62f, 1f);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            MarketAsset a = MarketSystem.Find(row.assetId);
            if (a == null || row.line == null) continue;

            int drop = a.layerStartPrice > 0
                ? Mathf.RoundToInt((1f - (float)a.price / a.layerStartPrice) * 100f)
                : 0;

            string move = drop > 0 ? ("本层 -" + drop + "%") : (drop < 0 ? ("本层 +" + (-drop) + "%") : "本层持平");
            string pos;
            if (a.units == 0) pos = "空仓";
            else if (a.units > 0) pos = "多 " + a.units + " 手";
            else pos = "空 " + (-a.units) + " 手";

            row.line.text = a.name + "  " + a.price + "   " + move + "   " + pos;
            row.line.color = a.units > 0 ? UiSkin.Mint : (a.units < 0 ? new Color(0.95f, 0.72f, 0.66f, 1f) : UiSkin.Ink);
        }

        if (footText != null)
        {
            int cash = gm != null ? gm.currentGold : 0;
            int pos = MarketSystem.PositionValue();
            footText.text = "补给点 " + cash + "   持仓 " + (pos >= 0 ? "+" : "") + pos + "   净资产 " + MarketSystem.TotalEquity();
        }
    }
}

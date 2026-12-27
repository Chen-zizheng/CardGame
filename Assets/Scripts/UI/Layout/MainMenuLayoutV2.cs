using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 主菜单视觉 v2（千问4 重做样张的运行时落地版）。
// 样张目标：01-游戏开发/美术契约/cardgame/ui-port-v1/reference/after-menu.png
// 规格与逐值说明：同目录 port-spec.md。
// 启用方式：MainMenuController.Start() 里把 MainMenuLayout.Apply() 换成 MainMenuLayoutV2.Apply()。
// 原则：零新增贴图资产（全部程序化九宫格/渐变），零场景改动，文案与存档数据一字不动。
public static class MainMenuLayoutV2
{
    public const string LayoutTag = "MENU-V2-2026-12-09-hero";

    // token：与样张 render.py 逐像素对应（hex 见 port-spec.md）
    private static readonly Color Hi    = new Color(0.8745f, 0.9725f, 0.9451f, 1f); // #DFF8F1
    private static readonly Color Ac    = new Color(0.5765f, 0.9176f, 0.8588f, 1f); // #93EADB
    private static readonly Color Ink   = new Color(0.0902f, 0.0667f, 0.1490f, 1f); // #171126
    private static readonly Color Scrim = new Color(0.018f, 0.052f, 0.071f, 1f); // #0D0817
    private static Color T(float a) { return new Color(Hi.r, Hi.g, Hi.b, a); }
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    private const float X = 120f;      // 左锚列
    private const float BW = 360f;     // 按钮宽

    public static void Apply()
    {
        Debug.Log("[BuildTag] " + LayoutTag + " 主菜单 v2 版式已接管");
        GameObject panelObj = GameObject.Find("MenuPanel");
        if (panelObj == null) return;
        RectTransform pr = panelObj.GetComponent<RectTransform>();
        pr.localScale = Vector3.one;
        pr.localRotation = Quaternion.identity;
        pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one;
        pr.pivot = new Vector2(0.5f, 0.5f);
        pr.offsetMin = Vector2.zero; pr.offsetMax = Vector2.zero;
        panelObj.transform.SetAsLastSibling();   // 保证 scrim 盖在背景 RawImage 之上

        EnsureScrim(panelObj.transform);
        EnsureHero(panelObj.transform);      // 海报主视觉垫在 scrim 下面（含 scrim 之下的场景背景会被盖住）
        HideStale(panelObj.transform, new[] { "TitleRule", "SaveCaption", "InfoPanelV2" });

        bool hasSave = SaveSystem.Exists();
        StyleTitle(panelObj.transform);
        BuildChip(panelObj.transform, hasSave);

        // 层级：继续=主 / 开始=次 / 图鉴·设置=三 / 退出=纯文字
        Button continueBtn = EnsureButton(panelObj.transform, "ContinueButton", "继续游戏", -472f, 64f, Tier.Primary);
        if (continueBtn != null && hasSave)
        {
            continueBtn.onClick.RemoveAllListeners();
            continueBtn.onClick.AddListener(() =>
            {
                MainMenuController c = Object.FindObjectOfType<MainMenuController>();
                if (c != null) c.ContinueGame();
            });
        }
        if (!hasSave && continueBtn != null) continueBtn.gameObject.SetActive(false);

        Button start = FindButton("StartButton");
        if (start != null)
        {
            Restyle(start, hasSave ? -552f : -472f, hasSave ? 56f : 64f, hasSave ? Tier.Secondary : Tier.Primary);
            SetLabel(start, hasSave ? "新夜班 · 三区" : "开始夜班 · 三区", hasSave ? 16f : 20f, hasSave ? 0f : 2f, hasSave ? T(0.85f) : Ink, true);
        }
        Button codex = EnsureButton(panelObj.transform, "CodexButton", "图鉴", hasSave ? -620f : -552f, 56f, Tier.Tertiary);
        if (codex != null) { codex.onClick.RemoveAllListeners(); codex.onClick.AddListener(() => CodexPanel.Open()); }
        Button settings = FindButton("SettingsButton");
        if (settings != null) { Restyle(settings, hasSave ? -688f : -620f, 56f, Tier.Tertiary); SetLabel(settings, "设置", 16f, 12.5f, T(0.52f), false); }
        Button quit = FindButton("QuitButton");
        if (quit != null) { Restyle(quit, hasSave ? -756f : -688f, 56f, Tier.Quiet); SetLabel(quit, "退出", 16f, 12.5f, T(0.36f), false); }

        // 右侧「存档只在战斗外写」说明面板：2026-12-11 用户要求删掉。老场景里存下来的节点由 HideStale 关掉。
        BrassPlate.Menu(continueBtn,true);
        BrassPlate.Menu(start,!hasSave);
        BrassPlate.Menu(codex,false);
        BrassPlate.Menu(settings,false);
        BrassPlate.Menu(quit,false);
        StyleCredit(panelObj.transform);
    }

    private enum Tier { Primary, Secondary, Tertiary, Quiet }

    // ---------- 主视觉：双人横版海报铺满全屏，靠在 scrim 下面 ----------
    // 2026-12-09：主菜单从"程序化渐变+星空"换成《深渊培育所》主视觉，标题仍由 TMP 实时画，所以用不带字的干净图。
    private static void EnsureHero(Transform panel)
    {
        Transform t = panel.Find("MenuHeroV2");
        GameObject go;
        if (t != null) go = t.gameObject;
        else
        {
            go = new GameObject("MenuHeroV2", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
        }
        go.transform.SetSiblingIndex(0);     // 最底层：scrim 与按钮都在它上面

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();
        img.sprite = LoadMenuHero();
        img.type = Image.Type.Simple;
        img.preserveAspect = false;
        img.color = Color.white;
        img.raycastTarget = false;
        if (img.sprite == null) img.color = new Color(0.055f, 0.047f, 0.086f, 1f);   // 图没导进来时保持原来的深底，不留白

        if (img.sprite && LayeredScenery.Attach(img,true)) return;
        ShiftRain.Attach(rt, 88);
        if (go.GetComponent<FullBleedImage>() == null) go.AddComponent<FullBleedImage>();
    }

    private static Sprite heroCache;
    private static Sprite LoadMenuHero()
    {
        if (heroCache != null) return heroCache;
        const string path = "Art/UI/menu_hero";
        heroCache = Resources.Load<Sprite>(path);
        if (heroCache == null)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null)
                heroCache = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
        if (heroCache == null) Debug.LogWarning("[主菜单v2] 主视觉没读到：Resources/" + path + "（检查导入设置 Texture Type=Sprite）");
        else Debug.Log("[主菜单v2] 主视觉 OK：" + heroCache.name + " " + (int)heroCache.rect.width + "x" + (int)heroCache.rect.height);
        return heroCache;
    }

    // ---------- 背景 scrim：左→右 + 底部渐变，替代样张里那块暗圆盘的作用 ----------
    private static void EnsureScrim(Transform panel)
    {
        Transform t = panel.Find("MenuScrimV2");
        GameObject go;
        if (t != null) go = t.gameObject;
        else
        {
            go = new GameObject("MenuScrimV2", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            go.transform.SetAsFirstSibling();
        }
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.sprite = ScrimSprite();
        img.type = Image.Type.Simple;
        img.color = Color.white;
        img.raycastTarget = false;
    }

    private static Sprite scrimCache;
    private static Sprite ScrimSprite()
    {
        if (scrimCache != null) return scrimCache;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            // 图像行 y=0 在底部：底部渐变 ay 在 v>0.80 处升起
            float v = y / (float)(n - 1);
            float ay = Mathf.Clamp01((v - 0.80f) / 0.20f) * 0.54f;
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)(n - 1);
                float ax = u < 0.30f ? Mathf.Lerp(0.94f, 0.70f, u / 0.30f)
                         : u < 0.52f ? Mathf.Lerp(0.70f, 0.20f, (u - 0.30f) / 0.22f)
                         : u < 0.70f ? Mathf.Lerp(0.20f, 0f, (u - 0.52f) / 0.18f) : 0f;
                // 只收暗外缘，保留玻璃后的表情和掌心的光。
                float ar = u > 0.86f ? Mathf.Clamp01((u - 0.86f) / 0.14f) * 0.32f : 0f;
                float a = Mathf.Max(ax, Mathf.Max(ay, ar));
                px[y * n + x] = new Color(Scrim.r, Scrim.g, Scrim.b, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        scrimCache = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return scrimCache;
    }

    // ---------- 标题锁up：kicker / 主标题，左对齐（2026-12-09 定名《深渊培育所》，删掉副标题介绍行） ----------
    private static void StyleTitle(Transform panel)
    {
        TextMeshProUGUI kicker = EnsureText(panel, "TitleKicker",
            "夜班记录   /   处置科 <color=#93EADB>CT-09</color>", 17f, T(0.88f), 14f);
        Place(kicker.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(X, -150f), new Vector2(700f, 20f));

        GameObject titleObj = GameObject.Find("TitleText");
        if (titleObj != null)
        {
            TextMeshProUGUI t = titleObj.GetComponent<TextMeshProUGUI>();
            if (t != null)
            {
                t.text = "深渊培育所";
                t.fontSize = 84f; t.fontStyle = FontStyles.Bold;
                t.enableAutoSizing = false;
                t.alignment = TextAlignmentOptions.TopLeft;
                t.color = T(1f);
                t.characterSpacing = 4f;
                t.raycastTarget = false;
            }
            Place(titleObj.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(X, -196f), new Vector2(600f, 100f));
            // 标题柔光：复用工程已有的径向软贴图（样张是 blur30，运行时用软贴图近似）
            Transform g = panel.Find("TitleGlowV2");
            GameObject ggo;
            if (g != null) ggo = g.gameObject;
            else { ggo = new GameObject("TitleGlowV2", typeof(RectTransform), typeof(Image)); ggo.transform.SetParent(panel, false); }
            RectTransform gr = ggo.GetComponent<RectTransform>();
            gr.anchorMin = new Vector2(0f, 1f); gr.anchorMax = new Vector2(0f, 1f); gr.pivot = new Vector2(0.5f, 0.5f);
            gr.anchoredPosition = new Vector2(X + 182f, -232f);
            gr.sizeDelta = new Vector2(470f, 160f);
            Image gi = ggo.GetComponent<Image>();
            gi.sprite = CardMotes.SoftSprite();
            gi.type = Image.Type.Simple;
            gi.color = new Color(Ac.r, Ac.g, Ac.b, 0.27f);
            gi.raycastTarget = false;
            ggo.transform.SetSiblingIndex(titleObj.transform.GetSiblingIndex());
        }

        TextMeshProUGUI sub = EnsureText(panel, "TitleSub", "交 班    /    雨停之前，带它们上去。", 21f, new Color32(246,205,142,255), 3f);
        sub.gameObject.SetActive(true);
        sub.alignment = TextAlignmentOptions.Left;
        Place(sub.rectTransform, new Vector2(0f,1f), new Vector2(0f,1f), new Vector2(X + 4f,-302f), new Vector2(670f,34f));
    }

    // ---------- 存档 chip + HP 微条（数据仍来自 SaveSystem.Peek） ----------
    private static void BuildChip(Transform panel, bool hasSave)
    {
        Transform old = panel.Find("SaveChipV2");
        if (old != null) { old.gameObject.SetActive(hasSave); if (!hasSave) return; }
        else
        {
            if (!hasSave) return;
            GameObject go = new GameObject("SaveChipV2", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            old = go.transform;
        }
        Place(old.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(X, -352f), new Vector2(400f, 80f));
        UiSkin.Frame(old.GetComponent<Image>(), T(0.06f), Clear, 0, 12);
        old.GetComponent<Image>().raycastTarget = false;

        SaveFile f = SaveSystem.Peek();
        string who = f == null || string.IsNullOrEmpty(f.characterName) ? "处置员" : f.characterName;
        int stage = f == null ? 1 : Mathf.Max(1, f.stageIndex);
        int hp = f == null ? 0 : f.hp;
        int maxHp = f == null ? 1 : Mathf.Max(1, f.maxHp);
        int cards = f == null || f.deck == null ? 0 : f.deck.Count;

        TextMeshProUGUI cap = EnsureText(old, "ChipCaption", f == null ? "存档异常 · 点击继续查看说明" : (SaveSystem.UsingBackup ? "备用存档 · " : "上次存档 · ") + who + " · 第 " + stage + " 层", 13f, T(0.72f), 0f);
        Place(cap.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(360f, 20f));

        Transform track = old.Find("HpTrack");
        if (track == null)
        {
            GameObject tgo = new GameObject("HpTrack", typeof(RectTransform), typeof(Image));
            tgo.transform.SetParent(old, false);
            track = tgo.transform;
        }
        Place(track.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -52f), new Vector2(160f, 4f));
        track.GetComponent<Image>().sprite = null;
        track.GetComponent<Image>().color = T(0.12f);
        track.GetComponent<Image>().raycastTarget = false;

        Transform fill = track.Find("HpFill");
        if (fill == null)
        {
            GameObject fgo = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
            fgo.transform.SetParent(track, false);
            fill = fgo.transform;
        }
        float ratio = Mathf.Clamp01(hp / (float)maxHp);
        Place(fill.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(160f * ratio, 4f));
        fill.GetComponent<Image>().sprite = null;
        fill.GetComponent<Image>().color = Ac;
        fill.GetComponent<Image>().raycastTarget = false;

        TextMeshProUGUI hpText = EnsureText(old, "ChipHp", "HP " + hp + "/" + maxHp, 12f, T(0.72f), 0f);
        Place(hpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(192f, -46f), new Vector2(100f, 18f));
        TextMeshProUGUI deck = EnsureText(old, "ChipDeck", cards + " 张牌", 12f, T(0.52f), 0f);
        Place(deck.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(280f, -46f), new Vector2(100f, 18f));
    }

    // ---------- 按钮四级 ----------
    private static Button FindButton(string name)
    {
        GameObject go = GameObject.Find(name);
        return go == null ? null : go.GetComponent<Button>();
    }

    private static Button EnsureButton(Transform panel, string name, string label, float y, float h, Tier tier)
    {
        Button btn = FindButton(name);
        if (btn == null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(panel, false);
            btn = go.GetComponent<Button>();
            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(go.transform, false);
            TextMeshProUGUI lt = labelObj.GetComponent<TextMeshProUGUI>();
            lt.text = label; lt.raycastTarget = false;
            RectTransform lrt = labelObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            btn.targetGraphic = go.GetComponent<Image>();
            btn.transition = Selectable.Transition.ColorTint;
        }
        btn.gameObject.SetActive(true);
        Restyle(btn, y, h, tier);
        if (tier == Tier.Primary) SetLabel(btn, label, 20f, 2f, Ink, true);
        else if (tier == Tier.Secondary) SetLabel(btn, label, 16f, 0f, T(0.85f), true);
        else SetLabel(btn, label, 16f, 12.5f, T(0.52f), false);
        return btn;
    }

    private static void Restyle(Button btn, float y, float h, Tier tier)
    {
        Place(btn.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(X, y), new Vector2(BW, h));
        Image img = btn.GetComponent<Image>();
        ColorBlock cb = btn.colors;
        cb.fadeDuration = 0.08f;
        cb.colorMultiplier = 1f;
        cb.normalColor = Color.white;
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(1f, 1f, 1f, 0.30f);
        if (tier == Tier.Primary)
        {
            UiSkin.Frame(img, Ac, Clear, 0, 12);
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.86f, 0.92f, 0.91f, 1f);

        }
        else if (tier == Tier.Secondary)
        {
            UiSkin.Frame(img, T(0.06f), Clear, 0, 12);
            cb.highlightedColor = new Color(1.67f, 1.67f, 1.67f, 1.67f);
            cb.pressedColor = new Color(0.80f, 0.85f, 0.85f, 1f);
        }
        else if (tier == Tier.Tertiary)
        {
            UiSkin.Frame(img, T(0.03f), Clear, 0, 12);
            cb.highlightedColor = new Color(2f, 2f, 2f, 2f);
            cb.pressedColor = new Color(0.80f, 0.85f, 0.85f, 1f);
        }
        else
        {
            img.sprite = null;
            img.color = Clear;   // 纯文字按钮：底透明，ColorTint 作用在文字上
            cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1.4f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            TextMeshProUGUI lt = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lt != null) btn.targetGraphic = lt;
        }
        btn.colors = cb;

    }

    private static void SetLabel(Button btn, string text, float size, float spacing, Color color, bool bold)
    {
        TextMeshProUGUI lt = btn.GetComponentInChildren<TextMeshProUGUI>();
        if (lt == null) return;
        lt.text = text;
        lt.fontSize = size;
        lt.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        lt.enableAutoSizing = false;
        lt.alignment = TextAlignmentOptions.Center;
        lt.verticalAlignment = VerticalAlignmentOptions.Middle;
        lt.characterSpacing = spacing;
        lt.color = color;
        lt.raycastTarget = false;
    }

    // 主按钮底下那圈柔光（样张 blur26 alpha80 → 软贴图近似）
    private static void EnsureGlow(Transform btn)
    {
        Transform g = btn.Find("GlowV2");
        GameObject go;
        if (g != null) go = g.gameObject;
        else { go = new GameObject("GlowV2", typeof(RectTransform), typeof(Image)); go.transform.SetParent(btn, false); }
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -8f);
        rt.sizeDelta = new Vector2(BW + 90f, 64f + 70f);
        Image img = go.GetComponent<Image>();
        img.sprite = CardMotes.SoftSprite();
        img.type = Image.Type.Simple;
        img.color = new Color(Ac.r, Ac.g, Ac.b, 0.31f);
        img.raycastTarget = false;
        go.transform.SetAsFirstSibling();
    }

    // focus 环：键盘/手柄选中时才亮（样张是 blur2 的薄荷环，运行时用 2px 环近似）
    private static void EnsureFocusRing(Button btn)
    {
        if (btn.GetComponent<MenuFocusRingV2>() != null) return;
        GameObject go = new GameObject("FocusRingV2", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(btn.transform, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(-3f, -3f); rt.offsetMax = new Vector2(3f, 3f);
        Image img = go.GetComponent<Image>();
        UiSkin.Frame(img, Clear, new Color(Ac.r, Ac.g, Ac.b, 0.35f), 2, 15);
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        MenuFocusRingV2 ring = btn.gameObject.AddComponent<MenuFocusRingV2>();
        ring.ring = img;
        go.transform.SetAsFirstSibling();
    }

    private static void StyleCredit(Transform panel)
    {
        TextMeshProUGUI credit = EnsureText(panel, "CreditLine", "v"+Application.version+"   长夜 · 美术致谢 game-icons.net (CC BY 3.0)", 12f, T(0.36f), 4.2f);
        Place(credit.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(X, 36f), new Vector2(900f, 20f));
    }

    // ---------- 小工具 ----------
    private static TextMeshProUGUI EnsureText(Transform parent, string name, string content, float size, Color color, float spacing)
    {
        Transform t = parent.Find(name);
        TextMeshProUGUI tmp;
        if (t != null) tmp = t.GetComponent<TextMeshProUGUI>();
        else
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            tmp = go.GetComponent<TextMeshProUGUI>();
        }
        if (tmp == null) return null;
        tmp.text = content;
        tmp.fontSize = size;
        tmp.enableAutoSizing = false;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.color = color;
        tmp.characterSpacing = spacing;
        tmp.raycastTarget = false;
        return tmp;
    }

    // pivot 恒取 amax：左列=(0,1)、底左=(0,0)、右侧栏=(1,0.5)，与全部调用点一致
    private static void Place(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size)
    {
        if (rt == null) return;
        rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = amax;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
    }

    private static void HideStale(Transform panel, string[] names)
    {
        foreach (string n in names)
        {
            Transform t = panel.Find(n);
            if (t != null) t.gameObject.SetActive(false);
        }
    }
}

/// <summary>focus 环亮度跟随 EventSystem 当前选中物体，指数逼近，不用补间。</summary>
public class MenuFocusRingV2 : MonoBehaviour
{
    public Image ring;
    private float current;
    private void Update()
    {
        EventSystem es = EventSystem.current;
        bool sel = es != null && es.currentSelectedGameObject == gameObject;
        current = Mathf.Lerp(current, sel ? 1f : 0f, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        if (ring != null) ring.color = new Color(1f, 1f, 1f, current);
    }
}

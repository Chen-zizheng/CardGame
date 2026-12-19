using CardCombat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 选人屏视觉 v2（千问4 重做样张的运行时落地版）。
// 样张目标：01-游戏开发/美术契约/cardgame/ui-port-v1/reference-select/after-select.png
// 规格与逐值说明：同目录 select-port-spec.md。
// 启用方式：CharacterSelectController.Start() 里把 CharacterSelectLayout.Apply(...) 换成 CharacterSelectLayoutV2.Apply(...)。
// 原则：零新增贴图资产（程序化九宫格/渐变）、零场景改动、文案一律取运行时权威源（CharacterCopy / CharacterData / TalentLibrary）。
public static class CharacterSelectLayoutV2
{
    public const string LayoutTag = "SELECT-V2-2026-12-10-highlight";

    // token：与样张 render_select.py 逐像素对应
    private static readonly Color Hi    = new Color(0.8745f, 0.9725f, 0.9451f, 1f); // #DFF8F1
    private static readonly Color Ac    = new Color(0.5765f, 0.9176f, 0.8588f, 1f); // #93EADB
    private static readonly Color Ink   = new Color(0.018f, 0.054f, 0.073f, 1f); // #171126
    private static Color T(float a) { return new Color(Hi.r, Hi.g, Hi.b, a); }
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    private const float CardW = 500f;
    private const float CardH = 768f;
    // 2026-12-08 全出血海报卡：立绘铺满整张卡（原来只有 430 高的窗口），文字压在底部渐变上。
    // 回滚：把 FullBleed 改回 false 即可恢复 430 高的窗口版式。
    private const bool FullBleed = true;
    private const float ArtH = FullBleed ? CardH : 430f;
    private const float X1 = 736f;
    private const float X2 = 1280f;
    private const float CY = -156f;
    // 全出血海报卡底部渐隐高度：只覆盖名字/被动/bio/初始本能这一段，人物上半身保持原亮度
    private const float FadeH = 270f;

    public static void Apply(CharacterData warrior, CharacterData ranger)
    {
        Debug.Log("[BuildTag] " + LayoutTag + " 选人屏 v2 版式已接管");

        GameObject title = GameObject.Find("TitleText");
        if (title != null)
        {
            TextMeshProUGUI t = title.GetComponent<TextMeshProUGUI>();
            if (t != null)
            {
                t.text = "选择处置员";
                t.fontSize = 69f; t.fontStyle = FontStyles.Bold;
                t.enableAutoSizing = false;
                t.alignment = TextAlignmentOptions.TopLeft;
                t.color = T(1f);
                t.characterSpacing = 6.25f;   // 样张 track5 / 80f * 100，实机校准项
                t.raycastTarget = false;
            }
            Place(title.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -269f), new Vector2(700f, 110f));
            // 标题柔光：复用工程径向软贴图（样张 blur30 的近似）
            Transform g = title.transform.parent != null ? title.transform.parent.Find("SelectTitleGlowV2") : null;
            GameObject ggo;
            if (g != null) ggo = g.gameObject;
            else { ggo = new GameObject("SelectTitleGlowV2", typeof(RectTransform), typeof(Image)); ggo.transform.SetParent(title.transform.parent, false); }
            RectTransform gr = ggo.GetComponent<RectTransform>();
            gr.anchorMin = new Vector2(0f, 1f); gr.anchorMax = new Vector2(0f, 1f); gr.pivot = new Vector2(0.5f, 0.5f);
            gr.anchoredPosition = new Vector2(X1 + 170f, -166f);
            gr.sizeDelta = new Vector2(420f, 150f);
            Image gi = ggo.GetComponent<Image>();
            gi.sprite = CardMotes.SoftSprite();
            gi.type = Image.Type.Simple;
            gi.color = new Color(Ac.r, Ac.g, Ac.b, 0.27f);
            gi.raycastTarget = false;
            ggo.transform.SetSiblingIndex(title.transform.GetSiblingIndex());
        }

        GameObject background = GameObject.Find("background");
        if (background != null)
        {
            RectTransform rt = background.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            }
            Image img = background.GetComponent<Image>();
            if (img != null) img.color = new Color(1f, 1f, 1f, 0f);
        }

        // 与 v1 同：场景容器带 HorizontalLayoutGroup 会改写卡坐标，必须搬进满屏无 LayoutGroup 的根
        RectTransform root = EnsureSelectRoot();
        if (root == null) { Debug.LogWarning("[选人v2] 没找到 Canvas，卡会留在场景原容器里"); return; }
        var backdrop = new GameObject("RosterBackdrop", typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        backdrop.rectTransform.SetParent(root,false);
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
        backdrop.sprite = UiSkin.LoadSprite("Art/select_bg");
        backdrop.color = new Color(.21f,.31f,.34f,1f);
        backdrop.raycastTarget = false;
        backdrop.transform.SetAsFirstSibling();
        backdrop.gameObject.AddComponent<FullBleedImage>();
        ShiftRain.Attach(backdrop.rectTransform,50);
        if (title != null) title.transform.SetParent(root,false);
        RosterLine(root,"RosterIndex","CT-09    /    夜班交接",199f,22f,Ac);
        RosterLine(root,"RosterCall","十层来了一张请假条。\n谁去接这个班？",412f,30f,T(.98f));
        RosterLine(root,"RosterA","清道夫    /    格挡回收，攒够再反击。",610f,23f,new Color32(255,209,144,255));
        RosterLine(root,"RosterB","解剖师    /    连打短牌，抢在对方前面。",676f,23f,Ac);
        RosterLine(root,"RosterTip","点击右侧肖像出发",862f,20f,T(.75f));
        Reparent(root, "WarriorButton");
        Reparent(root, "RangerButton");
        Transform staleHint = root.Find("SelectHint");
        if (staleHint != null) Object.Destroy(staleHint.gameObject);
        foreach (string cardName in new[] { "WarriorButton", "RangerButton" })
        {
            Transform c = root.Find(cardName);
            Transform staleTag = c != null ? c.Find("Tagline") : null;
            if (staleTag != null) Object.Destroy(staleTag.gameObject);
        }

        // 背景走 SceneBackdrop（CharacterSelectScene -> Art/select_bg），这里不再另挂一层
        StyleCard("WarriorButton", warrior, X1);
        StyleCard("RangerButton", ranger, X2);

        EnsureCardAura(root, "WarriorButton", new Color(Ac.r, Ac.g, Ac.b, 0.17f));
        EnsureCardAura(root, "RangerButton", new Color(0.76f, 0.86f, 0.55f, 0.14f));
    }

    private static void RosterLine(Transform root,string id,string copy,float top,float size,Color color)
    {
        var line = EnsureText(root,id,copy,size,color,2f);
        line.lineSpacing=18;
        Place(line.rectTransform,new Vector2(0,1),new Vector2(0,1),new Vector2(120,-top),new Vector2(593,130));
    }

    private static void StyleCard(string name, CharacterData data, float x)
    {
        GameObject go = GameObject.Find(name);
        if (go == null) return;
        RectTransform rt = go.GetComponent<RectTransform>();
        Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, CY), new Vector2(CardW, CardH));

        // 零边框实心暗石板（样张 .94；busy 背景上玻璃会透底，故实心）
        Image slab = go.GetComponent<Image>();
        if (slab != null) UiSkin.Frame(slab, new Color(Ink.r, Ink.g, Ink.b, 0.94f), Clear, 0, 12);

        Button btn = go.GetComponent<Button>();
        if (btn != null)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.selectedColor = Color.white;
            cb.highlightedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            cb.pressedColor = new Color(0.92f, 0.94f, 0.94f, 1f);
            cb.disabledColor = new Color(1f, 1f, 1f, 0.30f);
            cb.fadeDuration = 0.08f;
            cb.colorMultiplier = 1f;
            btn.colors = cb;
            btn.transition = Selectable.Transition.ColorTint;
        }

        // 没贴图的灰底 Image 压透明；v1 的 TextPlate/Divider 在 v2 里不需要（石板已实心、零边框原则）
        foreach (Image child in go.GetComponentsInChildren<Image>(true))
        {
            if (child == slab) continue;
            string n = child.gameObject.name;
            if (n == "ArtFrame" || n == "Portrait" || n == "Plate" || n == "KindEdge" || n == "InstinctPlate" || n == "NameGlow" || n == "ArtFadeV2" || n == "FocusRingV2") continue;
            if (child.sprite == null || n == "TextPlate" || n == "Divider" || n == "Scrim") child.color = Clear;
        }

        BrassPlate.Fit(btn,new Color32(11,28,33,255),name=="WarriorButton"?
            new Color32(228,179,114,255):new Color32(122,215,193,255));
        BuildArt(go.transform, data);
        BuildNameGlow(go.transform);

        // 场景原有 TMP：DescText=被动说明，PickHint=底部提示，其余=名字
        foreach (TextMeshProUGUI text in go.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            string n = text.gameObject.name;
            if (n == "DescText")
            {
                text.text = data != null ? (data.passiveDesc ?? "") : "";
                text.fontSize = 17f; text.enableAutoSizing = false;
                text.enableWordWrapping = true;
                text.lineSpacing = 7f;   // 目标 lh20，实机校准项
                text.alignment = TextAlignmentOptions.TopLeft;
                text.color = T(0.85f);
                text.fontStyle = FontStyles.Normal;
                text.characterSpacing = 0f;
                Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -565f), new Vector2(440f, 60f));
            }
            else if (n == "PickHint")
            {
                text.fontSize = 12f; text.enableAutoSizing = false;
                text.alignment = TextAlignmentOptions.Center;
                text.color = T(0.52f);
                Place(text.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(440f, 18f));
            }
            else if (n == "BioText" || n == "PassiveLabel" || n == "Kicker" || n == "InstinctName" || n == "InstinctDesc") continue;
            else
            {
                if (data != null && !string.IsNullOrEmpty(data.characterName)) text.text = data.characterName;
                text.fontSize = 32f; text.fontStyle = FontStyles.Bold;
                text.enableAutoSizing = false;
                text.alignment = TextAlignmentOptions.TopLeft;
                text.color = T(1f);
                text.characterSpacing = 6.25f;   // track2 / 32f * 100
                text.outlineWidth = 0f;
                text.raycastTarget = false;
                Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -392f), new Vector2(440f, 44f));
            }
        }

        TextMeshProUGUI label = EnsureText(go.transform, "PassiveLabel",
            "被动 · " + (data != null && !string.IsNullOrEmpty(data.passiveName) ? data.passiveName : "无"),
            15f, Ac, 4f);
        Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -538f), new Vector2(440f, 18f));

        TextMeshProUGUI bio = EnsureText(go.transform, "BioText", CharacterCopy.Bio(data), 17f, T(0.95f), 0f);
        bio.enableWordWrapping = true;
        bio.lineSpacing = 9f;   // 目标 lh22，实机校准项
        Place(bio.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -452f), new Vector2(440f, 66f));

        BuildInstinct(go.transform, data);
        BuildHoverAndFocus(go, btn);
        CardMotes.Attach(rt, CardW, CardH);
    }

    // 立绘：铺满再裁（RectMask2D），底部 70px 渐隐接石板
    private static void BuildArt(Transform card, CharacterData data)
    {
        Transform frame = card.Find("ArtFrame");
        if (frame == null)
        {
            GameObject obj = new GameObject("ArtFrame", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            obj.transform.SetParent(card, false);
            obj.transform.SetAsFirstSibling();
            frame = obj.transform;
        }
        if (frame.GetComponent<RectMask2D>() == null) frame.gameObject.AddComponent<RectMask2D>();
        RectTransform frt = frame.GetComponent<RectTransform>();
        frt.anchorMin = new Vector2(0f, 1f); frt.anchorMax = new Vector2(1f, 1f); frt.pivot = new Vector2(0.5f, 1f);
        frt.offsetMin = new Vector2(0f, -ArtH); frt.offsetMax = Vector2.zero;
        Image frameImg = frame.GetComponent<Image>();
        if (frameImg != null) { frameImg.color = Clear; frameImg.raycastTarget = false; }

        Transform plate = frame.Find("Plate");
        if (plate == null)
        {
            GameObject obj = new GameObject("Plate", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(frame, false);
            plate = obj.transform;
        }
        RectTransform plt = plate.GetComponent<RectTransform>();
        plt.anchorMin = Vector2.zero; plt.anchorMax = Vector2.one; plt.pivot = new Vector2(0.5f, 0.5f);
        plt.offsetMin = Vector2.zero; plt.offsetMax = Vector2.zero;
        Image plateImg = plate.GetComponent<Image>();
        if (plateImg != null)
        {
            Sprite plateSprite = UiSkin.LoadSprite("Art/portrait_plate");
            plateImg.sprite = plateSprite;
            plateImg.type = Image.Type.Simple;
            plateImg.color = plateSprite != null ? new Color(1f, 1f, 1f, 0.95f) : Clear;
            plateImg.raycastTarget = false;
        }
        plate.SetSiblingIndex(0);

        Transform portrait = frame.Find("Portrait");
        if (portrait == null)
        {
            GameObject obj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(frame, false);
            portrait = obj.transform;
        }
        Sprite sprite = PlayerArt.Select(data);
        if (sprite == null && data != null) sprite = data.battleSprite != null ? data.battleSprite : data.characterSprite;
        Debug.Log("[选人v2] 卡面贴图：" + (sprite != null ? sprite.name + " " + (int)sprite.rect.width + "x" + (int)sprite.rect.height : "null"));
        Image img = portrait.GetComponent<Image>();
        if (img != null)
        {
            img.sprite = sprite;
            img.preserveAspect = true;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            img.color = Color.white;
        }
        Vector2 size = new Vector2(CardW, ArtH);
        if (sprite != null && sprite.rect.height > 1f)
        {
            float aspect = sprite.rect.width / sprite.rect.height;
            if (aspect > CardW / ArtH) size = new Vector2(ArtH * aspect, ArtH);
            else size = new Vector2(CardW, CardW / aspect);
        }
        RectTransform prt = portrait.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.5f, 0.5f); prt.anchorMax = new Vector2(0.5f, 0.5f); prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = size; prt.anchoredPosition = Vector2.zero; prt.localScale = Vector3.one;
        portrait.SetAsLastSibling();

        // 底部渐隐（样张 70px fade → 程序化竖直渐变）
        Transform fade = frame.Find("ArtFadeV2");
        if (fade == null)
        {
            GameObject obj = new GameObject("ArtFadeV2", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(frame, false);
            fade = obj.transform;
        }
        RectTransform fdrt = fade.GetComponent<RectTransform>();
        fdrt.anchorMin = new Vector2(0f, 0f); fdrt.anchorMax = new Vector2(1f, 0f); fdrt.pivot = new Vector2(0.5f, 0f);
        fdrt.offsetMin = new Vector2(0f, 0f);
        fdrt.offsetMax = new Vector2(0f, FullBleed ? FadeH : 70f);   // 只压文字所在的下半段；730 会把人物脸也吃掉一半（2026-12-09 返工）
        Image fi = fade.GetComponent<Image>();
        fi.sprite = FadeSprite();
        fi.type = Image.Type.Simple;
        fi.color = Color.white;
        fi.raycastTarget = false;
        fade.SetAsLastSibling();

        // 文案底板：只压「名字→初始本能」这块，不再用整卡长渐变把人物压黑
        Transform copy = card.Find("CopyPlateV2");
        if (copy == null)
        {
            GameObject cobj = new GameObject("CopyPlateV2", typeof(RectTransform), typeof(Image));
            cobj.transform.SetParent(card, false);
            copy = cobj.transform;
        }
        Place(copy.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -370f), new Vector2(476f, 390f));
        Image copyImg = copy.GetComponent<Image>();
        UiSkin.Frame(copyImg, new Color(Ink.r, Ink.g, Ink.b, 0.88f), new Color(0.56f, 0.66f, 0.66f, 0.20f), 1, 14);
        copyImg.raycastTarget = false;
        copy.SetSiblingIndex(frame.GetSiblingIndex() + 1);   // 在 ArtFrame 之上、文字之下
    }

    private static Sprite fadeCache;
    private static Sprite FadeSprite()
    {
        if (fadeCache != null) return fadeCache;
        const int w = 8, h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);          // 0=底 1=顶
            float a = (FullBleed ? 0.99f : 0.92f) * Mathf.Pow(1f - v, FullBleed ? 0.55f : 1f);   // 幂次越小、越早压暗，保证海报卡上的白字可读
            for (int x = 0; x < w; x++) px[y * w + x] = new Color(Ink.r, Ink.g, Ink.b, a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        fadeCache = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return fadeCache;
    }

    private static void BuildNameGlow(Transform card)
    {
        Transform glow = card.Find("NameGlow");
        if (glow == null)
        {
            GameObject obj = new GameObject("NameGlow", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(card, false);
            glow = obj.transform;
        }
        RectTransform rt = glow.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(164f, -413f);
        rt.sizeDelta = new Vector2(330f, 110f);
        Image img = glow.GetComponent<Image>();
        img.sprite = CardMotes.SoftSprite();
        img.type = Image.Type.Simple;
        img.color = new Color(Ac.r, Ac.g, Ac.b, 0.16f);
        img.raycastTarget = false;
        glow.SetSiblingIndex(1);
    }

    // 初始本能 chip：零边框 surface .08，文案逐字取 TalentLibrary（不做 Replace）
    private static void BuildInstinct(Transform card, CharacterData data)
    {
        if (data == null) return;
        int owner = data.passiveSkill == PassiveSkillType.Dissector_Tempo ? TalentLibrary.Dissector : TalentLibrary.Sweeper;
        TalentDef starter = TalentLibrary.StarterFor(owner);

        Transform plate = card.Find("InstinctPlate");
        if (plate == null)
        {
            GameObject obj = new GameObject("InstinctPlate", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(card, false);
            plate = obj.transform;
        }
        Place(plate.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -654f), new Vector2(440f, 84f));
        Image img = plate.GetComponent<Image>();
        UiSkin.Frame(img, T(0.08f), Clear, 0, 12);
        img.raycastTarget = false;

        Transform iconT = plate.Find("Icon");
        if (iconT == null)
        {
            GameObject obj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(plate, false);
            iconT = obj.transform;
        }
        Place(iconT.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -30f), new Vector2(24f, 24f));
        Image icon = iconT.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.sprite = starter != null ? UiSkin.LoadSprite("Art/Talents/" + starter.Icon) : null;
        icon.color = icon.sprite != null ? Color.white : Clear;

        TextMeshProUGUI kick = EnsureText(plate, "Kicker", "初始本能", 15f, Ac, 4f);
        Place(kick.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -14f), new Vector2(360f, 16f));
        TextMeshProUGUI iname = EnsureText(plate, "InstinctName", starter != null ? starter.Name : "无", 16f, T(1f), 0f);
        iname.fontStyle = FontStyles.Bold;
        Place(iname.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -32f), new Vector2(360f, 22f));
        TextMeshProUGUI idesc = EnsureText(plate, "InstinctDesc", starter != null ? starter.Desc : "", 15f, T(.92f), 0f);
        idesc.enableWordWrapping = false;
        idesc.overflowMode = TextOverflowModes.Ellipsis;
        Place(idesc.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -56f), new Vector2(364f, 16f));
        plate.SetAsLastSibling();
    }

    // hover：提亮(ColorTint)+淡环 .35，不放大（样张决策）；focus：薄荷环 .90 + 名字变薄荷
    private static void BuildHoverAndFocus(GameObject card, Button btn)
    {
        CharacterCardHover hover = card.GetComponent<CharacterCardHover>();
        if (hover == null) hover = card.AddComponent<CharacterCardHover>();
        hover.card = card.GetComponent<RectTransform>();
        hover.scaleAmount = 0f;
        hover.edgeAlpha = 0.35f;
        Transform hintT = card.transform.Find("PickHint");
        hover.hint = hintT != null ? hintT.GetComponent<TextMeshProUGUI>() : null;

        Transform edgeT = card.transform.Find("KindEdge");
        if (edgeT == null)
        {
            GameObject edgeObj = new GameObject("KindEdge", typeof(RectTransform), typeof(Image));
            edgeObj.transform.SetParent(card.transform, false);
            edgeT = edgeObj.transform;
        }
        RectTransform ert = edgeT.GetComponent<RectTransform>();
        ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one; ert.pivot = new Vector2(0.5f, 0.5f);
        ert.offsetMin = new Vector2(-5f, -5f); ert.offsetMax = new Vector2(5f, 5f);
        Image edge = edgeT.GetComponent<Image>();
        UiSkin.Frame(edge, Clear, new Color(Ac.r, Ac.g, Ac.b, 1f), 2, 16);
        edge.raycastTarget = false;
        edge.color = Clear;
        edgeT.SetAsFirstSibling();
        hover.edge = edge;

        if (card.GetComponent<SelectFocusRingV2>() == null)
        {
            GameObject go = new GameObject("FocusRingV2", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(card.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-5f, -5f); rt.offsetMax = new Vector2(5f, 5f);
            Image img = go.GetComponent<Image>();
            UiSkin.Frame(img, Clear, new Color(Ac.r, Ac.g, Ac.b, 0.90f), 2, 16);
            img.raycastTarget = false;
            img.color = Clear;
            SelectFocusRingV2 ring = card.AddComponent<SelectFocusRingV2>();
            ring.ring = img;
            foreach (TextMeshProUGUI t in card.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                string n = t.gameObject.name;
                if (n != "DescText" && n != "PickHint" && n != "BioText" && n != "PassiveLabel" && n != "Kicker" && n != "InstinctName" && n != "InstinctDesc")
                { ring.nameText = t; break; }
            }
            go.transform.SetAsFirstSibling();
        }
    }

    // ---------- 小工具（与 MainMenuLayoutV2 同约定） ----------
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

    private static void Place(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size)
    {
        if (rt == null) return;
        rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = amax;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
    }

    // 卡片背后的光晕：径向软图，衬在卡板后面，给海报卡一点「打光」氛围
    private static void EnsureCardAura(RectTransform root, string cardName, Color tint)
    {
        if (root == null) return;
        Transform card = root.Find(cardName);
        if (card == null) return;
        string auraName = cardName + "_Aura";
        Transform existing = root.Find(auraName);
        GameObject go;
        if (existing != null) go = existing.gameObject;
        else
        {
            go = new GameObject(auraName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
        }
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
        float cardX = cardName == "WarriorButton" ? X1 : X2;
        rt.anchoredPosition = new Vector2(cardX + CardW * 0.5f, CY - CardH * 0.48f);
        rt.sizeDelta = new Vector2(CardW * 1.55f, CardH * 1.18f);
        rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;

        Image img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();
        img.sprite = CardMotes.SoftSprite();
        img.type = Image.Type.Simple;
        img.color = tint;
        img.raycastTarget = false;
        go.transform.SetSiblingIndex(card.GetSiblingIndex());
    }

    private static RectTransform EnsureSelectRoot()
    {
        Canvas target = null;
        Canvas[] canvases = Object.FindObjectsOfType<Canvas>();
        foreach (Canvas c in canvases)
        {
            if (c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { target = c; break; }
        }
        if (target == null && canvases.Length > 0) target = canvases[0];
        if (target == null) return null;
        Transform existing = target.transform.Find("SelectRoot");
        GameObject go;
        if (existing != null) go = existing.gameObject;
        else
        {
            go = new GameObject("SelectRoot", typeof(RectTransform));
            go.transform.SetParent(target.transform, false);
        }
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one; rt.localRotation = Quaternion.identity;
        go.transform.SetAsLastSibling();
        return rt;
    }

    private static void Reparent(Transform parent, string childName)
    {
        GameObject child = GameObject.Find(childName);
        if (child == null || child.transform.parent == parent) return;
        child.transform.SetParent(parent, false);
    }
}

/// <summary>focus 环亮度 + 名字颜色跟随 EventSystem 当前选中物体，指数逼近，不用补间。</summary>
public class SelectFocusRingV2 : MonoBehaviour
{
    public Image ring;
    public TextMeshProUGUI nameText;
    private float current;
    private void Update()
    {
        EventSystem es = EventSystem.current;
        bool sel = es != null && es.currentSelectedGameObject == gameObject;
        current = Mathf.Lerp(current, sel ? 1f : 0f, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        if (ring != null) ring.color = new Color(1f, 1f, 1f, current);
        if (nameText != null)
        {
            Color hi = new Color(0.8745f, 0.9725f, 0.9451f, 1f);
            Color ac = new Color(0.5765f, 0.9176f, 0.8588f, 1f);
            nameText.color = Color.Lerp(hi, ac, current);
        }
    }
}

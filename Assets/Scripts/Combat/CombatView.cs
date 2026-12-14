using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using CardCombat;

/// <summary>
/// 战斗画面。全部运行时用代码搭（编辑器在我这边起不来，Inspector 拖不了引用）。
/// 只画三样：时间轴双轨（传送带）、手牌条、飘字与闪光。
/// 角色立绘也是这里新建的，不复用场景里那两个 Image——
/// 它们的颜色 alpha 是 0、类型是 Sliced，改起来比新建更麻烦。
/// </summary>
public class CombatView : MonoBehaviour
{
    public Action<int> CardClicked;

    // ---- 传送带 ----
    private const int SlotCount = 10;
    private const float SlotW = 150f;
    // 2026-12-10 晚：两条轨道合成一条玻璃带（参考 Docs\美术风格试片\战斗_概念8_走廊即牌桌.jpg）。
    // 带子 88 高、10 格 x 150 宽；双方方块都画在同一条带子上，整格占位与格子宽度都没变。
    private const float SlotH = 88f;
    private const float BandY = -230f;     // 玻璃带中心：上沿 -186，下沿 -274
    private const float BandTaper = 0.90f;    // 顶边宽 / 底边宽：参考图 0.948 太保守，0.90 让透视一眼看得出来

    // ---- 手牌 ----
    private const float CardW = 150f;
    private const float CardH = 224f;
    private const float CardGap = 18f;
    private const float HandY = -432f;   // 底边留出 9 个设计单位

    // ---- 站位（2026-12-08 低机位走廊场景）----
    // 背景换成一点透视的走廊（CAM_C 低机位），镜头压到地面附近，所以人物必须"站在地上"。
    // 全身落地：立绘不裁腿，脚底对齐 GroundY，时间轴那两条正好横穿小腿（UI 压字，这是正常的）。
    // 之前试过"裁掉小腿让占位更大"，结果背景是站人的场景，人直接变成截肢，已废弃。
    // 脚底 Y = ActorPlayerY - ActorPlayerH/2 = 0 - 300 = -300；想整体挪人只改 X/Y，改 H 会连着脚底一起动。
    // 2026-12-08 差分：玩家立绘改成 832×1216 统一画布（差分必须与待机同比例，否则 preserveAspect 会跳缩放）。
    // 画布里人物占 1063/1216、脚底离图底 40px → 想让"人物身体"仍是 600 高：H = 600 / (1063/1216) ≈ 686，
    // 此时图底在 y = 20.7-343 = -322.3、脚底 = -322.3+0.0329*686 ≈ -300，落地不变。
    // 2026-12-10 乙：立绘抬高到操作台后面（脚底线约 -200），不再被两条轨道横穿小腿。
    private const float ActorPlayerX = -389f;
    private const float ActorPlayerY = 137f;   // 脚底 = ConsoleTopY，人是站在台子后面
    private const float ActorEnemyX = 373f;
    // 2026-12-10 怪物重画：Enemy/*.png 已换成"内容裁到画布边"的 1024 方图，底部留白只剩 4~5px。
    // 脚底对齐 ConsoleTopY：imageBottom = ConsoleTopY - (5/1024)*H ≈ -202.5 → Y = imageBottom + H/2 ≈ 57.5。
    private const float ActorEnemyY = 92f;
    private const float ActorPlayerH = 614f;
    private const float ActorEnemyH = 520f;

    // ---- 乙：底部操作台 / 生命维持罐 / 层数表盘（2026-12-10）----
    // 时间轴与手牌都装进这块台面里；立绘画在台面之前（更远），台面盖住它们的脚。
    private const float ConsoleTopY = -158f;
    // 乙-v2：左右两侧改成贴屏幕边缘定位。之前用画布中心固定坐标（±878），
    // 在 Free Aspect（1.61:1）下可见画布半宽只有约 915，罐子/表盘会被切掉半截。
    private const float TankMargin = 56f;    // 罐子离屏幕左右边的距离
    private const float TankW = 96f;
    private const float TankH = 380f;
    private const float DialMargin = 40f;    // 表盘离右上角的距离
    private const float HandScale = 0.88f;   // 手牌不多时的上限；满手时按可用宽度缩放

    private static readonly Color Ink = new Color(0.953f, 0.937f, 0.902f, 1f);
    private static readonly Color Dim = new Color(0.55f, 0.62f, 0.62f, 1f);
    private static readonly Color Mint = new Color(0.72f, 0.90f, 0.86f, 1f);
    private static readonly Color Red = new Color(0.80f, 0.30f, 0.38f, 1f);

    // ---- 质感层（2026-06 界面返工）----
    // 之前 HUD 是一堆裸字叠在背景上，时间轴是一块平涂矩形，卡牌是直接贴上去的图。
    // 这一组颜色只做"承托"：底板、格线、血条、压角。不加新美术，全靠运行时画。
    private static readonly Color PlateFill = new Color(0.040f, 0.045f, 0.068f, 0.66f);
    private static readonly Color PlateEdge = new Color(0.72f, 0.90f, 0.86f, 0.18f);
    private static readonly Color BarBack = new Color(0.11f, 0.10f, 0.15f, 0.92f);
    private static readonly Color BarGhost = new Color(0.80f, 0.34f, 0.38f, 0.50f);
    private static readonly Color BarPlayer = new Color(0.62f, 0.92f, 0.82f, 1f);
    private static readonly Color BarEnemy = new Color(0.88f, 0.42f, 0.48f, 1f);
    /// <summary>已占格方块上的字：方块现在是亮底，字必须反过来。</summary>

    private class CardSlot
    {
        public int shownDuration;
        public RectTransform rt;
        public Image bg;
        public TextMeshProUGUI name;
        public TextMeshProUGUI hint;
        public Button button;
        public CanvasGroup group;
        public TextMeshProUGUI cost;
        public Image kindBar;
        public Image costBg;
        public TextMeshProUGUI kindTag;
        public GameObject upgradeBadge;
        public RectTransform shadow;   // 卡影：手牌离地感全靠它
        public Action<int> capture;
    }

    private RectTransform root;
    private RectTransform handRow;
    private RectTransform band;
    private BandMesh bandMesh;
    private readonly List<BandMesh.Block> blockBuf = new List<BandMesh.Block>();
    // 方块里只写数字（2026-12-10 定）：数值用工业刻度感的窄体字，压在方块可见段的中心。
    private RectTransform valueLayer;
    private readonly List<TextMeshProUGUI> valuePool = new List<TextMeshProUGUI>();
    private int valueUsed;
    private static TMP_FontAsset numeralFont;
    private static bool numeralFontTried;
    private TextMeshProUGUI textTemplate;
    // 跳字占位：短时间内同一边会连出好几条，记一下谁还在屏幕上，新的往上让一格，免得叠成一坨。
    private readonly List<RectTransform> floatStack = new List<RectTransform>();
    private readonly List<float> floatStackTime = new List<float>();
    private TextMeshProUGUI hitLabel;
    private RectTransform speedBar;
    private Image[] speedBtnBg;
    private TextMeshProUGUI[] speedBtnText;
    private TextMeshProUGUI tutorialGuide;
    private Image playerActor;
    private Image enemyActor;
    private Canvas canvas;
    private Sprite playerSprite;
    private Sprite enemySprite;

    private readonly List<CardSlot> cards = new List<CardSlot>();
    private Image hitCaret;
    private Image hitHalo;
    private Image hitGlow;
    private Image hitLabelPlate;
    private RectTransform handRail;
    private RectTransform handRailGlow;
    private RectTransform handRailLip;
    private RectTransform[] handRailCaps;
    private int hitCellShown = -1;
    private float lastPlayerRatio = -1f;
    private float lastEnemyRatio = -1f;
    private string handSignature = "";

    public static CombatView Create(Transform parent, Sprite playerSprite, Sprite enemySprite,
        Image scenePlayerImage, Image sceneEnemyImage, TextMeshProUGUI textTemplate, Transform hudParent,
        string playerKey = null)
    {
        GameObject go = new GameObject("CombatView", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        CombatView view = go.AddComponent<CombatView>();
        view.root = rt;
        view.textTemplate = textTemplate;
        view.playerSprite = playerSprite;
        view.enemySprite = enemySprite;
        view.canvas = parent != null ? parent.GetComponentInParent<Canvas>() : null;
        if (view.canvas == null && scenePlayerImage != null) view.canvas = scenePlayerImage.canvas;

        // 压角 + 两块玻璃底板最先建：它们要垫在所有东西下面（底板的 sibling 顺序在 Plate 里单独处理）
        view.BuildVignette();
        view.BuildHudPlates(hudParent);

        // 2026-12-10 晚（m04412）：「N 格后 · 撞击 X 伤害」这行中央警告删掉。
        // 敌方招式现在就画在同一条玻璃带的红段里，段内第二行写着「几格后落地」，
        // 中央再喊一遍只是同一句话的第二份拷贝，而且它一直占着画面正中偏上的位置。

        // 速度控件不在这里建：它需要回调到 BattleSystem，等 Start 里 BuildView 之后再 BuildSpeedBar。

        view.band = view.BuildBand();
        view.handRow = view.BuildHandRow();

        view.playerActor = view.BuildActor("PlayerActor", playerSprite, ActorPlayerX, ActorPlayerY, ActorPlayerH, playerKey);
        view.enemyActor = view.BuildActor("EnemyActor", enemySprite, ActorEnemyX, ActorEnemyY, ActorEnemyH, null);
        view.WriteVariantDiag(playerSprite, playerKey);
        view.BuildActorGrounding();   // 地面投影 + 背后柔光：先建，垫在立绘下面
        view.BuildConsole();          // 前景操作台：轨道与手牌都装进去
        view.BuildLayerDial();        // 右上角层数表盘

        view.BuildPlan();
        view.BuildBandLabels();   // 「现在」+ 命中标注；我方/敌方行标随两条轨道一起删了

        view.BuildVitalTanks();       // 左右生命维持罐（替掉原来的两条横血条）
        view.EnsureBattleOrder();     // 统一收一次图层顺序，见 EnsureBattleOrder

        // 场景里那两个旧 Image 只关不删，避免它们以旧贴图/旧 alpha 叠在新立绘上
        if (scenePlayerImage != null) scenePlayerImage.gameObject.SetActive(false);
        if (sceneEnemyImage != null) sceneEnemyImage.gameObject.SetActive(false);
        return view;
    }

    // ---------------- 搭建 ----------------

    /// <summary>
    /// 单条玻璃时间带（2026-12-10 晚大改）。
    /// 之前是上下两条轨道：一条 62 高的圆角"管子"，里面塞 28 高的方块 —— 读起来就是管子里又套了一根细管。
    /// 可双方本来就共用同一套格号（CombatSim 里 Start/End 都是格号），分两条画只是把同一件事画了两遍。
    /// 现在合成一条：十格玻璃，双方方块都直接填满格内（66 高），谁的块压到谁的格上，就是撞上了。
    /// 硬约束没变：整格占位、SlotW、SlotCount、End 结算口径全部照旧，遮盖判定不受影响。
    /// </summary>
    private RectTransform BuildBand()
    {
        GameObject go = new GameObject("Band", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(SlotCount * SlotW, SlotH);
        rt.anchoredPosition = new Vector2(0f, BandY);

        RectMask2D mask = go.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;

        // 带子本体全在这一个 mesh 里：槽底 / 十格玻璃 / 斜划线 / 槽口上唇 / 现在线 / 双方方块。
        // Image 拼不出「上窄下宽」：RectTransform 只能平移旋转缩放、切不出梯形，
        // 相机是 Screen Space Overlay 也没有透视投影，所以顶点得自己生成 —— 见 BandMesh.cs。
        // 注意：Graphic 子类必须显式挂 CanvasRenderer。
        // new GameObject(..., typeof(BandMesh)) 不会触发 RequireComponent，
        // 少了它 Graphic 每帧去取 canvasRenderer 都会抛 MissingComponentException，
        // 结果就是整场战斗的 UI 建到一半停住、屏幕全黑（2026-12-09 实机踩过一次）。
        GameObject shapeGo = new GameObject("BandShape", typeof(RectTransform), typeof(CanvasRenderer), typeof(BandMesh));
        RectTransform srt = shapeGo.GetComponent<RectTransform>();
        srt.SetParent(rt, false);
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = Vector2.zero;
        srt.offsetMax = Vector2.zero;
        bandMesh = shapeGo.GetComponent<BandMesh>();
        bandMesh.slotCount = SlotCount;
        bandMesh.slotW = SlotW;
        bandMesh.taper = BandTaper;
        bandMesh.raycastTarget = false;

        // 「现在」的柔光还是软贴图垫一层（mesh 画不出柔边），位置跟着透视收一点。
        GameObject nowGlow = new GameObject("NowGlow", typeof(RectTransform), typeof(Image));
        RectTransform ngrt = nowGlow.GetComponent<RectTransform>();
        ngrt.SetParent(rt, false);
        ngrt.anchorMin = new Vector2(0.5f, 0.5f);
        ngrt.anchorMax = new Vector2(0.5f, 0.5f);
        ngrt.pivot = new Vector2(0.5f, 0.5f);
        ngrt.sizeDelta = new Vector2(18f, SlotH + 20f);
        ngrt.anchoredPosition = new Vector2(bandMesh.XAt(0f, 0.5f), 0f);
        Image ngimg = nowGlow.GetComponent<Image>();
        ngimg.sprite = CardMotes.SoftSprite();
        ngimg.color = new Color(0.72f, 0.90f, 0.86f, 0.13f);
        ngimg.raycastTarget = false;

        // 格号：小字压在格子底部，只在「数第几格」的时候看见它。
        for (int i = 0; i < SlotCount; i++)
        {
            TextMeshProUGUI num = MakeText("Num" + i, rt, (i + 1).ToString("00"), 14,
                new Color(0.80f, 0.95f, 0.90f, 0.26f), TextAlignmentOptions.Center,
                new Vector2(bandMesh.XAt(i + 0.5f, 0.16f), (0.16f - 0.5f) * SlotH), new Vector2(26f, 14f));
            numbers[i] = num;
            num.raycastTarget = false;
        }

        // 命中处的地面红晕：垫在方块下面，让那一格「发烫」。
        GameObject hgGo = new GameObject("HitGlow", typeof(RectTransform), typeof(Image));
        RectTransform hgrt = hgGo.GetComponent<RectTransform>();
        hgrt.SetParent(rt, false);
        hgrt.anchorMin = new Vector2(0.5f, 0.5f);
        hgrt.anchorMax = new Vector2(0.5f, 0.5f);
        hgrt.pivot = new Vector2(0.5f, 0.5f);
        hgrt.sizeDelta = new Vector2(300f, SlotH - 6f);
        Image hg = hgGo.GetComponent<Image>();
        hg.sprite = CardMotes.SoftSprite();
        hg.color = new Color(1f, 0.30f, 0.36f, 0.24f);
        hg.raycastTarget = false;
        hitGlow = hg;
        hgGo.SetActive(false);

        // 方块数字层：建在 HitGlow 之后，保证数字画在红晕/方块之上。
        // 它跟着带子一起被 RectMask2D 裁，滚出带子的数字不会露到台面上。
        GameObject vlGo = new GameObject("ValueLayer", typeof(RectTransform));
        valueLayer = vlGo.GetComponent<RectTransform>();
        valueLayer.SetParent(rt, false);
        valueLayer.anchorMin = Vector2.zero;
        valueLayer.anchorMax = Vector2.one;
        valueLayer.offsetMin = Vector2.zero;
        valueLayer.offsetMax = Vector2.zero;

        return rt;
    }

    /// <summary>
    /// 全屏压角。背景是一张画得很满的机房图，四角不收一下，UI 和场景抢注意力。
    /// 贴图运行时用代码画（256×256 径向 alpha），不进 Resources、不占包体。
    /// </summary>
    private void BuildVignette()
    {
        GameObject go = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.sprite = VignetteSprite();
        img.type = Image.Type.Simple;
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0.85f);
    }

    private static Sprite vignetteSprite;

    private static Sprite VignetteSprite()
    {
        if (vignetteSprite != null) return vignetteSprite;
        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 0.7071f;   // 0 中心 → 1 角
                float t = Mathf.Clamp01((d - 0.45f) / 0.55f);
                byte a = (byte)(t * t * 255f);
                px[y * size + x] = new Color32(8, 7, 12, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        vignetteSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        vignetteSprite.name = "Vignette";
        return vignetteSprite;
    }

    /// <summary>
    /// HUD 的两块玻璃底板。文字在场景里（BattleSystem 摆的），这里只补"它们坐在什么上面"。
    /// 底板挂在 HUD 文字同一个父节点下、插到背景之上，所以文字仍然压在最上面。
    /// </summary>
    private void BuildHudPlates(Transform hudParent)
    {
        if (hudParent == null) return;
        // 乙：血量数字搬去生命维持罐上方了，左板只留职业/灵能/回收/遗物。
        // 380 宽时右下大片是空的（用户 m04245：「可以」缩窄），收到 300。
        // 右板原本垫"意图"，意图搬进敌方方块以后这块板就没内容了，直接删掉。
        Plate(hudParent, "HudPlateLeft", new Vector2(0f, 1f), new Vector2(40f, -26f), new Vector2(300f, 200f), true);
    }

    private static void Plate(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool accentLeft)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.GetComponent<Image>();
        UiSkin.Frame(img, PlateFill, PlateEdge, 1, 18);
        img.raycastTarget = false;

        // 一道薄荷竖条：把"这是玩家状态"和背景分开，成本几乎为零，但立刻不像裸字
        GameObject bar = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        RectTransform brt = bar.GetComponent<RectTransform>();
        brt.SetParent(rt, false);
        brt.anchorMin = new Vector2(accentLeft ? 0f : 1f, 0.5f);
        brt.anchorMax = new Vector2(accentLeft ? 0f : 1f, 0.5f);
        brt.pivot = new Vector2(accentLeft ? 0f : 1f, 0.5f);
        brt.sizeDelta = new Vector2(3f, size.y - 48f);
        brt.anchoredPosition = new Vector2(accentLeft ? 9f : -9f, 0f);
        Image bimg = bar.GetComponent<Image>();
        bimg.color = new Color(0.72f, 0.90f, 0.86f, 0.40f);
        bimg.raycastTarget = false;

        // 背景是 0 号子物体；插到 1 号，就在背景之上、所有 HUD 文字之下
        if (parent.childCount > 1) go.transform.SetSiblingIndex(1);
    }

    /// <summary>
    /// 带子上的字：「现在」贴在 0 号格起点左上；命中标注跟着 End 格走（由 SyncHitMarker 挪）。
    /// 原来的「我方 / 敌方」两行行标随两条轨道一起删了 —— 现在只有一条带子，颜色就是阵营。
    /// </summary>
    private readonly Image[] plan = new Image[SlotCount];
    private readonly TextMeshProUGUI[] numbers = new TextMeshProUGUI[SlotCount];
    private int hovered = -1;
    private TextMeshProUGUI planText;

    private void OnDestroy()
    {
        // 切换场景时一并释放命中提示循环、飘字和还没收完的手牌动画。
        DOTween.Kill(this);
        foreach (var child in GetComponentsInChildren<RectTransform>(true))
            DOTween.Kill(child);
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            DOTween.Kill(graphic);
    }

    private void BuildPlan()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            GameObject go = new GameObject("Plan" + i, typeof(RectTransform), typeof(Image));
            var strip = go.GetComponent<Image>();
            RectTransform rt = strip.rectTransform;
            rt.SetParent(band, false);
            rt.sizeDelta = new Vector2(SlotW * BandTaper - 7f, 6f);
            rt.anchoredPosition = new Vector2(bandMesh.XAt(i + .5f, .9f), SlotH * .4f);
            strip.raycastTarget = false;
            strip.color = Color.clear;
            plan[i] = strip;
        }
        planText = MakeText("PlanHint", root, "", 19, Mint, TextAlignmentOptions.Right,
            new Vector2(448f, BandY + SlotH / 2f + 14f), new Vector2(456f, 24f));
        planText.enableWordWrapping = false;
    }

    private void SyncPlan(CombatSim sim, int hit, bool armor)
    {
        CardDef def = hovered >= 0 && hovered < sim.Hand.Count && !sim.IsOver ? sim.Hand[hovered] : null;
        int first = def == null ? -1 : sim.NextSlot() - sim.Tick;
        int last = def == null ? -1 : first + sim.EffectiveDuration(def) - 1;
        Color tint = def == null ? Mint : CardPalette.Of(def.Kind);
        for (int i = 0; i < SlotCount; i++)
        {
            bool covered = i >= first && i <= last;
            plan[i].color = covered ? tint : Color.clear;
            numbers[i].color = i == hit ? new Color32(255,195,135,255) :
                covered ? Color.white : new Color(.8f,.93f,.90f,.64f);
        }
        if (def == null) { planText.text = ""; return; }
        string message = def.Name + "    /    第 " + (first + 1) + (first == last ? "" : " - " + (last + 1)) + " 格";
        bool defense = def.Kind == CardKind.Guard || def.Kind == CardKind.Stagger;
        if (defense && hit >= 0)
        {
            if (hit < first || hit > last) { message += "    错过命中格"; tint = new Color32(255,162,100,255); }
            else if (def.Kind == CardKind.Stagger && armor) { message += "    霸体，无法打断"; tint = new Color32(255,162,100,255); }
            else message += def.Kind == CardKind.Guard ? "    可格挡" : "    可打断";
        }
        planText.color = tint;
        planText.text = message;
    }

    private void BuildBandLabels()
    {
        // 顶边比底边窄，字要贴着顶边的左端，不能拿底边那套坐标。
        float nowX = bandMesh != null ? bandMesh.XAt(0f, 1f) - 6f : -SlotCount * SlotW * 0.5f + 4f;
        TextMeshProUGUI now = MakeText("LabelNow", root, "现在", 16,
            new Color(0.72f, 0.90f, 0.86f, 0.88f), TextAlignmentOptions.Left,
            new Vector2(nowX, BandY + SlotH * 0.5f + 11f), new Vector2(80f, 14f));
        now.rectTransform.pivot = new Vector2(0f, 0.5f);

        float caretY = BandY - SlotH * 0.5f - 12f;
        float labelY = BandY - SlotH * 0.5f - 37f;

        // 命中标注：先一层红晕当底，再一枚大一点的三角，最后一行字。三角带呼吸，红晕跟着明暗。
        // 不画在带子里，是因为 88 高的带子被占位方块填满，框/斜线都会压到方块里的字。
        GameObject haloGo = new GameObject("HitHalo", typeof(RectTransform), typeof(Image));
        RectTransform halrt = haloGo.GetComponent<RectTransform>();
        halrt.SetParent(root, false);
        halrt.anchorMin = new Vector2(0.5f, 0.5f);
        halrt.anchorMax = new Vector2(0.5f, 0.5f);
        halrt.pivot = new Vector2(0.5f, 0.5f);
        halrt.sizeDelta = new Vector2(210f, 74f);
        halrt.anchoredPosition = new Vector2(0f, caretY);
        Image hali = haloGo.GetComponent<Image>();
        hali.sprite = CardMotes.SoftSprite();
        hali.color = new Color(1f, 0.24f, 0.30f, 0.52f);
        hali.raycastTarget = false;
        hitHalo = hali;
        haloGo.SetActive(false);

        GameObject hcGo = new GameObject("HitCaret", typeof(RectTransform), typeof(Image));
        RectTransform hcrt = hcGo.GetComponent<RectTransform>();
        hcrt.SetParent(root, false);
        hcrt.anchorMin = new Vector2(0.5f, 0.5f);
        hcrt.anchorMax = new Vector2(0.5f, 0.5f);
        hcrt.pivot = new Vector2(0.5f, 0.5f);
        hcrt.sizeDelta = new Vector2(33f, 18f);
        hcrt.anchoredPosition = new Vector2(0f, caretY);
        Image hci = hcGo.GetComponent<Image>();
        hci.sprite = CaretSprite();
        hci.color = new Color(1f, 0.94f, 0.90f, 0.98f);
        hci.raycastTarget = false;
        hitCaret = hci;
        hcGo.SetActive(false);

        // 呼吸：静态箭头只是"又一个图标"，动起来才像"这里马上要挨打"。
        hcrt.DOScale(1.14f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
        hali.DOColor(new Color(1f, 0.30f, 0.36f, 0.20f), 0.7f)
            .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);

        // 底板 + 字：字直接落在深色台面上还行，接上「命中 · 第 N 格」后垫一层更稳。
        GameObject plateGo = new GameObject("HitPlate", typeof(RectTransform), typeof(Image));
        RectTransform plrt = plateGo.GetComponent<RectTransform>();
        plrt.SetParent(root, false);
        plrt.anchorMin = new Vector2(0.5f, 0.5f);
        plrt.anchorMax = new Vector2(0.5f, 0.5f);
        plrt.pivot = new Vector2(0.5f, 0.5f);
        plrt.sizeDelta = new Vector2(254f, 26f);
        plrt.anchoredPosition = new Vector2(0f, labelY);
        Image pli = plateGo.GetComponent<Image>();
        UiSkin.Frame(pli, new Color(0.020f, 0.030f, 0.040f, 0.62f),
            new Color(0.95f, 0.55f, 0.55f, 0.18f), 1, 10);
        pli.raycastTarget = false;
        hitLabelPlate = pli;
        plateGo.SetActive(false);

        hitLabel = MakeText("HitLabel", root, "", 17, new Color(1f, 0.82f, 0.80f, 0.98f),
            TextAlignmentOptions.Center, new Vector2(0f, labelY), new Vector2(252f, 24f));
        hitLabel.text = "";
    }

    // ---------------- 乙：操作台 / 立绘落地 / 生命维持罐 / 层数表盘 ----------------
    // 这一段全是「观感层」：不碰 CombatSim，也不碰格子的占位与遮盖判定。
    // 硬约束（Docs\战斗界面_层级规范.md）：两条轨道仍然一格一格铺满，
    // 敌我双方的占位块还在同一个时间坐标系上 —— 这里只改它们画在哪、谁盖谁。

    private RectTransform consoleRt;
    private RectTransform playerLiquid;
    private RectTransform enemyLiquid;
    private RectTransform playerSurface;
    private RectTransform enemySurface;
    private TextMeshProUGUI dialText;
    private readonly List<Image> dialDots = new List<Image>();

    private static readonly Color TankGlassFill = new Color(0.040f, 0.055f, 0.070f, 0.62f);
    private static readonly Color TankGlassEdge = new Color(0.72f, 0.90f, 0.86f, 0.22f);

    private static float TankInnerH { get { return TankH - 54f; } }

    private static Sprite cellSprite;

    /// <summary>格子用的圆角块（九宫格）。32×32 就够，切边 6px。</summary>
    private static Sprite CellSprite()
    {
        if (cellSprite != null) return cellSprite;
        cellSprite = UiSkin.FrameSprite(Color.white, new Color(1f, 1f, 1f, 0f), 0, 6);
        return cellSprite;
    }

    private static Sprite shadeSprite;

    /// <summary>方块底部用的一层竖向渐变：上透明、下压深，让方块读成"一柱液体"。</summary>
    private static Sprite ShadeSprite()
    {
        if (shadeSprite != null) return shadeSprite;
        const int w = 8;
        const int h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);              // 0 = 顶，1 = 底
            float a = Mathf.Clamp01(v * v * 1.15f);
            px[y * w + 0] = new Color(1f, 1f, 1f, a);
            for (int x = 1; x < w; x++) px[y * w + x] = px[y * w];
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        shadeSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        return shadeSprite;
    }

    private static Sprite caretSprite;

    /// <summary>命中标记：朝上的小三角（顶点在上方），靠 Image.color 上色。</summary>
    private static Sprite CaretSprite()
    {
        if (caretSprite != null) return caretSprite;
        const int w = 32;
        const int h = 24;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // 底边满宽、顶点收在正中上方：|x-cx|/half 要小于 1 - y/h
                float u = Mathf.Abs(x - (w - 1) * 0.5f) / ((w - 1) * 0.5f);
                float v = 1f - (float)y / (h - 1);
                float a = Mathf.Clamp01((v - u) * 16f);
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        caretSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        return caretSprite;
    }

    private static Sprite hatchSprite;

    /// <summary>格与格之间的斜划线（参考图里那种 // 分隔）。白线透明底，靠 Image.color 调亮度。</summary>
    private static Sprite HatchSprite()
    {
        if (hatchSprite != null) return hatchSprite;
        const int w = 32;
        const int h = 96;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[w * h];
        // 两条斜线：x = anchor + k*y，k 取 0.30 让线在 96 高里斜过去约 29px，压到 16x72 的条里刚好是 // 
        float k = 0.30f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float a = 0f;
                for (int line = 0; line < 2; line++)
                {
                    float anchor = 7f + line * 16f;
                    float d = Mathf.Abs(x - (anchor + k * y));
                    a = Mathf.Max(a, Mathf.Clamp01(1f - d / 1.6f));
                }
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        hatchSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        return hatchSprite;
    }

    private static Sprite bubbleSprite;

    /// <summary>气泡：一圈亮边 + 左上一颗高光点。用来把"玻璃格"和"色块"区分开。</summary>
    private static Sprite BubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.80f) / 0.16f);
                float hx = dx + 0.30f;
                float hy = dy - 0.32f;
                float hl = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx + hy * hy) / 0.20f);
                float a = Mathf.Clamp01(ring * 0.85f + hl * 0.75f) * Mathf.Clamp01(1f - Mathf.Max(0f, d - 1f) * 4f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        bubbleSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        return bubbleSprite;
    }

    /// <summary>柔光/投影用的径向圆片，直接借选人卡上那套浮尘贴图，不额外生成。</summary>
    private static void AddSoft(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        Image img = go.GetComponent<Image>();
        img.sprite = CardMotes.SoftSprite();
        img.type = Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
    }

    /// <summary>一块纯色小方块（罐口、铜管、底座），圆角 4px。</summary>
    private static void MakeBlock(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        Image img = go.GetComponent<Image>();
        img.sprite = UiSkin.FrameSprite(Color.white, new Color(1f, 1f, 1f, 0f), 0, 4);
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
    }

    /// <summary>
    /// 立绘落地：脚下一块椭圆投影 + 背后一团柔光。
    /// 立绘抬到操作台后面以后，人物和走廊之间少了一层"接触"，补这两下就落住了。
    /// </summary>
    private void BuildActorGrounding()
    {
        AddSoft(root, "GlowPlayer", new Vector2(ActorPlayerX, 40f), new Vector2(720f, 780f),
            new Color(0.55f, 0.90f, 0.84f, 0.10f));
        AddSoft(root, "GlowEnemy", new Vector2(ActorEnemyX, 10f), new Vector2(680f, 680f),
            new Color(0.86f, 0.50f, 0.64f, 0.09f));
        AddSoft(root, "ShadowPlayer", new Vector2(ActorPlayerX + 14f, ConsoleTopY + 8f), new Vector2(600f, 120f),
            new Color(0.015f, 0.020f, 0.030f, 0.62f));
        AddSoft(root, "ShadowEnemy", new Vector2(ActorEnemyX + 8f, ConsoleTopY + 8f), new Vector2(540f, 108f),
            new Color(0.015f, 0.020f, 0.030f, 0.56f));
    }

    /// <summary>
    /// 底部操作台。半透明深色台面，从屏幕底一直到 ConsoleTopY，
    /// 台面上沿一道薄荷细线 —— 主角"站在台子后面"这件事全靠这条线立住。
    /// </summary>
    private void BuildConsole()
    {
        GameObject go = new GameObject("Console", typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        // 横向拉满：宽屏不会露出两侧背景，窄屏也不会把台面切掉
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        // 上沿必须钉死在设计坐标 ConsoleTopY 上：canvas 高度随窗口比例变，
        // 只按「离底固定 200」算，宽屏会把台面顶到轨道下面（实机就是这么露出地板的）。
        float halfH = root != null && root.rect.height > 1f ? root.rect.height * 0.5f : 540f;
        rt.sizeDelta = new Vector2(0f, halfH + ConsoleTopY);
        rt.anchoredPosition = Vector2.zero;
        consoleRt = rt;

        Image img = go.GetComponent<Image>();
        // alpha 0.90 是一整块纯黑死区（占屏高约 1/3，透不出地板）。降到 0.70，
        // 让湿地板的反光透上来一层，台面才像"罩在地板上的玻璃操作台"而不是把画面切掉一刀。
        UiSkin.Frame(img, new Color(0.016f, 0.048f, 0.064f, 0.89f),
            new Color(0.72f, 0.90f, 0.86f, 0.16f), 1, 20);
        img.raycastTarget = false;

        GameObject edgeGo = new GameObject("Edge", typeof(RectTransform), typeof(Image));
        RectTransform ert = edgeGo.GetComponent<RectTransform>();
        ert.SetParent(rt, false);
        ert.anchorMin = new Vector2(0f, 1f);
        ert.anchorMax = new Vector2(1f, 1f);
        ert.pivot = new Vector2(0.5f, 1f);
        ert.sizeDelta = new Vector2(0f, 2f);
        ert.anchoredPosition = Vector2.zero;
        Image eimg = edgeGo.GetComponent<Image>();
        eimg.color = new Color(0.72f, 0.90f, 0.86f, 0.38f);
        eimg.raycastTarget = false;

        // 上沿内侧一层极淡的玻璃反光。只有 0.045 白，但它把台面从"黑块"里救出来。
        GameObject sheenGo = new GameObject("Sheen", typeof(RectTransform), typeof(Image));
        RectTransform sheenRt = sheenGo.GetComponent<RectTransform>();
        sheenRt.SetParent(rt, false);
        sheenRt.anchorMin = new Vector2(0f, 1f);
        sheenRt.anchorMax = new Vector2(1f, 1f);
        sheenRt.pivot = new Vector2(0.5f, 1f);
        sheenRt.sizeDelta = new Vector2(0f, 110f);
        sheenRt.anchoredPosition = Vector2.zero;
        Image sheenImg = sheenGo.GetComponent<Image>();
        sheenImg.sprite = CardMotes.SoftSprite();
        sheenImg.color = new Color(0.72f, 0.90f, 0.86f, 0.045f);
        sheenImg.raycastTarget = false;

        // 手牌背后一团极淡的青绿柔光：五张卡贴底排开时，卡下面不是纯黑，牌才不像浮在虚空里。
        GameObject handGlowGo = new GameObject("HandGlow", typeof(RectTransform), typeof(Image));
        RectTransform handGlowRt = handGlowGo.GetComponent<RectTransform>();
        handGlowRt.SetParent(rt, false);
        handGlowRt.anchorMin = new Vector2(0.5f, 0f);
        handGlowRt.anchorMax = new Vector2(0.5f, 0f);
        handGlowRt.pivot = new Vector2(0.5f, 0f);
        handGlowRt.sizeDelta = new Vector2(1400f, 440f);
        handGlowRt.anchoredPosition = Vector2.zero;
        Image handGlowImg = handGlowGo.GetComponent<Image>();
        handGlowImg.sprite = CardMotes.SoftSprite();
        handGlowImg.color = new Color(0.46f, 0.86f, 0.78f, 0.055f);
        handGlowImg.raycastTarget = false;

        // 角落喷码（「处置科 · CT-09」「拖动卡牌…」）用户 m04245 说"删掉"：存在感接近 0，
        // 还占着台面下沿。教学信息走中央说明行，不在这里重复。
    }

    /// <summary>
    /// 左右两支生命维持罐。液面高度 = 血量比例，罐顶是铜阀口、罐底是金属底座。
    /// 之前是两条 330×8 的横条，数字再准也不像这个世界的血。
    /// </summary>
    private void BuildVitalTanks()
    {
        BuildTank("TankPlayer", false, new Color(0.62f, 0.94f, 0.84f, 0.90f), out playerLiquid, out playerSurface);
        BuildTank("TankEnemy", true, new Color(0.92f, 0.44f, 0.52f, 0.88f), out enemyLiquid, out enemySurface);
    }

    private void BuildTank(string name, bool right, Color tint, out RectTransform liquid, out RectTransform surface)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        // 贴屏幕左右边：窗口比例一变，罐子也不会被切掉
        float ax = right ? 1f : 0f;
        rt.anchorMin = new Vector2(ax, 0.5f);
        rt.anchorMax = new Vector2(ax, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(TankW, TankH);
        float x = right ? -(TankMargin + TankW * 0.5f) : (TankMargin + TankW * 0.5f);
        rt.anchoredPosition = new Vector2(x, ConsoleTopY + TankH * 0.5f);

        AddSoft(rt, "Glow", new Vector2(0f, -TankH * 0.28f), new Vector2(TankW * 3.6f, TankH * 1.25f),
            new Color(tint.r, tint.g, tint.b, 0.13f));

        GameObject glassGo = new GameObject("Glass", typeof(RectTransform), typeof(Image));
        RectTransform grt = glassGo.GetComponent<RectTransform>();
        grt.SetParent(rt, false);
        grt.anchorMin = Vector2.zero;
        grt.anchorMax = Vector2.one;
        grt.offsetMin = Vector2.zero;
        grt.offsetMax = Vector2.zero;
        Image glass = glassGo.GetComponent<Image>();
        UiSkin.Frame(glass, TankGlassFill, TankGlassEdge, 1, 16);
        glass.raycastTarget = false;

        GameObject cavGo = new GameObject("Cavity", typeof(RectTransform));
        RectTransform crt = cavGo.GetComponent<RectTransform>();
        crt.SetParent(rt, false);
        crt.anchorMin = new Vector2(0.5f, 0f);
        crt.anchorMax = new Vector2(0.5f, 0f);
        crt.pivot = new Vector2(0.5f, 0f);
        crt.sizeDelta = new Vector2(TankW - 16f, TankInnerH);
        crt.anchoredPosition = new Vector2(0f, 14f);

        GameObject liqGo = new GameObject("Liquid", typeof(RectTransform), typeof(Image));
        RectTransform lrt = liqGo.GetComponent<RectTransform>();
        lrt.SetParent(crt, false);
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(1f, 0f);
        lrt.pivot = new Vector2(0.5f, 0f);
        lrt.sizeDelta = new Vector2(0f, TankInnerH);
        lrt.anchoredPosition = Vector2.zero;
        Image liq = liqGo.GetComponent<Image>();
        liq.sprite = UiSkin.FrameSprite(new Color(1f, 1f, 1f, 0.92f), new Color(1f, 1f, 1f, 0f), 0, 10);
        liq.type = Image.Type.Sliced;
        liq.color = tint;
        liq.raycastTarget = false;
        liquid = lrt;

        GameObject surfGo = new GameObject("Surface", typeof(RectTransform), typeof(Image));
        RectTransform srt = surfGo.GetComponent<RectTransform>();
        srt.SetParent(rt, false);
        srt.anchorMin = new Vector2(0.5f, 0f);
        srt.anchorMax = new Vector2(0.5f, 0f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.sizeDelta = new Vector2(TankW - 26f, 3f);
        srt.anchoredPosition = new Vector2(0f, 14f + TankInnerH);
        Image surf = surfGo.GetComponent<Image>();
        surf.color = new Color(1f, 1f, 1f, 0.60f);
        surf.raycastTarget = false;
        surface = srt;

        for (int i = 1; i <= 4; i++)
        {
            GameObject tickGo = new GameObject("Tick" + i, typeof(RectTransform), typeof(Image));
            RectTransform trt = tickGo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = new Vector2(1f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(1f, 0.5f);
            trt.sizeDelta = new Vector2(9f, 1f);
            trt.anchoredPosition = new Vector2(-11f, 14f + TankInnerH * (i / 5f));
            Image timg = tickGo.GetComponent<Image>();
            timg.color = new Color(1f, 1f, 1f, 0.20f);
            timg.raycastTarget = false;
        }

        MakeBlock(rt, "Cap", new Vector2(0f, TankH * 0.5f - 8f), new Vector2(TankW + 12f, 10f),
            new Color(0.32f, 0.26f, 0.20f, 0.80f));
        MakeBlock(rt, "Pipe", new Vector2(0f, TankH * 0.5f + 3f), new Vector2(10f, 18f),
            new Color(0.40f, 0.30f, 0.22f, 0.80f));
        MakeBlock(rt, "Base", new Vector2(0f, -TankH * 0.5f + 6f), new Vector2(TankW + 16f, 9f),
            new Color(0.16f, 0.20f, 0.22f, 0.88f));
    }

    /// <summary>血量 → 罐里的液面。</summary>
    public void SetHpBars(int playerHp, int playerMax, int enemyHp, int enemyMax)
    {
        float pr = playerMax > 0 ? Mathf.Clamp01((float)playerHp / playerMax) : 1f;
        float er = enemyMax > 0 ? Mathf.Clamp01((float)enemyHp / enemyMax) : 1f;
        ApplyLiquid(playerLiquid, playerSurface, pr);
        ApplyLiquid(enemyLiquid, enemySurface, er);
        lastPlayerRatio = pr;
        lastEnemyRatio = er;
    }

    private static void ApplyLiquid(RectTransform liquid, RectTransform surface, float ratio)
    {
        if (liquid == null) return;
        float h = Mathf.Max(3f, TankInnerH * Mathf.Clamp01(ratio));
        liquid.sizeDelta = new Vector2(liquid.sizeDelta.x, h);
        if (surface != null) surface.anchoredPosition = new Vector2(0f, 14f + h);
    }

    /// <summary>右上角层数表盘：外圈 10 个点代表十层，亮到第几层就是第几层。</summary>
    private void BuildLayerDial()
    {
        GameObject go = new GameObject("Dial", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(112f, 112f);
        rt.anchoredPosition = new Vector2(-DialMargin - 56f, -DialMargin - 56f);

        // 表盘背后垫一团暗光：右上角正好是发亮的培养罐，纯线条在亮底上看不清
        AddSoft(rt, "DialBack", Vector2.zero, new Vector2(210f, 210f), new Color(0.01f, 0.02f, 0.03f, 0.60f));
        rt.GetChild(rt.childCount - 1).SetAsFirstSibling();

        GameObject ringGo = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        RectTransform rrt = ringGo.GetComponent<RectTransform>();
        rrt.SetParent(rt, false);
        rrt.anchorMin = new Vector2(0.5f, 0.5f);
        rrt.anchorMax = new Vector2(0.5f, 0.5f);
        rrt.pivot = new Vector2(0.5f, 0.5f);
        rrt.sizeDelta = new Vector2(104f, 104f);
        Image ring = ringGo.GetComponent<Image>();
        ring.sprite = DialRingSprite();
        ring.color = new Color(0.72f, 0.90f, 0.86f, 0.50f);
        ring.raycastTarget = false;

        for (int i = 0; i < 10; i++)
        {
            float ang = Mathf.Deg2Rad * (90f - i * 36f);
            GameObject dotGo = new GameObject("Dot" + i, typeof(RectTransform), typeof(Image));
            RectTransform drt = dotGo.GetComponent<RectTransform>();
            drt.SetParent(rt, false);
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(7f, 7f);
            drt.anchoredPosition = new Vector2(Mathf.Cos(ang) * 38f, Mathf.Sin(ang) * 38f);
            Image dot = dotGo.GetComponent<Image>();
            dot.sprite = UiSkin.FrameSprite(Color.white, new Color(1f, 1f, 1f, 0f), 0, 3);
            dot.type = Image.Type.Sliced;
            dot.color = new Color(1f, 1f, 1f, 0.16f);
            dot.raycastTarget = false;
            dialDots.Add(dot);
        }

        dialText = MakeText("DialText", rt, "第 1 层", 13, new Color(0.72f, 0.90f, 0.86f, 0.95f),
            TextAlignmentOptions.Center, Vector2.zero, new Vector2(90f, 20f));
    }

    private static Sprite dialRing;

    private static Sprite DialRingSprite()
    {
        if (dialRing != null) return dialRing;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.11f);
                px[y * n + x] = new Color(1f, 1f, 1f, a * a);
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        dialRing = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        return dialRing;
    }

    public void SetStageLabel(int stage)
    {
        if (dialText != null) dialText.text = "第 " + Mathf.Max(1, stage) + " 层";
        for (int i = 0; i < dialDots.Count; i++)
            dialDots[i].color = i < stage ? new Color(0.72f, 0.90f, 0.86f, 0.92f) : new Color(1f, 1f, 1f, 0.16f);
    }

    /// <summary>把右下角的"第 N 层"换成别的字样（教学关用）。</summary>
    public void SetStageTitle(string title)
    {
        if (dialText != null) dialText.text = title;
    }

    /// <summary>
    /// 收图层顺序。之前每个 Build 方法各塞一次 sibling，互相打架；
    /// 这里一次性排死：底 → 罐/光/影 → 立绘 → 操作台 → 轨道 → 手牌 → 文字 → 表盘。
    /// </summary>
    private void EnsureBattleOrder()
    {
        string[] order = {
            "Vignette", "TankPlayer", "TankEnemy", "GlowPlayer", "GlowEnemy",
            "ShadowPlayer", "ShadowEnemy", "PlayerActor", "EnemyActor", "Console",
            "Band", "HitHalo", "HitCaret", "HitPlate", "HitLabel", "HandRow", "SpeedBar", "LabelNow", "PlanHint", "Dial"
        };
        int idx = 0;
        for (int i = 0; i < order.Length; i++)
        {
            Transform t = root.Find(order[i]);
            if (t != null) t.SetSiblingIndex(idx++);
        }
    }

    private RectTransform BuildHandRow()
    {
        GameObject go = new GameObject("HandRow", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(SlotCount * CardW, CardH);
        rt.anchoredPosition = new Vector2(0f, HandY);
        // 乙：整排手牌缩到 0.82。不缩的话 224 高的卡会压到下面那条敌方轨道。
        rt.localScale = new Vector3(HandScale, HandScale, 1f);

        // 卡架：手牌不再"平摊在地板上"。
        // 后面一层托底柔光（HandRailGlow，压在卡后），前面一条玻璃槽口（HandRail，压在卡前），
        // 卡片看起来是插在槽里立着的。宽度/位置在 LayoutHand 里按实际手牌宽度改，这里只建节点。
        GameObject glowGo = new GameObject("HandRailGlow", typeof(RectTransform), typeof(Image));
        RectTransform glowRt = glowGo.GetComponent<RectTransform>();
        glowRt.SetParent(rt, false);
        glowRt.anchorMin = new Vector2(0.5f, 0.5f);
        glowRt.anchorMax = new Vector2(0.5f, 0.5f);
        glowRt.pivot = new Vector2(0.5f, 0.5f);
        glowRt.sizeDelta = new Vector2(760f, 150f);
        glowRt.anchoredPosition = new Vector2(0f, -CardH * 0.5f + 10f);
        Image glowImg = glowGo.GetComponent<Image>();
        glowImg.sprite = CardMotes.SoftSprite();
        glowImg.color = new Color(0.46f, 0.88f, 0.80f, 0.11f);
        glowImg.raycastTarget = false;
        handRailGlow = glowRt;

        GameObject railGo = new GameObject("HandRail", typeof(RectTransform), typeof(Image));
        RectTransform railRt = railGo.GetComponent<RectTransform>();
        railRt.SetParent(rt, false);
        railRt.anchorMin = new Vector2(0.5f, 0.5f);
        railRt.anchorMax = new Vector2(0.5f, 0.5f);
        railRt.pivot = new Vector2(0.5f, 0.5f);
        railRt.sizeDelta = new Vector2(760f, 34f);
        railRt.anchoredPosition = new Vector2(0f, -CardH * 0.5f - 15f);
        Image railImg = railGo.GetComponent<Image>();
        UiSkin.Frame(railImg, new Color(0.055f, 0.085f, 0.095f, 0.95f),
            new Color(0.70f, 1.00f, 0.95f, 0.40f), 1, 10);
        railImg.raycastTarget = false;
        handRail = railRt;

        // 槽口上沿的一道细高光：卡是"插进去"的，不是"摊"在上面的。
        GameObject lipGo = new GameObject("HandRailLip", typeof(RectTransform), typeof(Image));
        RectTransform lipRt = lipGo.GetComponent<RectTransform>();
        lipRt.SetParent(rt, false);
        lipRt.anchorMin = new Vector2(0.5f, 0.5f);
        lipRt.anchorMax = new Vector2(0.5f, 0.5f);
        lipRt.pivot = new Vector2(0.5f, 0.5f);
        lipRt.sizeDelta = new Vector2(760f, 3f);
        lipRt.anchoredPosition = new Vector2(0f, -CardH * 0.5f + 1f);
        Image lipImg = lipGo.GetComponent<Image>();
        lipImg.color = new Color(0.84f, 1f, 0.97f, 0.52f);
        lipImg.raycastTarget = false;
        handRailLip = lipRt;

        // 两端小支撑：没有它，整条架子读起来像一条悬空白线。
        handRailCaps = new RectTransform[2];
        for (int ci = 0; ci < 2; ci++)
        {
            GameObject capGo = new GameObject("HandRailCap", typeof(RectTransform), typeof(Image));
            RectTransform capRt = capGo.GetComponent<RectTransform>();
            capRt.SetParent(rt, false);
            capRt.anchorMin = new Vector2(0.5f, 0.5f);
            capRt.anchorMax = new Vector2(0.5f, 0.5f);
            capRt.pivot = new Vector2(0.5f, 0.5f);
            capRt.sizeDelta = new Vector2(16f, 46f);
            capRt.anchoredPosition = new Vector2(ci == 0 ? -400f : 400f, -CardH * 0.5f - 24f);
            Image capImg = capGo.GetComponent<Image>();
            UiSkin.Frame(capImg, new Color(0.045f, 0.070f, 0.080f, 0.92f),
                new Color(0.62f, 0.90f, 0.86f, 0.22f), 1, 6);
            capImg.raycastTarget = false;
            handRailCaps[ci] = capRt;
        }

        return rt;
    }

    private Image BuildActor(string name, Sprite sprite, float x, float y, float maxH, string variantKey)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = Color.white;          // 场景里那个 alpha 是 0，新建的这个必须显式给白
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.type = Image.Type.Simple;

        // 按贴图宽高比算尺寸：绝不拉伸
        float aspect = 1f;
        if (sprite != null && sprite.rect.height > 0f) aspect = sprite.rect.width / sprite.rect.height;
        float h = maxH;
        float w = h * aspect;
        if (w > maxH * 1.34f) { w = maxH * 1.34f; h = w / aspect; }
        rt.sizeDelta = new Vector2(w, h);

        // 待机动画只认烘焙帧表（2048x1536 = 4 列 x 3 行 x 512 格 = 12 帧）。
        // 没有帧表的立绘就静止不动 —— 程序化呼吸已经在 2026-12-08 试玩后被否掉了。
        // 显式给了 key（玩家角色名由 PlayerArt.KeyOf 决定）就用它；
        // 不能只靠 sprite.name 反推 —— 图一换名、或走 Texture2D 兜底建 Sprite，
        // animator 就挂不上，差分和受击反馈会一起静默失效（2026-12-08 实机踩过）。
        string animKey = !string.IsNullOrEmpty(variantKey) ? variantKey : ActorAnimKey(sprite);
        // 2026-12-10：怪物立绘整组重画后，Resources/Art/EnemyAnim 里还留着旧画风的帧表
        // （slime/giant/lord 的 _sheet 都在）。只要 loadFrames=true，Init 会立刻用第 0 帧把新图盖回去，
        // 外面看起来就是「换了新图但战斗里还是旧怪物」。所以帧表只在确实存在时才读；
        // 没有帧表的怪物也要挂 animator —— 受击挤压/抖动/闪白全在它身上，不挂 = 新怪不会被打。
        if (animKey == null && sprite != null && name != "PlayerActor") animKey = sprite.name;
        bool loadFrames = name == "PlayerActor" ? false : EnemyArt.HasSheet(animKey);
        if (animKey != null) ActorAnimator.Attach(img, animKey, 512, 4, 3, 8f, name == "PlayerActor", loadFrames);
        return img;
    }

    /// <summary>贴图名 → Resources/Art/EnemyAnim 下的动画表名。没表就返回 null（只做果冻）。</summary>
    private static string ActorAnimKey(Sprite sprite)
    {
        if (sprite == null) return null;
        switch (sprite.name)
        {
            case "史莱姆": return "slime";
            case "羊巨人": return "giant";
            case "图片替换 (14)": return "lord";
            // 玩家：Resources 里的图名就是 {key}_battle
            case "qingdao_battle": return "qingdao";
            case "jiepou_battle": return "jiepou";
        }
        // Resources 里的敌人图直接用敌人 id 命名（slime/eel/giant/moth/tank/lord），
        // 有对应的帧表就直接当动画表名用。
        if (EnemyArt.HasSheet(sprite.name)) return sprite.name;
        return null;
    }

    private TextMeshProUGUI MakeText(string name, Transform parent, string content, int size, Color color,
        TextAlignmentOptions align, Vector2 pos, Vector2 box)
    {
        TextMeshProUGUI text;
        if (textTemplate != null)
        {
            GameObject clone = Instantiate(textTemplate.gameObject, parent, false);
            clone.name = name;
            text = clone.GetComponent<TextMeshProUGUI>();
        }
        else
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            text = go.AddComponent<TextMeshProUGUI>();
        }

        RectTransform rt = text.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = box;
        rt.anchoredPosition = pos;

        text.text = content;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    // ---------------- 手牌 ----------------

    public void SetHand(CombatSim sim, bool instant)
    {
        string sig = "";
        for (int i = 0; i < sim.Hand.Count; i++) sig += sim.Hand[i].Id + ",";
        if (sig == handSignature && cards.Count >= sim.Hand.Count)
        {
            RefreshAffordable(sim);
            return;
        }
        handSignature = sig;

        while (cards.Count < sim.Hand.Count) cards.Add(CreateCardSlot());
        for (int i = 0; i < cards.Count; i++)
        {
            bool used = i < sim.Hand.Count;
            cards[i].rt.gameObject.SetActive(used);
            if (cards[i].shadow != null) cards[i].shadow.gameObject.SetActive(used);
            if (!used) continue;
            ApplyCard(cards[i], sim.Hand[i]);
        }

        LayoutHand(sim.Hand.Count, instant);
        RefreshAffordable(sim);
    }

    private CardSlot CreateCardSlot()
    {
        // 卡影：先建，sibling 在卡片前面 → 永远垫在卡后。软贴图圆点压暗，贴在卡底。
        GameObject shadowGo = new GameObject("CardShadow", typeof(RectTransform), typeof(Image));
        RectTransform shrt = shadowGo.GetComponent<RectTransform>();
        shrt.SetParent(handRow, false);
        shrt.anchorMin = new Vector2(0.5f, 0.5f);
        shrt.anchorMax = new Vector2(0.5f, 0.5f);
        shrt.pivot = new Vector2(0.5f, 0.5f);
        shrt.sizeDelta = new Vector2(CardW * 1.06f, 34f);
        shrt.anchoredPosition = new Vector2(0f, -CardH * 0.5f + 12f);
        Image shimg = shadowGo.GetComponent<Image>();
        shimg.sprite = CardMotes.SoftSprite();
        shimg.color = new Color(0.01f, 0.015f, 0.02f, 0.55f);
        shimg.raycastTarget = false;

        GameObject go = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button),
            typeof(CanvasGroup));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(handRow, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(CardW, CardH);

        Image bg = go.GetComponent<Image>();
        bg.raycastTarget = true;
        bg.preserveAspect = false;

        CardSlot slot = new CardSlot();
        slot.rt = rt;
        slot.bg = bg;
        slot.button = go.GetComponent<Button>();
        slot.group = go.GetComponent<CanvasGroup>();
        slot.shadow = shrt;

        GameObject costGo = new GameObject("Cost", typeof(RectTransform), typeof(Image));
        RectTransform crt = costGo.GetComponent<RectTransform>();
        crt.SetParent(rt, false);
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = new Vector2(0f, 1f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(38f, 38f);
        crt.anchoredPosition = new Vector2(26f, -26f);
        Image costBg = costGo.GetComponent<Image>();
        UiSkin.Circle(costBg, Ink);
        costBg.raycastTarget = false;
        slot.costBg = costBg;
        slot.cost = MakeText("CostText", costGo.transform, "1", 22, new Color(0.10f, 0.08f, 0.14f),
            TextAlignmentOptions.Center, Vector2.zero, new Vector2(38f, 38f));

        // 顶部一条类型色：不看字也能分出"这五张里哪几张是防守"。
        GameObject barGo = new GameObject("KindBar", typeof(RectTransform), typeof(Image));
        RectTransform brt = barGo.GetComponent<RectTransform>();
        brt.SetParent(rt, false);
        brt.anchorMin = new Vector2(0.5f, 1f);
        brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        brt.sizeDelta = new Vector2(CardW - 16f, 5f);
        brt.anchoredPosition = new Vector2(0f, -7f);
        slot.kindBar = barGo.GetComponent<Image>();
        slot.kindBar.raycastTarget = false;

        // 强化牌的小角标：手牌里 5 张挤在一起，名字末尾那个 "+" 很容易被忽略。
        // 常驻建出来，没强化就 SetActive(false) —— 手牌每帧不重建，开关比反复建节点便宜。
        GameObject badgeGo = new GameObject("UpgradeBadge", typeof(RectTransform), typeof(Image));
        RectTransform ubrt = badgeGo.GetComponent<RectTransform>();
        ubrt.SetParent(rt, false);
        ubrt.anchorMin = new Vector2(0.5f, 1f);
        ubrt.anchorMax = new Vector2(0.5f, 1f);
        ubrt.pivot = new Vector2(1f, 0.5f);
        ubrt.sizeDelta = new Vector2(44f, 15f);
        // -44：类型标签占 17~35、名字从 -76 起、卡面图标顶边约 -57，这条 36~51 的空带正好塞得下
        ubrt.anchoredPosition = new Vector2(CardW * 0.5f - 9f, -44f);
        Image badgeBg = badgeGo.GetComponent<Image>();
        UiSkin.Frame(badgeBg, new Color(0.42f, 0.86f, 0.76f, 0.96f), new Color(0.06f, 0.10f, 0.11f, 0.5f), 1, 7);
        badgeBg.raycastTarget = false;
        MakeText("Text", badgeGo.transform, "强化", 10, new Color(0.07f, 0.09f, 0.11f),
            TextAlignmentOptions.Center, Vector2.zero, new Vector2(44f, 15f));
        slot.upgradeBadge = badgeGo;

        // 2026-12-11 反馈"玻璃框上面的小字太小太隐蔽"：12px 提到 17px，加粗，再压一道深色描边，
        // 压在亮色卡面上也能读清。位置跟着往上一点，别和费用圆挤在一条线上。
        slot.kindTag = MakeText("KindTag", rt, "", 17, Mint, TextAlignmentOptions.Right,
            new Vector2(0f, -25f), new Vector2(CardW - 54f, 22f));
        slot.kindTag.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        slot.kindTag.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        slot.kindTag.rectTransform.pivot = new Vector2(1f, 0.5f);
        slot.kindTag.rectTransform.anchoredPosition = new Vector2(CardW * 0.5f - 9f, -25f);
        slot.kindTag.fontStyle = FontStyles.Bold;
        slot.kindTag.outlineWidth = 0.18f;
        slot.kindTag.outlineColor = new Color32(6, 12, 16, 255);

        slot.name = MakeText("Name", rt, "", 21, Ink, TextAlignmentOptions.Center,
            new Vector2(0f, -59f), new Vector2(CardW - 12f, 25f));
        slot.hint = MakeText("Hint", rt, "", 13, Dim, TextAlignmentOptions.Center,
            new Vector2(0f, -87f), new Vector2(CardW - 17f, 34f));
        slot.hint.enableAutoSizing = true;
        slot.hint.fontSizeMin = 10f;
        slot.hint.fontSizeMax = 15f;
        slot.hint.enableWordWrapping = false;
        slot.hint.color = new Color32(217,234,228,255);

        CombatCardHover hover = go.AddComponent<CombatCardHover>();
        hover.rt = rt;

        int captured = -1;
        slot.button.onClick.AddListener(() => { if (captured >= 0 && CardClicked != null) CardClicked(captured); });
        slot.capture = c => captured = c;
        hover.onFocus = active => {
            if (active) hovered = captured;
            else if (hovered == captured) hovered = -1;
        };
        return slot;
    }

    private void ApplyCard(CardSlot slot, CardDef def)
    {
        Sprite face = Resources.Load<Sprite>("Art/Cards/" + CardLibrary.BaseId(def.Id));
        if (face != null) slot.bg.sprite = face;
        // 卡面的玻璃瓶里是 3 帧液体，手牌这里也让它动起来（奖励/商店走 CardView）。
        CardFlow.Bind(slot.bg, CardLibrary.BaseId(def.Id), face);
        slot.bg.color = Color.white;
        slot.name.text = def.Name;
        slot.shownDuration = def.Duration;
        slot.hint.text = HintFor(def, def.Duration);
        slot.cost.text = def.Cost.ToString();

        // 类型配色：色条 + 右上角标签 + 名字 + 费用圆，四处同一个色调，扫一眼就知道该不该留。
        Color kind = CardPalette.Of(def.Kind);
        if (slot.kindBar != null) slot.kindBar.color = kind;
        if (slot.kindTag != null)
        {
            slot.kindTag.text = CardPalette.Label(def.Kind);
            slot.kindTag.color = new Color(kind.r, kind.g, kind.b, 1f);
        }
        slot.name.color = new Color(
            Mathf.Lerp(kind.r, 0.953f, 0.55f),
            Mathf.Lerp(kind.g, 0.937f, 0.55f),
            Mathf.Lerp(kind.b, 0.902f, 0.55f), 1f);
        if (slot.cost != null)
        {
            slot.cost.text = def.Cost.ToString();
            slot.cost.color = CardPalette.OnKind(def.Kind);
        }
        if (slot.costBg != null) slot.costBg.color = kind;

        if (slot.upgradeBadge != null) slot.upgradeBadge.SetActive(CardLibrary.IsUpgraded(def.Id));
    }

    private static string HintFor(CardDef def, int duration)
    {
        string head = duration + " 格 · ";
        string text;
        switch (def.Kind)
        {
            case CardKind.Guard:
                text = head + "格挡 " + def.Block;
                if (def.GaugeGainMul > 1f)
                    text += "\n回收挡下伤害的 " + Mathf.RoundToInt(def.GaugeGainMul * new CombatConfig().GaugeAbsorbPercent) + "%";
                break;
            case CardKind.Stagger: text = head + "打断" + "\n霸体免疫"; break;
            case CardKind.Heal: text = head + "生命 +" + def.Heal; break;
            case CardKind.Draw:
                text = head + "抽 " + def.Draw + " 张";
                if (def.EnergyGain > 0) text += "\n灵能 +" + def.EnergyGain;
                if (def.SelfDamage > 0) text += "\n自伤 " + def.SelfDamage;
                return text;
            default:
                text = def.HitsPerTick > 0
                    ? head + "每格伤害 " + def.Damage
                    : head + "伤害 " + def.Damage;
                if (def.Heal > 0) text += "\n生命 +" + def.Heal;
                if (def.SelfDamage > 0) text += "\n自伤 " + def.SelfDamage;
                break;
        }

        // 回收牌要把"这张牌跟你攒的弹药是什么关系"写在卡面上，否则玩家不知道它是清算牌。
        if (def.GaugeDamagePercent > 0)
        {
            text += "\n+回收 ×" + (def.GaugeDamagePercent / 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + (def.ConsumeGauge ? " · 清空" : " · 保留");
        }
        return text;
    }

    private void LayoutHand(int count, bool instant)
    {
        float total = count * CardW + Mathf.Max(0, count - 1) * CardGap;
        float scale = Mathf.Min(HandScale, 1210f / Mathf.Max(1f, total));
        handRow.localScale = new Vector3(scale,scale,1f);
        // 卡架跟着手牌宽度走：rail 要压在卡片前面，所以每次重排都提到 handRow 最上层。
        if (handRail != null)
        {
            handRail.sizeDelta = new Vector2(total + 96f, 34f);
            handRail.anchoredPosition = new Vector2(0f, -CardH * 0.5f - 15f);
            handRail.SetAsLastSibling();
            if (handRailLip != null)
            {
                handRailLip.sizeDelta = new Vector2(total + 96f, 3f);
                handRailLip.anchoredPosition = new Vector2(0f, -CardH * 0.5f + 1f);
                handRailLip.SetAsLastSibling();
            }
            if (handRailCaps != null)
            {
                float capX = (total + 96f) * 0.5f - 10f;
                for (int ci = 0; ci < handRailCaps.Length; ci++)
                {
                    if (handRailCaps[ci] == null) continue;
                    handRailCaps[ci].anchoredPosition = new Vector2(ci == 0 ? -capX : capX, -CardH * 0.5f - 24f);
                    handRailCaps[ci].SetAsLastSibling();
                }
            }
        }
        if (handRailGlow != null)
        {
            handRailGlow.sizeDelta = new Vector2(total + 280f, 150f);
            handRailGlow.anchoredPosition = new Vector2(0f, -CardH * 0.5f + 10f);
        }
        for (int i = 0; i < count; i++)
        {
            CardSlot slot = cards[i];
            float x = -total * 0.5f + CardW * 0.5f + i * (CardW + CardGap);
            Vector2 target = new Vector2(x, 0f);
            slot.capture(i);
            if (slot.shadow != null)
                slot.shadow.anchoredPosition = new Vector2(x, -CardH * 0.5f + 10f);
            if (instant)
            {
                slot.rt.anchoredPosition = target;
                slot.rt.localScale = Vector3.one;
            }
            else
            {
                slot.rt.DOKill();
                slot.rt.anchoredPosition = target;
                slot.rt.localScale = new Vector3(0.9f, 0.9f, 1f);
                slot.rt.DOScale(1f, 0.16f).SetEase(Ease.OutBack);
            }
        }
    }

    // ---- 速度控件 ----
    // 2026-12-11 反馈"按 Tab 加速这件事你没说"——暗规则换成看得见的三个按钮。
    // 1× / 2× / 停止，选中档填色：正常与加速用薄荷，停止用琥珀（"钟停了"要一眼看出来）。
    private static readonly Color SpeedIdleFill = new Color(0.05f, 0.09f, 0.10f, 0.92f);
    private static readonly Color SpeedIdleBorder = new Color(0.55f, 0.82f, 0.78f, 0.60f);
    private static readonly Color SpeedIdleText = new Color(0.76f, 0.94f, 0.90f, 1f);
    private static readonly Color SpeedOnText = new Color(0.05f, 0.11f, 0.12f, 1f);

    /// <summary>
    /// 右下角三个速度按钮。onPick 收 0=1×，1=2×，2=停止，由 BattleSystem 决定怎么兑现。
    /// 建在 root 上（不跟手牌一起缩放），窗口再小也不会被压扁。
    /// </summary>
    public void BuildSpeedBar(Action<int> onPick)
    {
        GameObject go = new GameObject("SpeedBar", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.sizeDelta = new Vector2(300f, 40f);
        rt.anchoredPosition = new Vector2(-24f, 16f);
        speedBar = rt;

        string[] labels = { "1×", "2×", "停止" };
        float[] widths = { 86f, 86f, 84f };
        const float gap = 8f;
        float total = widths[0] + widths[1] + widths[2] + gap * 2f;
        float x = (300f - total) * 0.5f;

        speedBtnBg = new Image[labels.Length];
        speedBtnText = new TextMeshProUGUI[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            GameObject bgGo = new GameObject("SpeedBtn" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform brt = (RectTransform)bgGo.transform;
            brt.SetParent(rt, false);
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.sizeDelta = new Vector2(widths[i], 32f);
            brt.anchoredPosition = new Vector2(x, 0f);
            x += widths[i] + gap;

            Image bg = bgGo.GetComponent<Image>();
            bg.raycastTarget = true;
            UiSkin.Frame(bg, SpeedIdleFill, SpeedIdleBorder, 1, 8);
            speedBtnBg[i] = bg;

            TextMeshProUGUI label = MakeText("Label", brt, labels[i], 17, SpeedIdleText,
                TextAlignmentOptions.Center, Vector2.zero, new Vector2(widths[i] - 6f, 30f));
            label.raycastTarget = false;
            label.fontStyle = FontStyles.Bold;
            speedBtnText[i] = label;

            int captured = i;
            Button btn = bgGo.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { if (onPick != null) onPick(captured); });
        }
    }

    /// <summary>切档后的外观：选中的那颗填色、字变深墨色；没选中的是深玻璃 + 薄荷字。</summary>
    public void SetSpeedState(int mode)
    {
        if (speedBtnBg == null) return;
        for (int i = 0; i < speedBtnBg.Length; i++)
        {
            bool on = i == mode;
            Color fill = SpeedIdleFill;
            Color border = SpeedIdleBorder;
            Color text = SpeedIdleText;
            if (on)
            {
                bool stop = i == 2;
                fill = stop ? new Color(1f, 0.80f, 0.46f, 0.98f) : new Color(0.62f, 0.93f, 0.85f, 0.98f);
                border = stop ? new Color(1f, 0.93f, 0.74f, 0.95f) : new Color(0.84f, 1f, 0.96f, 0.95f);
                text = SpeedOnText;
            }
            if (speedBtnBg[i] != null) UiSkin.Frame(speedBtnBg[i], fill, border, 1, 8);
            if (speedBtnText[i] != null) speedBtnText[i].color = text;
        }
    }

    private void RefreshAffordable(CombatSim sim)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            if (!cards[i].rt.gameObject.activeSelf) continue;
            bool ok = sim.CanPlay(i, out _);
            if (!ok && hovered == i) hovered = -1;
            if (i < sim.Hand.Count)
            {
                CardDef def = sim.Hand[i];
                cards[i].cost.text = sim.EffectiveCost(def).ToString();
                int duration = sim.EffectiveDuration(def);
                if (cards[i].shownDuration != duration)
                {
                    cards[i].shownDuration = duration;
                    cards[i].hint.text = HintFor(def, duration);
                }
            }
            // 0.58 压在一整块黑台面上几乎看不见（实机截图的"卸力"卡就快没了）。抬到 0.72：
            // 还是能一眼分出"出不了"，但不至于读成"这张牌不存在"。
            cards[i].group.alpha = ok ? 1f : 0.72f;
            cards[i].button.interactable = ok;
        }
    }

    // ---------------- 时间轴 ----------------

    public void SyncTimeline(CombatSim sim)
    {
        // 同一条带子画两遍：先我方（垫在下面），再敌方（压在上面）。
        // 谁的方块盖住谁的格子，在画面上就是"撞上了"——和 CombatSim 的整格占位是同一套规则。
        // 方块本体不再建 Image：全部进 BandMesh 的梯形顶点（见 BandMesh.cs）。
        if (bandMesh != null) bandMesh.SetFlowTime(Time.time);   // 液体流动：格子里那些柔光带 / 气泡靠它动
        blockBuf.Clear();
        valueUsed = 0;
        // 先敌方后我方：BandMesh 按列表顺序画，后画的压住先画的。
        // 重叠时让玩家方块盖住敌方方块 —— 这是用户点名要的读法（"我的方格遮住怪物方格"）。
        FillTrack(sim, ActOwner.Enemy);
        FillTrack(sim, ActOwner.Player);
        if (bandMesh != null) bandMesh.SetBlocks(blockBuf);
        HideUnusedValues();
        SyncHitMarker(sim);
    }

    /// <summary>
    /// 敌方这一击落在哪一格：End 结算格上一圈红框 + 一行「命中 · 第 N 格」。
    /// 口径同 CombatSim.ResolveAt（Tick == a.End 那格结算），和方块第二行的「N 格后落地」用同一个 offset。
    /// </summary>
    private void SyncHitMarker(CombatSim sim)
    {
        int cell = -1;
        Act incoming = null;
        if (sim != null && !sim.IsOver)
        {
            int best = int.MaxValue;
            for (int i = 0; i < sim.Acts.Count; i++)
            {
                Act a = sim.Acts[i];
                if (a.Owner != ActOwner.Enemy || a.Resolved || a.Cancelled) continue;
                int offset = a.End - sim.Tick;
                if (offset < 0) offset = 0;
                if (offset < best) { best = offset; cell = offset; incoming = a; }
            }
            if (cell < 0 || cell >= SlotCount) cell = -1;
        }

        bool show = cell >= 0;
        // 命中格的上唇在 mesh 里烧红：带子外有三角、带子上有红唇，两个方向夹住那一格。
        if (bandMesh != null) bandMesh.SetHotCell(show ? cell : -1);
        if (hitCaret != null) hitCaret.gameObject.SetActive(show);
        if (hitHalo != null) hitHalo.gameObject.SetActive(show);
        if (hitGlow != null) hitGlow.gameObject.SetActive(show);
        if (hitLabelPlate != null) hitLabelPlate.gameObject.SetActive(show);
        if (sim != null) SyncPlan(sim, cell, incoming != null && incoming.Armor);
        if (hitLabel != null) hitLabel.text = show ? ("第 " + (cell + 1) + " 格命中   /   " + incoming.Damage + " 伤害" + (incoming.Armor ? " · 霸体" : "")) : "";
        if (!show) { hitCellShown = -1; return; }
        if (cell == hitCellShown) return;
        hitCellShown = cell;

        // 命中格的中心要按各自的 v 算：带子是梯形，顶边和底边的 x 不一样。
        float cx = bandMesh != null ? bandMesh.XAt(cell + 0.5f, 0f)
            : -SlotCount * SlotW * 0.5f + cell * SlotW + SlotW * 0.5f;
        float glowX = bandMesh != null ? bandMesh.XAt(cell + 0.5f, 0.5f) : cx;
        float caretY = BandY - SlotH * 0.5f - 12f;
        float labelY = BandY - SlotH * 0.5f - 37f;
        if (hitGlow != null) hitGlow.rectTransform.anchoredPosition = new Vector2(glowX, 0f);
        if (hitHalo != null) hitHalo.rectTransform.anchoredPosition = new Vector2(cx, caretY);
        if (hitCaret != null) hitCaret.rectTransform.anchoredPosition = new Vector2(cx, caretY);
        if (hitLabelPlate != null) hitLabelPlate.rectTransform.anchoredPosition = new Vector2(cx, labelY);
        if (hitLabel != null) hitLabel.rectTransform.anchoredPosition = new Vector2(cx, labelY);
    }

    /// <summary>
    /// 把一条时间轴上的动作画进带子。
    /// 2026-12-10 用户实机反馈后改的口径：一整张牌画成"一整条连续的液体"，不再按格拆成留缝的小块 ——
    /// 按格拆会读成"玻璃前面贴了几张红纸"，灌满玻璃管才像液体。占几格改由压在液体上的玻璃隔断去读。
    /// 方块里不再写字：字压在色块上又丑又容易互相叠，信息全部交给颜色 + 单独的数字层。
    /// </summary>
    private void FillTrack(CombatSim sim, ActOwner owner)
    {
        if (bandMesh == null) return;
        for (int i = 0; i < sim.Acts.Count; i++)
        {
            Act a = sim.Acts[i];
            if (a.Owner != owner) continue;
            if (a.Resolved || a.Cancelled) continue;

            int offset = a.Start - sim.Tick;
            int len = a.End - a.Start + 1;
            if (offset + len <= 0) continue;          // 整块已经流过去
            if (offset >= SlotCount) continue;        // 还没进带子

            // 起点可能是负的（牌已经走了一半）：只画还留在带子上的那一段
            int visStart = Mathf.Max(0, offset);
            int visLen = len - (visStart - offset);
            if (visLen <= 0) continue;

            // 一整条连续液体：左右两端顶到格子边界（带子的边框和玻璃隔断会压在上面）。
            BandMesh.Block block = new BandMesh.Block();
            block.t0 = visStart;
            block.t1 = Mathf.Min(visStart + visLen, SlotCount);
            block.color = BlockColor(a, owner);
            if (block.t1 > block.t0) blockBuf.Add(block);

            int val = BlockValue(a);
            if (val > 0)
            {
                // 数字压在这块牌「当前还留在带子上」的那一段的中心：牌被"现在"从左边吃掉时，
                // 数字跟着可见段走，不会跑出带子外。
                float centerT = (block.t0 + block.t1) * .5f;
                PlaceValue(centerT, val, owner);
            }
        }
    }

    /// <summary>
    /// 方块里写什么数字：伤害优先，其次格挡。回复/卸力/抽牌这类没有"数值强弱"的方块不写数字，
    /// 靠颜色和宽度读（2026-12-10 定的"只写数字"口径）。
    /// </summary>
    private static int BlockValue(Act a)
    {
        if (a.Damage > 0)
        {
            // 多段牌（剥皮这类）现在一整张牌只画一条色块，数字写总伤，
            // 才对得上卡面文案里的「共 10 点」；单段牌就是它自己。
            int span = a.End - a.Start + 1;
            return a.HitsPerTick > 0 && span > 1 ? a.Damage * span : a.Damage;
        }
        if (a.Block > 0) return a.Block;
        return 0;
    }

    /// <summary>把数字贴到带子的 t 坐标上（t=0 是最左格起点，t=SlotCount 是最右格终点）。</summary>
    private void PlaceValue(float centerT, int value, ActOwner owner)
    {
        if (valueLayer == null || bandMesh == null) return;
        TextMeshProUGUI t;
        if (valueUsed < valuePool.Count)
        {
            t = valuePool[valueUsed];
        }
        else
        {
            t = MakeText("Val" + valuePool.Count, valueLayer, "", 34,
                new Color(1f, 1f, 1f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(150f, 46f));
            t.overflowMode = TextOverflowModes.Overflow;
            TMP_FontAsset nf = NumeralFont();
            if (nf != null) t.font = nf;
            valuePool.Add(t);
        }
        valueUsed++;
        t.gameObject.SetActive(true);
        t.text = value.ToString();
        // 我方方块是亮色（青绿/蓝/金），数字用墨色；敌方是暗红，数字用近白 —— 对比度都照着底下色块取。
        t.color = owner == ActOwner.Player
            ? new Color(0.043f, 0.078f, 0.090f, 0.92f)
            : new Color(1f, 0.965f, 0.949f, 0.94f);
        t.rectTransform.anchoredPosition = new Vector2(bandMesh.XAt(centerT, 0.5f), 0f);
    }

    private void HideUnusedValues()
    {
        for (int i = valueUsed; i < valuePool.Count; i++)
        {
            if (valuePool[i] != null && valuePool[i].gameObject.activeSelf)
                valuePool[i].gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 数字字体：Barlow Semi Condensed SemiBold（SIL OFL 1.1，可随游戏分发）——是 Bahnschrift
    /// 那种"工业刻度"观感的开源替代。TMP 资产在运行时建（动态 SDF），失败就退回工程默认字库。
    /// </summary>
    private static TMP_FontAsset NumeralFont()
    {
        if (numeralFontTried) return numeralFont;
        numeralFontTried = true;
        Font f = Resources.Load<Font>("Fonts/BarlowSemiCondensed-SemiBold");
        if (f == null)
        {
            Debug.LogWarning("[数字] 没找到 Assets/Resources/Fonts/BarlowSemiCondensed-SemiBold.ttf，数字改用默认字库。");
            return null;
        }
        numeralFont = TMP_FontAsset.CreateFontAsset(f);
        if (numeralFont != null) numeralFont.name = "BarlowSemiCondensed-SemiBold (runtime)";
        else Debug.LogWarning("[数字] 运行时创建 TMP 字体资产失败，数字改用默认字库。");
        return numeralFont;
    }

    /// <summary>
    /// 方块颜色是唯一的信号：我方按牌型（攻击青绿 / 格挡蓝 / 卸力金），
    /// 敌方按危险度（越疼的红越亮，重甲用琥珀）。不带字也不影响读懂。
    /// </summary>
    private static Color BlockColor(Act a, ActOwner owner)
    {
        if (owner == ActOwner.Player)
        {
            if (a.Kind == CardKind.Stagger) return new Color(0.86f, 0.72f, 0.34f, 0.97f);
            if (a.Kind == CardKind.Guard) return new Color(0.40f, 0.60f, 0.88f, 0.97f);
            return new Color(0.34f, 0.84f, 0.74f, 0.97f);
        }
        if (a.Armor) return new Color(0.94f, 0.72f, 0.30f, 0.97f);
        float k = Mathf.Clamp01(a.Damage / 26f);
        return Color.Lerp(new Color(0.62f, 0.20f, 0.26f, 0.95f), new Color(0.96f, 0.34f, 0.40f, 0.98f), k);
    }

    // ---------------- 反馈 ----------------

    /// <summary>给玩家换一张立绘差分（attack / guard / skill / hurt）。
    /// 差分是画好的图，换图就是全部动作；没有这张图就返回 false，画面保持待机。</summary>
    public bool PlayPlayerVariant(string variant, float hold)
    {
        if (playerActor == null) return false;
        ActorAnimator a = playerActor.GetComponent<ActorAnimator>();
        if (a == null) return false;
        // 2026-12-11 晚：差分改由 Flux Kontext 生成（同一角色、同画风的三帧），
        // 起手/突刺/收势是画出来的像素，不再对单张立绘做程序化形变。
        // 2026-12-11 夜（用户：三帧看着像三张图跳变）：三张姿势之间再补一道斩击弧光，
        // 让"挥过去"这条轨迹由特效交代，眼睛就不会去数姿势差多少。
        if (variant == "attack" || variant == "skill")
        {
            bool ok = a.PlayAttack(hold);
            if (ok) PlayPlayerSlash(hold * 0.20f);
            return ok;
        }
        return a.PlayVariant(variant, hold);
    }

    /// <summary>斩击弧光：玩家出手瞬间从身前扫向敌人，0.2 秒淡出。运行时画，不占美术资源。</summary>
    public void PlayPlayerSlash(float delay)
    {
        if (root == null || playerActor == null || enemyActor == null) return;
        GameObject go = new GameObject("PlayerSlash", typeof(RectTransform), typeof(Image));
        RectTransform srt = go.GetComponent<RectTransform>();
        srt.SetParent(root, false);
        srt.sizeDelta = new Vector2(600f, 600f);
        srt.position = Vector3.Lerp(playerActor.transform.position, enemyActor.transform.position, 0.62f);
        srt.localRotation = Quaternion.Euler(0f, 0f, -14f);
        srt.localScale = Vector3.one * 0.74f;
        Image si = go.GetComponent<Image>();
        si.sprite = SlashSprite();
        si.raycastTarget = false;
        Color c0 = new Color(0.80f, 1f, 0.96f, 0f);
        Color c1 = new Color(0.80f, 1f, 0.96f, 0.92f);
        si.color = c0;
        Sequence sq = DOTween.Sequence().SetUpdate(true).SetTarget(this);
        sq.AppendInterval(Mathf.Max(0f, delay));
        sq.AppendCallback(() => { si.color = c1; });
        sq.Append(srt.DOScale(1.24f, 0.20f).SetEase(Ease.OutQuad));
        sq.Join(DOTween.To(() => si.color, c => si.color = c, c0, 0.20f).SetEase(Ease.OutQuad));
        sq.Join(srt.DORotate(new Vector3(0f, 0f, 6f), 0.20f).SetEase(Ease.OutQuad));
        sq.OnComplete(() => { if (go != null) Destroy(go); });
    }

    private static Sprite slashSprite;
    private static Sprite SlashSprite()
    {
        if (slashSprite != null) return slashSprite;
        const int n = 256;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float nx = (x + 0.5f) / n * 2f - 1f;
                float ny = (y + 0.5f) / n * 2f - 1f;
                float rad = Mathf.Sqrt(nx * nx + ny * ny);
                // 环带：半径 0.78 附近一条细弧
                float band = Mathf.Exp(-Mathf.Pow((rad - 0.78f) / 0.10f, 2f));
                // 角度窗口：只留右上到左下的一段，两端收细
                float ang = Mathf.Atan2(ny, nx);
                float k = Mathf.Clamp((ang - 0.10f) / 1.55f, -1f, 1f);
                float wnd = Mathf.Cos(k * Mathf.PI * 0.5f);
                wnd = Mathf.Pow(Mathf.Max(0f, wnd), 2.4f);
                // 内缘再亮一点，像刀锋
                float edge = Mathf.Exp(-Mathf.Pow((rad - 0.72f) / 0.05f, 2f)) * wnd * 0.45f;
                float al = Mathf.Clamp01(band * wnd + edge);
                px[y * n + x] = new Color(1f, 1f, 1f, al);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        slashSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return slashSprite;
    }

    /// <summary>敌人出手：整张图朝玩家冲一下再弹回。它命中的那一刻由 BattleSystem 调。</summary>
    public void PlayEnemyAttack()
    {
        if (enemyActor == null) return;
        ActorAnimator a = enemyActor.GetComponent<ActorAnimator>();
        if (a == null) return;
        a.Lunge(96f, 0.46f);
        a.Lean(-6f, 0.40f);
    }

    /// <summary>
    /// 教学提示条：屏幕上方一块半透明底板 + 一行大字。
    /// 教学提示原来塞在手牌上方那行 12px 说明里，试玩时没人看见 —— 教学必须有一块"看着像提示"的东西。
    /// 传空串则隐藏。
    /// </summary>
    public void SetTutorialGuide(string text)
    {
        if (tutorialGuide == null)
        {
            if (string.IsNullOrEmpty(text)) return;
            GameObject go = new GameObject("TutorialGuide", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            // 2026-12-11 反馈"屏幕上方讲解的文字遮住角色立绘"：贴到画面最上沿、避开中间的 Stage 行，
            // 宽度收窄到 900，左右两侧的 HUD 面板与敌方意图框都不挡。
            rt.sizeDelta = new Vector2(1030f, 68f);
            rt.anchoredPosition = new Vector2(0f, -29f);
            Image bgImg = go.GetComponent<Image>();
            UiSkin.Frame(bgImg,new Color(.015f,.046f,.06f,.94f),new Color(.44f,.83f,.77f,.68f),1,12);
            bgImg.raycastTarget = false;
            tutorialGuide = MakeText("TutorialGuideText", rt, text, 21,
                new Color(0.78f, 0.98f, 0.92f, 1f), TextAlignmentOptions.Center,
                Vector2.zero, new Vector2(1000f, 64f));
            rt.SetAsLastSibling();
            return;
        }
        Transform rootTr = tutorialGuide.transform.parent;
        bool show = !string.IsNullOrEmpty(text);
        if (rootTr != null) rootTr.gameObject.SetActive(show);
        if (!show) return;
        tutorialGuide.text = text;
        if (rootTr != null) rootTr.SetAsLastSibling();
    }

    /// <summary>出牌时的一次整体前倾。
    ///
    /// 2026-12-08 停用：一次 ±1° 转 + 一次 0.035 挤压，实际看是"抖一下"，
    /// 玩家读不出是在发力，只觉得画面在震。打击感改由立绘差分承担
    /// （ActorAnimator 接 {角色}_attack 图），差分没到位之前这里就什么都不做。
    /// 保留这个入口是因为调用点不少，等差分上线直接从这儿接。</summary>
    public void LeanPlayer(float degrees, float seconds)
    {
        // 差分未接入前：不位移、不形变，立绘保持静止。
    }

    public void FlashPlayer(Color color, bool hurt = false) { Flash(playerActor, color, hurt); }
    public void FlashEnemy(Color color, bool hurt = false) { Flash(enemyActor, color, hurt); }

    public void Flash(Image image, Color color, bool hurt = false)
    {
        if (image == null) return;
        // 有 ActorAnimator 的立绘，Update 每帧都在写 transform，外面的 tween 会被覆盖，
        // 所以挤压/抖动必须交给它叠加。
        ActorAnimator anim = image.GetComponent<ActorAnimator>();
        if (anim != null)
        {
            // hurt=true 才换受击差分；回血这种"亮一下"只闪白，不能摆出挨打的姿势。
            if (hurt) anim.PlayHit(true);
            else anim.FlashOnly(0.34f, 0.09f);
        }
        else
        {
            Transform t = image.transform;
            t.DOKill();
            t.localScale = Vector3.one;
            t.DOPunchScale(new Vector3(hurt ? 0.10f : 0.06f, hurt ? 0.10f : 0.06f, 0f), hurt ? 0.26f : 0.22f, 8, 0.6f).SetUpdate(true);
        }

        Image img = image;
        img.color = color;
        DOTween.To(() => img.color, c => img.color = c, Color.white, 0.20f).SetUpdate(true).SetTarget(this);
    }

    /// <summary>临时自检（2026-12-08）：差分静默失效时没人看得见 Log，
    /// 所以把关键信息写进项目根目录 variant_diag.txt，试玩一次就能确认到底哪一步断了。</summary>
    private void WriteVariantDiag(Sprite playerSprite, string playerKey)
    {
        try
        {
            ActorAnimator a = playerActor != null ? playerActor.GetComponent<ActorAnimator>() : null;
            string key = a != null ? a.VariantKey : "(none)";
            string line1 = "playerKey=" + (playerKey == null ? "null" : playerKey)
                + " sprite=" + (playerSprite == null ? "null" : playerSprite.name)
                + " spriteSize=" + (playerSprite == null ? "null"
                    : ((int)playerSprite.rect.width).ToString() + "x" + ((int)playerSprite.rect.height).ToString())
                + " animatorKey=" + key;
            string line2 = a == null
                ? "animator=null（差分与受击反馈全部走兜底）"
                : "animator=ok attack=" + a.CanLoadVariant("attack")
                  + " guard=" + a.CanLoadVariant("guard")
                  + " hit=" + a.CanLoadVariant("hit")
                  + " idleSprite=" + (a.IdleSprite == null ? "null" : a.IdleSprite.name);
            // 战斗立绘到底读的是 StreamingAssets 原图，还是 Resources 里那份旧导入？一行写清楚。
            string line3 = "streamingBattle=";
            try
            {
                string sp = System.IO.Path.Combine(Application.streamingAssetsPath,
                    "Player/" + (playerKey == null ? "?" : playerKey) + "_battle.png");
                line3 += System.IO.File.Exists(sp)
                    ? (new System.IO.FileInfo(sp).Length + "B@" + System.IO.File.GetLastWriteTime(sp).ToString("HH:mm:ss"))
                    : "none";
            }
            catch (System.Exception) { line3 += "err"; }
            string path = System.IO.Path.Combine(Application.dataPath, "..", "variant_diag.txt");
            System.IO.File.WriteAllText(path, line1 + "\n" + line2 + "\n" + line3 + "\n");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[CombatView] 差分自检写文件失败：" + e.Message);
        }
    }

    /// <summary>跳字（旧签名）：只有一行主信息。保留着给其它调用方用。</summary>
    public void ShowFloat(Vector3 world, string content, Color color, int size = 34)
    {
        ShowFloat(world, content, color, size, null, Color.white, false);
    }

    /// <summary>
    /// 跳字：一条主数字 + 一行副信息，弹入、上飘、伤害带柔光爆闪。
    /// 2026-12-11 反馈"格挡成功回复和受伤叠在一起、跳字很平"——两个问题都在这：
    ///   1) 同一 tick 的事件由 BattleSystem 先归并成"主 + 副"，这里只画一条；
    ///   2) 同一边 0.5 秒内还在飘的跳字会往上让 52px，不再重合；
    ///   3) 动画从"匀速上飘"改成 弹入(0.62→1.22→1.0) + 两段上飘 + 后段淡出。
    /// </summary>
    public void ShowFloat(Vector3 world, string main, Color color, int size,
        string sub, Color subColor, bool burst)
    {
        if (root == null) return;
        Vector2 local;
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, world, cam, out local);

        float now = Time.time;
        int stack = 0;
        for (int i = floatStack.Count - 1; i >= 0; i--)
        {
            RectTransform other = floatStack[i];
            if (other == null) { floatStack.RemoveAt(i); floatStackTime.RemoveAt(i); continue; }
            if (now - floatStackTime[i] > 0.5f) continue;
            if (Mathf.Abs(other.anchoredPosition.x - local.x) < 190f) stack++;
        }

        Vector2 baseLocal = local + new Vector2(UnityEngine.Random.Range(-10f, 10f), stack * 52f);

        // 爆闪：柔光点压在字底下，只活 0.3 秒，负责"这一下打到了"的冲击感。
        if (burst)
        {
            GameObject go = new GameObject("FloatBurst", typeof(RectTransform));
            go.transform.SetParent(root, false);
            RectTransform grt = (RectTransform)go.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.pivot = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(size * 5.2f, size * 5.2f);
            grt.anchoredPosition = baseLocal;
            Image glow = go.AddComponent<Image>();
            glow.sprite = CardMotes.SoftSprite();
            glow.raycastTarget = false;
            glow.color = new Color(color.r, color.g, color.b, 0.45f);
            grt.SetAsLastSibling();
            grt.localScale = Vector3.one * 0.42f;
            grt.DOScale(1.18f, 0.30f).SetEase(Ease.OutQuad);
            glow.DOFade(0f, 0.30f).SetEase(Ease.OutQuad).OnComplete(() =>
            {
                if (go != null) Destroy(go);
            });
        }

        string content = string.IsNullOrEmpty(sub)
            ? main
            : main + "\n<size=" + Mathf.Max(12, Mathf.RoundToInt(size * 0.52f)) + "><color=#" +
              ColorUtility.ToHtmlStringRGBA(subColor) + ">" + sub + "</color></size>";

        // 字号放大之后高度要给够，不然两行会被裁。
        TextMeshProUGUI text = MakeText("Float", root, content, size, color, TextAlignmentOptions.Center,
            baseLocal, new Vector2(480f, size * 3.2f));
        text.fontStyle = FontStyles.Bold;   // 默认字重在大背景上偏细，数字要能一眼读到
        RectTransform rt = text.rectTransform;
        rt.SetAsLastSibling();
        floatStack.Add(rt);
        floatStackTime.Add(now);

        // 弹入 + 轻微歪一下再回正（纯放大像 UI 拉伸，带一点角度才像"被砸出来"）
        rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-4f, 4f));
        rt.localScale = Vector3.one * 0.62f;
        rt.DORotate(Vector3.zero, 0.18f).SetEase(Ease.OutQuad);
        rt.DOScale(1.22f, 0.085f).SetEase(Ease.OutQuad)
          .OnComplete(() => rt.DOScale(1f, 0.10f).SetEase(Ease.OutQuad));

        // 上飘：先弹 34px（跟着爆闪），再慢慢漂 82px
        Vector2 start = baseLocal;
        rt.DOAnchorPos(start + new Vector2(0f, 34f), 0.16f).SetEase(Ease.OutQuad)
          .OnComplete(() => rt.DOAnchorPos(start + new Vector2(0f, 116f), 0.77f).SetEase(Ease.OutQuad));

        // 前 0.64 秒亮着，之后 0.32 秒淡出
        text.DOFade(0f, 0.32f).SetDelay(0.64f).SetEase(Ease.InQuad).OnComplete(() =>
        {
            if (rt != null) Destroy(rt.gameObject);
        });
    }

    public Vector3 PlayerWorld { get { return playerActor != null ? playerActor.transform.position : new Vector3(Screen.width * 0.3f, Screen.height * 0.55f, 0f); } }
    public Vector3 EnemyWorld { get { return enemyActor != null ? enemyActor.transform.position : new Vector3(Screen.width * 0.7f, Screen.height * 0.55f, 0f); } }

    public Image PlayerActor { get { return playerActor; } }
    public Image EnemyActor { get { return enemyActor; } }
}

/// <summary>
/// 手牌悬停。卡面是 150×224 的整张图，鼠标经过时只放大 7%——
/// 放大再多就会盖住邻牌，而这是"这张我点得动"的提示，不是展示。
/// 只 kill 自己那条 tween，免得把 LayoutHand 的入场动画一起停掉。
/// </summary>
public class CombatCardHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
    UnityEngine.EventSystems.IPointerExitHandler
{
    public RectTransform rt;
    private Button button;
    public Action<bool> onFocus;
    private void OnDisable() { onFocus?.Invoke(false); }
    private Tween tween;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
    {
        if (button != null && !button.interactable) return;
        if (rt == null) rt = transform as RectTransform;
        if (rt == null) return;
        if (tween != null) tween.Kill();
        onFocus?.Invoke(true);
        tween = rt.DOScale(1.125f, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e)
    {
        if (rt == null) rt = transform as RectTransform;
        if (rt == null) return;
        if (tween != null) tween.Kill();
        onFocus?.Invoke(false);
        tween = rt.DOScale(1f, 0.14f).SetEase(Ease.OutQuad).SetUpdate(true);
    }
}
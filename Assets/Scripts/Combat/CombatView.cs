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
public partial class CombatView : MonoBehaviour
{
    public Action<int> CardClicked;

    // ---- 传送带 ----
    private const int SlotCount = 10;
    private const float SlotW = 150f;
    // 2026-12-10 晚：两条轨道合成一条玻璃带（参考 Docs\美术风格试片\战斗_概念8_走廊即牌桌.jpg）。
    // 带子 100 高、10 格 x 150 宽；双方方块都画在同一条带子上，整格占位与格子宽度都没变。
    private const float SlotH = 120f;
    private const float BandY = -187f;
    private const float BandTaper = 0.944f;

    // ---- 手牌 ----
    private const float CardW = 176f;
    private const float CardH = 236f;
    private const float CardGap = 18f;
    private const float HandY = -409f;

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
    private const float ActorPlayerY = 162f;   // 脚底 = ConsoleTopY，人是站在台子后面
    private const float ActorEnemyX = 373f;
    // 2026-12-10 怪物重画：Enemy/*.png 已换成"内容裁到画布边"的 1024 方图，底部留白只剩 4~5px。
    // 脚底对齐 ConsoleTopY：imageBottom = ConsoleTopY - (5/1024)*H ≈ -202.5 → Y = imageBottom + H/2 ≈ 57.5。
    private const float ActorEnemyY = 124f;
    private const float ActorPlayerH = 560f;
    private const float ActorEnemyH = 480f;

    // ---- 乙：底部操作台 / 生命维持罐 / 层数表盘（2026-12-10）----
    // 时间轴与手牌都装进这块台面里；立绘画在台面之前（更远），台面盖住它们的脚。
    private const float ConsoleTopY = -106f;
    // 乙-v2：左右两侧改成贴屏幕边缘定位。之前用画布中心固定坐标（±878），
    // 在 Free Aspect（1.61:1）下可见画布半宽只有约 915，罐子/表盘会被切掉半截。
    private const float TankMargin = 56f;    // 罐子离屏幕左右边的距离
    private const float TankW = 96f;
    private const float TankH = 334f;
    private const float DialMargin = 40f;    // 表盘离右上角的距离
    private const float HandScale = 1f;   // 手牌不多时的上限；满手时按可用宽度缩放

    private static readonly Color Ink = new Color(0.953f, 0.937f, 0.902f, 1f);
    private static readonly Color Dim = new Color(0.55f, 0.62f, 0.62f, 1f);
    private static readonly Color Mint = new Color(0.72f, 0.90f, 0.86f, 1f);
    private static readonly Color Red = new Color(0.80f, 0.30f, 0.38f, 1f);

    // ---- 质感层（2026-06 界面返工）----
    // 之前 HUD 是一堆裸字叠在背景上，时间轴是一块平涂矩形，卡牌是直接贴上去的图。
    // 这一组颜色只做"承托"：底板、格线、血条、压角。不加新美术，全靠运行时画。

    private static readonly Color BarBack = new Color(0.11f, 0.10f, 0.15f, 0.92f);
    private static readonly Color BarGhost = new Color(0.80f, 0.34f, 0.38f, 0.50f);
    private static readonly Color BarPlayer = new Color(0.62f, 0.92f, 0.82f, 1f);
    private static readonly Color BarEnemy = new Color(0.88f, 0.42f, 0.48f, 1f);
    /// <summary>已占格方块上的字：方块现在是亮底，字必须反过来。</summary>

    internal class CardSlot
    {
        public CardTerms terms;
        public bool fresh;
        public int shownDuration, shownDamage = -1, shownBlock = -1;
        public RectTransform rt;
        public Image bg;
        public TextMeshProUGUI name;
        public TextMeshProUGUI hint;
        public Button button;
        public CanvasGroup group;
        public TextMeshProUGUI cost;
        public InstrumentFace stock,trim;
        public TextMeshProUGUI kindTag,stat;
        public ShiftIcon clock,sign,basket;
        public GameObject upgradeBadge;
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

        // 压角与左上状态底板垫在文字下。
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
        if(Tutorial.Active)view.BuildLayerDial();        // 右上角层数表盘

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

        // 两行行动和命中列共享一套十格坐标。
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
            TextMeshProUGUI num = MakeText("Num" + i, rt, (i + 1).ToString("00"), 17,
                new Color(0.80f, 0.95f, 0.90f, 0.26f), TextAlignmentOptions.Center,
                new Vector2(bandMesh.XAt(i+.5f,.84f)-52,SlotH*.34f),new Vector2(29,22));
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
    RectTransform hudPlate;
    public void FitHud(bool energy,bool resource)
    {
        if(!hudPlate)return;
        float height=resource?(energy?138:104):energy?103:68;
        if(hudPlate.sizeDelta.y!=height)hudPlate.sizeDelta=new Vector2(311,height);
    }
    private void BuildHudPlates(Transform hudParent)
    {
        if (!hudParent) return;
        var go=new GameObject("HudPlateLeft",typeof(RectTransform));
        go.transform.SetParent(hudParent,false);
        hudPlate=(RectTransform)go.transform;
        UiSkin.SetRect(go,Vector2.up,Vector2.up,new Vector2(35,-25),new Vector2(311,140));
        InstrumentFace.Add(go.transform,InstrumentFace.Style.Readout,Mint);
        go.transform.SetSiblingIndex(1);
    }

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
            rt.sizeDelta = new Vector2(SlotW * BandTaper - 7f, 7f);
            rt.anchoredPosition = new Vector2(bandMesh.XAt(i+.5f,.065f),-SlotH*.435f);
            strip.raycastTarget = false;
            strip.color = Color.clear;
            plan[i] = strip;
        }
        planText = MakeText("PlanHint", root, "", 19, Mint, TextAlignmentOptions.Right,
            new Vector2(323f, BandY + SlotH / 2f + 15f), new Vector2(836f, 28f));
        planText.enableWordWrapping = false;
        planText.enableAutoSizing = true;
        planText.fontSizeMin = 14f;
        planText.fontSizeMax = 19f;
    }

    private CombatSim previewSource;
    private static readonly Color LinkGold = new Color32(255,201,87,255);
    private Image linkMark;
    private CombatSim queueSource, projected;
    private int queueTick, queueCount, queueGuard, previewGuard, queueGauge, previewGauge;
    private readonly Dictionary<int,int> waitPlans = new Dictionary<int,int>();
    private readonly Dictionary<int,CombatSim.Forecast> handPlans = new Dictionary<int,CombatSim.Forecast>();

    // Use real settlement for both the cards in hand and the tracks.
    private void ReadQueue(CombatSim sim)
    {
        if (queueSource==sim && queueTick==sim.Tick && queueCount==sim.StatCardsPlayed &&
            queueGuard==sim.GuardReady && queueGauge==sim.Gauge) return;
        queueSource=sim;
        queueTick=sim.Tick;
        queueCount=sim.StatCardsPlayed;
        queueGuard=sim.GuardReady;
        queueGauge=sim.Gauge;
        focusCue=null;
        shieldTip=null;
        handPlans.Clear();
        waitPlans.Clear();
        projected=null;
        int end=sim.PlayerEnd();
        if (end<=sim.Tick) return;
        projected=sim.PracticeCopy();
        while(!projected.IsOver && projected.Tick<end) projected.Step();
    }

    private CombatSim.Forecast ReadCard(CombatSim sim,int index)
    {
        ReadQueue(sim);
        if (!handPlans.TryGetValue(index,out var prediction))
            handPlans[index]=prediction=sim.Preview(index);
        return prediction;
    }

    private int WindowDelay(CombatSim sim,int index)
    {
        ReadQueue(sim);
        if (!waitPlans.TryGetValue(index,out int delay))
            waitPlans[index]=delay=sim.WaitForWindow(index);
        return delay;
    }

    private Act QueuedLink(Act incoming)
    {
        if (incoming==null || projected==null) return incoming;
        var future=projected.Acts.Find(a=>a.Id==incoming.Id);
        return future!=null && (future.Intercepted || future.SweepGuard>0)?future:incoming;
    }

    private void ShowWindow(CombatSim sim,Act incoming)
    {
        int slot=incoming==null?-1:incoming.End-sim.Tick-2;
        if(!sim.Salvaging || slot<0 || slot>=SlotCount || incoming.Intercepted ||
            (sim.Gauge<StyleDef.SalvageCost && (projected==null || projected.Gauge<StyleDef.SalvageCost) &&
            QueuedLink(incoming)==incoming))
        {
            if(linkMark)linkMark.gameObject.SetActive(false);
            return;
        }
        if(!linkMark)
        {
            linkMark=UiSkin.CreatePanel(band,"Window",LinkGold);
            linkMark.raycastTarget=false;
            var center=new Vector2(.5f,.5f);
            UiSkin.SetRect(linkMark.gameObject,center,center,Vector2.zero,new Vector2(16,16));
            linkMark.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            var core=UiSkin.CreatePanel(linkMark.transform,"Core",FieldInk);
            core.raycastTarget=false;
            UiSkin.SetRect(core.gameObject,center,center,Vector2.zero,new Vector2(7,7));
        }
        linkMark.gameObject.SetActive(true);
        linkMark.rectTransform.anchoredPosition=plan[slot].rectTransform.anchoredPosition;
        bool gold=sim.Linked && !incoming.Armor && (sim.Gauge>=StyleDef.InterceptCost ||
            (projected!=null && projected.Gauge>=StyleDef.InterceptCost));
        var queued=projected?.Acts.Find(a=>a.Id==incoming.Id);
        bool paired=queued!=null && (queued.Intercepted || queued.SweepGuard>0);
        bool ready=paired || sim.Gauge>=(gold?StyleDef.InterceptCost:StyleDef.SalvageCost);
        Color mark=paired ? (queued.Intercepted?LinkGold:Mint) : gold?LinkGold:Mint;
        linkMark.color=mark;
        linkMark.rectTransform.localScale=Vector3.one*(ready?1.18f: .87f);
        mark.a=ready?1f:.46f;
        plan[slot].color=mark;
    }

    private bool SalvageHint(CombatSim sim,CardDef def,CombatSim.Forecast result)
    {
        var card=result.Card;
        if (!sim.Salvaging || card==null || (def.GaugeDamagePercent==0 && def.Block==0))return false;
        string label;
        Color tint=Mint;
        if(card.OverloadHit)
        {
            tint=LinkGold;
            label=(card.PerfectHit?"反击过载":"过载清运")+"    /    伤害 "+card.HitTotal+(card.Intercepted?"    ·    截击":"");
        }
        else if(card.Intercepted)
        {
            tint=LinkGold;
            label="截击    /    伤害 "+card.HitTotal+"    ·    打断";
        }
        else if(card.SweepGuard>0)
            label="磁吸飞轮    /    伤害 "+card.HitTotal+"    ·    护 6";
        else if(def.GaugeDamagePercent>0)
            label=def.Name+"    /    伤害 "+card.HitTotal+(card.ConsumeGauge?"    ·    耗尽废料":"    ·    保留");
        else if(result.Blocked>0)
            label="格挡 "+result.Blocked+"    /    废料 "+result.Gauge+(card.FetchedHaul?"    ·    抽清运":"");
        else return false;
        if(def.GaugeDamagePercent>0 && !card.OverloadHit && !card.Intercepted && card.SweepGuard==0)
        {
            int delay=WindowDelay(sim,hovered);
            if(delay>0)label=def.Name+"    /    伤害 "+card.HitTotal;
        }
        if(card.RelicNote!=null && !card.OverloadHit)
            label=(card.Intercepted?"截击":def.Name)+"    /    伤害 "+card.HitTotal+"    ·    "+card.RelicNote;
        if(card.Reflected>0)label+="    追击 +"+card.Reflected;
        if (result.FieldLoss>0) label+="    地形 -"+result.FieldLoss;
        if(result.Hurt>0)
        {
            label+="    <color=#FFAD92>受伤 "+result.Hurt+"</color>";
        }
        planText.color=tint;
        planText.text=label;
        return true;
    }
    private int previewTick = -1, previewIndex = -1, previewPlayed = -1;
    private CombatSim.Forecast forecast;

    private void SyncPlan(CombatSim sim, int hit, Act incoming)
    {
        CardDef def = hovered >= 0 && hovered < sim.Hand.Count ? sim.Hand[hovered] : null;
        string why = null;
        if (def != null && !sim.CanPlay(hovered, out why)) def = null;
        int first = def == null ? -1 : sim.NextSlot() - sim.Tick - 1;
        int last = def == null ? -1 : first + sim.PlannedDuration(def) - 1;
        string id = def == null ? null : CardLibrary.BaseId(def.Id);
        if (def != null && def.Instant)
        {
            first = last = -1;
            if (id == CardLibrary.Rewind)
            {
                var move = sim.RewindTarget();
                first = move.Start - sim.Tick - 1;
                last = move.End - sim.Tick - 1;
            }
        }
        Color tint = def == null ? Mint : CardPalette.Of(def.Kind);
        for (int i = 0; i < SlotCount; i++)
        {
            bool covered = i >= first && i <= last;
            plan[i].color = covered ? tint : Color.clear;
            numbers[i].color = i == hit ? new Color32(255,195,135,255) :
                covered ? Color.white : new Color(.8f,.93f,.90f,.84f);
        }
        ShowWindow(sim,incoming);
        if (def == null)
        {
            planText.color = new Color32(255,195,135,255);
            planText.text = why ?? "";
            return;
        }
        string message = def.Name + "    /    第 " + (first + 1) + (first == last ? "" : " - " + (last + 1)) + " 格";
        if (def.Instant)
        {
            message = def.Name + "    /    即时生效";
            switch (id)
            {
                case CardLibrary.Rewind:
                    var move = sim.RewindTarget();
                    int refund = move.Refund + (CardLibrary.IsUpgraded(def.Id) ? 1 : 0);
                    message = "撤回「" + move.Name + "」   /   返还 " +
                        Mathf.Min(refund, sim.EnergyCap-sim.Energy) + " 灵能";
                    break;
                case CardLibrary.Freeze: message += "    敌招推迟 4 格，抽 1 张牌"; break;
                case CardLibrary.Afterimage: message += "    伤害 " + sim.RepeatDamage(def); break;
                case CardLibrary.Advance: message += "    灵能 +" + Mathf.Min(2,sim.EnergyCap-sim.Energy); break;
                case CardLibrary.Overclock: message += "    长攻击缩短 1 格"; break;
            }
        }
        if (id == CardLibrary.Rupture)
        {
            int stacks = sim.QueuedMarks();
            message += "    引爆 +"+stacks*5;
        }
        bool defense = def.Block > 0 || def.Kind == CardKind.Stagger;
        if (incoming != null)
        {
            if (previewSource != sim || previewTick != sim.Tick || previewIndex != hovered || previewPlayed != sim.StatCardsPlayed || previewGuard != sim.GuardReady || previewGauge!=sim.Gauge)
            {
                previewSource = sim;
                previewTick = sim.Tick;
                previewIndex = hovered;
                previewPlayed = sim.StatCardsPlayed;
                previewGuard=sim.GuardReady;
                previewGauge=sim.Gauge;
                forecast = sim.Salvaging || sim.ComboActive?ReadCard(sim,hovered):sim.Preview(hovered);
            }
            int target = forecast.Hit - sim.Tick - 1;
            Color warning = new Color32(255,178,116,255);
            if (forecast.Outcome != CombatOutcome.None)
            {
                bool win = forecast.Outcome == CombatOutcome.Win;
                int ticks = forecast.ThroughTick - sim.Tick;
                string when = ticks == 0 ? "立即" : ticks + " 格后";
                planText.text = def.Name + "    /    " + when + (win
                    ? "预计击杀    ·    剩余 " + forecast.RemainingHp + " 生命"
                    : "将失联    ·    致命来源「" + forecast.Cause + "」");
                planText.color = win ? new Color32(130,255,194,255) : new Color32(255,154,123,255);
                return;
            }
            if(SalvageHint(sim,def,forecast))return;
            if(sim.Chaining && def.HitsPerTick>0 && forecast.Card!=null && forecast.Card.Resolved)
                message+="    "+(forecast.Card.ChainFinisher?"爆发":"叠标记")+" · 伤害 "+forecast.Card.HitTotal;
            if(forecast.Card!=null && forecast.Card.Reflected>0)message+="    追击 +"+forecast.Card.Reflected;
            if (forecast.Strikes > incoming.Strikes)
                message += forecast.Strikes >= (incoming.Threat==Threat.Gate && sim.Config.FacilityFloor==8?1:2)
                    ? "    破甲 -8" : "    破甲 1/2";
            if (forecast.NoHit) message += "    未命中";
            else if (forecast.Interrupted) message += "    可打断";
            else
            {
                if (defense && target > last) { message += "    提前 " + (target-last) + " 格结束"; tint = warning; }
                else if (defense && target < first) { message += "    晚 " + (first-target) + " 格起手"; tint = warning; }
                else if (def.Kind == CardKind.Stagger && incoming.Armor) { message += "    霸体，无法打断"; tint = warning; }
                else if (def.Kind == CardKind.Attack && (last == target || (def.HitsPerTick > 0 && first <= target && last >= target)))
                    message += "    同格敌人先命中";
                if (defense || forecast.Blocked > 0 || id == CardLibrary.Rewind || forecast.Hurt > 0)
                {
                    if (forecast.Blocked > 0) message += "    挡下 " + forecast.Blocked;
                    if (forecast.Hurt > 0) message += "    受伤 " + forecast.Hurt;
                    if (forecast.Heal > 0) message += " · 回血 " + forecast.Heal;
                    if (forecast.Hurt > 0 && defense) tint = warning;
                }
                if (forecast.Hit != incoming.End) message += "    命中移至第 " + (target+1) + " 格";
            }
        }
        if(incoming!=null && forecast.Card?.RelicNote!=null)
            message+="    <color=#FFCF7C>"+forecast.Card.RelicNote+"</color>";
        else if(incoming!=null && !string.IsNullOrEmpty(forecast.StyleNote))message+="   "+forecast.StyleNote;
        message += sim.LandingHint(def);
        if (incoming != null && (forecast.RemainingHp != sim.PlayerHp || forecast.FieldLoss + forecast.SelfLoss > 0))
            message += "    生命 → " + forecast.RemainingHp;
        planText.color = tint;
        planText.text = message;
    }

    private void BuildBandLabels()
    {
        // 顶边比底边窄，字要贴着顶边的左端，不能拿底边那套坐标。
        float nowX = bandMesh != null ? bandMesh.XAt(0f, 1f) - 6f : -SlotCount * SlotW * 0.5f + 4f;
        TextMeshProUGUI now = MakeText("LabelNow", root, "现在", 16,
            new Color(0.72f, 0.90f, 0.86f, 0.88f), TextAlignmentOptions.Left,
            new Vector2(nowX, BandY + SlotH * 0.5f + 13f), new Vector2(80f, 14f));
        now.rectTransform.pivot = new Vector2(0f, 0.5f);

        float caretY = BandY - SlotH * 0.5f - 9f;
        float labelY = BandY - SlotH * 0.5f - 30f;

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
        hcrt.sizeDelta = new Vector2(30f, 14f);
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
        plrt.sizeDelta = new Vector2(196f, 26f);
        plrt.anchoredPosition = new Vector2(0f, labelY);
        Image pli = plateGo.GetComponent<Image>();
        UiSkin.Frame(pli, new Color(0.020f, 0.030f, 0.040f, 0.62f),
            new Color(0.95f, 0.55f, 0.55f, 0.18f), 1, 10);
        pli.raycastTarget = false;
        hitLabelPlate = pli;
        plateGo.SetActive(false);

        hitLabel = MakeText("HitLabel", root, "", 17, new Color(1f, 0.82f, 0.80f, 0.98f),
            TextAlignmentOptions.Center, new Vector2(0f, labelY), new Vector2(192f, 24f));
        hitLabel.enableAutoSizing = true;
        hitLabel.fontSizeMin = 14;
        hitLabel.fontSizeMax = 17;
        hitLabel.enableWordWrapping = false;
        hitLabel.text = "";
    }

    // ---------------- 乙：操作台 / 立绘落地 / 生命维持罐 / 层数表盘 ----------------
    // 这一段全是「观感层」：不碰 CombatSim，也不碰格子的占位与遮盖判定。
    // 硬约束（Docs\战斗界面_层级规范.md）：两条轨道仍然一格一格铺满，
    // 敌我双方的占位块还在同一个时间坐标系上 —— 这里只改它们画在哪、谁盖谁。


    private TextMeshProUGUI dialText;
    private readonly List<Image> dialDots = new List<Image>();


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
        rt.anchoredPosition = Vector2.zero;
        rt.anchorMax=new Vector2(1f,.5f);
        rt.sizeDelta=new Vector2(0,ConsoleTopY);

        Image img = go.GetComponent<Image>();
        // alpha 0.90 是一整块纯黑死区（占屏高约 1/3，透不出地板）。降到 0.70，
        // 让湿地板的反光透上来一层，台面才像"罩在地板上的玻璃操作台"而不是把画面切掉一刀。
        UiSkin.Frame(img, new Color(0.016f, 0.048f, 0.064f, 0.96f),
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
        eimg.color = new Color32(200,158,91,224);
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
    private static readonly Color DarkGlass=new Color32(9,27,30,223);
    private InstrumentFace playerVessel, enemyVessel, crystals;
    private TextMeshProUGUI fuel, counts, beyond;

    private void BuildVitalTanks()
    {
        playerVessel = Vessel("TankPlayer",false,new Color32(97,241,199,255));
        enemyVessel = Vessel("TankEnemy",true,new Color32(255,111,118,255));
        BuildReadouts();
    }

    private InstrumentFace Vessel(string name,bool right,Color tint)
    {
        var go = new GameObject(name,typeof(RectTransform));
        var rt=(RectTransform)go.transform;
        rt.SetParent(root,false);
        rt.anchorMin=rt.anchorMax=new Vector2(right?1:0,.5f);
        rt.sizeDelta=new Vector2(TankW,TankH);
        rt.anchoredPosition=new Vector2((right?-1:1)*(TankMargin+TankW*.5f),ConsoleTopY+TankH*.5f);
        AddSoft(rt,"Glow",Vector2.zero,new Vector2(225,TankH*1.14f),new Color(tint.r,tint.g,tint.b,.2f));
        var label = UiSkin.CreatePanel(rt,"Readout",DarkGlass);
        var center = new Vector2(.5f,.5f);
        UiSkin.SetRect(label.gameObject,center,center,new Vector2(0,275-rt.anchoredPosition.y),
            new Vector2(166,right?64:44));
        UiSkin.Frame(label,DarkGlass,new Color32(171,133,78,255),1,10);
        return InstrumentFace.Add(rt,InstrumentFace.Style.Vessel,tint);
    }

    // 数字与读数底板放在同一层，避免场景内的旧文字落到玻璃板后。
    public void AttachVitalLabels(TextMeshProUGUI player,TextMeshProUGUI enemy)
    {
        void PlaceLabel(InstrumentFace tank,TextMeshProUGUI text)
        {
            if (!text) return;
            var panel=tank.transform.parent.Find("Readout");
            text.transform.SetParent(panel,false);
            UiSpecApply.Stretch(text.gameObject);
            text.rectTransform.offsetMin=new Vector2(4,2);
            text.rectTransform.offsetMax=new Vector2(-4,-2);
            text.alignment=TextAlignmentOptions.Center;
            text.raycastTarget=false;
            text.enableWordWrapping=false;
            text.fontSizeMax=text.fontSize;
            text.fontSizeMin=14;
            text.enableAutoSizing=true;
            text.color=Ink;
        }
        PlaceLabel(playerVessel,player);
        PlaceLabel(enemyVessel,enemy);
    }

    public void SetHpBars(int playerHp,int playerMax,int enemyHp,int enemyMax)
    {
        float p = playerMax>0 ? Mathf.Clamp01((float)playerHp/playerMax) : 0;
        float e = enemyMax>0 ? Mathf.Clamp01((float)enemyHp/enemyMax) : 0;
        playerVessel.Fill(p,lastPlayerRatio<0);
        enemyVessel.Fill(e,lastEnemyRatio<0);
        lastPlayerRatio=p;lastEnemyRatio=e;
    }

    private void BuildReadouts()
    {
        var c=new Vector2(.5f,.5f);
        RectTransform Panel(string id,float x,Color tint)
        {
            var go=new GameObject(id,typeof(RectTransform));
            go.transform.SetParent(root,false);
            UiSkin.SetRect(go,c,c,new Vector2(x,-361),new Vector2(334,126));
            InstrumentFace.Add(go.transform,InstrumentFace.Style.Readout,tint);
            return (RectTransform)go.transform;
        }
        var left=Panel("EnergyMeter",-710,Mint);
        fuel=MakeText("Available",left,"",23,Mint,TextAlignmentOptions.Center,
            new Vector2(0,37),new Vector2(300,30));
        crystals=InstrumentFace.Add(left,InstrumentFace.Style.Charge,new Color32(76,237,204,255));
        UiSkin.SetRect(crystals.gameObject,c,c,new Vector2(0,1),new Vector2(276,34));
        counts=MakeText("Piles",left,"",17,Ink,TextAlignmentOptions.Center,
            new Vector2(0,-32),new Vector2(308,26));

        beyond=MakeText("BeyondTrack",band,"",17,FieldGold,TextAlignmentOptions.Center,
            new Vector2(bandMesh.XAt(SlotCount-.55f,.5f),BandMesh.LaneOffset(true,SlotH)),new Vector2(140,32));
        beyond.enableWordWrapping=false;
        beyond.enableAutoSizing=true;
        beyond.fontSizeMin=14;
        beyond.fontSizeMax=17;
        for(int i=0;i<2;++i)
        {
            float y=BandY+BandMesh.LaneOffset(i==0,SlotH);
            var col=i==0?new Color32(255,170,151,255):new Color32(144,240,214,255);
            MakeText("Lane"+i,root,i==0?"敌方":"我方",18,col,TextAlignmentOptions.Center,
                new Vector2(-809,y),new Vector2(92,30));
        }
    }

    private (int,int,int,int,int) lastEnergy;
    private void ReadInstruments(CombatSim sim)
    {
        int cost = hovered>=0 && hovered<sim.Hand.Count ? sim.EffectiveCost(sim.Hand[hovered]) : -1;
        // 停表和悬停时战斗仍逐帧请求刷新，同一读数不重复拼接文字。
        var energy=(sim.Energy,sim.EnergyCap,cost,sim.DrawPileCount,sim.DiscardPileCount);
        if (energy.Equals(lastEnergy))return;
        lastEnergy=energy;
        crystals.Charge(sim.EnergyCap,sim.Energy,Mathf.Max(0,cost));
        fuel.text="灵能   "+sim.Energy+" / "+sim.EnergyCap+(cost>=0 ? "      费用 "+cost : "");
        fuel.color=cost>sim.Energy?new Color32(255,152,125,255):Mint;
        counts.text="待抽  "+sim.DrawPileCount+"      /      弃牌  "+sim.DiscardPileCount;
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

        InstrumentFace.Add(rt,InstrumentFace.Style.Dial,FieldGold);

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

        dialText = MakeText("DialText", rt, "第 1 层", 15, new Color(0.72f, 0.90f, 0.86f, 0.95f),
            TextAlignmentOptions.Center, Vector2.zero, new Vector2(90f, 20f));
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
        rt.sizeDelta = new Vector2(1030f, CardH);
        rt.anchoredPosition = new Vector2(0f, HandY);
        // 乙：整排手牌缩到 0.82。不缩的话 224 高的卡会压到下面那条敌方轨道。
        rt.localScale = new Vector3(HandScale, HandScale, 1f);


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
        if (hovered >= sim.Hand.Count) hovered = -1;
        handSignature = sig;

        while (cards.Count < sim.Hand.Count)
        {
            var next = CreateCardSlot();
            next.rt.gameObject.SetActive(false);
            cards.Add(next);
        }
        for (int i = 0; i < cards.Count; i++)
        {
            bool used = i < sim.Hand.Count;
            cards[i].fresh = used && !cards[i].rt.gameObject.activeSelf;
            cards[i].rt.gameObject.SetActive(used);
            if (!used) continue;
            ApplyCard(cards[i], sim.Hand[i]);
        }

        LayoutHand(sim.Hand.Count, instant);
        RefreshAffordable(sim);
    }

    internal static CardSlot PrintCard(Transform parent,CardDef card)
    {
        var slot=CreateFace(parent,null);
        ApplyCard(slot,card);
        slot.cost.text=card.Cost.ToString();
        var gm=GameManager.Instance;
        PrintFiledStats(slot,card,gm && gm.style==Discipline.Chain,false);
        return slot;
    }

    internal static void PrintFiledStats(CardSlot slot,CardDef card,bool chain,bool reward)
    {
        var gm=GameManager.Instance;
        int damage=card.Damage;
        string cue=null;
        slot.terms.ChainExample=chain && card.HitsPerTick>0;
        if(slot.terms.ChainExample)
        {
            var deck=gm.playerDeck.ConvertAll(DeckNotes.Resolve);
            if(reward)deck.Add(card);
            int limit=StyleDef.Get(Discipline.Chain).Capacity(deck);
            int mask=RelicLibrary.MaskOf(gm.relics);
            damage=StyleDef.ChainDamage(card,limit,false,mask);
            cue="标记 2 层 "+StyleDef.ChainDamage(card,limit,true,mask)+"×"+card.Duration;
        }
        PrintStats(slot,card,DeckNotes.Slots(gm,card),damage,card.Block,cue);
    }

    private static CardSlot CreateFace(Transform parent,CombatView owner)
    {
        TextMeshProUGUI Write(string key,Transform p,string text,int size,Color color,TextAlignmentOptions align,
            Vector2 point,Vector2 dims)
        {
            if(owner!=null)return owner.MakeText(key,p,text,size,color,align,point,dims);
            return UiSkin.CreateText(p,key,text,Vector2.one*.5f,Vector2.one*.5f,point,dims,size,color,align);
        }
        var go = new GameObject("Card",typeof(RectTransform),typeof(Image),typeof(Button),typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent,false);
        rt.sizeDelta = new Vector2(CardW,CardH);
        var button = go.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation {mode=Navigation.Mode.None};
        var paper = go.GetComponent<Image>();
        UiSkin.Frame(paper,new Color32(9,23,28,255),new Color32(95,73,41,255),1,12);
        paper.raycastTarget = true;
        var slot = new CardSlot {terms=go.AddComponent<CardTerms>(),rt=rt,button=button,group=go.GetComponent<CanvasGroup>()};

        var center = new Vector2(.5f,.5f);

        // 只露出插画区。沿用原卡的帧动画，费用和描述另行排版。
        slot.stock = InstrumentFace.Add(rt,InstrumentFace.Style.Back,Mint);
        var window = new GameObject("Window",typeof(RectTransform),typeof(RectMask2D));
        window.transform.SetParent(rt,false);
        UiSkin.SetRect(window,center,center,new Vector2(0,42),new Vector2(156,130));
        slot.bg = UiSkin.CreatePanel(window.transform,"Illustration",Color.white);
        UiSkin.SetRect(slot.bg.gameObject,center,center,new Vector2(0,-20),new Vector2(184,276));
        slot.trim = InstrumentFace.Add(rt,InstrumentFace.Style.Card,Mint);
        slot.cost = Write("CostText",rt,"",26,Ink,TextAlignmentOptions.Center,
            new Vector2(-64,95),new Vector2(39,38));
        slot.cost.fontStyle = FontStyles.Bold;
        slot.kindTag = Write("KindTag",rt,"",17,Mint,TextAlignmentOptions.Center,
            new Vector2(63,94),new Vector2(27,24));
        slot.clock=ShiftIcon.Add(rt,ShiftIcon.Shape.Clock,40,94,18,FieldGold);
        slot.sign=ShiftIcon.Add(rt,ShiftIcon.Shape.Sword,-18,-75,21,Mint);
        slot.basket=ShiftIcon.Add(rt,ShiftIcon.Shape.Basket,-56,-97,19,FieldGold);
        slot.stat=Write("Value",rt,"",19,Ink,TextAlignmentOptions.Center,new Vector2(14,-75),new Vector2(70,23));
        slot.stat.fontStyle=FontStyles.Bold;
        var badge = UiSkin.CreatePanel(rt,"UpgradeBadge",FieldGold);
        UiSkin.SetRect(badge.gameObject,center,center,new Vector2(55,-9),new Vector2(46,22));
        UiSkin.Frame(badge,FieldGold,new Color32(119,87,38,255),1,5);
        Write("Text",badge.transform,"强化",14,FieldInk,TextAlignmentOptions.Center,Vector2.zero,new Vector2(44,20));
        slot.upgradeBadge = badge.gameObject;
        slot.name = Write("Name",rt,"",22,Ink,TextAlignmentOptions.Center,
            new Vector2(0,-42),new Vector2(146,30));
        slot.name.enableAutoSizing=true;
        slot.name.fontSizeMin=14;slot.name.fontSizeMax=22;
        slot.name.enableWordWrapping=false;
        slot.hint = Write("Hint",rt,"",17,Ink,TextAlignmentOptions.Center,
            new Vector2(0,-84),new Vector2(143,43));
        slot.hint.enableAutoSizing=true;
        slot.hint.fontSizeMin=11;slot.hint.fontSizeMax=17;
        slot.hint.enableWordWrapping=false;
        slot.hint.color = new Color32(230,239,231,255);

        return slot;
    }

    private CardSlot CreateCardSlot()
    {
        var slot=CreateFace(handRow,this);
        var rt=slot.rt;
        var go=rt.gameObject;
        int captured = -1;
        slot.button.onClick.AddListener(() => { if (captured >= 0) CardClicked?.Invoke(captured); });
        slot.capture = i => captured=i;
        var hover = go.AddComponent<CombatCardHover>();
        hover.rt=rt;
        hover.onFocus = active => {
            if (active) hovered=captured;
            else if (hovered==captured) hovered=-1;
        };
        return slot;
    }

    private static void ApplyCard(CardSlot slot, CardDef def)
    {
        string id=CardLibrary.BaseId(def.Id);
        var face=Resources.Load<Sprite>("Art/Cards/"+id);
        slot.terms.Bind(def);
        slot.bg.sprite=face;
        slot.bg.rectTransform.sizeDelta=id==CardLibrary.Sweep?new Vector2(158,158):new Vector2(184,276);
        slot.bg.rectTransform.anchoredPosition=id==CardLibrary.Sweep?Vector2.zero:new Vector2(0,-20);
        CardFlow.Bind(slot.bg,id,face);
        slot.name.text=def.Name;
        slot.name.color=slot.stat.color=Ink;
        slot.shownDuration=-1;
        slot.kindTag.text="";
        slot.kindTag.color=CardPalette.Of(def.Kind);
        slot.cost.color=CardPalette.OnKind(def.Kind);
        slot.upgradeBadge.SetActive(CardLibrary.IsUpgraded(def.Id));
    }

    static void PrintStats(CardSlot slot,CardDef card,int duration,int damage,int block,string cue=null)
    {
        bool instant=card.Instant;
        string id=CardLibrary.BaseId(card.Id);
        var tint=CardPalette.Of(card.Kind);
        slot.clock.Show(instant?ShiftIcon.Shape.Bolt:ShiftIcon.Shape.Clock,FieldGold);
        slot.kindTag.text=instant?"即":duration.ToString();
        slot.kindTag.color=string.IsNullOrEmpty(cue)?tint:FieldGold;
        slot.stat.gameObject.SetActive(!instant);
        slot.sign.gameObject.SetActive(!instant);
        bool hasBasket=card.GaugeDamagePercent>0 && !card.ConsumeGauge;
        slot.basket.gameObject.SetActive(hasBasket);
        string note=cue??ShortEffect(card,block);
        bool detail=note.Length!=0;
        float y=detail?-75:-84;
        slot.hint.rectTransform.anchoredPosition=instant?new Vector2(0,-84):new Vector2(hasBasket?10:0,-97);
        if(hasBasket)slot.basket.rectTransform.anchoredPosition=new Vector2(cue==null?-40:-53,-97);
        slot.hint.rectTransform.sizeDelta=instant?new Vector2(146,45):new Vector2(hasBasket?105:140,22);
        slot.hint.color=cue==null?Ink:FieldGold;
        slot.terms.Print(slot.hint,note);
        if(instant)return;
        var shape=ShiftIcon.Shape.Sword;
        string stat=damage.ToString();
        switch(card.Kind)
        {
            case CardKind.Guard: shape=ShiftIcon.Shape.Shield;stat=block.ToString();break;
            case CardKind.Draw: shape=ShiftIcon.Shape.Cards;stat=card.Draw.ToString();break;
            case CardKind.Heal: shape=ShiftIcon.Shape.Heart;stat="+"+card.Heal;break;
            case CardKind.Stagger: shape=ShiftIcon.Shape.Bolt;stat="打断";break;
        }
        if(card.HitsPerTick>0)stat=damage+"×"+card.Duration;
        slot.stat.text=stat;
        slot.sign.Show(shape,tint);
        slot.sign.rectTransform.anchoredPosition=new Vector2(stat.Length>2 || card.Kind==CardKind.Stagger?-27:-17,y);
        slot.stat.rectTransform.anchoredPosition=new Vector2(13,y);
    }

    static string ShortEffect(CardDef card,int block)
    {
        if(card.Instant)return CardLibrary.SpecialHint(card,0,0,0)??"";
        switch(CardLibrary.BaseId(card.Id))
        {
            case CardLibrary.Ram:return "蓄力格挡 "+block;
            case CardLibrary.Repulse:return "格挡 · 反伤 50%";
            case CardLibrary.Trace:return "标记 +2";
            case CardLibrary.Rupture:return "每层标记 +5";
            case CardLibrary.Stagger:return "霸体免疫";
        }
        if(card.GaugeDamagePercent>0)
            return card.ConsumeGauge?"耗尽回收增伤":"回收增伤";
        if(card.GaugeGainMul>1f)return "回收 "+Mathf.RoundToInt(card.GaugeGainMul*50)+"% 挡伤";
        if(card.HitsPerTick>0 && GameManager.Instance && GameManager.Instance.style==Discipline.Chain)
            return "满 2 层爆发";
        if(card.HitsPerTick>0)return GameManager.Instance && GameManager.Instance.HasRelic(RelicLibrary.Spool)?"末段标记 +2":"末段标记 +1";
        if(card.EnergyGain>0)return "灵能 +"+card.EnergyGain;
        if(card.SelfDamage>0)return "生命 -"+card.SelfDamage;
        if(card.Damage>0 && card.Heal>0)return "生命 +"+card.Heal;
        return "";
    }

    private void LayoutHand(int count, bool instant)
    {
        float total = count * CardW + Mathf.Max(0, count - 1) * CardGap;
        float scale = Mathf.Min(HandScale, 1030f / Mathf.Max(1f, total));
        handRow.localScale = new Vector3(scale,scale,1f);

        for (int i = 0; i < count; i++)
        {
            CardSlot slot = cards[i];
            float x = -total * 0.5f + CardW * 0.5f + i * (CardW + CardGap);
            Vector2 target = new Vector2(x, 0f);
            slot.capture(i);
            slot.rt.DOKill();
            slot.rt.localScale = Vector3.one;
            if (instant) slot.rt.anchoredPosition = target;
            else
            {
                if (slot.fresh)
                {
                    slot.rt.anchoredPosition = target + new Vector2(-32,-63);
                    slot.rt.localScale = Vector3.one*.86f;
                }
                slot.rt.DOScale(hovered==i ? 1.048f : 1f,.14f).SetEase(Ease.OutQuad);
                slot.rt.DOAnchorPos(target,.18f).SetEase(Ease.OutCubic);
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
        rt.anchorMin = new Vector2(.5f, .5f);
        rt.anchorMax = rt.pivot = rt.anchorMin;
        rt.sizeDelta = new Vector2(334f, 76f);
        rt.anchoredPosition = new Vector2(710,-479);
        speedBar = rt;

        string[] labels = { "1×", "2×", "停表", "走一格" };
        float[] widths = { 63f, 63f, 79f, 105f };
        const float gap = 8f;
        float x = 0;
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
            brt.sizeDelta = new Vector2(widths[i], 42f);
            brt.anchoredPosition = new Vector2(x, -15f);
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
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.transition = Selectable.Transition.None;
            BrassPlate.Fit(btn);
            btn.onClick.AddListener(() => { if (onPick != null) onPick(captured); });
        }
        safetyBadge = UiSkin.CreatePanel(root, "SafetyStop", SpeedIdleFill);
        UiSkin.SetRect(safetyBadge.gameObject,Vector2.one*.5f,Vector2.one*.5f,new Vector2(-710,-494),new Vector2(272,42));
        safetyBadge.raycastTarget = true;
        var toggle = safetyBadge.gameObject.AddComponent<Button>();
        BrassPlate.Fit(toggle);
        toggle.navigation = new Navigation { mode = Navigation.Mode.None };
        toggle.onClick.AddListener(() => onPick(4));
        safetyLabel = MakeText("SafetyStatus",safetyBadge.transform,"",18,SpeedIdleText,
            TextAlignmentOptions.Center,Vector2.zero,new Vector2(258,40));
    }

    private Image safetyBadge;
    private TextMeshProUGUI safetyLabel;
    public void ShowSafety(int mode)
    {
        if (safetyLabel == null) return;
        bool active = mode > 0;
        safetyLabel.text = mode==2?"可防守时暂停":active?"致命前暂停":"自动暂停   关";
        IconTip.Attach(safetyBadge.gameObject,"点击切换",mode==2?"可减伤、即将倒下或打出即时牌时暂停。":
            active?"下一格会倒下时暂停。":"只在手动操作时暂停。");
        safetyLabel.color = active ? FieldGold : SpeedIdleText;
        UiSkin.Frame(safetyBadge, SpeedIdleFill, active ? FieldGold : SpeedIdleBorder, 1, 8);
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
            if (i < sim.Hand.Count)
            {
                CardDef def = sim.Hand[i];
                cards[i].cost.text = sim.EffectiveCost(def).ToString();
                int duration = sim.PlannedDuration(def);
                int damage = sim.EffectiveDamage(def);
                int block = sim.EffectiveBlock(def);
                if(sim.Chaining && def.HitsPerTick>0)
                {
                    bool ready=sim.ChainReady;
                    var act=ready && ok ? ReadCard(sim,i).Card : null;
                    string cue=ready ? "消耗 2 层标记" : "半伤 · 标记 +"+sim.MultiMarkGain;
                    if(act!=null && act.Reflected>0)cue="标记 -2 · 追击 +"+act.Reflected;
                    PrintStats(cards[i],def,duration,damage,block,cue);
                    cards[i].stat.color=cards[i].name.color=ready ? LinkGold : Ink;
                    cards[i].hint.color=ready ? LinkGold : Ink;
                }
                else if(sim.Salvaging && (def.GaugeGainMul>1f || def.GaugeDamagePercent>0))
                {
                    var act=ok?ReadCard(sim,i).Card:null;
                    bool cut=act!=null && act.Intercepted;
                    bool guard=act!=null && act.SweepGuard>0;
                    bool find=act!=null && act.FetchedHaul;
                    if(def.GaugeDamagePercent>0)
                        damage=act!=null && act.Resolved ? act.TotalImpact:damage+sim.Gauge*def.GaugeDamagePercent/100;
                    bool blast=act!=null?act.OverloadHit:sim.Overloaded && def.ConsumeGauge;
                    if(blast && act==null)damage+=StyleDef.OverloadBonus;
                    string cue=blast?(act!=null && act.PerfectHit?"反击过载":cut?"过载截击":sim.Config.LongShift?"过载 · 回血 5":"过载"):
                        find?"抽清运":cut?"截击":guard?"护身 6":
                        null;
                    if(def.ConsumeGauge && !ok)
                        cue=sim.EffectiveCost(def)>sim.Energy?"灵能不足":"时间轴已满";
                    else if(blast && act!=null && sim.CounterLeft>0 && !act.PerfectHit && act.End>sim.Tick+sim.CounterLeft)
                        cue="反击晚 "+(act.End-sim.Tick-sim.CounterLeft)+" 格";
                    PrintStats(cards[i],def,duration,damage,block,cue);
                    cards[i].stat.color=blast?LinkGold:Ink;
                    cards[i].name.color=blast?LinkGold:Ink;
                }
                else if (def.GaugeDamagePercent>0 || cards[i].shownDuration != duration || cards[i].shownDamage != damage || cards[i].shownBlock != block)
                {
                    cards[i].shownDuration = duration;
                    cards[i].shownDamage = damage;
                    cards[i].shownBlock = block;
                    if(def.GaugeDamagePercent>0)damage+=sim.Gauge*def.GaugeDamagePercent/100;
                    PrintStats(cards[i],def,duration,damage,block);
                }
            }
            // 0.58 压在一整块黑台面上几乎看不见（实机截图的"卸力"卡就快没了）。抬到 0.72：
            // 还是能一眼分出"出不了"，但不至于读成"这张牌不存在"。
            // Only a legal, on-time counter lights up. Use the same preview as the rail.
            if(i<sim.Hand.Count && sim.Style!=null && sim.ComboActive && sim.Hand[i].Kind==CardKind.Attack)
            {
                var predicted=ok ? ReadCard(sim,i).Card : null;
                bool counter=predicted!=null && predicted.Reflected>0;
                bool burst=sim.Chaining && sim.Hand[i].HitsPerTick>0 && sim.ChainReady;
                if(!sim.Salvaging || sim.Hand[i].GaugeDamagePercent==0)
                    cards[i].name.color=counter || burst ? LinkGold : Ink;
                else if(counter)cards[i].name.color=LinkGold;
            }
            cards[i].stock.Card(cards[i].kindTag.color,hovered==i,ok);
            cards[i].trim.Card(cards[i].kindTag.color,hovered==i,ok);
            cards[i].bg.color=ok?Color.white:new Color(.46f,.49f,.5f,1);
            cards[i].group.alpha = ok || hovered==i ? 1f : .81f;
            cards[i].button.interactable = ok;
        }
    }

    // ---------------- 时间轴 ----------------

    public void SyncTimeline(CombatSim sim)
    {
        // 同一条带子画两遍：先我方（垫在下面），再敌方（压在上面）。
        // 谁的方块盖住谁的格子，在画面上就是"撞上了"——和 CombatSim 的整格占位是同一套规则。
        // 方块本体不再建 Image：全部进 BandMesh 的梯形顶点（见 BandMesh.cs）。
        if (bandMesh != null && LivingLayer.Enabled) bandMesh.SetFlowTime(Time.time);   // 液体流动：格子里那些柔光带 / 气泡靠它动
        if(bandMesh!=null && sim!=null)
        {
            if(bandMesh.animateFlow!=LivingLayer.Enabled)
            {
                bandMesh.animateFlow=LivingLayer.Enabled;
                bandMesh.SetVerticesDirty();
            }
            bandMesh.ReadTime(sim.Tick);
        }
        blockBuf.Clear();
        valueUsed = 0;
        // 先敌方后我方：BandMesh 按列表顺序画，后画的压住先画的。
        // 重叠时让玩家方块盖住敌方方块 —— 这是用户点名要的读法（"我的方格遮住怪物方格"）。
        if(sim.ComboActive || sim.Salvaging || sim.Chaining || (sim.Config.Relics & (RelicLibrary.FlagPiston | RelicLibrary.FlagAnvil | RelicLibrary.FlagTank))!=0) ReadQueue(sim);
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
                int offset = a.End - sim.Tick - 1;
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
        SyncEncounter(sim, incoming);
        if(sim!=null)
        {
            ReadInstruments(sim);
            // The gauge has only ten cells. Telegraph a later impact on its edge.
            int distance=incoming==null?0:incoming.End-sim.Tick;
            bool outside=distance>SlotCount;
            beyond.gameObject.SetActive(outside);
            if(outside)
            {
                beyond.transform.SetAsLastSibling();
                beyond.text="→ "+distance+"格   "+incoming.Damage+"伤";
            }
        }
        if (sim != null) SyncPlan(sim, cell, incoming);
        if (hitLabel != null) hitLabel.text = !show ? "" : incoming.Armor ? "霸体 · "+(cell+1)+" 格" : sim.Salvaging && QueuedLink(incoming).Intercepted ?
            (incoming.Intercepted?"已截击":"预计打断") : "第 "+(cell+1)+" 格命中";
        if (!show) { hitCellShown = -1; return; }
        if (cell == hitCellShown) return;
        hitCellShown = cell;

        // 命中格的中心要按各自的 v 算：带子是梯形，顶边和底边的 x 不一样。
        float cx = bandMesh != null ? bandMesh.XAt(cell + 0.5f, 0f)
            : -SlotCount * SlotW * 0.5f + cell * SlotW + SlotW * 0.5f;
        float glowX = bandMesh != null ? bandMesh.XAt(cell + 0.5f, 0.5f) : cx;
        float caretY = BandY - SlotH * 0.5f - 9f;
        float labelY = BandY - SlotH * 0.5f - 30f;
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

            int offset = a.Start - sim.Tick - 1;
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
            Act future = queueSource==sim ? projected?.Acts.Find(x=>x.Id==a.Id) : null;
            if(owner==ActOwner.Player && future!=null)
            {
                if(future.Intercepted || future.RelicNote!=null)block.color=LinkGold;
                if(future.SweepGuard>0 || future.FetchedHaul)block.color=Mint;
                if(future.ChainFinisher || future.Reflected>0)block.color=LinkGold;
            }
            block.enemy = owner == ActOwner.Enemy;
            if (block.t1 > block.t0) blockBuf.Add(block);

            int val = BlockValue(a)+(owner==ActOwner.Player?sim.ExtraStrike(a):0);
            if (a.Owner == ActOwner.Player && CardLibrary.BaseId(a.CardId) == CardLibrary.Rupture)
                val += sim.QueuedMarks(a.Id)*5;
            if (a.Owner == ActOwner.Player && a.Kind == CardKind.Attack && sim.CellAt(a.End) == FieldCell.Clear)
                val += 4;
            if (a.Owner == ActOwner.Player && a.Kind == CardKind.Attack && sim.HasOpening(a.End, a.Id))
                val += 6;
            if (owner==ActOwner.Enemy && a.End-sim.Tick>SlotCount)continue;
            if (val > 0 || a.Owner == ActOwner.Player)
            {
                // 数字压在这块牌「当前还留在带子上」的那一段的中心：牌被"现在"从左边吃掉时，
                // 数字跟着可见段走，不会跑出带子外。
                float centerT = (block.t0 + block.t1) * .5f;
                if(future!=null && future.Resolved && (sim.Chaining && a.HitsPerTick>0 || a.GaugeDamagePercent>0 || !string.IsNullOrEmpty(future.RelicNote)))val=future.HitTotal;
                if(future!=null && future.Reflected>0)val=future.TotalImpact;
                PlaceValue(centerT, val, a, future);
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
            int span = a.End - a.Start + 1 - (a.Rift > 0 ? 1 : 0);
            return a.HitsPerTick > 0 && span > 1 ? a.Damage * span : a.Damage;
        }
        if (a.Block > 0) return a.Block;
        return 0;
    }

    /// <summary>把数字贴到带子的 t 坐标上（t=0 是最左格起点，t=SlotCount 是最右格终点）。</summary>
    private void PlaceValue(float centerT, int value, Act action, Act future)
    {
        var owner=action.Owner;
        if (valueLayer == null || bandMesh == null) return;
        TextMeshProUGUI t;
        if (valueUsed < valuePool.Count)
        {
            t = valuePool[valueUsed];
        }
        else
        {
            t = MakeText("Val" + valuePool.Count, valueLayer, "", 20,
                new Color(1f, 1f, 1f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(150f, 46f));
            t.overflowMode = TextOverflowModes.Overflow;
            t.enableWordWrapping=false;
            t.enableAutoSizing=true;
            t.fontSizeMin=14;
            t.fontSizeMax=20;
            var shade=t.gameObject.AddComponent<Shadow>();
            shade.effectDistance=new Vector2(0,-1);
            shade.effectColor=new Color(0,0,0,.62f);
            t.rectTransform.sizeDelta=new Vector2(132,31);
            valuePool.Add(t);
        }
        valueUsed++;
        t.gameObject.SetActive(true);
        string label="伤害 "+value;
        if(action.Threat==Threat.Echo)label="复现 "+value;
        if(action.Threat==Threat.Bell)label=(action.Strikes<2?"终钟 ":"破钟 ")+value;
        if(owner==ActOwner.Enemy && action.Armor)label="霸体  "+value;
        if(owner==ActOwner.Player)
        {
            switch(action.Kind)
            {
                case CardKind.Guard: label="格挡 "+action.Block; break;
                case CardKind.Stagger: label="卸力"; break;
                case CardKind.Heal: label="生命 +"+action.Heal; break;
                case CardKind.Draw: label="抽牌 "+action.Draw; break;
            }
        }
        var link=future??action;
        if(link.Intercepted)label=owner==ActOwner.Player?"截击 "+value:action.Intercepted?"已截击":"打断 "+value;
        if(link.OverloadHit && owner==ActOwner.Player)label=(link.PerfectHit?"反击 ":"过载 ")+value;
        if(action.ForgedBlock>0 && owner==ActOwner.Enemy && !link.Intercepted)label="铸盾 "+action.ForgedBlock+" / "+value;
        if(link.SweepGuard>0 && owner==ActOwner.Player)label="伤害 "+value+" · 护 6";
        if(link.Reflected>0 && owner==ActOwner.Player)label="伤害 "+value;
        t.text=label;
        // 我方方块是亮色（青绿/蓝/金），数字用墨色；敌方是暗红，数字用近白 —— 对比度都照着底下色块取。
        t.GetComponent<Shadow>().effectColor = owner==ActOwner.Player
            ? new Color(1,1,1,.43f) : new Color(0,0,0,.78f);
        t.color = owner == ActOwner.Player
            ? new Color(0.012f, 0.039f, 0.054f, 1f)
            : new Color(1f, 0.965f, 0.949f, 0.94f);
        t.rectTransform.anchoredPosition = new Vector2(bandMesh.XAt(centerT,BandMesh.Lane(owner==ActOwner.Enemy)),BandMesh.LaneOffset(owner==ActOwner.Enemy,SlotH));
    }

    private void HideUnusedValues()
    {
        for (int i = valueUsed; i < valuePool.Count; i++)
        {
            if (valuePool[i] != null && valuePool[i].gameObject.activeSelf)
                valuePool[i].gameObject.SetActive(false);
        }
    }


    private static Color BlockColor(Act a, ActOwner owner)
    {
        if (owner == ActOwner.Player)
        {
            if (a.Kind == CardKind.Stagger) return new Color(0.86f, 0.72f, 0.34f, 0.97f);
            if (a.Kind == CardKind.Guard) return new Color(0.49f, 0.77f, 1f, 1f);
            return new Color(0.34f, 0.84f, 0.74f, 0.97f);
        }
        if (a.Threat==Threat.Bell && a.Strikes<2) return new Color32(184,71,26,255);
        if (a.Threat==Threat.Echo) return new Color32(117,59,131,255);
        if (a.Armor) return new Color32(170,84,17,255);
        float k = Mathf.Clamp01(a.Damage / 26f);
        return Color.Lerp(new Color(0.62f, 0.20f, 0.26f, 0.95f), new Color(0.96f, 0.34f, 0.40f, 0.98f), k);
    }

    // ---------------- 反馈 ----------------

    /// <summary>给玩家换一张立绘差分（attack / guard / skill / hurt）。
    /// 差分是画好的图，换图就是全部动作；没有这张图就返回 false，画面保持待机。</summary>
    public void ShowDrawPulse()
    {
        FlashPlayer(new Color(.98f, .85f, .53f));
    }

    public void ShowTimeCast(CardDef card)
    {
        string key = CardLibrary.BaseId(card.Id);
        bool forward = key == CardLibrary.Overclock || key == CardLibrary.Advance;
        Color tint = forward ? FieldGold : key == CardLibrary.Freeze
            ? new Color32(140,224,255,255) : new Color32(214,176,255,255);
        var dial = new GameObject("TimeCast",typeof(RectTransform),typeof(CanvasGroup));
        var face = (RectTransform)dial.transform;
        face.SetParent(root,false);
        face.anchoredPosition = DialPosition(card);
        var group = dial.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        AddSoft(face,"Glow",Vector2.zero,Vector2.one*400,new Color(tint.r,tint.g,tint.b,.32f));
        Vector2 c = Vector2.one * .5f;
        for (int i=0; i<60; i++)
        {
            float angle = i * 6f;
            bool major = i % 5 == 0;
            var mark = UiSkin.CreatePanel(face,"Minute",major ? tint : new Color(tint.r,tint.g,tint.b,.62f));
            UiSkin.SetRect(mark.gameObject,c,c,Quaternion.Euler(0,0,angle)*Vector3.up*(major ? 137 : 143),
                new Vector2(major ? 4 : 2,major ? 23 : 8));
            mark.rectTransform.localRotation = Quaternion.Euler(0,0,angle);
        }
        var hand = UiSkin.CreatePanel(face,"Hand",tint);
        UiSkin.SetRect(hand.gameObject,c,new Vector2(.5f,.14f),Vector2.zero,new Vector2(4,144));
        var hub = UiSkin.CreatePanel(face,"Pin",tint);
        UiSkin.SetRect(hub.gameObject,c,c,Vector2.zero,Vector2.one*16);
        UiSkin.Circle(hub,tint);
        face.localScale = Vector3.one * .75f;
        var seq = DOTween.Sequence().SetTarget(this);
        seq.Append(face.DOScale(1.03f,.25f).SetEase(Ease.OutCubic));
        seq.Join(hand.rectTransform.DOLocalRotate(new Vector3(0,0,forward ? -255 : 255),.52f,RotateMode.FastBeyond360)
            .SetEase(Ease.OutCubic));
        seq.Insert(.25f,group.DOFade(0,.35f));
        seq.OnComplete(()=>{ if (dial != null) Destroy(dial); });
    }

    public bool PlayPlayerVariant(string variant, float hold)
    {
        if (playerActor == null) return false;
        ActorAnimator a = playerActor.GetComponent<ActorAnimator>();
        if (a == null) return false;
        // 2026-12-11 晚：差分改由 Flux Kontext 生成（同一角色、同画风的三帧），
        // 起手/突刺/收势是画出来的像素，不再对单张立绘做程序化形变。
        return variant == "attack" ? a.PlayAttack(hold) : a.PlayVariant(variant, hold);
    }

    /// <summary>敌人出手：整张图朝玩家冲一下再弹回。它命中的那一刻由 BattleSystem 调。</summary>
    public void PlayEnemyAttack(string moveName)
    {
        if (enemyActor == null) return;
        var actor = moveName == "后排弹跳" && secondBody != null ? secondBody : enemyActor;
        ActorAnimator a = actor.GetComponent<ActorAnimator>();
        if (a == null) return;
        if (!LivingLayer.Enabled) return;
        bool heavy = species=="knight" || species=="tide" || species==EnemyLibrary.Giant || species==EnemyLibrary.Tank;
        bool ranged = species=="seraph" || species=="bloom" || species=="pitcher" || species==EnemyLibrary.Lord || species==EnemyLibrary.Moth;
        a.Lunge(heavy?45f:ranged?18f:96f, heavy?.46f:.34f);
        a.Lean(heavy?-3f:ranged?-2f:-6f, .40f);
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
            rt.sizeDelta = new Vector2(822f, 68f);
            rt.anchoredPosition = new Vector2(-104f, -29f);
            Image bgImg = go.GetComponent<Image>();
            UiSkin.Frame(bgImg,new Color(.015f,.046f,.06f,.94f),new Color(.44f,.83f,.77f,.68f),1,12);
            bgImg.raycastTarget = false;
            tutorialGuide = MakeText("TutorialGuideText", rt, text, 21,
                new Color(0.78f, 0.98f, 0.92f, 1f), TextAlignmentOptions.Center,
                Vector2.zero, new Vector2(801f, 64f));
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
        string sub, Color subColor, bool burst, bool quick = false)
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
            if (!other.gameObject.activeSelf || now - floatStackTime[i] > 0.5f || other.GetComponent<CanvasGroup>().alpha < .1f) continue;
            if (Mathf.Abs(other.anchoredPosition.x - local.x) < 170f) stack++;
        }

        if(burst && local.x>0)
        {
            foreach(var prior in floatStack)
                if(prior && prior.anchoredPosition.x>0)prior.gameObject.SetActive(false);
            stack=0;
        }
        Vector2 baseLocal = local + new Vector2((local.x<0 ? 1 : -1)*94f, 50f+stack*85f);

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
        text.fontStyle = FontStyles.Bold;
        float width = text.GetPreferredValues(content).x;
        var plate = new GameObject("ContactText",typeof(RectTransform),typeof(CanvasGroup));
        var rt = (RectTransform)plate.transform;
        rt.SetParent(root,false);
        rt.anchoredPosition = baseLocal;
        var group = plate.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        float height = size*(string.IsNullOrEmpty(sub) ? 1.15f : 1.94f);
        CombatMotion.Draw(rt,CombatMotion.Cue.Ink,Vector2.zero,new Vector2(width*.53f,height),color,1);
        text.rectTransform.SetParent(rt,false);
        text.rectTransform.anchoredPosition = Vector2.zero;
        floatStack.Add(rt);
        floatStackTime.Add(now);

        rt.localRotation = Quaternion.Euler(0,0,local.x<0 ? 4f : -4f);
        rt.localScale = Vector3.one*.64f;
        var seq = DOTween.Sequence().SetTarget(this);
        seq.Append(rt.DOAnchorPosY(baseLocal.y+32f,.16f).SetEase(Ease.OutQuad));
        seq.Append(rt.DOAnchorPosY(baseLocal.y+92f,.72f).SetEase(Ease.OutQuad));
        seq.Insert(0,rt.DORotate(Vector3.zero,.18f).SetEase(Ease.OutQuad));
        seq.Insert(0,rt.DOScale(burst ? 1.19f : 1.09f,.075f).SetEase(Ease.OutQuad));
        seq.Insert(.075f,rt.DOScale(1f,.12f).SetEase(Ease.OutQuad));
        seq.Insert(quick ? .31f : .57f,group.DOFade(0f,quick ? .17f : .31f).SetEase(Ease.InQuad));
        seq.OnComplete(() => { if (plate != null) Destroy(plate); });
    }

    public System.Collections.IEnumerator CloseBattle(CombatSim sim)
    {
        var parent=canvas.transform;
        var drift=ClearDissolve.Begin(enemyActor);
        var veil=UiSkin.CreatePanel(parent,"VictoryShade",new Color(.01f,.044f,.054f,0));
        veil.raycastTarget=true;
        var page=SalvageLayout.Surface(veil.transform,"Victory");
        var band=SalvageLayout.Box(page,"Clearance",0,58,944,221);
        var group=band.gameObject.AddComponent<CanvasGroup>();
        group.alpha=0;
        Afterglow.Behind(band,1480,394);
        SalvageLayout.Heading(band,sim.FinalWatch?"交班完成":sim.Config.Elite?"收容解除":"清场完成",
            sim.FinalWatch?"「门开了。带它们去看天亮吧。」":sim.Enemy.Name+"    /    "+sim.Tick+" 格",-1);
        if(sim.FinalWatch)BattleAudio.Instance?.Knock(.79f,.54f);
        SalvageLayout.Label(band,"Highlights","出牌 "+sim.StatCardsPlayed+" 张      ·      挡下 "+sim.StatDamageBlocked+
            " 伤害      ·      打断 "+sim.StatInterrupts+" 次",0,-68,790,42,24,SalvageLayout.Green);

        float duration=sim.FinalWatch?2.45f:LivingLayer.Enabled?1.13f:.77f;
        for(float t=0;t<duration;t+=Time.deltaTime)
        {
            float u=t/duration;
            if(drift)drift.Advance(u/.74f);
            float show=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.45f,u));
            group.alpha=show;
            if(LivingLayer.Enabled)band.anchoredPosition=new Vector2(0,24+34*show);
            veil.color=new Color(.01f,.044f,.054f,.49f*show);
            yield return null;
        }
        var fade=UiSkin.CreatePanel(parent,"ClearFade",new Color(.016f,.067f,.082f,0));
        for(float t=0;t<.16f;t+=Time.deltaTime)
        {
            fade.color=new Color(.016f,.067f,.082f,t/.16f);
            yield return null;
        }
        fade.color=new Color(.016f,.067f,.082f,1);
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
        onFocus?.Invoke(true);
        if (button != null && !button.interactable) return;
        if (rt == null) rt = transform as RectTransform;
        if (rt == null) return;
        if (tween != null) tween.Kill();
        tween = rt.DOScale(1.048f, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true);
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

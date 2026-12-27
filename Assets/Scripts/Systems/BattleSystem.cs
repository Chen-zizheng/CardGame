using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using DG.Tweening;
using CardCombat;

public enum CardType { Attack, Heal, Shield, Draw }
public enum EnemyIntentType { Attack, Defend, Buff }

[System.Serializable]
public class CardData
{
    // 卡牌在 CardLibrary 里的 id（basic/heavy/guard...）。存档只认这个，
    // 名字是给人看的，改文案不该让存档里的牌变成别的牌。
    public string id;
    public string cardName;
    public int damage;
    [TextArea] public string description;
    public CardType cardType;
    // 纯逻辑层的五类（攻击/格挡/卸力/回复/抽牌）。UI 靠它上色，
    // 所以商店、奖励、牌库这些"预制体卡"也能和手牌同一个色，不用各自判 cardType。
    public CardKind kind;
    public Color rareColor;

    [Header("消耗与回能")]
    public int cost;
    public int hpCost = 0;       // 卖血
    public int energyGain = 0;   // 爆费

    [Header("进阶机制 (打勾开启)")]
    public bool isRetain;        // 保留：回合结束不进弃牌堆
    public bool isDesperation;   // 绝境：玩家血量低于30%时，伤害翻3倍！
    public int healAmount = 0;   // 吸血：无论什么卡，只要填了数字打出就能回血

    public Sprite cardBackgroundSprite;
}

/// <summary>
/// 战斗宿主（薄适配器）。
/// 规则和数值全在 Assets\Scripts\Combat\ 里：纯 C#、零 UnityEngine 引用，
/// 可以在命令行里跑几十万局（D:\deepharnes\.tmp\combat\harness.exe）。
/// 这里只做四件事：把时间换成格子、把手牌画出来、把点击翻译成命令、把事件播成反馈。
/// </summary>
public partial class BattleSystem : MonoBehaviour
{
    public static BattleSystem Instance;

    [Header("基础UI引用")]
    [SerializeField] private TextMeshProUGUI stageInfoText;
    [SerializeField] private TextMeshProUGUI enemyHpText;
    [SerializeField] private TextMeshProUGUI playerHpText;
    [SerializeField] private TextMeshProUGUI energyText;
    private TextMeshProUGUI gaugeText;
    [SerializeField] private Button endTurnButton;
    [SerializeField] private TextMeshProUGUI cardDescriptionText;
    [SerializeField] private TextMeshProUGUI enemyIntentText;

    // 职业标签（"清道夫 · 格挡回血"）。运行时自己建，不依赖场景里有没有这个物体。
    private TextMeshProUGUI classLabel;
    private float styleFlash;
    private string styleEvent;

    [Header("战斗对象引用")]
    [SerializeField] private Image playerImage;
    [SerializeField] private Image enemyImage;

    [Header("UI预制体与节点")]
    [SerializeField] private CardView[] cardViews;
    [SerializeField] private GameObject damagePopupPrefab;
    [SerializeField] private Transform popupCanvasParent;

    [SerializeField] private Transform deckTransform;
    [SerializeField] private Transform discardTransform;

    [Header("战斗配置")]
    [SerializeField] private int drawCardPerTurn = 5;
    [SerializeField] private int maxEnergy = 3;

    [Header("节奏")]
    [Tooltip("一格等于多少秒。0.34 秒一格时，一场战斗大约 8~16 秒。")]
    [SerializeField] private float tickSeconds = 0.55f;

    private CombatSim sim;
    private CombatView view;
    private EnemyData currentEnemyData;
    private float accumulator;
    private bool finished;
    public bool CanTrade=>!Tutorial.Active && !finished && sim!=null && !sim.IsOver;

    // ---- 速度档位 ----
    // 三档按钮：1×（看得清）/ 2×（熟了以后快进）/ 停止（钟停住，慢慢数格子）。
    // 旧版是 Tab 和方括号的暗规则，界面上只写"速度 1× [慢] 快"，玩家根本不知道能点。
    public const int SpeedModeNormal = 0;
    public const int SpeedModeFast = 1;
    public const int SpeedModeStop = 2;

    private static readonly float[] SpeedSteps = { 0.5f, 0.75f, 1f, 1.5f, 2f, 3f };
    private int speedMode = SpeedModeNormal;
    private int speedIndex = 2;                       // 档位 2 = 1×（一格 1 秒）；档位 4 = 2×
    private bool clockStopped;
    private int resumeMode, warnedAt = -1;
    private int stopMode;
    private string stopReason;
    private const string SafetyPref = "Shift.StopBeforeLethal";

    private float TickStep()
    {
        float mult = SpeedSteps[Mathf.Clamp(speedIndex, 0, SpeedSteps.Length - 1)];
        return Mathf.Max(0.08f, tickSeconds / mult);
    }

    private void ClockCommand(int command)
    {
        if (sim == null || sim.IsOver || finished || PauseMenu.IsOpen) return;
        if (command == 4)
        {
            stopMode = (stopMode + 1) % 3;
            PlayerPrefs.SetInt(SafetyPref, stopMode);
            view.ShowSafety(stopMode);
            return;
        }
        if (command == 3)
        {
            if (Tutorial.Active && Tutorial.IsFrozenStep(Tutorial.Step)) return;
            SetSpeedMode(SpeedModeStop);
            AdvanceClock();
            view.SyncTimeline(sim);
            view.SetHand(sim, false);
            UpdateHud();
            return;
        }
        SetSpeedMode(command);
    }

    private void AdvanceClock()
    {
        stopReason = null;
        sim.Step();
        DrainEvents();
        IncidentLog.EndStep(sim);
        if (!sim.IsOver && !Tutorial.Active)
        {
            bool alert=sim.Acts.Exists(a=>a.Owner==ActOwner.Enemy && !a.Cancelled && !a.Resolved && a.End==sim.Tick+1);
            BattleAudio.Instance.Signal(alert ? WatchCue.Alert : (sim.Tick%2==0 ? WatchCue.Tick : WatchCue.Tock),alert ? .32f : .085f);
            if (alert) view.CueCreature(false);
        }
        if (Tutorial.Active) StepTutorial();
    }

    private void SetSpeedMode(int mode)
    {
        if (Tutorial.Active && Tutorial.Step == Tutorial.StepAttack) practiceReadTime = 0f;
        CloseFocus();
        speedMode = Mathf.Clamp(mode, SpeedModeNormal, SpeedModeStop);
        clockStopped = speedMode == SpeedModeStop;
        if (!clockStopped) { resumeMode = speedMode; stopReason = null; }
        speedIndex = resumeMode == SpeedModeFast ? 4 : 2;
        accumulator = 0f;                             // 换档别把攒了半格的余量带过去
        if (view != null) view.SetSpeedState(speedMode);
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("【战斗】找不到 GameManager（直接运行 BattleScene 时属正常）");
            enabled = false;
            return;
        }

        if (Instance != null && Instance != this)
        {
            int mine = WiredRefCount();
            int theirs = Instance.WiredRefCount();
            if (theirs >= mine)
            {
                Debug.LogWarning("【战斗】发现重复组件，已关闭 " + name);
                enabled = false;
                return;
            }
        }
        Instance = this;

        if (tickSeconds < 0.02f) tickSeconds = 0.55f;   // 老场景里没有这个字段时是 0，防死循环
        // 一格给 1 秒。实测：反应 4 格（≈2.2 秒一次决策）在 0.55 秒/格下胜率 63%/0%/0%，
        // 人读五张牌 + 数轨道格数 + 点下去本来就要 2~4 秒，慢一点才打得动。
        if (tickSeconds < 1.0f) tickSeconds = 1.0f;

        ApplyHudLayout();
        BattleBackdrop.Ensure(transform);

        BuildSim();
        IncidentLog.Begin(Tutorial.Active ? null : sim);
        ObservationBook.Begin(!Tutorial.Active);
        LoadPortraits();
        BuildView();
        if (view != null)
        {
            stopMode = Mathf.Clamp(PlayerPrefs.GetInt(SafetyPref, 0), 0, 2);
            view.BuildSpeedBar(ClockCommand);
            view.ShowSafety(stopMode);
            view.SetSpeedState(speedMode);
        }
        UpdateHud();

        if (Tutorial.Active) SetGuide(TutorialGuide());

        BattleAudio audio = BattleAudio.Ensure();
        audio.BindBattle(this);
        audio.BattleScore(sim.Config.FacilityFloor,sim.FinalWatch || sim.Config.ChapterGate,sim.Config.Elite);

        Debug.Log("【开战】" + sim.Enemy.Name + " " + sim.EnemyMaxHp + "HP · 牌库 " + sim.TotalCards
            + " 张 · 一格 " + tickSeconds + " 秒 · 节奏：" + sim.Config.EnergyEveryTicks + " 格回 1 灵能");
    }

    private void Update()
    {
        if (sim == null || finished || PauseMenu.IsOpen) return;

        HandleKeyboard();

        // 玩家按了「停止」：钟就不走了。只刷界面，让人能一条一条数格子、想清楚再点。
        if (clockStopped && !sim.IsOver)
        {
            view.SyncTimeline(sim);
            view.SetHand(sim, false);
            UpdateHud();
            return;
        }

        // 教学里"放格挡"的两步要把钟停住：等玩家把方块盖到那块红块上，再让时间重新走。
        // 停表时时间轴上已经有敌方红块，所以玩家是在"挡一个正在来的攻击"，不是空放一张盾。
        if (Tutorial.Active && Tutorial.IsFrozenStep(Tutorial.Step))
        {
            view.SyncTimeline(sim);
            view.SetHand(sim, false);
            UpdateHud();
            return;
        }

        // 自由练习先留一点读题时间。按停表或出牌都可以立即接手，不把读题时间累计成出牌时间。
        if (Tutorial.Active && Tutorial.Step == Tutorial.StepAttack && sim.Tick == 12 &&
            sim.StatCardsPlayed == 2 && practiceReadTime > 0f)
        {
            practiceReadTime -= Time.deltaTime;
            view.SyncTimeline(sim);
            view.SetHand(sim, false);
            return;
        }
        float step = TickStep();
        accumulator += ClockDelta(Time.deltaTime);
        int guard = 0;
        while (accumulator >= step && !sim.IsOver && guard < 8)
        {
            if (stopMode > 0 && !Tutorial.Active && warnedAt != sim.Tick &&
                sim.ShouldStopNextTick(stopMode == 2, out bool lethal))
            {
                warnedAt = sim.Tick;
                SetSpeedMode(SpeedModeStop);
                stopReason = lethal ? "致命！空格继续" : "可防守 · 空格继续";

                break;
            }
            accumulator -= step;
            AdvanceClock();
            guard++;
            if(focusSeconds>0)break;
            if (Tutorial.Active && Tutorial.IsFrozenStep(Tutorial.Step)) { accumulator = 0f; break; }
        }

        view.SyncTimeline(sim);
        view.SetHand(sim, false);
        UpdateHud();


        if (sim.IsOver && !finished)
        {
            finished = true;
            StartCoroutine(FinishRoutine());
        }
    }

    // ---------------- 初始化 ----------------

    private int WiredRefCount()
    {
        int n = 0;
        if (stageInfoText != null) n++;
        if (enemyHpText != null) n++;
        if (playerHpText != null) n++;
        if (energyText != null) n++;
        if (endTurnButton != null) n++;
        if (cardDescriptionText != null) n++;
        if (enemyIntentText != null) n++;
        if (playerImage != null) n++;
        if (enemyImage != null) n++;
        if (damagePopupPrefab != null) n++;
        if (popupCanvasParent != null) n++;
        if (deckTransform != null) n++;
        if (discardTransform != null) n++;
        return n;
    }

    /// <summary>
    /// 找出这一场敌人的贴图。
    /// 不能按 currentEnemyLevel 取：地图上随便点哪个战斗格都会把它设成 1，
    /// 于是第五关的领主会顶着史莱姆的立绘上场（上一版就是这么错的）。
    /// 现在按战斗核心给出的敌人名字匹配，匹配不到才退回关卡序号。
    /// </summary>
    private void LoadPortraits()
    {
        GameManager gm = GameManager.Instance;
        List<EnemyData> enemies = gm.stageEnemies;
        currentEnemyData = null;
        if (enemies == null || enemies.Count == 0) return;

        string wanted = sim != null ? sim.Enemy.Name : "";
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyData data = enemies[i];
            if (data == null || data.enemySprite == null) continue;
            if (!string.IsNullOrEmpty(wanted) && data.enemyName != null &&
                (wanted.Contains(data.enemyName) || data.enemyName.Contains(wanted)))
            {
                currentEnemyData = data;
                return;
            }
        }

        int index = Mathf.Clamp(gm.currentEnemyLevel - 1, 0, enemies.Count - 1);
        currentEnemyData = enemies[index];
    }

    private void BuildSim()
    {
        GameManager gm = GameManager.Instance;

        // 教学关：牌库和敌人都是写死的，不走地图/层数那一套。
        if (Tutorial.Active)
        {
            BuildTutorialSim(gm);
            return;
        }

        List<string> deck = new List<string>();
        if (gm.playerDeck != null)
        {
            for (int i = 0; i < gm.playerDeck.Count; i++)
            {
                CardData data = gm.playerDeck[i];
                if (data == null) continue;
                // 有 id 就信 id（强化牌是 "haul+"，中文名映射会把它退回基础牌、强化就丢了）。
                string id = string.IsNullOrEmpty(data.id) ? CardLibrary.MapChinese(data.cardName) : data.id;
                if (CardLibrary.Get(id) == null) id = CardLibrary.MapChinese(data.cardName);
                deck.Add(id);
            }
        }

        bool dissector = gm.IsDissector;

        if (deck.Count == 0)
        {
            Debug.LogWarning("【战斗】playerDeck 为空，改用角色起始牌组");
            deck.Clear();
            deck.AddRange(CardLibrary.StarterDeck(dissector));
        }

        // 打断牌是这套战斗唯一的防守型胜负手，老存档的牌组里没有它，至少补到 3 张。
        int stagger = 0;
        for (int i = 0; i < deck.Count; i++) if (CardLibrary.BaseId(deck[i]) == CardLibrary.Stagger) stagger++;
        if(!LongShift.Active)for (int i = stagger; i < 3; i++) deck.Add(CardLibrary.Stagger);

        // 敌人按「层数 + 节点档位」生成：普通格 / 精英格 / Boss 格的血量与伤害不同。
        // 以前 currentEnemyLevel 只拿去搅种子，于是精英格和普通格打起来一模一样。
        int stageForEnemy = Mathf.Max(0, gm.currentStageIndex - 1);
        int enemyTier = Mathf.Clamp(gm.currentEnemyLevel <= 0 ? 1 : gm.currentEnemyLevel, 1, 3);
        // 亚种用「地图种子 + 层号」定：同一张图同一个节点永远是同一只，
        // 重开一局地图换了种子，同一个怪就换成另一种亚种。
        // 盐值的算法搬到 EnemyLibrary.SaltForStage：地图节点上要写的名字用的是同一份，
        // 不然会出现"地图写着狂躁的鳞蛾、点进去打的是硬壳的鳞蛾"。
        int mapSeed = MapManager.Instance != null ? MapManager.Instance.mapSeed : 0;
        int variantSalt = EnemyLibrary.SaltForStage(stageForEnemy, mapSeed);
        // 出哪只怪由「地图上点的那一格」决定，不再只看第几层：
        // 同一层两个战斗格可能站着不同族群，这正是市场系统里"打谁压谁的价"能玩起来的前提。
        string speciesId = string.IsNullOrEmpty(gm.currentEnemySpecies)
            ? EnemyLibrary.IdForStage(stageForEnemy)
            : gm.currentEnemySpecies;
        EnemyTemplate template = EnemyLibrary.ForStageOf(speciesId, stageForEnemy, enemyTier, variantSalt);
        int seed = System.Environment.TickCount ^ (gm.currentStageIndex * 7919) ^ (enemyTier * 104729);

        CombatConfig cfg = new CombatConfig();
        cfg.PlayerMaxHp = Mathf.Max(1, gm.playerMaxHp);
        cfg.HandCap = 5;

        // 职业差异就落在两条数上：灵能上限 + 被动。
        // 清道夫只能攒 3 点，所以它的牌必须大；解剖师能攒 4 点，靠碎牌续节奏。
        // 场景里序列化的 maxEnergy 是老回合制留下的 3，不再参与计算。
        if (dissector)
        {
            cfg.EnergyCap = 4;
            cfg.Passive = PassiveId.DissectorTempo;
        }
        else
        {
            cfg.EnergyCap = 3;
            cfg.Passive = PassiveId.SweeperGuardHeal;
        }
        cfg.PassiveHealAmount = 2;
        // 解剖师的续航：每打出 2 张牌回 3 点生命（清道夫靠"挡得住"回，她靠"动得多"回）。
        // 每场平均出牌 12.7 张 → 约 19 点，抵掉一场掉血的一大半。
        // 数字是整局台（600 局 · 300/职业 · 4 格反应 · 30% 手滑 · 战后整备 30% · 篝火 30%）量出来的：
        //   每张回 1  → 解剖师 36.3%，清道夫 41.0%（差 −4.7）
        //   每张回 2  → 解剖师 46.0%，清道夫 41.0%（差 +5.0，反超过头）
        //   每 2 张回 3 → 取中间那档，目标是和清道夫打平。
        cfg.DissectorHealPerCard = 3;
        cfg.DissectorHealEveryN = 2;
        cfg.Relics = RelicLibrary.MaskOf(gm.relics);

        cfg.LongShift = LongShift.Active;
        cfg.ChapterGate=LongShift.Gate(gm.currentStageIndex);
        cfg.Style=StyleDef.Validate(gm.style,dissector);
        cfg.FacilityFloor = gm.currentStageIndex;
        if (enemyTier == 2) Facility.ApplyHazard(gm.currentStageIndex, cfg);
        gm.water.SupportBattle(cfg);
        sim = new CombatSim(cfg, deck, template, new SeededRandom(seed));
        if (gm.currentPlayerHp > 0 && gm.currentPlayerHp < cfg.PlayerMaxHp)
        {
            // 继承上一场的血量（CombatSim 内部只暴露只读血量，这里用受伤补齐）
            int missing = cfg.PlayerMaxHp - gm.currentPlayerHp;
            sim.ApplyCarryOverDamage(missing);
        }
        gm.currentPlayerHp = sim.PlayerHp;
    }

    /// <summary>
    /// 教学关专用开局：起手 5 张全在手上、固定敌人、满血起手。
    /// 不读地图、不读 currentEnemySpecies、不继承上一场血量 —— 这一关必须可复现。
    /// </summary>
    private void BuildTutorialSim(GameManager gm)
    {
        CombatConfig cfg = new CombatConfig();
        cfg.PlayerMaxHp = Mathf.Max(1, gm.playerMaxHp);
        cfg.HandCap = 5;
        // 起手直接抓满 5 张：两次冻结都要等玩家出指定的一张牌，抽牌随机性不能卡住教学。
        cfg.StartHand = 5;
        if (gm.IsDissector)
        {
            cfg.EnergyCap = 4;
            cfg.Passive = PassiveId.DissectorTempo;
        }
        else
        {
            cfg.EnergyCap = 3;
            cfg.Passive = PassiveId.SweeperGuardHeal;
        }
        cfg.PassiveHealAmount = 2;
        cfg.DissectorHealPerCard = 3;
        cfg.DissectorHealEveryN = 2;
        cfg.Relics = RelicLibrary.MaskOf(gm.relics);

        EnemyTemplate template = Tutorial.BuildEnemy();
        sim = new CombatSim(cfg, Tutorial.BuildDeck(), template, new SeededRandom(20261210));
        gm.currentPlayerHp = sim.PlayerHp;
    }

    private void BuildView()
    {
        Transform canvasRoot = playerImage != null && playerImage.canvas != null
            ? playerImage.canvas.transform
            : (enemyImage != null && enemyImage.canvas != null ? enemyImage.canvas.transform : transform);

        // 战斗立绘优先取 Resources 里那一套「全身站位」，取不到才退回角色 asset 里的旧字段
        CharacterData pc = GameManager.Instance.currentCharacter;
        Sprite playerSprite = PlayerArt.Battle(pc);
        if (playerSprite == null) playerSprite = pc != null ? pc.battleSprite : null;
        // 敌人立绘优先按敌人 id 从 Resources 取（新增的 6 种都走这里），
        // 取不到才退回场景里那三个 EnemyData 槽位（老图兜底）。
        Sprite enemySprite = sim != null ? EnemyArt.Load(sim.Enemy.Id) : null;
        if (enemySprite == null && currentEnemyData != null) enemySprite = currentEnemyData.enemySprite;

        // 最后这个参数是 HUD 文字的父节点：CombatView 要在它们下面垫两块玻璃底板
        Transform hudParent = playerHpText != null ? playerHpText.transform.parent : null;
        // 显式把角色 key 传下去：差分前缀不能靠 sprite.name 反推（图换名/走 Texture2D 兜底时会挂不上）。
        view = CombatView.Create(canvasRoot, playerSprite, enemySprite, playerImage, enemyImage, stageInfoText, hudParent,
            PlayerArt.KeyOf(pc));
        view.AttachVitalLabels(playerHpText,enemyHpText);
        view.CardClicked = TryPlayIndex;
        {
            var anchor=new Vector2(0,0.5f);
            braceButton=UiSkin.CreateButton(canvasRoot,"ReserveGuard","",anchor,anchor,new Vector2(155,163),new Vector2(212,58),23);
            BrassPlate.Fit(braceButton,new Color32(14,48,55,248),UiSkin.Mint);
            braceButton.GetComponentInChildren<TextMeshProUGUI>().text="应急防御    G";
            var tab=SalvageLayout.Plate(braceButton.transform,"BraceCost",0,50,194,38,new Color32(7,25,30,236));
            UiSkin.Frame(tab,new Color32(7,25,30,236),new Color32(83,122,116,230),1,7);
            tab.raycastTarget=false;
            braceText=SalvageLayout.Label(tab.transform,"Cost","",0,0,188,35,20,UiSkin.Ink);
            braceText.raycastTarget=false;
            braceText.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
            braceButton.onClick.AddListener(UseBrace);
            IconTip.Attach(braceButton.gameObject,"应急防御    /    G",
                "连续 2 格，每格挡 "+sim.BracePower+" 点伤害。\n出手后冷却 5 格。",true);
        }
        if(!Tutorial.Active)
        {
            var anchor=new Vector2(0,0.5f);
            var slip=UiSkin.CreatePanel(canvasRoot,"StyleCue",new Color32(9,24,29,235));
            UiSkin.SetRect(slip.gameObject,anchor,anchor,new Vector2(155,sim.Salvaging?72:87),new Vector2(228,sim.Salvaging?89:57));
            UiSkin.Frame(slip,new Color32(9,24,29,235),new Color32(90,122,115,255),1,8);
            strategy=SalvageLayout.Label(slip.transform,"Plan","",0,0,215,50,18,UiSkin.Mint);
            strategy.enableWordWrapping=false;
            string recovery = sim.Config.LongShift
                ? "九层起每战被动治疗上限 3。流派上限达 3 次后，每次触发再增加 3 点额度。疾走单独计算。"
                : "九层起每战被动治疗上限 6，每次触发流派增加 3 点额度。";
            if(sim.Salvaging)
            {
                var mid=new Vector2(.5f,.5f);
                for(int i=0;i<salvageCells.Length;i++)
                {
                    var pip=UiSkin.CreatePanel(slip.transform,"Charge"+i,Color.clear);
                    pip.raycastTarget=false;
                    UiSkin.SetRect(pip.gameObject,mid,mid,new Vector2(-91+i*16+(i>=6?6:0),22),new Vector2(13,11));
                    salvageCells[i]=pip;
                }
                strategy.rectTransform.anchoredPosition=new Vector2(15,-12);
                strategy.rectTransform.sizeDelta=new Vector2(182,44);
                strategy.fontSize=20;
                strategy.enableAutoSizing=true;
                strategy.fontSizeMax=20;
                strategy.fontSizeMin=14;
                strategy.raycastTarget=false;
                useFocus=PlayerPrefs.GetInt(FocusKey,1)!=0;
                focusIcon=ShiftIcon.Add(slip.transform,ShiftIcon.Shape.Clock,-82,-12,25,UiSkin.Mint);
                slip.raycastTarget=true;
                var toggle=slip.gameObject.AddComponent<Button>();
                toggle.transition=Selectable.Transition.None;
                toggle.onClick.AddListener(()=>{
                    useFocus=!useFocus;
                    PlayerPrefs.SetInt(FocusKey,useFocus?1:0);
                    if(!useFocus)CloseFocus();
                    strategy.text=useFocus?"慢动作已开":"慢动作已关";
                    styleFlash=Time.time+1.15f;
                    styleEvent=strategy.text;
                });
                IconTip.Attach(slip.gameObject,"废料    /    点击开关慢动作","格挡攒废料，6 点可铸盾。\n攒满 12 点，有空位时找回清运。",true);
                forgeButton=UiSkin.CreateButton(canvasRoot,"ForgeShield","",anchor,anchor,new Vector2(155,-13),new Vector2(212,58),23);
                BrassPlate.Fit(forgeButton,new Color32(16,54,60,248),UiSkin.Mint);
                forgeCost=forgeButton.GetComponentInChildren<TextMeshProUGUI>();
                forgeCost.rectTransform.anchoredPosition+=new Vector2(12,0);
                forgeCost.fontSize=21;
                forgeCost.enableWordWrapping=false;
                forgeBasket=ShiftIcon.Add(forgeButton.transform,ShiftIcon.Shape.Basket,25,0,23,FieldSalvageGold);
                ShiftIcon.Add(forgeButton.transform,ShiftIcon.Shape.Shield,-72,0,26,UiSkin.Mint);
                forgeButton.onClick.AddListener(Forge);
                IconTip.Attach(forgeButton.gameObject,"铸盾    /    F","");
                forgeTip=forgeButton.GetComponent<IconTip>();
                forgeTip.LiveBody=()=>view.ShieldTip(sim);
            }
            else IconTip.Attach(slip.gameObject,"值班提示",sim.Config.Passive==PassiveId.DissectorTempo ?
                recovery : "四层起格挡牌额外格挡 2 点。应急防御不享受加成。");
        }
        if (Tutorial.Active)
        {
            view.SetStageLabel(1);
            view.SetStageTitle("教学");
            var top = new Vector2(.5f, 1f);
            var skip = UiSkin.CreateButton(canvasRoot, "SkipTraining", "跳过教程", top, top,
                new Vector2(430f, -33f), new Vector2(170f, 60f), 21f);
            skip.onClick.AddListener(SkipTraining);
            // 2026-12-11 反馈"屏幕上方讲解的文字遮住角色立绘"：提示条已上移到距顶 64 的位置，
            // 正好压住原来 -46 那行 Stage 小标题。教学关把它抬到最上沿，两条不再打架。
            Place(stageInfoText, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(900f, 40f),
                TextAlignmentOptions.Center, 22, new Color(0.86f, 0.88f, 0.86f, 1f));
        }
        else
        {
            view.SetStageLabel(GameManager.Instance != null ? GameManager.Instance.currentStageIndex : 1);
        }
        HideLegacyNodes();

        // CombatView 是运行时最后挂上去的，它会盖住场景里的 HUD 文字。
        // 手牌上方那行说明正好压在敌方轨道下沿，必须提到最上层才看得见。
        if (cardDescriptionText != null) cardDescriptionText.transform.SetAsLastSibling();
        view.SetHand(sim, true);
        view.SyncTimeline(sim);
    }

    /// <summary>
    /// 老战斗场景里还摆着一排卡牌模板和一堆占位节点。
    /// 新画面全部由 CombatView 现搭，这些旧东西要么挡住手牌、要么抢走点击，统一关掉。
    /// 只关不删：场景文件不改，回滚时重开就好。
    /// </summary>
    private void HideLegacyNodes()
    {
        if (cardViews != null)
        {
            for (int i = 0; i < cardViews.Length; i++)
            {
                if (cardViews[i] == null) continue;
                cardViews[i].gameObject.SetActive(false);
            }
        }

        Transform hand = transform.Find("HandContainer");
        if (hand == null) hand = GameObject.Find("HandContainer")?.transform;
        if (hand != null) hand.gameObject.SetActive(false);

        if (deckTransform != null) deckTransform.gameObject.SetActive(false);
        if (discardTransform != null) discardTransform.gameObject.SetActive(false);
    }

    // ---------------- 布局（代码搭，不依赖 Inspector） ----------------

    private void ApplyHudLayout()
    {
        Place(stageInfoText, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(900f, 40f), TextAlignmentOptions.Center, 22, new Color(0.86f, 0.88f, 0.86f, 1f));

        // 乙：左上那套只留职业/灵能/回收/遗物（血量数字搬去左边的生命维持罐上方）
        EnsureClassLabel();
        Place(classLabel, new Vector2(0f, 1f), new Vector2(62f, -48f), new Vector2(259f, 30f),
            TextAlignmentOptions.Left, 20, new Color32(255,215,146,255));
        Place(energyText, new Vector2(0f, 1f), new Vector2(62f, -88f), new Vector2(259f, 30f), TextAlignmentOptions.Left, 18, MintCol);
        EnsureGaugeText();
        Place(gaugeText, new Vector2(0f, 1f), new Vector2(62f, -120f), new Vector2(260f, 41f),
            TextAlignmentOptions.Left, 18, new Color(0.80f, 0.95f, 0.90f, 0.92f));
        foreach(var line in new[]{energyText,gaugeText,classLabel})
        {
            if (!line) continue;
            line.fontSizeMax=line.fontSize;
            line.fontSizeMin=13;
            line.enableAutoSizing=true;
            line.enableWordWrapping=line==gaugeText;
        }

        // 血量数字：压在左右两支罐子上方。罐子贴屏幕边（CombatView.TankMargin=56，宽 96 → 罐心距边 104），
        // 文字也跟着用左右边缘锚点，窗口比例变了不会跑到屏幕外。
        Place(playerHpText, new Vector2(0f, 0.5f), new Vector2(104f, 275f), new Vector2(170f, 30f),
            TextAlignmentOptions.Center, 24, InkCol);
        // Place 会把 pivot 设成 anchor，左锚点 + 左 pivot 会让文字整体偏到罐子右边；
        // 这里改回居中 pivot，数字正好落在罐顶中轴上
        if (playerHpText != null) playerHpText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        Place(enemyHpText, new Vector2(1f, 0.5f), new Vector2(-104f, 275f), new Vector2(180f, 56f),
            TextAlignmentOptions.Center, 20, InkCol);
        if (enemyHpText != null) enemyHpText.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        // 意图原来挂在右上角，和屏幕中央那行是同一句话（用户 m04245：「删掉」）。
        // 现在意图钉在敌方方块上（CombatView.FillTrack 的第二行），右上角整块关掉，留给层数表盘。
        if (enemyIntentText != null) enemyIntentText.gameObject.SetActive(false);
        // 说明行原来按「离屏幕底 264」定位，窗口一高就落到敌方轨道上（实机截图就是这样压的）。
        // 改成和轨道同一套画布中心坐标：两条轨道之间的空带中心是 (-252 + -330)/2 = -291。
        // 两条轨道之间只剩 16 单位的缝，11 号字塞进去会贴着轨道边（实机截图像被压扁的一行）。
        // 挪到台面上沿那条 21 单位的空带里（原来放规则行、规则行已删），和左端「现在」同一水平线。
        // 2026-12-10 晚：两条轨道合成一条玻璃带（带子上沿 -224），说明行挪到台面上沿那条 24 宽的缝里，
        // 跟带子左上的「现在」同一水平线；带子下面留给「命中 · 第 N 格」。
        Place(cardDescriptionText, new Vector2(0.5f, 0.5f), new Vector2(-343f, -121f), new Vector2(456f, 25f), TextAlignmentOptions.Center, 17, new Color(0.74f, 0.80f, 0.80f, 1f));
        // 这行平时当常驻规则（原来台面上沿那行「挡住「命中」那格才算数」搬过来了），
        // 点牌/被拒时再换成对应的提示 —— 两条轨道之间这条空带只放得下一行，就一行两用。
        if (cardDescriptionText != null) cardDescriptionText.text = "";

        if (endTurnButton != null) endTurnButton.gameObject.SetActive(false);
    }

    private void EnsureClassLabel()
    {
        if (classLabel != null) return;
        Transform parent = playerHpText != null ? playerHpText.transform.parent : transform;
        GameObject go = new GameObject("ClassLabel", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        classLabel = go.AddComponent<TextMeshProUGUI>();
        if (playerHpText != null) classLabel.font = playerHpText.font;
        classLabel.raycastTarget = false;
        classLabel.enableAutoSizing = false;
        classLabel.overflowMode = TextOverflowModes.Overflow;
    }

    /// <summary>
    /// 回收值那一行。清道夫的流派资源没有它，玩家看不见自己攒了多少弹药，
    /// "清运"就变成一张莫名其妙的大数字牌。
    /// </summary>
    private void EnsureGaugeText()
    {
        if (gaugeText != null) return;
        Transform parent = energyText != null ? energyText.transform.parent : transform;
        GameObject go = new GameObject("GaugeLabel", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        gaugeText = go.AddComponent<TextMeshProUGUI>();
        if (energyText != null) gaugeText.font = energyText.font;
        gaugeText.raycastTarget = false;
        gaugeText.enableAutoSizing = false;
        gaugeText.overflowMode = TextOverflowModes.Overflow;
    }

    private static readonly Color InkCol = new Color(0.953f, 0.937f, 0.902f, 1f);
    private static readonly Color MintCol = new Color(0.72f, 0.90f, 0.86f, 1f);

    private static void Place(TextMeshProUGUI text, Vector2 anchor, Vector2 pos, Vector2 size,
        TextAlignmentOptions align, int fontSize, Color color)
    {
        if (text == null) return;
        RectTransform rt = text.rectTransform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(anchor.x, anchor.y);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        text.alignment = align;
        text.enableAutoSizing = false;
        text.fontSize = fontSize;
        text.color = color;
    }

    // ---------------- 输入 ----------------

    private void HandleKeyboard()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return;
        if (Input.GetKeyDown(KeyCode.Space)) { ClockCommand(clockStopped ? resumeMode : SpeedModeStop); return; }
        if (Input.GetKeyDown(KeyCode.RightArrow)) { ClockCommand(3); return; }
        if (Input.GetKeyDown(KeyCode.Tab)) { ClockCommand(resumeMode == SpeedModeFast ? SpeedModeNormal : SpeedModeFast); return; }
        if(Input.GetKeyDown(KeyCode.G)){UseBrace();return;}
        if(sim.Salvaging && Input.GetKeyDown(KeyCode.F)){Forge();return;}
        if (Input.GetKeyDown(KeyCode.Alpha1)) TryPlayIndex(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) TryPlayIndex(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) TryPlayIndex(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) TryPlayIndex(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) TryPlayIndex(4);
#endif
    }

    TextMeshProUGUI strategy;
    UnityEngine.UI.Button braceButton;
    TextMeshProUGUI braceText;
    int seenPressure;
    float pressureUntil;
    void UseBrace(){
        if((Tutorial.Active && Tutorial.Step!=Tutorial.StepAttack) || finished || PauseMenu.IsOpen || sim==null || sim.IsOver || DeckLedger.IsOpen)return;
        if(!sim.Brace()){Reject(sim.GuardWait>0?"应急防御冷却中":"需要 1 灵能和排牌空间");return;}
        CloseFocus();
        stopReason = null;
        if(Tutorial.Active)
        {
            practiceReadTime=0;
            SetGuide("盾牌会挡住覆盖格的伤害。试试接上普攻。");
        }
        else IncidentLog.Played("应急防御");
        BattleAudio.Ensure().Play("card_shield",.7f);
        view.SyncTimeline(sim);
        view.SetHand(sim,false);
        UpdateHud();
    }
    private void TryPlayIndex(int index)
    {
        if (sim == null || sim.IsOver || PauseMenu.IsOpen) return;

        // 教学关按步骤来：先让它打一拳（演示没挡住的代价），再放格挡，看它被挡住，最后反击。
        if (Tutorial.Active)
        {
            if (Tutorial.Step == Tutorial.StepWatchFirst)
            {
                Reject("先看红色的命中标记，这一击暂时不能出牌。");
                return;
            }
            if (Tutorial.Step == Tutorial.StepGuardGood)
            {
                CardDef picked = index >= 0 && index < sim.Hand.Count ? sim.Hand[index] : null;
                if (picked == null || picked.Id != CardLibrary.Guard)
                {
                    Reject("点「格挡」，让它盖住撞击的命中格。");
                    return;
                }
            }
            else if (Tutorial.Step == Tutorial.StepWatchBlocked)
            {
                Reject("格挡已经排好，等撞击命中。");
                return;
            }
            else if (Tutorial.Step == Tutorial.StepStagger)
            {
                CardDef picked = index >= 0 && index < sim.Hand.Count ? sim.Hand[index] : null;
                if (picked == null || picked.Id != CardLibrary.Stagger)
                {
                    Reject("点「卸力」，打断这次撕咬。");
                    return;
                }
            }
            else if (Tutorial.Step == Tutorial.StepWatchInterrupted)
            {
                Reject("卸力已经排好，等撕咬被打断。");
                return;
            }
            // 最后一课放开全部手牌，允许先攻击、等一格、格挡或直接抢攻。
        }

        string reason;
        if (!sim.CanPlay(index, out reason)) { Reject(reason); return; }

        CardDef def = sim.Hand[index];
        int playedDuration = sim.PlannedDuration(def);
        if (!sim.TryPlay(index, out reason)) { Reject(reason); return; }
        CloseFocus();
        stopReason = null;
        if (stopMode == 2 && !Tutorial.Active && def.Instant && !clockStopped && !sim.IsOver)
        {
            SetSpeedMode(SpeedModeStop);
            stopReason = "即时牌 · 可继续排牌";
        }
        view.Launch(index,def,sim);
        IncidentLog.Played(def.Name);
        DrainEvents();

        view.SetHand(sim, false);
        view.SyncTimeline(sim);
        UpdateHud();

        if (def.Instant)
        {
            string key = CardLibrary.BaseId(def.Id);
            if (key == CardLibrary.Freeze || key == CardLibrary.Steal) view.CueCreature(true);
            BattleAudio.Instance.Signal(key == CardLibrary.Rewind ? WatchCue.Rewind :
                key == CardLibrary.Freeze || key == CardLibrary.Steal ? WatchCue.Freeze :
                key == CardLibrary.Afterimage ? WatchCue.Copy : WatchCue.Surge,.76f);
        }

        CardData data = new CardData
        {
            cardName = def.Name,
            damage = def.Damage,
            cost = def.Cost,
            cardType = DeckFactory.ToType(def.Kind), id = def.Id, kind = def.Kind
        };
        RaiseCardPlayed(data);

        if (def.Instant) view.ShowTimeCast(def);
        // 教学期间这行小字已让位给顶部提示条，不再写"打出 X"，只留 6/6 步那句总提示
        if (!Tutorial.Active && cardDescriptionText != null) cardDescriptionText.text = "";

        if (Tutorial.Active)
        {
            if (clockStopped && Tutorial.IsFrozenStep(Tutorial.Step)) SetSpeedMode(SpeedModeNormal);
            if (Tutorial.Step == Tutorial.StepGuardGood)
            {
                Tutorial.Step = Tutorial.StepWatchBlocked;
                SetGuide(TutorialGuide());
            }
            else if (Tutorial.Step == Tutorial.StepStagger)
            {
                Tutorial.Step = Tutorial.StepWatchInterrupted;
                SetGuide(TutorialGuide());
            }
        }
    }

    private void Reject(string reason)
    {
        Debug.LogWarning("[出牌被拒] " + reason);
        if (cardDescriptionText != null) cardDescriptionText.text = "无法出牌 · " + reason;
    }

    // ---------------- 事件 -> 反馈 ----------------

    // 跳字只报三件事：挨了多少、回了多少、卸力成功。
    // 格挡值 / 回收值 / 回灵能 / 激怒 / 换招这些细节，血条、时间轴和意图框上本来就有，
    // 再糊一行到屏幕中间只会把画面糊满（2026-12-11 反馈"废话太多"）。
    private void DrainEvents()
    {
        List<CombatEvent> events = sim.DrainEvents();
        IncidentLog.Events(events);
        if (events.Count == 0) return;
        view.PresentTick(events);
        if(sim.Salvaging)
        {
            bool charged=events.Exists(e=>e.Kind==CombatEventKind.Charged);
            bool counter=sim.CounterLeft==StyleDef.CounterTicks && events.Exists(e=>e.Kind==CombatEventKind.Interrupted && e.Amount==0);
            bool impact=events.Exists(e=>e.Kind==CombatEventKind.Discharge);
            if(impact && sim.IsOver)closingBlast=true;
            if(!impact && !sim.IsOver && sim.Overloaded && (charged || counter))OpenFocus();
            if(sim.IsOver)CloseFocus();
        }
        foreach (var e in events)
        {
            ObservationBook.See(sim,e);
            switch (e.Kind)
            {
                case CombatEventKind.EnemyHurt: RaiseEnemyDamaged(e.Amount,sim.EnemyHp); break;
                case CombatEventKind.PlayerHurt: RaisePlayerDamaged(e.Amount,sim.PlayerHp); break;
                case CombatEventKind.Relic:
                case CombatEventKind.Style:
                    styleEvent=e.Label;
                    styleFlash=Time.time+1.6f;
                    if(e.Kind==CombatEventKind.Relic)BattleAudio.Instance.Signal(WatchCue.Opening,.30f);
                    break;
                case CombatEventKind.Enraged: BattleAudio.Instance.Play("enemy_buff",.72f); break;
                case CombatEventKind.Announced:
                    if (e.Label.StartsWith("复现")) BattleAudio.Instance.Signal(WatchCue.Copy,.73f);
                    break;
                case CombatEventKind.Field:
                    if (e.Owner == ActOwner.Enemy) BattleAudio.Instance.Signal(WatchCue.Opening,.58f);
                    break;
                case CombatEventKind.Drawn: break;
            }
        }
    }

    readonly Image[] salvageCells=new Image[StyleDef.OverloadAt];
    Button forgeButton;
    IconTip forgeTip;
    TextMeshProUGUI forgeCost;
    ShiftIcon focusIcon,forgeBasket;
    float focusSeconds;
    bool useFocus=true, closingBlast;
    static readonly Color32 FieldSalvageGold=new Color32(255,199,92,255);
    const float FocusTime=1.65f;
    const string FocusKey="Shift.SalvageFocus";

    // Advance only the battle clock at one fifth speed. The pointer, UI, pause
    // menu, audio, hit animations and fixed simulation ticks stay independent.
    float ClockDelta(float dt)
    {
        if(focusSeconds<=0)return dt;
        float slowed=Mathf.Min(dt,focusSeconds);
        focusSeconds-=slowed;
        return dt-.8f*slowed;
    }
    void CloseFocus()
    {
        focusSeconds=0;
        if(view!=null)view.FocusMeter(0,sim);
    }
    void OpenFocus()
    {
        if(!useFocus || clockStopped || Tutorial.Active || sim.IsOver || !sim.Salvaging)return;
        accumulator=0f;
        focusSeconds=FocusTime;
    }
    void Forge()
    {
        if(finished || PauseMenu.IsOpen || sim==null || DeckLedger.IsOpen || !sim.ForgeShield())return;
        CloseFocus();
        stopReason=null;
        IncidentLog.Played("铸盾");
        DrainEvents();
        view.SyncTimeline(sim);
        view.SetHand(sim,false);
        UpdateHud();
    }
    void DisplaySalvage()
    {
        if(!strategy || !forgeButton)return;
        var gold=new Color32(255,199,92,255);
        var hot=new Color32(255,142,76,255);
        bool primed=sim.Overloaded && sim.CounterLeft>0;
        Color tint=primed?hot:sim.Overloaded?gold:UiSkin.Mint;
        float pulse=sim.Overloaded && LivingLayer.Enabled && !clockStopped?
            .17f*(1+Mathf.Sin(Time.time*8f)):0;
        for(int i=0;i<salvageCells.Length;i++)
        {
            bool upper=i>=StyleDef.SalvageCost;
            Color active=primed?hot:upper || sim.Overloaded?gold:UiSkin.Mint;
            salvageCells[i].color=i<sim.Gauge ? Color.Lerp(active,Color.white,pulse) :
                upper ? new Color32(101,77,47,255) : new Color32(39,77,83,255);
        }
        var attack=sim.Acts.Find(a=>a.Owner==ActOwner.Enemy && !a.Cancelled && !a.Resolved);
        bool forged=attack!=null && attack.ForgedBlock>0;
        forgeCost.text=forged?"已铸盾  "+attack.ForgedBlock:"铸盾     6";
        forgeBasket.gameObject.SetActive(!forged);
        forgeButton.interactable=sim.CanForge;
        focusIcon.color=useFocus?tint:new Color32(101,112,112,255);
        strategy.color=stopReason!=null?gold:tint;
        strategy.text=stopReason!=null?stopReason:sim.Overloaded?
            "废料 "+sim.Gauge+(primed?" · 反击 "+sim.CounterLeft+" 格":" · 过载"):
            "废料  "+sim.Gauge+" / "+StyleDef.OverloadAt;
        forgeTip.RefreshVisible();
        view.FocusMeter(focusSeconds/FocusTime,sim);
    }

    private void UpdateHud()
    {
        if(braceButton && sim!=null){
            braceButton.gameObject.SetActive(!Tutorial.Active || Tutorial.Step==Tutorial.StepAttack);
            braceButton.interactable=sim.CanBrace;
            if(sim.Salvaging) DisplaySalvage();
            else if(strategy)
            {
                bool warning=stopReason!=null;
                strategy.transform.parent.gameObject.SetActive(warning);
                strategy.text=warning?stopReason:"";
            }
            braceText.text=sim.GuardWait>0?sim.GuardWait+" 格后可用":"格挡 "+sim.BracePower+"    1 灵能";
            braceText.color=sim.BracePower>6?FieldSalvageGold:UiSkin.Ink;
        }
        if (sim == null) return;
        if (classLabel != null)
        {
            GameManager gm = GameManager.Instance;
            string who = gm != null && !string.IsNullOrEmpty(gm.ClassName) ? gm.ClassName : "处置员";
            string passive = gm != null && gm.currentCharacter != null ? gm.currentCharacter.passiveName : "";
            classLabel.text=Time.time<styleFlash?styleEvent:sim.Primed?"下次攻击强化":who;
            classLabel.color=sim.Primed || Time.time<styleFlash?MintCol:new Color32(255,215,146,255);
            if(!classLabel.raycastTarget && gm && gm.currentCharacter)
            {
                classLabel.raycastTarget=true;
                IconTip.Attach(classLabel.gameObject,who+"  /  "+passive,"",true);
                var tip=classLabel.GetComponent<IconTip>();
                tip.LiveBody=()=>{
                    if(sim.Style==null)return gm.currentCharacter.passiveDesc;
                    string effect=sim.Salvaging?"铸盾挡伤时回复 "+(sim.Linked?7:5)+" 生命":sim.Style.Effect(sim.Linked,sim.StyleLimit);
                    if(sim.Style.Id==Discipline.Hammer)
                        effect="原长至少 3 格的单击，伤害 +"+sim.Style.StrikePower(sim.Linked,sim.StyleLimit);
                    return effect+"\n本战剩余 "+(sim.StyleLimit-sim.StyleUses)+" 次"+(sim.Chaining?"抽牌":"");
                };
            }
            if(classLabel.raycastTarget)classLabel.GetComponent<IconTip>()?.RefreshVisible();
        }

        // 乙：血量数字改成罐子上方的「当前 / 上限」
        if (playerHpText != null) playerHpText.text = sim.PlayerHp + " / " + sim.PlayerMaxHp;
        if (energyText != null)
        {
            int interval=sim.Config.EnergyEveryTicks;
            string regen=sim.RecoveryLock>0 ? "暂停回能  "+sim.RecoveryLock+" 格"
                : sim.Energy>=sim.EnergyCap ? ""
                : interval>0 ? (interval-sim.Tick%interval)+" 格后灵能 +1" : "无自然回能";
            CardTerms.Set(energyText,sim.OverclockLeft>0 ? "接下来 "+sim.OverclockLeft+" 次长攻击缩短 1 格" : regen);
        }
        if (gaugeText != null)
        {
            int pendingMarks=sim.Chaining || sim.Style?.Id==Discipline.Hunt ? sim.QueuedMarks() : sim.Marks;
            bool show = (!sim.Salvaging && sim.Gauge > 0) || sim.Marks > 0 || pendingMarks>0 || sim.EchoReady || sim.SprintReady;
            bool second=energyText && !string.IsNullOrEmpty(energyText.text);
            gaugeText.gameObject.SetActive(show);
            gaugeText.rectTransform.anchoredPosition=new Vector2(62,second?-120:-82);
            view?.FitHud(second,show);
            if (show) CardTerms.Set(gaugeText,(!sim.Salvaging && sim.Gauge > 0 ? "废料 " + sim.Gauge + "   " : "")
                + (pendingMarks!=sim.Marks ? "<color=#FFB399>标记 "+sim.Marks+" → "+pendingMarks+"</color>   " :
                    sim.Marks > 0 ? "<color=#FFB399>标记 " + sim.Marks + "/4</color>   " : "") +
                (sim.EchoReady ? "余韵 +" + RelicLibrary.EchoBonus : "") + (sim.SprintReady ? "  疾走 1/2" : ""));
        }
        if (enemyHpText != null) enemyHpText.text = (sim.Enemy.Id == EnemyLibrary.Lord ? (sim.Phase2 ? "值守员 · 第二班" : "值守员 · 第一班") : sim.Enemy.Name) + "\n" + sim.EnemyHp + " / " + sim.EnemyMaxHp;

        if (view != null)
        {
            view.SetHpBars(sim.PlayerHp, sim.PlayerMaxHp, sim.EnemyHp, sim.EnemyMaxHp);
            if (!Tutorial.Active) view.SetStageLabel(GameManager.Instance != null ? GameManager.Instance.currentStageIndex : 1);
        }
        if (stageInfoText != null)
        {
            if(sim.Pressure>seenPressure)
            {
                seenPressure=sim.Pressure;
                pressureUntil=Time.time+3f;
                stageInfoText.color=new Color32(255,160,119,255);
            }
            stageInfoText.text=Time.time<pressureUntil?
                (seenPressure==2?"敌人新招伤害 +2":"敌人新招伤害 +4（上限）"):"";
        }
    }

    // ---------------- 收尾 ----------------

    private IEnumerator FinishRoutine()
    {
        bool win = sim.Outcome == CombatOutcome.Win;
        ObservationBook.Finish(sim);
        if (win && !Tutorial.Active)
        {
            // Let the final contact and hit sound land before the clear cue.
            yield return new WaitForSeconds(closingBlast?.82f:.24f);
            RaiseBattleEnded(true);
            yield return view.CloseBattle(sim);
        }
        else
        {
            RaiseBattleEnded(win);
            yield return new WaitForSecondsRealtime(.9f);
        }
        if (this == null) yield break;

        // 教学关：不记战绩、不进市场、不发奖励，打赢了直接进地图正式开局。
        if (Tutorial.Active)
        {
            bool cleared = win;
            Tutorial.Active = false;
            Tutorial.StorySeen = true;
            if (cleared) Tutorial.Done = true;
            // 教学关只是教学，不该吃掉正式开局的血：打赢了满血进地图。
            if (GameManager.Instance != null) GameManager.Instance.currentPlayerHp = sim.PlayerMaxHp;
            if (cardDescriptionText != null)
                cardDescriptionText.text = cleared ? "教学完成 · 生命已回满" : "再来一次";
            if (!cleared)
            {
                yield return new WaitForSecondsRealtime(0.6f);
                SceneManager.LoadScene("FailScene");
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.4f);
            SceneManager.LoadScene("MapScene");
            yield break;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null) yield break;

        // 统计先行：输的那场也要记（失败屏同样显示"你打出了多少"）
        gm.AddBattleStats(sim);

        if (!win)
        {
            gm.runWon = false;
            gm.runMaxStage = Mathf.Max(gm.runMaxStage, gm.currentStageIndex);
            if (cardDescriptionText != null) cardDescriptionText.text = "处置员失联";
            yield return new WaitForSecondsRealtime(0.5f);
            SceneManager.LoadScene("FailScene");
            yield break;
        }

        // 打赢了：先把战绩记上，结局屏/奖励屏都从这里取数
        int beforeGold = gm.currentGold;
        gm.NoteBattleWon(gm.currentStageIndex);

        // Preserve the pending shipment across the reward checkpoint.
        MarketSystem.OnBattleWon(gm.currentEnemySpecies,sim.RecoveryGrade);

        if (cardDescriptionText != null) cardDescriptionText.text = "清场完成";

        // 战后整备：两职业一样，长夜回复已损生命的 10%，旧路线 30%。
        // 以前这条只挂在清道夫身上，整局模拟跑出来 37% / 6% —— 差的不是战斗里的手法，
        // 是"能不能回血"这件事本身（单场台子每场都满血起手，所以看不见）。
        int missingHp = sim.PlayerMaxHp - sim.PlayerHp;
        gm.currentPlayerHp = missingHp > 0
            ? Mathf.Min(sim.PlayerMaxHp, sim.PlayerHp + Mathf.RoundToInt(missingHp * (LongShift.Active ? .10f : .3f)))
            : sim.PlayerHp;

        int stage = gm.currentStageIndex;
        if (gm.stageCleared != null)
        {
            if (stage - 1 >= 0 && stage - 1 < gm.stageCleared.Length) gm.stageCleared[stage - 1] = true;
            if (stage < gm.stageCleared.Length) gm.stageCleared[stage] = true;
        }
        // 结算单：没花掉的灵能换成补给点。它把"留着灵能保命"从浪费变成收益。
        if (gm.HasRelic(RelicLibrary.Invoice) && sim.Energy > 0)
        {
            int bonus = sim.Energy * RelicLibrary.InvoiceGoldPerEnergy;
            gm.currentGold += bonus;
            if (cardDescriptionText != null) cardDescriptionText.text = "结算单 +" + bonus + " 补给点";
        }


        gm.SaveStageData();

        // 什么时候算"打通"：优先看地图的首领层（地图 7 层 → 第 7 场就是首领），
        // 地图配置拿不到时退回 totalStageCount。
        bool lastStage = stage >= gm.totalStageCount;
        if (MapManager.Instance != null && MapManager.Instance.mapConfig != null)
        {
            lastStage = stage - 1 >= MapManager.Instance.mapConfig.bossLayerIndex;
        }

        if (lastStage)
        {
            // 工程里没有独立的结局场景，结局屏与失败屏共用 FailScene，
            // 由 ResultScreen 读 gm.runWon 决定显示"通关"还是"败退"。
            gm.runWon = true;
            SceneManager.LoadScene("FailScene");
        }
        else
        {
            gm.currentGold += LongShift.Gate(stage)?45:gm.currentEnemyLevel==2?RewardController.EliteGold:Random.Range(15, 31);
            bool offer=stage==1 || gm.currentEnemyLevel>=2 || Random.value<.20f;
            if(offer && !RelicDraft.Available(gm))
            {
                if(gm.currentEnemyLevel==2 && !LongShift.Gate(stage))gm.currentGold+=RewardController.ExtraGold;
                offer=false;
            }
            RewardController.NoteVictory(gm.currentGold-beforeGold,gm.currentPlayerHp-sim.PlayerHp,null,sim,offer);
            SaveSystem.Save();
            SceneManager.LoadScene("RewardScene");
        }
    }

    // ---------------- 教学关 ----------------
    private void SkipTraining()
    {
        if (!Tutorial.Active || finished || PauseMenu.IsOpen || sim == null || sim.IsOver) return;
        var gm = GameManager.Instance;
        if (gm == null) return;
        finished = true;
        Tutorial.Skip();
        gm.currentPlayerHp = gm.playerMaxHp;
        // No victory, reward, stats, or trading tick. MapScene owns the first save.
        SceneManager.LoadScene("MapScene");
    }


    /// <summary>教学关那行说明。步骤在 Tutorial.Step 里，文字集中写在这里，改文案只改这一处。</summary>
    private static string TutorialGuide()
    {
        if (Tutorial.Step == Tutorial.StepWatchFirst)
            return "1 / 6　看红格，撞击将在这里命中。";
        if (Tutorial.Step == Tutorial.StepGuardGood)
            return "2 / 6　点「格挡」，让盾覆盖红格。";
        if (Tutorial.Step == Tutorial.StepWatchBlocked)
            return "3 / 6　格挡 12，撞击 8。你没掉血。";
        if (Tutorial.Step == Tutorial.StepStagger)
            return "4 / 6　下一格命中。现在点「卸力」。";
        if (Tutorial.Step == Tutorial.StepWatchInterrupted)
            return "5 / 6　撕咬命中时打断。霸体无法卸力。";
        return "6 / 6　空格停表。没格挡牌时，按 G 或点左侧「应急防御」。";
    }

    /// <summary>教学关的步骤推进：每到"玩家该看的东西已经发生"的时刻就停表 / 换一步。</summary>
    private float practiceReadTime = 3f;
    private bool practiceResult;
    private void StepTutorial()
    {
        if (Tutorial.Step == Tutorial.StepAttack && !practiceResult && sim.Tick >= 17)
        {
            practiceResult = true;
            string result = sim.StatDamageBlocked > 8 || sim.StatInterrupts > 1 ?
                "接住了！" : "这次没挡住也没关系。";
            SetGuide(result + "  用普攻收尾。");
        }
        // 第一拳在第 4 格落下（tick 4 结算完）：立刻停表，让玩家看清"掉血了"，再教怎么挡下一拳。
        if (Tutorial.Step == Tutorial.StepWatchFirst && sim.Tick >= 4)
        {
            Tutorial.Step = Tutorial.StepGuardGood;
            SetGuide(TutorialGuide());
        }
        // 第二拳在第 6 格被格挡挡下；等这一眼看完，在命中前一格停表，进卸力课。
        else if (Tutorial.Step == Tutorial.StepWatchBlocked && sim.Tick >= 10)
        {
            Tutorial.Step = Tutorial.StepStagger;
            SetGuide(TutorialGuide());
        }
        // 卸力在第 11 格把「撕咬」整招取消：等玩家看清结果，tick 12 放开反击。
        else if (Tutorial.Step == Tutorial.StepWatchInterrupted && sim.Tick >= 12)
        {
            Tutorial.Step = Tutorial.StepAttack;
            SetGuide(TutorialGuide());
        }
    }

    /// <summary>改手牌上方那行说明（平时它显示"打出 X / 无法出牌 · …"）。</summary>
    private void SetGuide(string text)
    {
        if (Tutorial.Active)
        {
            // 教学提示只写在屏幕上方的提示条里。手牌上方那行 12px 小字原来也写同一句，
            // 试玩反馈是"跟屏幕上方一模一样，没必要" —— 直接把重复的那行清空。
            if (view != null) view.SetTutorialGuide(text);
            if (cardDescriptionText != null) cardDescriptionText.text = string.Empty;
            return;
        }

        if (cardDescriptionText == null) return;
        cardDescriptionText.text = text;
        cardDescriptionText.color = new Color(0.72f, 0.96f, 0.90f, 1f);
    }
}

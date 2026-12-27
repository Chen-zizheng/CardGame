using CardCombat;
using static SalvageLayout;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 一局"打完了"之后的那一屏。
//
// 之前的问题：胜利分支走到 `stage >= totalStageCount` 就直接回主菜单，
// 而工程里根本没有 EndingScene.scene（只有一段引用它的死代码 EndingController），
// 所以这游戏没有结局，打完三场被弹回菜单 = 玩家觉得"没做完"。
//
// 现在结局屏和失败屏共用同一个场景（FailScene），内容按 GameManager.runWon 分支。
// 有意不为它新建 .scene：这份工程里的 guid 是加密 base64，手工给新场景编 guid 风险太大。
// 想拆成两个场景时，只要把 SceneName 的判断改成场景名即可。
public static class ResultScreen
{
    private const string ResultScene = "FailScene";

    private static readonly Color Ink = new Color(0.953f, 0.937f, 0.902f, 1f);
    private static readonly Color Dim = new Color(0.64f, 0.72f, 0.72f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply(SceneManager.GetActiveScene().name);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply(scene.name);
    }

    public static void Apply(string sceneName)
    {
        if (sceneName != ResultScene && sceneName != "EndingScene") return;

        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null) return;
        if (canvas.transform.Find("ResultRoot") != null) return;

        Build(canvas.transform);
    }

    private static void Build(Transform canvas)
    {
        GameManager gm = GameManager.Instance;
        bool won = gm != null && gm.runWon;

        // 老场景里那几行固定文字和按钮全部关掉，只留背景层
        for (int i = canvas.childCount - 1; i >= 0; i--)
        {
            Transform child = canvas.GetChild(i);
            string n = child.name;
            if (n == "SceneBackdrop" || n == "FutaBackdrop") continue;
            child.gameObject.SetActive(false);
        }

        GameObject root = new GameObject("ResultRoot", typeof(RectTransform));
        root.transform.SetParent(canvas, false);
        RectTransform rrt = root.GetComponent<RectTransform>();
        rrt.anchorMin = Vector2.zero;
        rrt.anchorMax = Vector2.one;
        rrt.pivot = new Vector2(0.5f, 0.5f);
        rrt.offsetMin = Vector2.zero;
        rrt.offsetMax = Vector2.zero;

        CanvasGroup group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        if(won && LivingLayer.Enabled) CurtainCall(canvas,group,gm.water.outcome,gm.totalStageCount);
        else group.DOFade(1f, 0.45f).SetUpdate(true);

        // 交班记录贴在右侧，给天台和传真机留出画面。
        rrt.anchorMin = rrt.anchorMax = new Vector2(.5f,.5f);
        rrt.sizeDelta = new Vector2(874,782);
        rrt.anchoredPosition = new Vector2(407,0);
        Image scrim = UiSkin.CreatePanel(root.transform, "Scrim", new Color(0.035f, 0.032f, 0.05f, 0.62f));
        UiSkin.Frame(scrim, new Color(.018f,.062f,.074f,.94f),new Color(.65f,.81f,.75f,.5f),2,18);
        scrim.raycastTarget = true;

        int total = gm != null ? Mathf.Max(1, gm.totalStageCount) : 10;
        int depth = gm != null ? Mathf.Clamp(gm.runMaxStage, 1, total) : 1;
        int wins = gm != null ? Mathf.Max(0, gm.runWins) : 0;
        int deck = gm != null && gm.playerDeck != null ? gm.playerDeck.Count : 0;
        int gold = gm != null ? gm.currentGold : 0;
        int seconds = gm != null ? gm.RunElapsedSeconds() : 0;

        UiSkin.CreateText(root.transform, "Kicker", won ? (gm.water.outcome==2?"交 班 记 录    /    档 案 室":"交 班 记 录    /    天 台") : "失 联 报 告    /    处 置 科",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 286f), new Vector2(900f, 28f),
            15f, new Color(Dim.r, Dim.g, Dim.b, 0.70f)).characterSpacing = 12f;

        TextMeshProUGUI title = UiSkin.CreateText(root.transform, "Title", won ? Spillway.Titles[gm.water.outcome] : "已被同化",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 208f), new Vector2(1000f, 120f),
            66f, won ? new Color32(255,215,155,255) : new Color32(255,163,146,255));
        title.characterSpacing = 22f;

        UiSkin.CreateText(root.transform, "Subtitle",
            won ? gm.water.Epilogue : ("第 " + depth + " 层失联。次日，处置科收到你签的请假条。"),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 121f), new Vector2(1000f, 34f),
            21f, new Color(Dim.r, Dim.g, Dim.b, 0.92f));

        GameObject rule = new GameObject("Rule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(root.transform, false);
        UiSkin.SetRect(rule, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 84f), new Vector2(120f, 2f));
        Image ruleImg = rule.GetComponent<Image>();
        ruleImg.color = new Color(UiSkin.Mint.r, UiSkin.Mint.g, UiSkin.Mint.b, 0.45f);
        ruleImg.raycastTarget = false;

        // 两列：左边是"走到哪、剩下什么"，右边是"这一局你干了什么"。
        // 单列五行的时候，出牌数/伤害这些最该被看见的数根本没地方放。
        int relics = gm != null && gm.relics != null ? gm.relics.Count : 0;
        int events = gm != null && gm.eventsSeen != null ? gm.eventsSeen.Count : 0;
        int played = gm != null ? gm.statCardsPlayed : 0;
        int dealt = gm != null ? gm.statDamageDealt : 0;
        int blocked = gm != null ? gm.statDamageBlocked : 0;
        int stops = gm != null ? gm.statInterrupts : 0;
        int kills = gm != null ? gm.statKills : 0;

        // 强化牌张数：牌组里能看，结算时也该有个交代 —— 篝火选几次强化是这一局最重的几个决定之一。
        int upgraded = 0;
        if (gm != null && gm.playerDeck != null)
        {
            foreach (CardData c in gm.playerDeck)
                if (c != null && CardLibrary.IsUpgraded(c.id)) upgraded++;
        }

        float y = 60f;
        AddRow(root.transform, "深度", depth + " / " + total, -187f, y);
        AddRow(root.transform, "清场", wins + " 次", 187f, y); y -= 46f;
        AddRow(root.transform, "牌组", deck + " 张" + (upgraded > 0 ? " · 强化 " + upgraded : ""), -187f, y);
        AddRow(root.transform, "击杀", kills + " 只", 187f, y); y -= 46f;
        AddRow(root.transform, "用时", FormatTime(seconds), -187f, y);
        AddRow(root.transform, "出牌", played + " 张", 187f, y); y -= 46f;
        AddRow(root.transform, "补给点数", gold.ToString(), -187f, y);
        AddRow(root.transform, "造成伤害", dealt.ToString(), 187f, y); y -= 46f;
        AddRow(root.transform, "挡下伤害", blocked.ToString(), -187f, y);
        AddRow(root.transform, "卸力", stops + " 次", 187f, y);

        UiSkin.CreateText(root.transform, "Loadout",
            "遗物 " + relics + " 件 · 事件 " + events + " 个",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -176f), new Vector2(1000f, 26f),
            19f, new Color(Dim.r, Dim.g, Dim.b, 0.80f));

        if(won)
            UiSkin.CreateText(root.transform,"WaterEnding",gm.water.Record(),Vector2.one*.5f,Vector2.one*.5f,
                new Vector2(0,-336),new Vector2(796,44),23,UiSkin.Mint);
        if(won && !string.IsNullOrEmpty(MarketSystem.Postscript))
            UiSkin.CreateText(root.transform,"ClinicOutcome",MarketSystem.Postscript,Vector2.one*.5f,Vector2.one*.5f,
                new Vector2(0,-206),new Vector2(793,33),19,new Color32(255,208,139,255));
        if (!won && IncidentLog.Available)
        {
            Button review=UiSkin.CreateButton(root.transform,"OpenReview","失联复盘   /   重试最后几格",
                Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,-338),new Vector2(664,56),22);
            UiSkin.StyleButton(review,22,new Color(.07f,.16f,.18f),UiSkin.Mint,UiSkin.Mint);
            review.onClick.AddListener(()=>IncidentPanel.Open(canvas));
        }
        if (!string.IsNullOrEmpty(ObservationBook.Latest))
            UiSkin.CreateText(root.transform,"FileStamp",ObservationBook.Latest,Vector2.one*.5f,Vector2.one*.5f,
                new Vector2(0,340),new Vector2(746,31),18,UiSkin.Mint);
        if (won)
        {
            Button menu = UiSkin.CreateButton(root.transform, "MenuButton", "回主菜单",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -262f), new Vector2(320f, 68f), 24f);
            StylePrimary(menu);
            menu.onClick.AddListener(LoadMainMenu);
        }
        else
        {
            Button retry = UiSkin.CreateButton(root.transform, "RetryButton", "重新派遣",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-172f, -262f), new Vector2(320f, 68f), 24f);
            StylePrimary(retry);
            retry.onClick.AddListener(RetryStage);

            Button menu = UiSkin.CreateButton(root.transform, "MenuButton", "回主菜单",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(172f, -262f), new Vector2(320f, 68f), 24f);
            menu.onClick.AddListener(LoadMainMenu);
        }
    }

    /// <summary>一行"标签 值"，cx 是这一列的中缝（左列 -330 / 右列 +330）。</summary>
    private static void CurtainCall(Transform canvas,CanvasGroup report,int route,int floor)
    {
        report.interactable=report.blocksRaycasts=false;
        var veil=UiSkin.CreatePanel(canvas,"LastLift",Color.clear);
        veil.raycastTarget=true;
        var sky=UiSkin.CreatePanel(veil.transform,"Beyond",Color.white);
        sky.sprite=UiSkin.LoadSprite(route==2?"Art/shift_records":"Art/shift_dawn");
        sky.gameObject.AddComponent<FullBleedImage>();
        if(route!=2)ShiftRain.Attach(sky.rectTransform,route==1?230:105);
        var stage=Surface(veil.transform,"Lift");
        var shade=Plate(stage,"Dusk",0,0,5000,3000,new Color(.012f,.04f,.05f,.58f));
        var doors=Box(stage,"Doors",0,0,1920,1080);
        var steel=new Color32(11,31,37,255);
        var brass=new Color32(192,147,84,255);
        var seq=DOTween.Sequence().SetUpdate(true).SetLink(veil.gameObject);
        for(int side=-1;side<=1;side+=2)
        {
            var door=Plate(doors,"Gate",side*1300,0,2600,3200,steel);
            for(int j=0;j<6;j++)
                Plate(door.transform,"Rib",side*(-1290+j*15),0,j==1?5:1,2600,j%2==0?brass:new Color32(49,82,86,255));
            for(int j=0;j<5;j++){
                var slat=Plate(door.transform,"Slot",side*(-805),-96+j*48,330,12,new Color32(4,17,20,255));
                UiSkin.Frame(slat,steel,new Color32(51,79,80,255),1,4);
            }
            seq.Insert(8.5f,door.rectTransform.DOAnchorPosX(side*3400,3.8f).SetEase(Ease.InOutCubic));
        }
        var meter=Plate(doors,"Meter",0,81,470,515,new Color32(7,22,26,255));
        UiSkin.Frame(meter,new Color32(7,22,26,255),brass,3,18);
        var clock=Box(meter.transform,"Dial",0,23,350,350);
        for(int j=0;j<60;j++){
            float a=j*Mathf.PI/30;
            var tick=Plate(clock,"Tick",Mathf.Sin(a)*156,Mathf.Cos(a)*156,j%5==0?4:2,j%5==0?21:8,j%5==0?Gold:brass);
            tick.rectTransform.localRotation=Quaternion.Euler(0,0,-6*j);
        }
        var hand=Box(clock,"Spindle",0,0,1,1);
        Plate(hand,"Needle",0,66,4,139,Green);
        UiSkin.Circle(Plate(hand,"Pin",0,0,18,18,Gold),Gold);
        Label(meter.transform,"Caption","夜  班    /    2 1 1 4   天",0,212,420,48,20,Gold);
        var number=Label(meter.transform,"Floor","第 "+floor+" 层",0,-190,370,75,47,Green);
        seq.Insert(0,hand.DOLocalRotate(new Vector3(0,0,-360),7.8f,RotateMode.FastBeyond360).SetEase(Ease.InOutSine));
        int last=floor;
        seq.Insert(2,DOVirtual.Float(floor,0,5.75f,v=>{
            int f=Mathf.CeilToInt(v);
            if(last==f)return;
            last=f;number.text=f==0?"天  台":"第 "+f+" 层";
            if(f%4==0)BattleAudio.Ensure().Play("dial_Tick",.44f);
        }).SetEase(Ease.InOutSine));
        seq.Insert(7.85f,meter.DOFade(0,.5f));
        seq.Insert(7.7f,meter.gameObject.AddComponent<CanvasGroup>().DOFade(0,.7f));
        seq.InsertCallback(8.65f,()=>BattleAudio.Ensure().Play("door",.6f));
        seq.Insert(9.4f,shade.DOFade(0,4.2f));
        if(route==2){
            for(int j=0;j<33;j++){
                var wave=Plate(stage,"Voice",(j-16)*13,-197,5,6,Green);
                seq.Insert(12+j*.026f,wave.rectTransform.DOSizeDelta(new Vector2(5,20+(j*47%96)),.3f).SetLoops(12,LoopType.Yoyo));
                seq.Insert(16.6f,wave.DOFade(0,.7f));
            }
        }else if(route==1){
            for(int j=0;j<22;j++){
                var lamp=Plate(stage,"Drift",-560+(j*73)%990,-730,6+j%7,6+j%7,Gold);
                UiSkin.Circle(lamp,Gold);
                seq.Insert(10+j*.22f,lamp.rectTransform.DOAnchorPos(new Vector2(-820+(j*83)%1230,860),6.5f).SetEase(Ease.InSine));
            }
        }
        void Say(float at,string line,float length){
            var band=Plate(stage,"Intertitle",0,-333,1020,102,new Color32(3,17,20,208));
            var cg=band.gameObject.AddComponent<CanvasGroup>();cg.alpha=0;
            Rail(band.transform,0,49,864,brass);
            Label(band.transform,"Line",line,0,-1,970,80,31,Ink);
            seq.Insert(at,cg.DOFade(1,.6f));
            seq.Insert(at+length,cg.DOFade(0,.68f));
        }
        Say(.3f,"「替我看十分钟就好。」",3f);
        Say(4.4f,"电梯一直向上。最后一次报层，没人说话。",3f);
        Say(11.5f,route==2?"广播接通了。远处传来第一个名字。":route==1?"雨水灌进管道，第一群幼体游出了井口。":"「原来你说的雨，就是这个声音。」",4.4f);
        Say(17.2f,Spillway.Run.Epilogue,4.6f);
        var skip=Key(stage,"SkipLift","跳过演出",693,417,185,54,21);
        void Finish(){
            if(!veil)return;
            veil.gameObject.SetActive(false);
            Object.Destroy(veil.gameObject);
            report.interactable=report.blocksRaycasts=true;
            report.DOFade(1,.65f).SetUpdate(true).SetLink(report.gameObject);
        }
        skip.onClick.AddListener(()=>{seq.Kill();Finish();});
        seq.OnComplete(Finish);
    }

    private static void AddRow(Transform parent, string label, string value, float cx, float y)
    {
        UiSkin.CreateText(parent, "Row_" + label, label,
            new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(cx - 14f, y), new Vector2(185f, 32f),
            19f, new Color(Dim.r, Dim.g, Dim.b, 0.85f), TextAlignmentOptions.Right);

        UiSkin.CreateText(parent, "RowVal_" + label, value,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cx + 14f, y), new Vector2(185f, 32f),
            21f, Ink, TextAlignmentOptions.Left);
    }

    private static void StylePrimary(Button btn)
    {
        if (btn == null) return;
        Color paper = new Color(0.93f, 0.92f, 0.88f, 0.95f);
        UiSkin.StyleButton(btn, 24f, paper, paper, UiSkin.Dark);
        TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.characterSpacing = 6f;
    }

    private static string FormatTime(int seconds)
    {
        if (seconds < 0) seconds = 0;
        return (seconds / 60) + ":" + (seconds % 60).ToString("00");
    }

    private static void LoadMainMenu()
    {
        SceneManager.LoadScene("MainMenu");
    }

    private static void RetryStage()
    {
        if (GameManager.Instance != null)
        {
            SceneManager.LoadScene("BattleScene");
            return;
        }
        SceneManager.LoadScene("MainMenu");
    }
}

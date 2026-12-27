using UnityEngine;
using DG.Tweening;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using CardCombat;

public class MapView : MonoBehaviour
{
    [Header("UI 引用")]
    [Tooltip("拖入 Scroll View 里面的 Content 物体")]
    public RectTransform contentParent;
    public GameObject mapNodePrefab;
    public GameObject mapLinePrefab;

    [Header("节点类型颜色")]
    public Color normalColor = Color.white;
    public Color eliteColor = new Color(1f, 0.4f, 0.4f); // 偏红
    public Color campfireColor = new Color(1f, 0.6f, 0.2f); // 橘色
    public Color shopColor = Color.yellow;
    public Color bossColor = Color.magenta;

    [Header("节点状态颜色（透明度）")]
    public float lockedAlpha = 0.4f;     // 没解锁的灰暗
    public float accessibleAlpha = 1.0f; // 可以点击的高亮
    public float visitedAlpha = 0.2f;    // 走过的变半透明

    private const float NodeSize = 84f;
    private const float ContentWidth = 1240f;
    private const float EdgePadding = 118f;

    // 地图节点在 Content 里的坐标原点（生成时整叠居中用）
    private Vector2 layoutOrigin;

    private const float Pitch = 1.23f;
    private bool slideToFloor;
    private MapDrag drag;
    private RectTransform viewport;
    private Canvas canvas;

    // 拆掉 ScrollRect / Mask：Content 直接铺在 Canvas 中央，节点不再被视口裁掉
    private void PrepareFlatCanvas()
    {
        if (contentParent == null) return;

        viewport = contentParent.parent as RectTransform;
        canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = Object.FindObjectOfType<Canvas>();

        if (viewport != null)
        {
            Mask mask = viewport.GetComponent<Mask>();
            if (mask != null) Destroy(mask);

            RectMask2D rectMask = viewport.GetComponent<RectMask2D>();
            if (rectMask != null) Destroy(rectMask);

            Image vpImage = viewport.GetComponent<Image>();
            if (vpImage != null)
            {
                vpImage.color = new Color(1f, 1f, 1f, 0f);
                vpImage.raycastTarget = false;
            }

            ScrollRect scroll = viewport.GetComponentInParent<ScrollRect>();
            if (scroll != null)
            {
                scroll.enabled = false;
                Image bg = scroll.GetComponent<Image>();
                if (bg != null)
                {
                    bg.color = new Color(1f, 1f, 1f, 0f);
                    bg.raycastTarget = false;
                }
            }

            EnsureDragSurface();
        }

        contentParent.anchorMin = new Vector2(0.5f, 0.5f);
        contentParent.anchorMax = new Vector2(0.5f, 0.5f);
        contentParent.pivot = new Vector2(0.5f, 0.5f);
        contentParent.anchoredPosition = Vector2.zero;
        contentParent.localScale = Vector3.one;
    }

    // 拖动用的透明板：排在 Content 前面，所以不会挡住节点的点击
    private void EnsureDragSurface()
    {
        drag = viewport.GetComponent<MapDrag>() ?? viewport.gameObject.AddComponent<MapDrag>();
        Transform existing = viewport.Find("MapDragSurface");
        if (existing != null)
        {

            return;
        }

        GameObject go = new GameObject("MapDragSurface", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(viewport, false);
        go.transform.SetAsFirstSibling();

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;


    }

    internal static bool ArrivingFromReward,GuardUpgrade;
    System.Collections.IEnumerator ShowGuardUpgrade(int floor)
    {
        yield return null;
        while(canvas && (canvas.transform.Find("Crossing") || canvas.transform.Find("RelicChoice")))yield return null;
        if(!canvas || Spillway.Floor!=floor)yield break;
        var pane=SalvageLayout.Plate(canvas.transform,"GuardUpgrade",0,0,400,153,new Color32(6,23,29,253));
        UiSkin.Frame(pane,new Color32(6,23,29,253),SalvageLayout.Gold,2,18);
        var group=pane.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts=false;
        var rect=pane.rectTransform;
        rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one;
        rect.anchoredPosition=new Vector2(-46,-200);
        rect.localScale=Vector3.one*Mathf.Min(1,((RectTransform)canvas.transform).rect.width/1650);
        SalvageLayout.Label(pane.transform,"Skill","应急防御升级",0,32,368,51,35,SalvageLayout.Gold);
        SalvageLayout.Label(pane.transform,"Gain","G    格挡  "+CombatSim.GuardAt(floor-1)+"  →  "+CombatSim.GuardAt(floor),0,-30,366,56,35,UiSkin.Ink);
        BattleAudio.Ensure().Play("ui_confirm",.48f);
        yield return new WaitForSecondsRealtime(3.2f);
        if(group)group.DOFade(0,.35f).SetUpdate(true).SetLink(pane.gameObject).OnComplete(()=>Destroy(pane.gameObject));
    }
    private Image arrival;

    private void Start()
    {
        if (ArrivingFromReward)
        {
            ArrivingFromReward=false;
            var target=GetComponentInParent<Canvas>() ?? Object.FindObjectOfType<Canvas>();
            if(target && MapManager.Instance!=null && mapNodePrefab && mapLinePrefab)
                arrival=UiSkin.CreatePanel(target.transform,"MapFade",new Color32(4,17,21,255));
        }
        // 进地图就把"这一局要打几层"对齐到地图的实际层数。
        // 选人时 MapManager 可能还不存在，那时候拿到的是场景里的旧值（3）。
        if (GameManager.Instance != null) GameManager.Instance.SyncStageCountFromMap();

        // 延迟0.1秒执行，确保 MapManager 先把地图数据生成完毕
        Invoke("GenerateUI", 0.1f);
    }

    private void GenerateUI()
    {
        if (MapManager.Instance == null || mapNodePrefab == null || mapLinePrefab == null) return;

        if(GameManager.Instance?.ticket?.active==true)
        {
            SceneManager.LoadScene("RewardScene");
            return;
        }
        // 先开市再存盘：价格（订单、到货和回收）都结算完之后，
        // 玩家才是在"知道这一层价钱"的情况下决定打哪一格，存档也才是自洽的。
        OpenMarket();
        SaveSystem.Save();

        BuildMapVisuals(false);
        ShowMarketPanel();
        int floor=Spillway.Floor;
        if(LongShift.Active && ((GuardUpgrade && floor==4) || (arrival && floor==18)))
            StartCoroutine(ShowGuardUpgrade(floor));
        GuardUpgrade=false;
        if (arrival)
        {
            arrival.transform.SetAsLastSibling();
            arrival.DOFade(0,.22f).SetLink(arrival.gameObject).OnComplete(()=>Destroy(arrival.gameObject));
        }
    }

    /// <summary>
    /// 事件结算完之后原地重画（节点状态变了：走过的、能走的都换了）。
    ///
    /// 不重载场景：MapManager 是 DontDestroyOnLoad，重载只会把同一张图再摆一遍，
    /// 而玩家应该还站在刚才那个位置。所以这里清掉 contentParent 的子物体再画一次，
    /// 用 preserveView 把缩放和纵向位置接回去。
    /// </summary>
    public void RebuildMap()
    {
        if (MapManager.Instance == null || mapNodePrefab == null || mapLinePrefab == null) return;
        OpenMarket();
        SaveSystem.Save();
        BuildMapVisuals(true);
        ShowMarketPanel();
    }

    /// <summary>每层开市：先把这一层的价格结算完（幂等，同一层反复调只算一次）。</summary>
    private void OpenMarket()
    {
        int seed = MapManager.Instance != null ? MapManager.Instance.mapSeed : 0;
        if (!MarketSystem.Ready || MarketSystem.Layer == 0) MarketSystem.ResetForNewRun(seed);

        // 选路时就进入待选层，不能在点击节点时把刚下的空单提前结掉。
        var map=MapManager.Instance;
        MarketSystem.EnterLayer(Mathf.Min(map.VisitedDepth+1,map.mapConfig.totalLayers));
    }

    private void ShowMarketPanel()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null || contentParent == null) return;
        MarketPanel.Create(canvas.transform);
        NightCounter.Mount(canvas.transform);
        canvas.transform.Find("Crossing")?.SetAsLastSibling();
        Transform modal = canvas.transform.Find("RelicChoice");
        if (modal != null) modal.SetAsLastSibling();
        Vector2 p = contentParent.anchoredPosition;
        p.x = 0f;
        contentParent.anchoredPosition = p;
    }

    private int firstLayer;
    private int endLayer;

    private void BuildMapVisuals(bool preserveView)
    {
        int region = Regions.Current;
        firstLayer = LongShift.Active ? Regions.Start(region) : 0;
        endLayer = LongShift.Active ? Regions.End(region) : MapManager.Instance.mapConfig.totalLayers;
        int totalLayers = endLayer - firstLayer;
        float layerSpacing = MapManager.Instance.mapConfig.layerVerticalSpacing * Pitch;

        PrepareFlatCanvas();
        // sceneLoaded 早于 MapManager.Start，首局和读档都要等节点就绪再挂地图背景。
        if (!preserveView && canvas != null && canvas.transform.Find("SceneBackdrop") is Transform backdrop)
        {
            var photo = backdrop.GetComponent<Image>();
            if (LongShift.Active)
            {
                photo.sprite = Regions.Hall(region);
                photo.color = new Color(.76f,.79f,.84f);
                backdrop.gameObject.AddComponent<FullBleedImage>();
                LivingLayer.Add(backdrop,Regions.Path(firstLayer+1));
            }
            else LayeredScenery.Attach(photo,false);
        }

        float contentHeight = (totalLayers - 1) * layerSpacing + NodeSize + EdgePadding * 2f;
        contentParent.sizeDelta = new Vector2(ContentWidth, contentHeight);
        contentParent.localScale = Vector3.one;

        // 重画之前先把上一轮的节点和线收掉。直接 Destroy 的话它们会活到帧末，
        // 新节点压上旧节点，一帧里会出现两层圆盘；所以先脱父再销毁。

        for (int i = contentParent.childCount - 1; i >= 0; i--)
        {
            Transform child = contentParent.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        // 整叠节点在竖直方向居中：入口在上，向下直抵值守室
        layoutOrigin = new Vector2(0f, (totalLayers - 1 + 2 * firstLayer) * layerSpacing * 0.5f);

        CreateScrim();
        DrawAllLines(endLayer);
        DrawAllNodes(endLayer);
        if(firstLayer == 0) PumpRoom.Starter(canvas.transform,RebuildMap);
        if(Spillway.FacilityMap && Spillway.Floor==8 && Spillway.Run.Door)
        {
            var row=MapManager.Instance.GetNodesByLayer(7);
            var prior=MapManager.Instance.GetNodesByLayer(6).Find(n=>n.isVisited);
            var spot=new Vector2(411,Point(row[0]).y);
            if(prior!=null)
            {
                var start=Point(prior);
                var elbow=start+new Vector2(64,54);
                var joint=new Vector2(spot.x,elbow.y);
                CreateLineBetween(start+new Vector2(33,28),elbow,.88f,3);
                CreateLineBetween(elbow,joint,.88f,3);
                CreateLineBetween(joint,spot+Vector2.up*31,.88f,3);
            }
            var key=UiSkin.CreateButton(contentParent,"PumpDoor","零号泵房",Vector2.one*.5f,Vector2.one*.5f,spot,new Vector2(173,62),23);
            BrassPlate.Fit(key,new Color32(11,70,69,255),UiSkin.Mint);
            key.onClick.AddListener(()=>PumpRoom.Enter(canvas.transform,RebuildMap));
        }

        if (drag != null && viewport != null)
        {
            drag.Configure(contentParent,viewport,canvas,layerSpacing);
            FocusOnCurrentProgress();
        }
        BuildNavigation();
        if (LongShift.Active && !preserveView)
        {
            Regions.Mark(canvas.transform, region);
            if (MapManager.Instance.VisitedDepth == firstLayer && firstLayer > 0 &&
                (arrival || GameManager.Instance.relicOffers.Count > 0))
                StartCoroutine(Regions.Arrive(canvas.transform, region));
        }
        RelicDraft.Mount(canvas.transform);
    }

    /// <summary>
    /// 回到地图时，把镜头对到"当前该做决定的那一层"：找最上面一层还有可走节点的地方，
    /// 取这一层的平均高度，放在视口偏上 62% 的位置（下面留出接下来的路）。
    /// 只设一次初始位置，玩家之后照样能拖能缩 —— 不是锁镜头。
    /// </summary>
    private void FocusOnCurrentProgress()
    {
        if (drag == null || MapManager.Instance == null) return;

        int totalLayers = endLayer;
        int focusLayer = -1;
        float focusY = 0f;

        // 优先看"可走的节点"——打完一场回来，玩家要选的就是下一层
        for (int layer = firstLayer; layer < totalLayers; layer++)
        {
            List<MapNode> nodes = MapManager.Instance.GetNodesByLayer(layer);
            float sum = 0f;
            int count = 0;
            foreach (MapNode node in nodes)
            {
                if (!node.isAccessible) continue;
                sum += node.position.y;
                count++;
            }
            if (count > 0)
            {
                focusLayer = layer;
                focusY = sum / count;
            }
        }

        // 没有可走节点（理论上只在极端老档）就退到"走过的最高一层"
        if (focusLayer < 0)
        {
            for (int layer = firstLayer; layer < totalLayers; layer++)
            {
                List<MapNode> nodes = MapManager.Instance.GetNodesByLayer(layer);
                foreach (MapNode node in nodes)
                {
                    if (!node.isVisited) continue;
                    focusLayer = layer;
                    focusY = node.position.y;
                }
            }
        }

        if (focusLayer < 0) focusY = 0f;

        drag.FocusContentY(layoutOrigin.y - focusY * Pitch, .63f, !slideToFloor);
    }

    private void CreateScrim()
    {
        if(canvas==null||canvas.transform.Find("Shade"))return;
        ShaftShade.Add(canvas.transform,true);
        canvas.transform.Find("Shade").SetSiblingIndex(1);
    }

    Pocket resources;
    void LateUpdate()=>resources?.Sync(GameManager.Instance);

    private void BuildNavigation()
    {
        if(!canvas)return;
        resources=Facility.Brief(canvas.transform);
        resources.Sync(GameManager.Instance);
        if(canvas.transform.Find("LocateFloor"))return;
        Vector2 a=new Vector2(1,0);
        var go=UiSkin.CreateButton(canvas.transform,"LocateFloor","回到当前层",a,a,new Vector2(-56,60),new Vector2(200,58),23);
        go.onClick.AddListener(()=>{slideToFloor=true;FocusOnCurrentProgress();slideToFloor=false;});
        var guide = UiSkin.CreatePanel(canvas.transform,"MapGuide",Color.white);
        UiSkin.SetRect(guide.gameObject,a,a,new Vector2(-56,127),new Vector2(200,40));
        UiSkin.Frame(guide,new Color(.024f,.052f,.05f,.88f),new Color(.72f,.55f,.29f,.62f),1,7);
        var center = Vector2.one*.5f;
        UiSkin.CreateText(guide.transform,"ScrollHint","滚轮或拖动上下浏览",center,center,Vector2.zero,new Vector2(194,36),19,UiSkin.Ink);
    }

    // 保留存档坐标，只在显示时将设施翻成向下探索。
    private Vector2 Point(MapNode node)
    {
        return layoutOrigin + new Vector2(node.position.x*.83f, -node.position.y*Pitch);
    }

    private void DrawAllLines(int totalLayers)
    {
        for (int layer = firstLayer; layer < totalLayers - 1; layer++)
        {
            var row = MapManager.Instance.GetNodesByLayer(layer);
            var next = MapManager.Instance.GetNodesByLayer(layer+1);
            // 两排之间全部相通时只画一条公共走廊；部分连通的岔路仍逐条画。
            if (row.Count > 1 && next.Count > 1 && row.TrueForAll(n =>
                next.TrueForAll(m => System.Array.IndexOf(n.connectedNodeIds, m.nodeId) >= 0)))
            {
                float y = Mathf.Lerp(Point(row[0]).y, Point(next[0]).y, .58f);
                float left = float.MaxValue, right = float.MinValue;
                bool lit = false;
                foreach (var n in row)
                {
                    Vector2 p = Point(n);
                    left = Mathf.Min(left,p.x); right = Mathf.Max(right,p.x);
                    lit |= n.isAccessible || n.isVisited;
                    CreateLineBetween(p+Vector2.down*66, new Vector2(p.x,y), n.isVisited || n.isAccessible ? .9f : .32f, 3f);
                }
                foreach (var n in next)
                {
                    Vector2 p = Point(n);
                    left = Mathf.Min(left,p.x); right = Mathf.Max(right,p.x);
                    CreateLineBetween(new Vector2(p.x,y),p+Vector2.up*40,n.isVisited || n.isAccessible ? .9f : .32f,3f);
                }
                CreateLineBetween(new Vector2(left,y),new Vector2(right,y),lit ? .72f : .32f,3f);
                continue;
            }
            foreach (MapNode node in row)
            {
                foreach (int targetId in node.connectedNodeIds)
                {
                    MapNode targetNode = MapManager.Instance.GetNodeById(targetId);
                    if (targetNode != null)
                    {
                        Vector2 a = Point(node);
                        Vector2 b = Point(targetNode);
                        bool active = node.isVisited && (targetNode.isVisited || targetNode.isAccessible);
                        Vector2 direction = (b-a).normalized;
                        CreateLineBetween(a + direction*41f, b - direction*41f, active ? .92f : node.isAccessible ? .68f : .32f, active ? 5f : 3f);
                    }
                }
            }
        }
    }

    private void CreateLineBetween(Vector2 startPos, Vector2 endPos, float alpha, float width)
    {
        GameObject lineObj = Instantiate(mapLinePrefab, contentParent);
        RectTransform lineRect = lineObj.GetComponent<RectTransform>();

        // 线的原点放在起点，锚点用 Content 的中心（和节点保持同一套坐标系）
        lineRect.anchorMin = new Vector2(0.5f, 0.5f);
        lineRect.anchorMax = new Vector2(0.5f, 0.5f);
        lineRect.pivot = new Vector2(0f, 0.5f);
        lineRect.anchoredPosition = startPos;
        lineRect.localScale = Vector3.one;

        float distance = Vector2.Distance(startPos, endPos);
        lineRect.sizeDelta = new Vector2(distance, width);

        float angle = Mathf.Atan2(endPos.y - startPos.y, endPos.x - startPos.x) * Mathf.Rad2Deg;
        lineRect.localEulerAngles = new Vector3(0, 0, angle);

        Image lineImage = lineObj.GetComponent<Image>();
        if (lineImage == null) return;
        lineImage.sprite=null;
        lineImage.raycastTarget=false;
        lineImage.color=new Color(.085f,.065f,.04f,.93f);
        lineRect.sizeDelta=new Vector2(distance,width+3);
        Color brass=alpha>=.65f?new Color32(255,209,127,255):new Color32(153,135,97,245);
        var tube=UiSkin.CreatePanel(lineRect,"Pipe",brass);
        tube.rectTransform.offsetMin=new Vector2(0,1.5f);
        tube.rectTransform.offsetMax=new Vector2(0,-1.5f);
        if(distance>74f){
            var joint=UiSkin.CreatePanel(lineRect,"Joint",brass);
            UiSkin.SetRect(joint.gameObject,Vector2.one*.5f,Vector2.one*.5f,Vector2.zero,Vector2.one*8);
            joint.transform.localRotation=Quaternion.Euler(0,0,45);
        }
    }

    private void DrawAllNodes(int totalLayers)
    {
        for (int layer = firstLayer; layer < totalLayers; layer++)
        {
            foreach (MapNode node in MapManager.Instance.GetNodesByLayer(layer))
            {
                GameObject nodeObj = Instantiate(mapNodePrefab, contentParent);
                RectTransform nodeRect = nodeObj.GetComponent<RectTransform>();

                nodeRect.anchorMin = new Vector2(0.5f, 0.5f);
                nodeRect.anchorMax = new Vector2(0.5f, 0.5f);
                nodeRect.pivot = new Vector2(0.5f, 0.5f);
                nodeRect.sizeDelta = new Vector2(NodeSize, NodeSize);
                nodeRect.anchoredPosition = Point(node);
                nodeRect.localScale = Vector3.one;

                nodeObj.name = "Route_" + node.nodeId;
                SetupNodeVisuals(nodeObj, node);

                Button btn = nodeObj.GetComponent<Button>();
                if (btn != null)
                {
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => OnNodeClicked(node));
                }
            }
        }
    }

    private void SetupNodeVisuals(GameObject nodeObj, MapNode nodeData)
    {
        Image bgImage = nodeObj.GetComponent<Image>();

        if (bgImage != null)
        {
            Color accent = nodeData.nodeType == MapNodeType.Elite ? new Color32(255,147,122,255) :
                nodeData.nodeType == MapNodeType.Event ? new Color32(147,209,255,255) :
                nodeData.nodeType == MapNodeType.ClockRoom ? new Color32(217,177,255,255) :
                nodeData.nodeType == MapNodeType.Normal || nodeData.nodeType == MapNodeType.Lab ?
                new Color32(147,237,211,255) : new Color32(250,203,133,255);
            DoorSeal.Mount(nodeObj,nodeData,accent);

            string caption = Facility.Caption(nodeData);
            if(nodeData.nodeType==MapNodeType.Event && !nodeData.isVisited && Spillway.Career(nodeData.layerIndex+1))
            {
                caption=GameManager.Instance.ClassName+" · 事件";
            }
            // ---- 战斗格上写「这一格站的是谁」----
            // 以前格子只标普通/精英/Boss，进去才知道打什么，于是"这层该打谁"没法规划，
            // 市场系统里"打什么怪压什么价"也就成了抽盲盒。这里把名字提前亮出来。
            // 名字必须和点进去打的那只完全一致 —— 两边都走 EnemyLibrary.NameOf，
            // 用的是同一份盐值（层号 + 地图种子），不是各算各的。
            if (nodeData.nodeType == MapNodeType.Normal
                || nodeData.nodeType == MapNodeType.Elite
                || nodeData.nodeType == MapNodeType.Boss)
            {
                int tier = nodeData.nodeType == MapNodeType.Boss ? 3
                         : nodeData.nodeType == MapNodeType.Elite ? 2 : 1;
                int mapSeed = MapManager.Instance != null ? MapManager.Instance.mapSeed : 0;
                // 优先用格子上记的怪种；老档没补上时退回"按层数取"，至少不会显示空
                string species = string.IsNullOrEmpty(nodeData.speciesId)
                    ? EnemyLibrary.IdForStage(nodeData.layerIndex) : nodeData.speciesId;
                string who = EnemyLibrary.NameOf(species, nodeData.layerIndex, tier, mapSeed);

                caption = LongShift.Gate(nodeData.layerIndex+1) ? LongShift.GateName(nodeData.layerIndex+1) :
                    nodeData.nodeType == MapNodeType.Boss ? (LongShift.Active ? "首领 · 终钟天使" : "末班 · 值守员") :
                    nodeData.nodeType == MapNodeType.Elite ? "精英 · " + who : who;
            }
            Facility.Tag(nodeObj.transform, nodeData, caption, accent);

            Button btn = nodeObj.GetComponent<Button>();
            if (btn != null) btn.interactable = nodeData.isAccessible && !nodeData.isVisited;

        }
    }

    private bool atDoor;

    private void OnNodeClicked(MapNode nodeData)
    {
        if (atDoor || !nodeData.isAccessible || nodeData.isVisited) return;
        if ((nodeData.nodeType == MapNodeType.Elite || LongShift.Gate(nodeData.layerIndex+1)) && canvas != null)
        {
            atDoor = true;
            Facility.Warn(canvas.transform, nodeData, () => atDoor = false, () => EnterNode(nodeData));
            return;
        }
        if (nodeData.nodeType == MapNodeType.Boss && canvas != null)
        {
            atDoor = true;
            StartCoroutine(KnockTwice(nodeData));
            return;
        }
        EnterNode(nodeData);
    }

    private System.Collections.IEnumerator KnockTwice(MapNode node)
    {
        var shade = UiSkin.CreatePanel(canvas.transform, "NightDoor", new Color(.004f,.035f,.04f,.95f));
        shade.raycastTarget = true;
        shade.sprite = LongShift.Active ? Regions.Hall(2) : UiSkin.LoadSprite("Art/map_bg");
        shade.color = new Color(.41f, .52f, .54f, 1f);
        var root = shade.transform;
        Vector2 c = new Vector2(.5f,.5f);
        var amber = new Color32(255,209,144,255);
        UiSkin.CreateText(root,"Floor","末站    /    夜班交接",c,c,new Vector2(0,164),new Vector2(900,45),23,amber);
        var text = UiSkin.CreateText(root,"Voice",Spillway.Run.outcome==1?"雨水管里，传来一阵划水声。":Spillway.Run.outcome==2?"门后的广播正在试音。":"门后，有人把收音机拧小了。",c,c,new Vector2(0,60),new Vector2(1060,82),40,UiSkin.Ink);
        var button = UiSkin.CreateButton(root,"Knock","敲门    0 / 2",c,c,new Vector2(0,-82),new Vector2(310,74),27);
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        int count = 0;
        var audio = BattleAudio.Ensure();
        button.onClick.AddListener(() =>
        {
            if (count >= 2) return;
            count++;
            audio.Knock(count == 1 ? 1f : .96f, 1f);
            label.text = "敲门    " + count + " / 2";
            if (count == 1) text.text = "再敲一下。";
            else button.interactable = false;
        });
        while (count < 2) yield return null;
        yield return new WaitForSeconds(.52f);
        button.gameObject.SetActive(false);
        text.text = "门里传来两声轻响。";
        audio.Knock(.81f,.6f);
        yield return new WaitForSeconds(.28f);
        audio.Knock(.76f,.6f);
        yield return new WaitForSeconds(.52f);
        text.text = "接着，好多双手一起敲了回来。";
        for (int i = 0; i < 7; i++)
        {
            audio.Knock(.62f + (i*3 % 7)*.09f, .42f);
            yield return new WaitForSeconds(i == 3 ? .18f : .056f);
        }
        yield return new WaitForSeconds(.65f);
        // Reveal the room while the answering knocks are still audible.
        // This runs on the map, so no combat ticks pass behind the curtain.
        var room=UiSkin.CreatePanel(root,"LastWatch",Color.white);
        room.sprite=LongShift.Active ? Regions.Hall(2) : UiSkin.LoadSprite("Art/shift_watch");
        room.gameObject.AddComponent<FullBleedImage>();
        UiSkin.CreatePanel(root,"Dusk",new Color(.014f,.037f,.052f,.40f));
        var page=SalvageLayout.Surface(root,"NightWatch");
        var dial=WatchFace.Add(page,new Vector2(347,0),829);
        dial.Portrait(true,false);
        var portrait=SalvageLayout.Plate(page,"Keeper",347,0,782,782,Color.white);
        portrait.sprite=EnemyArt.Load(node.speciesId);
        portrait.preserveAspect=true;
        LivingLayer.Add(portrait.transform,node.speciesId,true);
        var note=SalvageLayout.Box(page,"Oath",-434,9,721,512);
        Afterglow.Behind(note,1190,785);
        SalvageLayout.Label(note,"Place",LongShift.Active?"停摆钟楼   /   交班机":"夜班值守室",0,176,656,50,27,amber);
        SalvageLayout.Label(note,"Name",LongShift.Active?"终钟天使":"最后的值守员",0,76,711,116,76,UiSkin.Ink).characterSpacing=7;
        SalvageLayout.Rail(note,0,2,505,amber);
        SalvageLayout.Label(note,"Story",Spillway.Run.outcome==1?"「天台的门，我替你留着。」":Spillway.Run.outcome==2?"「最后那个名字，留给我来念。」":"「交接簿上，还差你的笔迹。」",0,-60,701,73,30,amber);
        SalvageLayout.Label(note,"Tip",LongShift.Active?"终钟响起前，打完两张攻击牌破甲。":"每逢偶数招，它会复现你最近打完的攻击牌。\n完全格挡或卸力，能让它露出破绽。",0,-164,690,110,24,UiSkin.Ink);
        var shadeIn=page.gameObject.AddComponent<CanvasGroup>();
        bool skip=false;
        SalvageLayout.Key(page,"EnterWatch","开始交班",-434,-333,291,67,24).onClick.AddListener(()=>skip=true);
        audio.Signal(WatchCue.Toll,.85f);
        for(float t=0;t<3.6f && !skip;t+=Time.deltaTime)
        {
            if(LivingLayer.Enabled)
            {
                float u=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.59f));
                shadeIn.alpha=u;
                dial.rectTransform.localRotation=Quaternion.Euler(0,0,(1-u)*-36);
                portrait.rectTransform.anchoredPosition=new Vector2(347,54*(1-u));
                note.anchoredPosition=new Vector2(-434-95*(1-u),9);
            }
            yield return null;
        }
        EnterNode(node);
    }

    private void EnterNode(MapNode nodeData)
    {
        Debug.Log($"点击了节点 ID: {nodeData.nodeId}, 类型: {nodeData.nodeType}");

        nodeData.isVisited = true;
        nodeData.isAccessible = false;

        for (int i = 0; i < MapManager.Instance.mapConfig.totalLayers; i++)
        {
            foreach (var n in MapManager.Instance.GetNodesByLayer(i))
            {
                if (!n.isVisited) n.isAccessible = false;
            }
        }

        foreach (int nextId in nodeData.connectedNodeIds)
        {
            MapNode nextNode = MapManager.Instance.GetNodeById(nextId);
            if (nextNode != null) nextNode.isAccessible = true;
        }

        switch (nodeData.nodeType)
        {
            case MapNodeType.Normal:
                GameManager.Instance.currentEnemyLevel = 1;
                GameManager.Instance.currentEnemySpecies = nodeData.speciesId;
                GameManager.Instance.currentStageIndex = nodeData.layerIndex + 1;
                SceneManager.LoadScene("BattleScene");
                break;

            case MapNodeType.Elite:
                GameManager.Instance.currentEnemyLevel = 2;
                GameManager.Instance.currentEnemySpecies = nodeData.speciesId;
                GameManager.Instance.currentStageIndex = nodeData.layerIndex + 1;
                SceneManager.LoadScene("BattleScene");
                break;

            case MapNodeType.Boss:
                GameManager.Instance.currentEnemyLevel = 3;
                GameManager.Instance.currentEnemySpecies = nodeData.speciesId;
                GameManager.Instance.currentStageIndex = nodeData.layerIndex + 1;
                SceneManager.LoadScene("BattleScene");
                break;

            case MapNodeType.Campfire:
                SceneManager.LoadScene("CampfireScene");
                break;

            case MapNodeType.Shop:
                SceneManager.LoadScene("ShopScene");
                break;

            case MapNodeType.Event:
                OpenEvent(nodeData.layerIndex + 1);
                break;
            case MapNodeType.ClockRoom:
            case MapNodeType.Lab:
                Facility.Special(canvas.transform, nodeData.nodeType, RebuildMap);
                break;
        }
    }

    /// <summary>
    /// 事件格：抽一个这一局还没读过的事件，弹窗，读完关掉之后原地重画地图。
    /// 种子由「层数 + 地图种子」决定，所以同一张图上的同一个格子，
    /// 重开也在同一个位置（存读档不会变成另一个事件）。
    /// </summary>
    private void OpenEvent(int floor)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) { RebuildMap(); return; }

        if(Spillway.Career(floor)){PumpRoom.Career(canvas.transform,floor,RebuildMap);return;}
        int seed = floor * 7919;
        if (MapManager.Instance != null) seed ^= MapManager.Instance.mapSeed;

        EventDef def = EventLibrary.ForFloor(floor, new SeededRandom(seed), gm.eventsSeen);
        if (def == null) { RebuildMap(); return; }

        if (gm.eventsSeen == null) gm.eventsSeen = new List<string>();
        if (!gm.eventsSeen.Contains(def.Id)) gm.eventsSeen.Add(def.Id);

        EventPanel.Open(def, RebuildMap);
    }
}

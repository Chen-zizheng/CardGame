using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 大地图系统核心管理器
/// 负责生成、存储和管理整个地图的节点数据
/// </summary>
public class MapManager : MonoBehaviour
{
    public static MapManager Instance;

    [Header("地图配置")]
    public MapConfig mapConfig; // 拖拽你刚才创建的DefaultMapConfig到这里

    [Header("调试选项")]
    public bool generateOnStart = true; // 启动时自动生成地图
    public bool printDebugLog = true; // 打印生成日志

    // 存储所有生成的节点
    // 仅在回到地图、结算本能时读取。兼容旧档中没有更新战斗层号的篝火和事件。
    public int VisitedDepth
    {
        get
        {
            int depth = 0;
            foreach (var node in allNodes)
                if (node.isVisited) depth = Mathf.Max(depth, node.layerIndex + 1);
            return depth;
        }
    }

    private List<MapNode> allNodes = new List<MapNode>();
    // 按层存储节点，方便快速访问
    private Dictionary<int, List<MapNode>> nodesByLayer = new Dictionary<int, List<MapNode>>();

    private int nextNodeId = 0;

    // 这张地图是从存档铺回来的：Start 时不要再生成一张新的
    private bool restoredFromSave;

    [Header("随机种子（同一种子必然长出一模一样的地图）")]
    public int mapSeed;

    // 地图生成用带种子的随机源，不再碰 UnityEngine.Random：
    // 这样一局的布局可以被抄下来、复现、写进存档，读档时才不会长出另一张图。
    private CardCombat.SeededRandom rng;

    private int Rand(int minInclusive, int maxExclusive)
    {
        if (rng == null) rng = new CardCombat.SeededRandom(mapSeed != 0 ? mapSeed : 1);
        if (maxExclusive <= minInclusive) return minInclusive;
        return minInclusive + rng.Next(maxExclusive - minInclusive);
    }

    private float RandValue()
    {
        if (rng == null) rng = new CardCombat.SeededRandom(mapSeed != 0 ? mapSeed : 1);
        return rng.Next(1000000) / 1000000f;
    }

    private void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            if(mapConfig)mapConfig=Instantiate(mapConfig);
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // 放在 Awake：任何 Start 里的存盘都发生在这之后，存档地图不会先被空地图盖掉
        if (SaveSystem.TryApplyPendingMap(this)) restoredFromSave = true;
    }

    private void Start()
    {
        if (restoredFromSave) return;

        if (generateOnStart)
        {
            GenerateNewMap();
        }
    }

    /// <summary>
    /// 生成一张全新的随机地图
    /// </summary>
    public void GenerateNewMap()
    {
        GenerateNewMap(NewSeed());
    }

    /// <summary>按指定种子生成。相同的种子 = 完全相同的地图（节点类型、数量、连线都一样）。</summary>
    public void GenerateNewMap(int seed)
    {
        mapSeed = seed != 0 ? seed : NewSeed();
        rng = new CardCombat.SeededRandom(mapSeed);

        // 清空旧数据
        allNodes.Clear();
        nodesByLayer.Clear();
        nextNodeId = 0;

        if (printDebugLog)
        {
            Debug.Log("【MapManager】开始生成新地图，种子 " + mapSeed + "...");
        }

        // 十层设施使用分区路线。其他自定义层数沿用配置里的概率生成器。
        if ((mapConfig.totalLayers == 10 && mapConfig.bossLayerIndex == 9) || mapConfig.totalLayers==26)
        {
            GenerateFacility();
            return;
        }

        // 按自定义配置生成节点
        for (int layer = 0; layer < mapConfig.totalLayers; layer++)
        {
            GenerateLayer(layer);
        }

        // 2. 建立节点之间的连接关系
        ConnectAllLayers();
        // 3. 设置初始可到达节点（第0层所有节点）
        foreach (MapNode node in nodesByLayer[0])
        {
            node.isAccessible = true;
        }

        // ==========================================
        // 【新增：商店强制保底机制】
        // 保证在地图的第 2 层或第 3 层（中段），必定有一个商店！
        // ==========================================
        bool hasShop = false;
        foreach (var node in allNodes)
        {
            if (node.nodeType == MapNodeType.Shop) hasShop = true;
        }

        if (!hasShop && mapConfig.totalLayers > 3)
        {
            // 随机找第 3 层的某一个节点，强制变成商店！
            List<MapNode> middleLayerNodes = nodesByLayer[mapConfig.totalLayers / 2];
            int randomNodeIndex = Rand(0, middleLayerNodes.Count);
            middleLayerNodes[randomNodeIndex].nodeType = MapNodeType.Shop;
            middleLayerNodes[randomNodeIndex].speciesId = null;   // 商店格上不站怪
            Debug.Log("【保底机制触发】强制生成了一个商店！");
        }
        // ==========================================

        if (printDebugLog)
        {
            Debug.Log($"【MapManager】地图生成完成！总节点数：{allNodes.Count}");
            PrintMapDebugInfo();
        }
    }

    // 每个分区由入口分流，最后交回休息站。取捷径仍需承担一次遭遇。
    private void GenerateFacility()
    {
        mapConfig.totalLayers=26;
        mapConfig.bossLayerIndex=25;
        const MapNodeType fight=MapNodeType.Normal, elite=MapNodeType.Elite, rest=MapNodeType.Campfire;
        const MapNodeType story=MapNodeType.Event, shop=MapNodeType.Shop, boss=MapNodeType.Boss;

        // 泵站保留支线、泵房和职业事件。
        AddFloor(0,fight);
        Fork(1,fight,story);
        AddFloor(2,rest);
        AddWing(3,story,shop);
        Fork(5,rest,MapNodeType.Lab);
        Fork(6,MapNodeType.ClockRoom,fight);
        AddFloor(7,boss);

        // 两组交错花径，均能从中央挑战精英。
        AddFloor(8,rest);
        // Keep a combat route to every elite. Vary
        // the extra stop without changing node IDs or existing save edges.
        bool earlyGarden=(mapSeed & 4)==0, earlyTower=(mapSeed & 8)==0;
        AddFloor(9,fight,earlyGarden?story:fight);
        AddFloor(10,fight,elite,story);
        Fork(11,shop,story);
        AddFloor(12,earlyGarden?fight:story,fight);
        AddFloor(13,rest,elite,MapNodeType.Lab);
        Fork(14,fight,elite);
        Fork(15,story,fight);
        AddFloor(16,boss);

        // 钟楼双轨，每次选边后锁定两站，在补给处重新汇合。
        AddFloor(17,rest);
        AddFloor(18,fight,earlyTower?story:fight);
        AddFloor(19,elite,fight);
        Fork(20,shop,story);
        AddFloor(21,earlyTower?fight:story,fight);
        AddFloor(22,earlyTower?story:fight,elite);
        AddFloor(23,earlyTower?fight:story,elite);
        AddFloor(24,rest);
        AddFloor(25,boss);
        for (int l = 0; l < mapConfig.totalLayers-1; l++)
        {
            var row = nodesByLayer[l];
            var next = nodesByLayer[l + 1];
            for (int i = 0; i < row.Count; i++)
            {
                // 两条走廊共用中央收容室，外侧通往各自独有的房间。
                row[i].connectedNodeIds = (l == 18 || l == 21) ? new[] { next[i].nodeId } : next.Count == 3
                    ? new[] { next[i].nodeId, next[i + 1].nodeId }
                    : next.Select(n => n.nodeId).ToArray();
            }
        }
        nodesByLayer[0][0].isAccessible = true;
        if (printDebugLog) PrintMapDebugInfo();
    }

    private void AddWing(int layer, MapNodeType detour, MapNodeType service)
    {
        bool flip = Rand(0, 2) == 1;
        var fight = MapNodeType.Normal;
        AddFloor(layer, flip ? detour : fight, flip ? fight : detour);
        AddFloor(layer + 1, flip ? fight : service, MapNodeType.Elite, flip ? service : fight);
    }

    private void Fork(int layer, MapNodeType a, MapNodeType b)
    {
        if (Rand(0, 2) == 0) AddFloor(layer, a, b);
        else AddFloor(layer, b, a);
    }

    private void AddFloor(int layer, params MapNodeType[] types)
    {
        var row = new List<MapNode>();
        for (int i = 0; i < types.Length; i++)
        {
            float x = (i - (types.Length - 1) * .5f) * mapConfig.nodeHorizontalSpacing * 1.3f;
            var node = new MapNode {
                nodeId = nextNodeId++, layerIndex = layer, nodeType = types[i],
                speciesId = AssignSpecies(layer, types[i], i),
                position = new Vector2(x, layer * mapConfig.layerVerticalSpacing),
                connectedNodeIds = new int[0]
            };
            row.Add(node);
            allNodes.Add(node);
        }
        nodesByLayer.Add(layer, row);
    }

    /// <summary>
    /// 生成指定层数的节点。
    /// 节点的 x 不再"每层各自居中"，而是落在固定的几条航道上（lane）：
    /// 上下层的点因此天然对齐成一条条竖直的路，连线不会再拧成一张网。
    /// </summary>
    private void GenerateLayer(int layerIndex)
    {
        List<MapNode> layerNodes = new List<MapNode>();
        int nodeCount;

        // 特殊处理：Boss层只有1个节点
        if (layerIndex == mapConfig.bossLayerIndex)
        {
            nodeCount = 1;
        }
        else
        {
            // 随机生成该层节点数
            nodeCount = Rand(mapConfig.minNodesPerLayer, mapConfig.maxNodesPerLayer + 1);
        }

        int laneCount = Mathf.Max(1, mapConfig.laneCount);
        nodeCount = Mathf.Clamp(nodeCount, 1, laneCount);
        float centerLane = (laneCount - 1) * 0.5f;

        // 从所有航道里随机挑 nodeCount 条，再按从左到右排序。
        // Boss 层固定站在正中间那条航道上。
        int[] lanes = new int[nodeCount];
        if (layerIndex == mapConfig.bossLayerIndex)
        {
            lanes[0] = Mathf.RoundToInt(centerLane);
        }
        else
        {
            List<int> pool = new List<int>(laneCount);
            for (int i = 0; i < laneCount; i++) pool.Add(i);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Rand(0, i + 1);
                int tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            }
            for (int i = 0; i < nodeCount; i++) lanes[i] = pool[i];
            System.Array.Sort(lanes);
        }

        for (int i = 0; i < nodeCount; i++)
        {
            MapNode node = new MapNode();
            node.nodeId = nextNodeId++;
            node.layerIndex = layerIndex;
            node.isVisited = false;
            node.isAccessible = false;
            node.connectedNodeIds = new int[0];

            // 落在这条航道上，层内左右顺序和航道顺序一致
            float x = (lanes[i] - centerLane) * mapConfig.nodeHorizontalSpacing;
            float y = layerIndex * mapConfig.layerVerticalSpacing;
            node.position = new Vector2(x, y);

            // 分配节点类型
            node.nodeType = GetRandomNodeType(layerIndex);
            // 再分配这一格站的是哪只怪：同层不同格可以是不同族群，
            // 玩家才可能在"打这只压这个价"和"打那只压那个价"之间做选择。
            node.speciesId = AssignSpecies(layerIndex, node.nodeType, i);

            layerNodes.Add(node);
            allNodes.Add(node);
        }

        nodesByLayer.Add(layerIndex, layerNodes);
    }

    /// <summary>
    /// 根据层数和概率获取随机节点类型
    /// </summary>
    private MapNodeType GetRandomNodeType(int layerIndex)
    {
        // 第一层永远是战斗：开局第一格如果是事件/商店，玩家还没打过一场就先做决定，
        // 而这时他身上没有资源、也没有对时间轴的手感 —— 决策会变成纯看文案。
        if (layerIndex == 0)
        {
            return MapNodeType.Normal;
        }

        // Boss层固定为Boss
        if (layerIndex == mapConfig.bossLayerIndex)
        {
            return MapNodeType.Boss;
        }

        // 强制篝火层固定为篝火
        foreach (int campfireLayer in mapConfig.campfireLayerIndices)
        {
            if (layerIndex == campfireLayer)
            {
                return MapNodeType.Campfire;
            }
        }

        // 随机生成其他类型
        float roll = RandValue();
        if (roll < mapConfig.normalNodeChance)
        {
            return MapNodeType.Normal;
        }
        else if (roll < mapConfig.normalNodeChance + mapConfig.eliteNodeChance)
        {
            return MapNodeType.Elite;
        }
        else if (roll < mapConfig.normalNodeChance + mapConfig.eliteNodeChance + mapConfig.campfireNodeChance)
        {
            return MapNodeType.Campfire;
        }
        else if (roll < mapConfig.normalNodeChance + mapConfig.eliteNodeChance
                 + mapConfig.campfireNodeChance + mapConfig.eventNodeChance)
        {
            // 事件格排在商店前面：商店有"全图保底一个"，事件没有，
            // 所以让事件先吃掉概率，商店靠保底补上。
            return MapNodeType.Event;
        }
        else
        {
            return MapNodeType.Shop;
        }
    }

    /// <summary>这一格站的是谁。非战斗格返回 null（篝火/商店/事件上不站怪）。</summary>
    private static readonly string[] garden = { "pitcher", "orchid", "moth" };
    private static readonly string[] tower = { "owl", "knight", "giant" };

    private string AssignSpecies(int layerIndex, MapNodeType type, int nodeIndex)
    {
        if (type != MapNodeType.Normal && type != MapNodeType.Elite && type != MapNodeType.Boss) return null;
        int tier = type == MapNodeType.Boss ? 3 : (type == MapNodeType.Elite ? 2 : 1);
        if (mapConfig.totalLayers == 26)
        {
            switch (layerIndex)
            {
                case 0: return "slime";
                case 1: return "angler";
                case 3: return "coil";
                case 4: return tier == 2 ? "tank" : "eel";
                case 6: return "angler";
                case 7: return "tide";
                case 16: return "bloom";
                case 25: return "seraph";
            }
            // 每区入口总能看见两只本区的新敌人。后续轮换，读档不重掷。
            var pool = layerIndex < 16 ? garden : tower;
            int first = layerIndex < 16 ? 9 : 18;
            int offset = (layerIndex - first) % 3;
            int direction = (mapSeed & (first == 9 ? 1 : 2)) == 0 ? 1 : -1;
            return pool[(offset + (direction == 1 ? nodeIndex : 4 - nodeIndex)) % 3];
        }
        return CardCombat.EnemyLibrary.SpeciesForNode(layerIndex, tier, nodeIndex, mapSeed);
    }

    /// <summary>
    /// 连接所有相邻层的节点
    /// </summary>
    private void ConnectAllLayers()
    {
        for (int layer = 0; layer < mapConfig.totalLayers - 1; layer++)
        {
            ConnectTwoLayers(layer, layer + 1);
        }
    }

    /// <summary>
    /// 连接两层节点。旧做法是"每个下层节点随机连 1~2 个上层"，随机连必然交叉；
    /// 现在按左右顺序做单调分配：把上层节点从左到右切成 L 段，第 i 个下层节点只连第 i 段。
    /// 这样每条边都只往上、不会左右穿插，整张图变成一条条干净的航道。
    /// 上层比下层多时一个节点会分叉，上层比下层少时几条边汇到同一格。
    /// </summary>
    private void ConnectTwoLayers(int lowerLayer, int upperLayer)
    {
        List<MapNode> lowerNodes = nodesByLayer[lowerLayer];
        List<MapNode> upperNodes = nodesByLayer[upperLayer];
        int L = lowerNodes.Count;
        int U = upperNodes.Count;
        if (L <= 0 || U <= 0) return;

        // 按 x 从左到右排，保证"第 i 个下层"和"第 i 段上层"是同一个方向
        lowerNodes.Sort((a, b) => a.position.x.CompareTo(b.position.x));
        upperNodes.Sort((a, b) => a.position.x.CompareTo(b.position.x));

        List<int>[] links = new List<int>[L];
        for (int i = 0; i < L; i++) links[i] = new List<int>();

        if (U >= L)
        {
            // 上层更多：把上层切成 L 段，第 i 个下层连第 i 段（可能分叉出 2~3 条）
            int baseSize = U / L;
            int extra = U % L;
            int cursor = 0;
            for (int i = 0; i < L; i++)
            {
                int size = baseSize + (i < extra ? 1 : 0);
                for (int k = 0; k < size; k++)
                {
                    links[i].Add(upperNodes[cursor + k].nodeId);
                }
                cursor += size;
            }
        }
        else
        {
            // 下层更多：第 i 个下层指向 floor(i*U/L)，多条边汇到同一格
            for (int i = 0; i < L; i++)
            {
                int target = Mathf.Min(U - 1, Mathf.FloorToInt(i * U / (float)L));
                links[i].Add(upperNodes[target].nodeId);
            }
        }

        // 一点额外的跨段分叉：左节点多连一格右边那段的第一格。
        // 只往右跨，所以边仍然是单调的，不会出现左连右、右连左的交叉。
        for (int i = 0; i < L - 1; i++)
        {
            if (RandValue() >= 0.35f) continue;
            int nextTarget = links[i + 1][0];
            if (!links[i].Contains(nextTarget)) links[i].Add(nextTarget);
        }

        for (int i = 0; i < L; i++)
        {
            links[i].Sort();
            lowerNodes[i].connectedNodeIds = links[i].ToArray();
        }
    }

    /// <summary>
    /// 根据节点ID获取节点数据
    /// </summary>
    public MapNode GetNodeById(int nodeId)
    {
        return allNodes.Find(n => n.nodeId == nodeId);
    }

    /// <summary>
    /// 获取指定层数的所有节点
    /// </summary>
    public List<MapNode> GetNodesByLayer(int layerIndex)
    {
        if (nodesByLayer.TryGetValue(layerIndex, out List<MapNode> nodes))
        {
            return nodes;
        }
        return new List<MapNode>();
    }

    // ---------------- 存档用 ----------------

    /// <summary>每次新开局换一个种子。0 会被 SeededRandom 当成固定值，所以显式避开。</summary>
    public static int NewSeed()
    {
        int s = (int)(System.DateTime.Now.Ticks & 0x7FFFFFFF) ^ (int)(System.Environment.TickCount * 2654435761u);
        return s == 0 ? 12345 : s;
    }

    /// <summary>把整张地图压成可序列化的扁平结构，存档用。</summary>
    public List<SavedNode> ExportNodes()
    {
        List<SavedNode> list = new List<SavedNode>(allNodes.Count);
        for (int i = 0; i < allNodes.Count; i++)
        {
            MapNode n = allNodes[i];
            SavedNode s = new SavedNode();
            s.id = n.nodeId;
            s.layer = n.layerIndex;
            s.type = (int)n.nodeType;
            s.x = n.position.x;
            s.y = n.position.y;
            s.visited = n.isVisited;
            s.accessible = n.isAccessible;
            s.links = n.connectedNodeIds;
            s.species = n.speciesId;
            list.Add(s);
        }
        return list;
    }

    /// <summary>读档：把节点状态原样铺回去（连线、走过的、可走的全保留）。</summary>
    public void RestoreNodes(List<SavedNode> list)
    {
        allNodes.Clear();
        nodesByLayer.Clear();
        nextNodeId = 0;
        if (list == null) return;
        int layers=list.Where(n=>n!=null).Select(n=>n.layer+1).DefaultIfEmpty(0).Max();
        if(layers==10 || layers==26){
            mapConfig.totalLayers=layers;
            mapConfig.bossLayerIndex=layers-1;
        }

        for (int i = 0; i < list.Count; i++)
        {
            SavedNode s = list[i];
            if (s == null) continue;

            MapNode n = new MapNode();
            n.nodeId = s.id;
            n.layerIndex = s.layer;
            n.nodeType = (MapNodeType)s.type;
            n.position = new Vector2(s.x, s.y);
            n.isVisited = s.visited;
            n.isAccessible = s.accessible;
            n.connectedNodeIds = s.links != null ? s.links : new int[0];
            n.speciesId = s.species;   // 老档是 null，下面统一补

            allNodes.Add(n);

            List<MapNode> layerNodes;
            if (!nodesByLayer.TryGetValue(n.layerIndex, out layerNodes))
            {
                layerNodes = new List<MapNode>();
                nodesByLayer.Add(n.layerIndex, layerNodes);
            }
            layerNodes.Add(n);

            if (n.nodeId >= nextNodeId) nextNodeId = n.nodeId + 1;
        }

        // 老存档没有 species 字段：按层内顺序补一只，和"重新生成一张图"用的是同一套规则。
        // 不补的话读档后战斗会退回 IdForStage，地图上写的名字和实际打到的就对不上了。
        foreach (var kv in nodesByLayer)
        {
            List<MapNode> layerNodes = kv.Value;
            for (int i = 0; i < layerNodes.Count; i++)
            {
                MapNode n = layerNodes[i];
                if (layers == 26 && !n.isVisited)
                {
                    if (n.layerIndex == 7 || n.layerIndex == 16) n.nodeType = MapNodeType.Boss;
                }
                else if (!string.IsNullOrEmpty(n.speciesId)) continue;
                n.speciesId = AssignSpecies(n.layerIndex, n.nodeType, i);
            }
        }

        // 老存档的节点位置是旧排版（每层各自居中、层与层错开半格），读出来就是歪的。
        // 这里只把 x 重新铺到固定航道上，连线 / 已走 / 可走全部保留 ——
        // 手头这一局也能立刻变整齐，不用非开新档。
        // 新设施存档已含精确坐标，重排会使分岔位置漂移。
        if (!allNodes.Any(n => n.nodeType == MapNodeType.ClockRoom)) RelayoutToLanes();

        if (printDebugLog)
        {
            Debug.Log("【MapManager】已还原存档地图：节点 " + allNodes.Count + " 个，种子 " + mapSeed);
        }
    }

    /// <summary>
    /// 把读档进来的节点重新铺到固定航道上（只改 x，不改 y / 连线 / 状态）。
    /// 旧档的位置是按"每层自己居中"算的，层与层之间差半格，看起来就是歪七扭八的。
    /// </summary>
    private void RelayoutToLanes()
    {
        int laneCount = Mathf.Max(1, mapConfig.laneCount);
        float centerLane = (laneCount - 1) * 0.5f;

        foreach (var kv in nodesByLayer)
        {
            List<MapNode> layerNodes = kv.Value;
            if (layerNodes.Count == 0) continue;

            layerNodes.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            int count = layerNodes.Count;

            for (int i = 0; i < count; i++)
            {
                // 平均铺开：1 个点放正中，2 个点放 1/4、3/4 处，依此类推
                float lane = count == 1
                    ? centerLane
                    : (laneCount - 1) * (i + 0.5f) / count;
                lane = Mathf.Clamp(lane, 0f, laneCount - 1f);
                layerNodes[i].position = new Vector2(
                    (lane - centerLane) * mapConfig.nodeHorizontalSpacing,
                    layerNodes[i].position.y);
            }
        }
    }

    /// <summary>
    /// 打印地图调试信息
    /// </summary>
    private void PrintMapDebugInfo()
    {
        for (int layer = 0; layer < mapConfig.totalLayers; layer++)
        {
            List<MapNode> nodes = GetNodesByLayer(layer);
            string layerInfo = $"第{layer}层: ";

            foreach (MapNode node in nodes)
            {
                layerInfo += $"[{node.nodeId}:{node.nodeType}] ";
            }

            Debug.Log(layerInfo);
        }
    }
}

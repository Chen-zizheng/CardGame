using UnityEngine;

/// <summary>
/// 地图节点类型枚举
/// </summary>
public enum MapNodeType
{
    Normal,     // 普通怪
    Elite,      // 精英怪
    Campfire,   // 篝火
    Shop,       // 商店
    Boss,       // Boss
    Event,      // 事件（? 格）：一段话 + 一个选择，不打架
    ClockRoom,  // 八格校时
    Lab,        // 换牌实验室
                // 注意：新类型只能往后面加。存档里 nodeType 存的是 int，
                // 插在中间会让老档里的 Boss 变回商店。
}

/// <summary>
/// 单个地图节点的数据结构
/// </summary>
[System.Serializable]
public class MapNode
{
    public int nodeId;               // 节点唯一ID
    public int layerIndex;           // 所在层数（从0开始，入口是第0层）
    public MapNodeType nodeType;     // 节点类型
    public Vector2 position;         // UI坐标
    public bool isVisited;           // 是否已访问过
    public bool isAccessible;        // 当前是否可到达
    public int[] connectedNodeIds;   // 连接的上层节点ID数组

    // 这一格上站的是谁（EnemyLibrary 里的 id，如 "moth"）。
    // 以前敌人的种类只由「第几层」决定，于是同一层所有战斗格都是同一只，"打哪个"没得选，
    // 市场系统把价格和"你打谁"绑在一起后，这条路必须打通：同层不同格可以是不同的族群。
    // 空字符串 = 老存档没有这个字段，读档后由 MapManager 按层数补上。
    public string speciesId;
}
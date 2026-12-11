using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 时间轴那条「嵌在台面里的玻璃带」—— 整块用一个 mesh 画。
///
/// 为什么不用几十个 Image 拼：
///   RectTransform 只能平移 / 旋转 / 缩放，切不出「上窄下宽」的梯形；
///   相机又是 Screen Space Overlay，没有透视投影，绕 X 轴转也变不出透视。
/// 所以这里直接生成顶点：v = 0 是底边（宽），v = 1 是顶边（宽 × taper）。
/// 槽底 / 十格玻璃 / 斜划线 / 槽口上唇 / 「现在」线 / 双方占位方块，全在这一个 mesh 里。
/// 方块的颜色每帧由 CombatView.FillTrack 塞进 SetBlocks。
/// </summary>
public class BandMesh : MaskableGraphic
{
    public int slotCount = 10;
    public float slotW = 150f;

    /// <summary>顶边宽 / 底边宽。参考图量出来是 1448 / 1528 ≈ 0.948：幅度很小，读起来是「俯视」而不是「歪」。</summary>
    public float taper = 0.948f;

    public Color bedFill = new Color(0.022f, 0.038f, 0.044f, 0.46f);
    public Color edgeColor = new Color(0.72f, 0.90f, 0.86f, 0.24f);
    public Color cellColorA = new Color(0.32f, 0.56f, 0.54f, 0.17f);
    public Color cellColorB = new Color(0.32f, 0.56f, 0.54f, 0.11f);
    public Color hatchColor = new Color(0.86f, 1f, 0.97f, 0.30f);
    public Color lipColor = new Color(0.88f, 1f, 0.98f, 0.26f);
    public Color bubbleColor = new Color(0.86f, 1f, 0.97f, 0.28f);
    public Color shadeColor = new Color(0.02f, 0.05f, 0.06f, 0.42f);
    public Color surfaceColor = new Color(1f, 1f, 1f, 0.30f);
    public Color nowColor = new Color(0.86f, 1f, 0.97f, 0.92f);

    /// <summary>命中格（-1 = 没有）。带子里被方块和字占满了，所以只把这一格的上唇烧红。</summary>
    public Color hotLipColor = new Color(1f, 0.34f, 0.38f, 0.90f);
    public Color hotEdgeColor = new Color(1f, 0.70f, 0.66f, 0.80f);

    public struct Block
    {
        public float t0;      // 起始格（可以是小数：格子边界上）
        public float t1;      // 结束格
        public Color color;
    }

    private readonly List<Block> blocks = new List<Block>();

    /// <summary>液体流动的相位（秒）。由 CombatView 每帧喂当前时间，格子里才会「淌」。</summary>
    public float flowTime;

    /// <summary>关掉就是静态液面（截图 / 验收时对比用）。</summary>
    public bool animateFlow = true;

    /// <summary>每帧喂一次时间；变了才重画顶点（流动是靠顶点重算做的，没有 shader）。</summary>
    public void SetFlowTime(float t)
    {
        if (Mathf.Approximately(flowTime, t)) return;
        flowTime = t;
        SetVerticesDirty();
    }

    /// <summary>命中格：-1 表示没有。改了才重建顶点。</summary>
    public int hotCell = -1;

    public void SetHotCell(int cell)
    {
        if (hotCell == cell) return;
        hotCell = cell;
        SetVerticesDirty();
    }

    public void SetBlocks(List<Block> src)
    {
        blocks.Clear();
        if (src != null) blocks.AddRange(src);
        SetVerticesDirty();
    }

    private float H
    {
        get { return rectTransform != null && rectTransform.rect.height > 1f ? rectTransform.rect.height : 88f; }
    }

    /// <summary>v 处的宽度缩放：0 底边 → 1 顶边。</summary>
    private float ScaleAt(float v) { return Mathf.Lerp(1f, taper, v); }

    /// <summary>带子坐标 (t, v) → 本地坐标。t 的单位是「格」，0..slotCount；v 是 0..1。</summary>
    public Vector2 Pt(float t, float v)
    {
        float w = ScaleAt(v);
        return new Vector2((t - slotCount * 0.5f) * slotW * w, (v - 0.5f) * H);
    }

    /// <summary>只取 x：给带子外面的命中三角 / 标注对位用。</summary>
    public float XAt(float t, float v)
    {
        return (t - slotCount * 0.5f) * slotW * ScaleAt(v);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float h = H;
        float px = 1f / h;                       // 1 像素在 v 上有多高
        float edge = Mathf.Max(px, 0.012f);

        // 画法（2026-12-10 用户反馈"色块没填充好、不像嵌进玻璃里"后重排）：
        // 先铺槽底和十格底色，再把色块整块灌进去，最后把所有玻璃细节（隔断 / 上唇 / 气泡 /
        // 边框 / 现在线）压在色块上面。这样色块读起来是"管里的液体"，而不是玻璃前的贴纸。
        // 槽底：整块梯形
        AddQuad(vh, Pt(0f, 0f), Pt(slotCount, 0f), Pt(slotCount, 1f), Pt(0f, 1f), bedFill);

        // 十格底色：空槽才看得见（有方块的地方会被整块液体盖住）
        float gap = 4.5f / slotW;
        for (int i = 0; i < slotCount; i++)
        {
            float t0 = i + gap;
            float t1 = i + 1f - gap;
            AddQuad(vh, Pt(t0, 0.06f), Pt(t1, 0.06f), Pt(t1, 0.94f), Pt(t0, 0.94f),
                i % 2 == 0 ? cellColorA : cellColorB);
        }

        // 双方占位方块（2026-12-10 二改：用户要"色块像水一样流动、外面是玻璃框"）。
        // 不再是一整块顶到上唇的实心梯形，改成一段一段拼出来的"液柱"：
        //   · 顶边是起伏的液面线（相邻两段接在同一个高度，整条连起来就是波面）；
        //   · 液面上方留一条玻璃空腔（能看到壳体），液面压一条亮线当月牙面；
        //   · 液体内部几条柔光带慢慢往左淌，气泡升到液面附近为止。
        float bv0 = 1.5f / h;
        Color liquidClear = new Color(1f, 1f, 1f, 0f);
        Color liquidPeak = new Color(1f, 1f, 1f, 0.15f);
        for (int i = 0; i < blocks.Count; i++)
        {
            Block b = blocks[i];
            float t0 = b.t0;
            float t1 = b.t1;
            if (t1 <= t0) continue;

            float w = t1 - t0;
            int segs = Mathf.Clamp(Mathf.CeilToInt(w / 0.2f), 2, 64);
            float dt = w / segs;
            float prevT = t0;
            float prevTop = SurfaceV(t0);
            for (int s = 0; s < segs; s++)
            {
                float nt = t0 + (s + 1) * dt;
                float ntop = SurfaceV(nt);
                // 液柱本体 + 底部压深（顶边各自跟着液面走）
                AddQuad(vh, Pt(prevT, bv0), Pt(nt, bv0), Pt(nt, ntop), Pt(prevT, prevTop), b.color);
                AddQuadGradient(vh, Pt(prevT, bv0), Pt(nt, bv0), Pt(nt, ntop), Pt(prevT, prevTop),
                    shadeColor, new Color(shadeColor.r, shadeColor.g, shadeColor.b, 0f));
                // 月牙面：水面那条亮线（亮 0.5）+ 紧贴下面一道暗线（水的厚度）
                AddQuad(vh, Pt(prevT, prevTop - 2.2f / h), Pt(nt, ntop - 2.2f / h),
                    Pt(nt, ntop + 0.7f / h), Pt(prevT, prevTop + 0.7f / h), surfaceColor);
                AddQuad(vh, Pt(prevT, prevTop - 5.0f / h), Pt(nt, ntop - 5.0f / h),
                    Pt(nt, ntop - 2.2f / h), Pt(prevT, prevTop - 2.2f / h), new Color(0.02f, 0.05f, 0.06f, 0.20f));
                prevT = nt;
                prevTop = ntop;
            }

            // 流动：几条柔光带在液体里慢慢往左卷（没有 shader，纯顶点动画）。顶边同样贴着液面。
            if (animateFlow)
            {
                int stripes = Mathf.Max(1, Mathf.RoundToInt(w * 0.5f));
                float half = Mathf.Min(0.30f, w * 0.24f);
                for (int k = 0; k < stripes; k++)
                {
                    float u = Mathf.Repeat(k / (float)stripes - flowTime * 0.16f, 1f);
                    float c = t0 + u * w;
                    float l = Mathf.Max(c - half, t0);
                    float r = Mathf.Min(c + half, t1);
                    if (r - l < 0.02f || c - l < 0.02f || r - c < 0.02f) continue;
                    AddQuadGradientX(vh, Pt(l, bv0), Pt(c, bv0), Pt(c, SurfaceV(c)), Pt(l, SurfaceV(l)), liquidClear, liquidPeak);
                    AddQuadGradientX(vh, Pt(c, bv0), Pt(r, bv0), Pt(r, SurfaceV(r)), Pt(c, SurfaceV(c)), liquidPeak, liquidClear);
                }
            }
        }

        // 格与格之间的斜划线（参考图里那种 // 分隔）：压在色块上，读成玻璃隔断。
        for (int i = 1; i < slotCount; i++)
        {
            float tw = 7f / slotW;
            float skew = 0.055f;
            AddQuad(vh, Pt(i - tw - skew, 0.02f), Pt(i + tw - skew, 0.02f),
                Pt(i + tw + skew, 0.98f), Pt(i - tw + skew, 0.98f), hatchColor);
        }

        // 整片玻璃的一层极淡横向反光：横穿整条带子，读成"上面盖着一整张玻璃板"，而不是每格各一块。
        AddQuad(vh, Pt(0f, 0.868f), Pt(slotCount, 0.868f), Pt(slotCount, 0.878f), Pt(0f, 0.878f),
            new Color(1f, 1f, 1f, 0.06f));

        // 槽口上唇：贴着上沿内侧的一条亮边，制造「凹下去一刀」的厚度（压在色块顶上）
        AddQuad(vh, Pt(0f, 0.955f), Pt(slotCount, 0.955f), Pt(slotCount, 0.99f), Pt(0f, 0.99f), lipColor);

        // 命中格的上唇单独烧红：带子里塞满方块，框一定压字，所以标记放在"槽口"这条 4px 的边上。
        if (hotCell >= 0 && hotCell < slotCount)
        {
            float ht0 = hotCell;
            float ht1 = hotCell + 1f;
            AddQuad(vh, Pt(ht0, 0.936f), Pt(ht1, 0.936f), Pt(ht1, 0.952f), Pt(ht0, 0.952f), hotLipColor);
            AddQuad(vh, Pt(ht0, 0.952f), Pt(ht1, 0.952f), Pt(ht1, 0.995f), Pt(ht0, 0.995f), hotEdgeColor);
            AddQuad(vh, Pt(ht0, 0.995f), Pt(ht1, 0.995f), Pt(ht1, 1f), Pt(ht0, 1f), new Color(1f, 0.96f, 0.92f, 0.95f));
        }

        // 格子里的气泡：按格号算位置，不用 Random —— 每次进战斗一样，截图前后才比得出改动。
        // 画在色块之后，气泡就浮在液体里。两枚一格，慢慢往上升 + 左右微摆，和柔光带一起给出流动感。
        for (int i = 0; i < slotCount; i++)
        {
            for (int k = 0; k < 2; k++)
            {
                float seed = ((i * 37 + k * 61) % 100) / 100f;
                float rise = animateFlow
                    ? Mathf.Repeat(seed + flowTime * (0.055f + 0.035f * ((i + k) % 3)), 1f)
                    : 0.10f + 0.075f * ((i * 23) % 100) / 100f;
                float sway = animateFlow ? 0.035f * Mathf.Sin(flowTime * 1.3f + i * 1.1f + k * 2f) : 0f;
                float bx = i + 0.16f + 0.58f * ((i * 37 + k * 29) % 100) / 100f + sway;
                float by = animateFlow ? 0.06f + rise * 0.80f : rise;
                float r = 1.3f + ((i * 7 + k * 3) % 5) * 0.42f;
                float rs = r / slotW;
                float rv = r / h;
                AddQuad(vh, Pt(bx - rs, by - rv), Pt(bx + rs, by - rv), Pt(bx + rs, by + rv), Pt(bx - rs, by + rv), bubbleColor);
            }
        }

        // 1px 边框：上下两条横的 + 左右两条斜的 —— 最后画，压在色块边缘上，色块就被"框"住了
        AddQuad(vh, Pt(0f, 0f), Pt(slotCount, 0f), Pt(slotCount, edge), Pt(0f, edge), edgeColor);
        AddQuad(vh, Pt(0f, 1f - edge), Pt(slotCount, 1f - edge), Pt(slotCount, 1f), Pt(0f, 1f), edgeColor);
        float ew = 1.2f / slotW;
        AddQuad(vh, Pt(0f, 0f), Pt(ew, 0f), Pt(ew, 1f), Pt(0f, 1f), edgeColor);
        AddQuad(vh, Pt(slotCount - ew, 0f), Pt(slotCount, 0f), Pt(slotCount, 1f), Pt(slotCount - ew, 1f), edgeColor);

        // 「现在」那条线：从底边一直冒出到顶边外一点，宽 2px（跟着透视走，上下各算一次）
        float nw = 1.1f / slotW;
        AddQuad(vh, Pt(-nw, -0.02f), Pt(nw, -0.02f), Pt(nw, 1.02f), Pt(-nw, 1.02f), nowColor);
    }

    private static void AddQuad(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(bl, color, Vector2.zero);
        vh.AddVert(br, color, Vector2.zero);
        vh.AddVert(tr, color, Vector2.zero);
        vh.AddVert(tl, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    /// <summary>液面高度（v 坐标）：两个不同速度的正弦叠一起，读起来是缓慢起伏的水面；关掉动画就是静止液面。</summary>
    private float SurfaceV(float t)
    {
        float a = animateFlow ? flowTime : 0f;
        return 0.902f
            + 0.024f * Mathf.Sin(t * 1.15f - a * 1.5f)
            + 0.009f * Mathf.Sin(t * 2.7f + a * 2.1f);
    }

    /// <summary>横向渐变（左→右）：液体里那条柔光带靠它做出软边。</summary>
    private static void AddQuadGradientX(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color left, Color right)
    {
        int i = vh.currentVertCount;
        vh.AddVert(bl, left, Vector2.zero);
        vh.AddVert(br, right, Vector2.zero);
        vh.AddVert(tr, right, Vector2.zero);
        vh.AddVert(tl, left, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void AddQuadGradient(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color bottom, Color top)
    {
        int i = vh.currentVertCount;
        vh.AddVert(bl, bottom, Vector2.zero);
        vh.AddVert(br, bottom, Vector2.zero);
        vh.AddVert(tr, top, Vector2.zero);
        vh.AddVert(tl, top, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}
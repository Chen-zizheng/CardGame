using UnityEngine;
using UnityEngine.UI;

// 地图上「下一步能走」的节点：一道细长的高光斜着从玻璃球表面扫过去，扫完停一会儿再来。
// 2026-12-11 反馈：原来的整体缩放"呼吸"没必要，换成流动的高光 —— 只动光、不动节点本身，
// 所以不会带着底下的连线、名字一起晃，也不会和未解锁节点抢注意力。
// 用 unpaced 的 Update 直接算相位，不挂 Tween：一个节点一个 float，比 Sequence 好调也好收。
public class MapNodeSheen : MonoBehaviour
{
    private const float Period = 3.0f;   // 一轮总长（扫 + 停顿）
    private const float Sweep = 0.95f;   // 高光斜穿球体用的时间
    private const float Rise = 0.18f;    // 淡入
    private const float Hold = 0.52f;    // 顶亮到这一刻开始淡出
    private const float Fall = 0.40f;    // 淡出长度
    private const float Peak = 0.70f;    // 最亮时的整层不透明度
    private const float MoveX = 16f;     // 只在球心左右各 16px 内扫，不越出玻璃

    private RectTransform root;
    private CanvasGroup group;
    private float startTime;

    private static Sprite sheenSprite;

    private void OnEnable()
    {
        Build();
        startTime = Time.unscaledTime;
    }

    private void OnDisable()
    {
        if (group != null) group.alpha = 0f;
    }

    // 细长的高光：纵向两头收尖、横向一条窄芯，旋转后就像玻璃上掠过的一道反光。
    // 不用径向柔光点，是因为那种点放大后是一团雾，在 84px 的节点上看不出"在扫"。
    private static Sprite SheenSprite()
    {
        if (sheenSprite != null) return sheenSprite;

        const int w = 32;
        const int h = 128;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float fy = (y + 0.5f) / h;
            float taper = Mathf.Sin(fy * Mathf.PI);
            taper *= taper;

            for (int x = 0; x < w; x++)
            {
                float fx = ((x + 0.5f) / w) * 2f - 1f;
                float core = Mathf.Exp(-(fx * fx) * 7f);
                float a = Mathf.Clamp01(core * taper * 1.15f);
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        sheenSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return sheenSprite;
    }

    private void Build()
    {
        if (root != null) return;

        GameObject go = new GameObject("Sheen", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        root = go.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(18f, 92f);
        root.localEulerAngles = new Vector3(0f, 0f, 22f);
        root.localScale = Vector3.one;

        group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        GameObject bar = new GameObject("SheenBar", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(root, false);
        RectTransform rt = bar.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = bar.GetComponent<Image>();
        img.sprite = SheenSprite();
        img.type = Image.Type.Simple;
        img.raycastTarget = false;
        img.color = new Color(0.84f, 1f, 0.94f, 0.55f);

        // 插到图标前面：光从玻璃里扫过，不能糊在字形上
        Transform glyph = transform.Find("Glyph");
        if (glyph != null) root.SetSiblingIndex(glyph.GetSiblingIndex());
        else root.SetAsLastSibling();
    }

    private void Update()
    {
        if (root == null || group == null) return;

        float t = Mathf.Repeat(Time.unscaledTime - startTime, Period);

        if (t >= Sweep)
        {
            if (group.alpha != 0f) group.alpha = 0f;
            return;
        }

        // 位置：从左边扫到右边，两头缓一点
        float p = Mathf.SmoothStep(0f, 1f, t / Sweep);
        Vector2 pos = root.anchoredPosition;
        pos.x = Mathf.Lerp(-MoveX, MoveX, p);
        root.anchoredPosition = pos;

        // 亮度：淡入 → 顶亮 → 淡出，扫出右缘前已经归零
        float a;
        if (t < Rise) a = t / Rise;
        else if (t < Hold) a = 1f;
        else a = Mathf.Clamp01(1f - (t - Hold) / Fall);

        group.alpha = a * Peak;
    }
}

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 序章：选完角色之后、进教学关之前的一段黑底对话。
///
/// 台词不写死在代码里，从 Resources/Story/prologue.txt 读（一行一句，格式：说话人|台词）。
/// 这样改剧情不用碰 C#，也不依赖场景文件。
/// </summary>
public class ProloguePanel : MonoBehaviour
{
    private struct Line
    {
        public string Speaker;
        public string Text;
    }

    private static readonly Color Mint = new Color(0.36f, 0.92f, 0.84f, 1f);
    private static readonly Color Ink = new Color(0.90f, 0.94f, 0.92f, 1f);

    private List<Line> lines;
    private int index;
    private System.Action onDone;

    private TMP_FontAsset font;
    private CanvasGroup group;
    private TextMeshProUGUI speakerText;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI hintText;
    private bool typing;
    private bool canAdvance;
    private Coroutine typingRoutine;

    /// <summary>在选人场景的 Canvas 上盖一张全屏剧情层。onDone 在"演完了/跳过了"之后调。</summary>
    public static void Show(Transform canvas, System.Action done)
    {
        if (canvas == null)
        {
            if (done != null) done();
            return;
        }

        GameObject go = new GameObject("ProloguePanel", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(canvas, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetAsLastSibling();

        ProloguePanel panel = go.AddComponent<ProloguePanel>();
        panel.onDone = done;
        panel.Build();
    }

    private void Build()
    {
        font = ResolveFont();
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;

        // 背景：复用地图那张走廊图，压暗到只当底色。
        Image bg = NewImage("Bg", transform, null);
        Sprite backdrop = Resources.Load<Sprite>("Art/map_bg");
        if (backdrop != null) bg.sprite = backdrop;
        bg.color = new Color(0.42f, 0.46f, 0.46f, 1f);
        bg.preserveAspect = false;
        bg.raycastTarget = true;

        // 压暗层不挡点击：整块屏幕的点击要落到底下那张 Bg 的按钮上。
        Image shade = NewImage("Shade", transform, null);
        shade.color = new Color(0.02f, 0.03f, 0.03f, 0.55f);
        shade.raycastTarget = false;

        // 底部台词带
        Image band = NewImage("Band", transform, null);
        RectTransform bandRt = band.rectTransform;
        bandRt.anchorMin = new Vector2(0f, 0f);
        bandRt.anchorMax = new Vector2(1f, 0f);
        bandRt.pivot = new Vector2(0.5f, 0f);
        bandRt.offsetMin = new Vector2(0f, 0f);
        bandRt.offsetMax = new Vector2(0f, 300f);
        band.color = new Color(0.01f, 0.02f, 0.02f, 0.82f);

        // 顶部档案编号（和主菜单同一句）
        TextMeshProUGUI tag = NewText("Tag", transform, 15, new Color(0.86f, 0.92f, 0.90f, 0.62f), TextAlignmentOptions.Left);
        RectTransform tagRt = tag.rectTransform;
        tagRt.anchorMin = new Vector2(0f, 1f);
        tagRt.anchorMax = new Vector2(0f, 1f);
        tagRt.pivot = new Vector2(0f, 1f);
        tagRt.anchoredPosition = new Vector2(56f, -36f);
        tagRt.sizeDelta = new Vector2(560f, 26f);
        tag.text = "处置科 · 外勤记录 CT-09";

        speakerText = NewText("Speaker", transform, 26, Mint, TextAlignmentOptions.Left);
        RectTransform spRt = speakerText.rectTransform;
        spRt.anchorMin = new Vector2(0f, 0f);
        spRt.anchorMax = new Vector2(0f, 0f);
        spRt.pivot = new Vector2(0f, 0f);
        spRt.anchoredPosition = new Vector2(88f, 206f);
        spRt.sizeDelta = new Vector2(700f, 42f);

        bodyText = NewText("Body", transform, 27, Ink, TextAlignmentOptions.TopLeft);
        RectTransform bodyRt = bodyText.rectTransform;
        bodyRt.anchorMin = new Vector2(0f, 0f);
        bodyRt.anchorMax = new Vector2(1f, 0f);
        bodyRt.pivot = new Vector2(0.5f, 0f);
        bodyRt.offsetMin = new Vector2(88f, 88f);
        bodyRt.offsetMax = new Vector2(-88f, 188f);

        hintText = NewText("Hint", transform, 15, new Color(0.72f, 0.80f, 0.78f, 0.85f), TextAlignmentOptions.Right);
        RectTransform hintRt = hintText.rectTransform;
        hintRt.anchorMin = new Vector2(0f, 0f);
        hintRt.anchorMax = new Vector2(1f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.offsetMin = new Vector2(0f, 40f);
        hintRt.offsetMax = new Vector2(-88f, 74f);
        hintText.text = "点击任意处继续　·　Esc 跳过";

        // 跳过按钮（右上角）：剧情看过就看过，不该强迫每次新局都点一遍。
        Image skipBg = NewImage("Skip", transform, null);
        RectTransform skipRt = skipBg.rectTransform;
        skipRt.anchorMin = new Vector2(1f, 1f);
        skipRt.anchorMax = new Vector2(1f, 1f);
        skipRt.pivot = new Vector2(1f, 1f);
        skipRt.anchoredPosition = new Vector2(-40f, -28f);
        skipRt.sizeDelta = new Vector2(148f, 42f);
        skipBg.color = new Color(0.10f, 0.14f, 0.14f, 0.72f);

        Button skip = skipBg.gameObject.AddComponent<Button>();
        BrassPlate.Fit(skip);
        skip.onClick.AddListener(Finish);

        TextMeshProUGUI skipLabel = NewText("SkipLabel", skipBg.transform, 16, new Color(0.86f, 0.94f, 0.90f, 0.9f), TextAlignmentOptions.Center);
        RectTransform slRt = skipLabel.rectTransform;
        slRt.anchorMin = Vector2.zero;
        slRt.anchorMax = Vector2.one;
        slRt.offsetMin = Vector2.zero;
        slRt.offsetMax = Vector2.zero;
        skipLabel.text = "跳过序章";

        // 点整块背景推进（跳过按钮在它上面，先吃到点击）
        Button advance = bg.gameObject.AddComponent<Button>();
        advance.targetGraphic = bg;
        advance.onClick.AddListener(Advance);

        lines = LoadLines();
        index = 0;
        StartCoroutine(FadeIn());
        ShowLine(0);
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(t / 0.35f);
            yield return null;
        }
        group.alpha = 1f;
    }

    private void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) { Finish(); return; }
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) Advance();
#endif
    }

    private void Advance()
    {
        if (!canAdvance) return;

        // 正在打字 → 先把这一句放完；已经放完 → 下一句。
        if (typing)
        {
            if (typingRoutine != null) StopCoroutine(typingRoutine);
            typing = false;
            bodyText.text = lines[index].Text;
            hintText.text = "点击任意处继续　·　Esc 跳过";
            return;
        }

        index++;
        if (index >= lines.Count) { Finish(); return; }
        ShowLine(index);
    }

    private void ShowLine(int i)
    {
        Line line = lines[i];
        speakerText.text = string.IsNullOrEmpty(line.Speaker) ? "" : line.Speaker;

        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = StartCoroutine(TypeLine(line.Text));
    }

    private IEnumerator TypeLine(string text)
    {
        typing = true;
        canAdvance = false;
        bodyText.text = "";
        hintText.text = "";

        // 先等淡入跑完，不然第一句会跟黑屏一起出现
        yield return new WaitForSecondsRealtime(0.2f);
        canAdvance = true;

        int shown = 0;
        float acc = 0f;
        const float charsPerSecond = 38f;
        while (shown < text.Length)
        {
            acc += Time.unscaledDeltaTime * charsPerSecond;
            int add = Mathf.FloorToInt(acc);
            if (add > 0)
            {
                acc -= add;
                shown = Mathf.Min(text.Length, shown + add);
                bodyText.text = text.Substring(0, shown);
            }
            yield return null;
        }

        typing = false;
        hintText.text = "点击任意处继续　·　Esc 跳过";
    }

    private void Finish()
    {
        StopAllCoroutines();
        if (group != null) group.blocksRaycasts = false;
        if (onDone != null)
        {
            System.Action cb = onDone;
            onDone = null;
            cb();
        }
        Destroy(gameObject);
    }

    // ---------------- 台词 ----------------

    private static List<Line> LoadLines()
    {
        List<Line> result = new List<Line>();
        GameManager gm = GameManager.Instance;
        string role = gm != null ? gm.ClassName : "清道夫";
        TextAsset asset = Resources.Load<TextAsset>("Story/prologue");
        if (asset != null)
        {
            string[] raw = asset.text.Replace("十层夜班","末站夜班").Split(new[] { '\r', '\n' }, System.StringSplitOptions.None);
            for (int i = 0; i < raw.Length; i++)
            {
                string s = raw[i].Trim();
                if (s.Length == 0 || s.StartsWith("#")) continue;

                int bar = s.IndexOf('|');
                string speaker = bar > 0 ? s.Substring(0, bar).Trim() : "";
                string body = bar > 0 ? s.Substring(bar + 1).Trim() : s;
                if (body.Length == 0) continue;
                // 两位处置员各有一句应答，其他角色的台词共用。
                if ((speaker == "清道夫" || speaker == "解剖师") && speaker != role) continue;
                if (speaker == "旁白") speaker = "";
                result.Add(new Line { Speaker = speaker, Text = body });
            }
        }

        if (result.Count == 0)
        {
            result.Add(new Line { Speaker = "末站夜班", Text = "能来替我十分钟吗？我想上去看看雨。" });
            result.Add(new Line { Speaker = "", Text = "你刚走到一层，门里就敲了两下。" });
        }
        return result;
    }

    // ---------------- 小工具 ----------------

    private static TMP_FontAsset ResolveFont()
    {
        TMP_FontAsset f = TMP_Settings.defaultFontAsset;
        if (f != null) return f;
        TextMeshProUGUI any = Object.FindObjectOfType<TextMeshProUGUI>();
        return any != null ? any.font : null;
    }

    private Image NewImage(string name, Transform parent, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return img;
    }

    private TextMeshProUGUI NewText(string name, Transform parent, int size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.enableWordWrapping = true;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }
}

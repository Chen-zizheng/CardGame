using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 立绘的动画层。只有两件事：
/// 1) 贴图翻页——Resources/Art/EnemyAnim/{key}_sheet 是烘焙好的循环帧表。
///    帧表实际是 2048x1536 = 4 列 x 3 行、每格 512 的 12 帧方阵，敌人和玩家用的是同一套版式。
///    （之前玩家按 6x4/384 去切，2304 > 2048，切图直接失败，玩家待机动画从来没播过。）
/// 2) 受击反响——挤压 / 抖动 / 前倾 / 闪白 / 短顿。全部是"被触发才播"的一次性动作。
///
/// 注意：2026-12-08 把程序化的待机呼吸/摆头/上下浮整段删了。
/// 试玩结论是那套东西看起来像在抖，不像在呼吸，读不出重量。
/// 待机动作改走帧表差分（画出来的像素），别再往这里加正弦波。
/// 没有帧表的立绘就老老实实静止，别用程序形变假装它活着。
/// </summary>
public class ActorAnimator : MonoBehaviour
{
    private Image image;
    private RectTransform rt;
    private Sprite[] frames;
    private int index = -1;
    private float clock;
    private float fps = 7f;
    private Vector2 basePos;
    private bool groundAnchor;

    // 闪白层：复制一张同贴图的子 Image 盖在最上面，只改它的 alpha，不动原图的 color。
    private Image flash;
    private float flashA;
    private float flashDur = 0.12f;

    // 换帧过渡：把上一帧盖在上面淡出，切帧不再是"啪"地一下换人。
    private Image cross;
    private float crossA;
    private float crossDur = 0.09f;

    // 残影：出手时在身后留 1~2 张半透明的旧帧，补出"挥过去"的速度感。
    private class Ghost
    {
        public Image img;
        public float t;
        public float dur;
        public float startA;
        public Vector2 pos;
    }
    private readonly List<Ghost> ghosts = new List<Ghost>();

    // 顿住：这段时间里 dt 按 0 走，挤压/抖动/翻页全部停住（时间本身不停，别的敌人照常动）。
    private float freezeT = 99f;
    private float freezeDur = 0f;

    // ---- 立绘差分 ----
    // 约定：Resources/Art/Player/{key}_{variant} 是一张和待机同画布、同机位、同比例的单图。
    // 换图只换 sprite，不做任何位移/缩放/旋转 —— 动作全部由画出来的像素承担。
    // 文件不存在就什么都不做（敌人和还没出差的角色走原样）。
    private string variantKey;
    private Sprite idleSprite;
    private Dictionary<string, Sprite> variantCache = new Dictionary<string, Sprite>();
    private bool variantOn;
    private float variantT;
    private float variantHold;

    // ---- 三帧攻击 ----
    // 2026-12-11 用户要求"真正的三帧连贯动作"：起手 → 出手 → 收势。
    // attack1/2/3 三张图必须同画布同机位（安装脚本用同一个缩放系数对齐），
    // 播完自动回待机；缺任何一张就退回单张 attack。
    private Sprite[] seq;
    private float[] seqHold;
    private int seqIndex;
    private float seqT;
    private bool seqOn;

    private float punchAmp, punchDur, punchT = 99f;
    private float shakeAmp, shakeDur, shakeT = 99f;
    private float leanAmp, leanDur, leanT = 99f;   // 出牌前倾（角度，度）
    // 出手位移：整张图朝左（玩家那侧）冲出去再缓回。敌人的"攻击"以前只有红块和飘字，
    // 立绘站着不动，读不出"它打过来了"—— 这一层就是补这个动作。
    private float lungeAmp, lungeDur, lungeT = 99f;

    /// <summary>softFallback：差分读不到时只闪白、不做挤压抖动。
    /// 玩家立绘用这个 —— 用户明确要求"别抖"，宁可什么都不动也不要整图震一下。</summary>
    public static void Attach(Image img, string key, int cell, int cols, int rows, float fps,
        bool softFallback = false, bool loadFrames = true)
    {
        if (img == null) return;
        ActorAnimator a = img.gameObject.AddComponent<ActorAnimator>();
        a.Init(img, key, cell, cols, rows, fps, softFallback, loadFrames);
    }

    private bool softFallback;

    private void Init(Image img, string key, int cell, int cols, int rows, float fpsIn, bool softFallbackIn, bool loadFramesIn)
    {
        softFallback = softFallbackIn;
        fps = fpsIn > 0f ? fpsIn : 7f;
        image = img;
        rt = img.rectTransform;
        basePos = rt.anchoredPosition;
        groundAnchor = true;
        variantKey = key;
        idleSprite = img.sprite;
        // 2026-12-08 实机踩坑：玩家角色没有帧表这套了（改走差分图），但 Resources/Art/EnemyAnim 里
        // 还留着 jiepou_sheet.png 这种旧画风的 12 帧帧表 —— 一旦被当成帧表加载，Init 会立刻
        // 用第 0 帧覆盖刚换上的新战斗立绘，外面看起来就是"换了新图但战斗里还是旧图"。
        // 玩家传 loadFrames=false，永远只用那张整图立绘 + 差分。
        frames = loadFramesIn ? LoadFrames(key, cell, cols, rows) : null;
        if (frames != null) { index = 0; img.sprite = frames[0]; }
        CreateCross();
        CreateFlash();
    }

    /// <summary>播一张立绘差分，停留 hold 秒后自动回待机。没有这张图就返回 false，游戏照常跑。</summary>
    public bool PlayVariant(string name, float hold)
    {
        if (image == null || string.IsNullOrEmpty(name)) return false;

        Sprite s = LoadVariant(name);
        // 2026-12-08 临时：skill 差分还没画，先用 attack 的姿势兜着，免得技能牌出牌没反应。
        if (s == null && name == "skill") s = LoadVariant("attack");
        if (s == null) return false;

        seqOn = false;
        CrossFade(s, 0.55f, 0.10f);
        image.sprite = s;
        if (flash != null) flash.sprite = s;
        variantOn = true;
        variantT = 0f;
        variantHold = Mathf.Max(0.05f, hold);
        return true;
    }

    /// <summary>播三帧攻击：起手(attack1) → 出手(attack2) → 收势(attack3)。
    /// 三张图缺一张就退回单张 attack，不会把战斗卡住。</summary>
    public bool PlayAttack(float hold)
    {
        if (image == null) return false;

        Sprite a1 = LoadVariant("attack1");
        Sprite a2 = LoadVariant("attack2");
        Sprite a3 = LoadVariant("attack3");
        if (a1 == null || a2 == null || a3 == null) return PlayVariant("attack", hold);

        seq = new[] { a1, a2, a3 };
        // 清道夫蓄力后整步前冲，解剖师的出手更快，定势略长。
        bool quick = variantKey == "jiepou";
        seqHold = new[] { hold * (quick ? .16f : .23f), hold * (quick ? .36f : .29f), hold * .48f };
        seqIndex = 0;
        seqT = 0f;
        seqOn = true;
        variantOn = false;
        CrossFade(seq[0], 0.60f, 0.07f);
        image.sprite = seq[0];
        if (flash != null) flash.sprite = seq[0];
        LungeForward(quick ? 108f : 158f, hold);
        return true;
    }

    /// <summary>立刻回到待机（打断差分）。</summary>
    public void ResetIdle()
    {
        if (image == null) return;
        variantOn = false;
        Sprite back = frames != null ? frames[Mathf.Clamp(index, 0, frames.Length - 1)] : idleSprite;
        CrossFade(back, 0.50f, 0.12f);
        image.sprite = back;
        if (flash != null && image.sprite != null) flash.sprite = image.sprite;
    }

    /// <summary>差分能不能读到（给自检用，不打日志）。</summary>
    public bool CanLoadVariant(string name) { return LoadVariant(name) != null; }

    /// <summary>当前挂的差分前缀（qingdao / jiepou ...），自检用。</summary>
    public string VariantKey { get { return variantKey; } }

    /// <summary>待机那张图，自检用。</summary>
    public Sprite IdleSprite { get { return idleSprite; } }

    /// <summary>只闪白、不换姿势。回血/被治疗走这条，不能借用受击差分。</summary>
    public void FlashOnly(float alpha, float seconds) { FlashWhite(alpha, seconds); }

    private Sprite LoadVariant(string name)
    {
        if (string.IsNullOrEmpty(variantKey)) return null;
        Sprite s;
        if (variantCache.TryGetValue(name, out s)) return s;

        // 三级保底（2026-12-08 实机踩坑：手写 .meta 的 GUID 不合法，Unity 直接忽略整张图）：
        // 1) Resources 里的 Sprite（正常情况）
        // 2) Resources 里的 Texture2D，运行时自己切
        // 3) StreamingAssets/Diffs/{key}_{variant}.png，直接读字节建贴图 —— 不经过 Unity 导入，
        //    美术图临时换、导入设置坏掉时也不会静默失效。
        string path = "Art/Player/" + variantKey + "_" + name;
        s = Resources.Load<Sprite>(path);
        if (s == null)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null && tex.width > 0 && tex.height > 0)
            {
                s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                if (s != null) s.name = variantKey + "_" + name;
            }
        }
        if (s == null)
        {
            s = LoadSpriteFromStreamingAssets(variantKey + "_" + name);
        }

        variantCache[name] = s;
        if (s == null)
        {
            Debug.LogWarning("[ActorAnimator] 差分缺失：" + path + "（跳过，不影响战斗）");
            return null;
        }
        // 差分的画布必须和待机一致，不然换图会跳比例。这里只报警，不改尺寸。
        if (idleSprite != null && idleSprite.rect.height > 0f && s.rect.height > 0f)
        {
            float a0 = idleSprite.rect.width / idleSprite.rect.height;
            float a1 = s.rect.width / s.rect.height;
            if (Mathf.Abs(a0 - a1) > 0.015f)
                Debug.LogWarning(string.Format(
                    "[ActorAnimator] 差分 {0} 宽高比 {1:F3} ≠ 待机 {2:F3}，换图会有缩放跳变",
                    name, a1, a0));
        }
        return s;
    }

    /// <summary>从 StreamingAssets/Diffs/ 直接读 PNG 建 Sprite（不依赖 Unity 导入）。</summary>
    private static Sprite LoadSpriteFromStreamingAssets(string file)
    {
        try
        {
            string dir = System.IO.Path.Combine(Application.streamingAssetsPath, "Diffs");
            string path = System.IO.Path.Combine(dir, file + ".png");
            if (!System.IO.File.Exists(path)) return null;
            byte[] bytes = System.IO.File.ReadAllBytes(path);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) return null;
            Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            if (s != null) s.name = file;
            return s;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[ActorAnimator] StreamingAssets 读图失败：" + file + " / " + e.Message);
            return null;
        }
    }

    /// <summary>受击：挤压 + 抖动 + 闪白 + 短顿（strong = 掉血的实打，false 用于格挡/增益）。
    /// 2026-12-08 差分：有 "hit" 立绘的角色改成"换差分 + 闪白"，不再挤压/抖动（用户要求立绘会变、不要抖）。</summary>
    public bool PlayHit(bool strong = true)
    {
        if (PlayVariant("hit", strong ? 0.30f : 0.22f))
        {
            FlashWhite(strong ? 0.60f : 0.34f, strong ? 0.12f : 0.09f);
            return true;
        }
        // 玩家：差分缺失时只闪白。整图挤压+抖动被用户否过两次，不再作为兜底。
        if (softFallback)
        {
            FlashWhite(strong ? 0.55f : 0.30f, strong ? 0.13f : 0.10f);
            return false;
        }
        Punch(strong ? 0.13f : 0.07f, strong ? 0.30f : 0.20f);
        Shake(strong ? 9f : 5f, strong ? 0.30f : 0.20f);
        FlashWhite(strong ? 0.55f : 0.30f, strong ? 0.13f : 0.10f);
        if (strong) Freeze(0.06f);
        return false;
    }

    /// <summary>受击挤压。</summary>
    public void Punch(float amount, float seconds) { punchAmp = amount; punchDur = Mathf.Max(0.01f, seconds); punchT = 0f; }

    /// <summary>受击抖动（像素）。</summary>
    public void Shake(float pixels, float seconds) { shakeAmp = pixels; shakeDur = Mathf.Max(0.01f, seconds); shakeT = 0f; }

    /// <summary>出牌时的一次前倾/后仰（角度，正数往前压）。</summary>
    public void Lean(float degrees, float seconds) { leanAmp = degrees; leanDur = Mathf.Max(0.01f, seconds); leanT = 0f; }

    /// <summary>出手：整张图朝左冲出去再缓回（像素）。敌人打玩家时用。</summary>
    public void Lunge(float pixels, float seconds) { lungeAmp = -pixels; lungeDur = Mathf.Max(0.01f, seconds); lungeT = 0f; }

    /// <summary>出手：整张图朝右顶出去（玩家朝敌人那侧冲）。</summary>
    public void LungeForward(float pixels, float seconds) { lungeAmp = pixels; lungeDur = Mathf.Max(0.01f, seconds); lungeT = 0f; }

    /// <summary>闪白一次。alpha 0~1。</summary>
    public void FlashWhite(float alpha, float seconds) { flashA = Mathf.Clamp01(alpha); flashDur = Mathf.Max(0.01f, seconds); }

    /// <summary>原地顿住一段时间（不冻结游戏时间）。</summary>
    public void Freeze(float seconds) { freezeDur = Mathf.Max(0f, seconds); freezeT = 0f; }

    private void CreateFlash()
    {
        if (flash != null) return;
        GameObject go = new GameObject("HitFlash", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        RectTransform crt = go.GetComponent<RectTransform>();
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = Vector2.one;
        crt.offsetMin = Vector2.zero;
        crt.offsetMax = Vector2.zero;
        flash = go.GetComponent<Image>();
        flash.raycastTarget = false;
        flash.preserveAspect = true;
        flash.type = Image.Type.Simple;
        flash.sprite = image != null ? image.sprite : null;
        flash.color = new Color(1f, 1f, 1f, 0f);
    }

    private void CreateCross()
    {
        GameObject go = new GameObject("FrameCross", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        RectTransform crt = go.GetComponent<RectTransform>();
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = Vector2.one;
        crt.offsetMin = Vector2.zero;
        crt.offsetMax = Vector2.zero;
        cross = go.GetComponent<Image>();
        cross.raycastTarget = false;
        cross.preserveAspect = true;
        cross.type = Image.Type.Simple;
        cross.color = new Color(1f, 1f, 1f, 0f);
    }

    /// <summary>把当前这一帧垫在下一次换图的下面淡出：切帧变成一小段叠化，不再"啪"地换人。</summary>
    private void CrossFade(Sprite next, float alpha, float seconds)
    {
        if (cross == null || image == null || next == null) return;
        if (image.sprite == null || ReferenceEquals(next, image.sprite)) return;
        cross.sprite = image.sprite;
        crossA = Mathf.Clamp01(alpha);
        crossDur = Mathf.Max(0.02f, seconds);
    }

    /// <summary>身后留一张半透明旧帧。offsetX 为横向偏移，玩家朝右所以拖影往左。</summary>
    private void SpawnGhost(Sprite s, float offsetX, float alpha)
    {
        if (s == null || rt == null || rt.parent == null) return;
        GameObject go = new GameObject("AttackGhost", typeof(RectTransform), typeof(Image));
        RectTransform grt = go.GetComponent<RectTransform>();
        grt.SetParent(rt.parent, false);
        grt.anchorMin = rt.anchorMin;
        grt.anchorMax = rt.anchorMax;
        grt.pivot = rt.pivot;
        grt.sizeDelta = rt.sizeDelta;
        grt.localRotation = rt.localRotation;
        grt.localScale = rt.localScale;
        grt.anchoredPosition = rt.anchoredPosition + new Vector2(offsetX, 0f);
        Image gi = go.GetComponent<Image>();
        gi.sprite = s;
        gi.preserveAspect = true;
        gi.raycastTarget = false;
        gi.type = Image.Type.Simple;
        gi.color = new Color(0.74f, 0.98f, 0.94f, alpha);
        go.transform.SetSiblingIndex(Mathf.Max(0, rt.GetSiblingIndex()));
        Ghost g = new Ghost();
        g.img = gi;
        g.t = 0f;
        g.dur = 0.18f;
        g.startA = alpha;
        g.pos = grt.anchoredPosition;
        ghosts.Add(g);
    }

    private static Sprite[] LoadFrames(string key, int cell, int cols, int rows)
    {
        if (string.IsNullOrEmpty(key) || cell <= 0 || cols <= 0 || rows <= 0) return null;
        Texture2D sheet = Resources.Load<Texture2D>("Art/EnemyAnim/" + key + "_sheet");
        if (sheet == null) return null;
        if (sheet.width < cell * cols || sheet.height < cell * rows)
        {
            // 这条以前是静默失败，玩家立绘因此两三年没动过。以后再对不上要喊出来。
            Debug.LogWarning(string.Format(
                "[ActorAnimator] 帧表 {0}_sheet 是 {1}x{2}，切不过 {3}x{4} 格 x {5}px，动画跳过",
                key, sheet.width, sheet.height, cols, rows, cell));
            return null;
        }

        List<Sprite> list = new List<Sprite>(cols * rows);
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                // Sprite 的 rect 以左下角为原点，而 sheet 是从上往下排的
                Rect rect = new Rect(c * cell, sheet.height - (r + 1) * cell, cell, cell);
                Sprite s = Sprite.Create(sheet, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                if (s != null) list.Add(s);
            }
        }
        return list.Count > 1 ? list.ToArray() : null;
    }

    // Hit stop is local to this actor. A simultaneous strike keeps its attack pose.
    float poseLeft, recoilT = 1f, recoil;
    public void HoldPose(float duration)
    {
        if (seqOn && seqIndex == 0)
        {
            // A long rendering frame can cross the wind-up and contact together.
            seqT = seqHold[0];
            lungeT = lungeDur * .34f;
        }
        poseLeft = Mathf.Max(poseLeft,duration);
    }

    public void Contact(float pixels, float pause, bool heavy)
    {
        if (softFallback && !seqOn && !variantOn) PlayVariant("hit",heavy ? .26f : .19f);
        FlashWhite(heavy ? .66f : .45f,heavy ? .16f : .13f);
        if (!LivingLayer.Enabled) return;
        recoil = pixels;
        recoilT = 0;
        HoldPose(pause);
    }

    private void Update()
    {
        if (image == null || rt == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (poseLeft > 0)
        {
            float used = Mathf.Min(dt,poseLeft);
            poseLeft -= used;
            dt -= used;
        }
        float dtw = dt;
        if (freezeT < freezeDur)
        {
            freezeT += dt;
            dtw = 0f;   // 顿住：翻页停在当前这一帧，受击挤压照常走
        }

        // ---- 0a. 三帧攻击 ----
        if (seqOn)
        {
            seqT += dt;
            if (seqT >= seqHold[seqIndex])
            {
                seqT -= seqHold[seqIndex];
                seqIndex++;
                if (seqIndex >= seq.Length)
                {
                    seqOn = false;
                    ResetIdle();
                }
                else
                {
                    // 突刺那一帧留两道残影，收势再留一道淡的：眼睛看到的是"挥过去的一道"，不是三张图。
                    SpawnGhost(image.sprite, seqIndex == 1 ? -30f : -18f, seqIndex == 1 ? 0.30f : 0.18f);
                    if (seqIndex == 2) SpawnGhost(seq[1], -52f, 0.14f);
                    CrossFade(seq[seqIndex], seqIndex == 1 ? 0.35f : 0.42f, seqIndex == 1 ? 0.032f : 0.06f);
                    image.sprite = seq[seqIndex];
                    if (flash != null) flash.sprite = seq[seqIndex];
                }
            }
        }

        // ---- 0. 差分停留 ----
        if (variantOn)
        {
            variantT += dt;
            if (variantT >= variantHold) ResetIdle();
        }

        // ---- 1. 翻页 ----
        if (frames != null && dtw > 0f && !variantOn && !seqOn)
        {
            clock += dtw * fps;
            int next = (int)clock % frames.Length;
            if (next != index)
            {
                index = next;
                image.sprite = frames[index];
                if (flash != null) flash.sprite = frames[index];
            }
        }

        // ---- 2. 受击形变。没被触发时缩放恒等于 1，待机一律静止 ----
        float sx = 1f, sy = 1f;
        if (punchT < punchDur)
        {
            punchT += dt;
            float k = Mathf.Clamp01(1f - punchT / punchDur);
            float e = Mathf.Sin(punchT * Mathf.PI * 7f) * k * k;
            sx *= 1f + punchAmp * e;
            sy *= 1f + punchAmp * e;
        }
        float extraRot = 0f;
        if (leanT < leanDur)
        {
            leanT += dt;
            float u = Mathf.Clamp01(leanT / leanDur);
            float k = 1f - u;
            extraRot += leanAmp * Mathf.Sin(u * Mathf.PI) * k;
        }
        rt.localScale = new Vector3(sx, sy, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, extraRot);

        // 缩放是绕中心做的，所以竖着压扁时下沿会往下跑、拉高时下沿会往上跑。
        // 站在地上的角色要补回这一半位移，脚才踩得住地面（不然像在原地飘）。
        float h = rt.rect.height;
        float keepFeet = groundAnchor ? h * (sy - 1f) * 0.5f : 0f;
        float shx = 0f, shy = 0f;
        if (shakeT < shakeDur)
        {
            shakeT += dt;
            float k = Mathf.Clamp01(1f - shakeT / shakeDur);
            shx = shakeAmp * k * k * Mathf.Sin(shakeT * 92f);
            shy = shakeAmp * 0.45f * k * k * Mathf.Sin(shakeT * 71f + 1.2f);
        }
        // 出手位移：前 30% 时间冲到位，剩下按余弦缓回（像猛地一撞再收住）。
        float lx = 0f;
        if (lungeT < lungeDur)
        {
            lungeT += dt;
            float u = Mathf.Clamp01(lungeT / lungeDur);
            float e;
            if (lungeAmp < 0f)
                e = u < .27f ? Mathf.SmoothStep(0f, 1f, u / .27f) : Mathf.SmoothStep(1f, 0f, (u - .27f) / .73f);
            else
            {
                float wind = variantKey == "jiepou" ? .10f : .16f;
                if (u < wind) e = Mathf.SmoothStep(0f, -.10f, u / wind);
                else if (u < wind + .17f) e = Mathf.SmoothStep(-.10f, 1f, (u - wind) / .17f);
                else e = Mathf.SmoothStep(1f, 0f, (u - .45f) / .55f);
            }
            lx = lungeAmp * e;
        }

        // 只有浮游生物离地。受击、突进及停帧期间保持动作读得清。
        if (variantKey == "seraph" || variantKey == "owl" || variantKey == "angler" || variantKey == "moth" || variantKey == "lord" || variantKey == "eel")
        {
            float phase = Time.time * (variantKey == "moth" ? 2.45f : 1.65f);
            shy += 23f + Mathf.Sin(phase) * 12f;
            shx += Mathf.Sin(phase * .5f) * 8f;
        }
        if (recoilT < 1f)
        {
            recoilT = Mathf.Min(1f,recoilT+dt/.24f);
            shx += recoil * (recoilT < .21f ? Mathf.SmoothStep(0,1,recoilT/.21f)
                : Mathf.SmoothStep(1,0,(recoilT-.21f)/.79f));
        }
        rt.anchoredPosition = basePos + new Vector2(shx + lx, keepFeet + shy);

        // ---- 3b. 残影淡出 ----
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            Ghost g = ghosts[i];
            g.t += dt;
            float u = Mathf.Clamp01(g.t / g.dur);
            Color gc = g.img.color;
            gc.a = g.startA * (1f - u) * (1f - u);
            g.img.color = gc;
            g.img.rectTransform.anchoredPosition = g.pos + new Vector2(-34f * u, 0f);
            if (u >= 1f)
            {
                Destroy(g.img.gameObject);
                ghosts.RemoveAt(i);
            }
        }

        // ---- 4. 闪白 ----
        if (flash != null)
        {
            if (flashA > 0f)
            {
                flashA = Mathf.Max(0f, flashA - dt / flashDur);
                Color c = flash.color;
                c.a = flashA;
                flash.color = c;
            }
        }
        if (cross != null && crossA > 0f)
        {
            crossA = Mathf.Max(0f, crossA - dt / crossDur);
            Color cc = cross.color;
            cc.a = crossA;
            cross.color = cc;
        }
    }
}

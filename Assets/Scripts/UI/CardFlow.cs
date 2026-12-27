using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 2026-12-11 反馈「卡牌的水没有流动」。
// 24 张卡面原本只装了生成时的第 0 帧（水是静的），batch 里其实已经有 3 帧。
// 这里做一个极轻的 3 帧轮播：只换画面底图，不碰文字/费用/类型色条，
// 手牌、奖励、商店、牌库共用。帧间隔 0.42s，三帧循环约 1.26s 一轮，
// 看起来像液体在玻璃后面缓慢晃，而不是 GIF 那种快放。
public class CardFlow : MonoBehaviour
{
    private const float FrameTime = 0.42f;

    private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();

    private Image target;
    private Sprite[] frames;
    private int index;
    private float timer;

    public static void Bind(Image target, string cardId, Sprite baseSprite)
    {
        if (target == null) return;

        CardFlow flow = target.GetComponent<CardFlow>();
        if (flow == null) flow = target.gameObject.AddComponent<CardFlow>();
        flow.Setup(target, CardId(cardId), baseSprite);
    }

    // 强化牌 id 带后缀（basic+），贴图仍然是 basic。
    private static string CardId(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        int plus = id.IndexOf('+');
        return plus > 0 ? id.Substring(0, plus) : id;
    }

    private static Sprite[] Frames(string baseId, Sprite baseSprite)
    {
        if (string.IsNullOrEmpty(baseId)) return null;

        Sprite[] cached;
        if (Cache.TryGetValue(baseId, out cached)) return cached;

        Sprite f0 = baseSprite != null ? baseSprite : Resources.Load<Sprite>("Art/Cards/" + baseId);
        if(baseId=="sweep")return Cache[baseId]=new[]{f0};
        Sprite f1 = Resources.Load<Sprite>("Art/Cards/flow/" + baseId + "_1");
        Sprite f2 = Resources.Load<Sprite>("Art/Cards/flow/" + baseId + "_2");
        cached = (f1 != null && f2 != null) ? new[] { f0, f1, f2 } : new[] { f0 };
        Cache[baseId] = cached;
        return cached;
    }

    private void Setup(Image img, string baseId, Sprite baseSprite)
    {
        target = img;
        frames = Frames(baseId, baseSprite);
        index = 0;
        timer = 0f;
        if (frames != null && frames.Length > 0 && frames[0] != null) target.sprite = frames[0];
    }

    private void Update()
    {
        if (target == null || frames == null || frames.Length < 2) return;

        timer += Time.unscaledDeltaTime;
        if (timer < FrameTime) return;
        timer -= FrameTime;

        index = (index + 1) % frames.Length;
        if (frames[index] != null) target.sprite = frames[index];
    }
}

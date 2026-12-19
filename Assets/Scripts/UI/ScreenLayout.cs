using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class ScreenLayout
{
    public static void ApplyReward(Canvas canvas, Transform cardGridParent, Button skipButton)
    {
        if (canvas == null) return;

        HideLegacyTexts(canvas.transform, "请选择一张卡牌");
        if (cardGridParent != null) cardGridParent.gameObject.SetActive(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);
    }

    private static void HideLegacyTexts(Transform root, string keyword)
    {
        TextMeshProUGUI[] texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null || string.IsNullOrEmpty(texts[i].text)) continue;
            if (texts[i].text.Contains(keyword)) texts[i].gameObject.SetActive(false);
        }
    }
}

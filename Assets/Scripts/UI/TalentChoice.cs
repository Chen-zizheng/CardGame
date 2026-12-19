using System.Collections.Generic;
using CardCombat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 天赋二选一的弹窗。
///
/// 挂在地图场景上：每打完第 3 / 6 / 9 层回到地图，如果还有天赋位没选，
/// 就先把这张盖上来（Modal，必须选一张才能继续走）。
///
/// 全部运行时建：编辑器起不来（团结引擎 140063），场景文件不能改，
/// 所以跟 PauseMenu、主菜单的"继续游戏"一样，用代码搭。
/// </summary>
public class TalentChoice : MonoBehaviour
{
    private static TalentChoice _instance;

    private RectTransform _panel;
    private RectTransform _optionRoot;
    private TextMeshProUGUI _sub;

    /// <summary>地图生成完之后调一次。没有待选天赋就什么都不做。</summary>
    public static void TryShow()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || _instance != null) return;
        if (gm.PendingTalents() <= 0) return;

        Canvas canvas = FindCanvas();
        if (canvas == null) return;

        GameObject go = new GameObject("TalentChoice", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        _instance = go.AddComponent<TalentChoice>();
        _instance.Build(rt);
    }

    private static Canvas FindCanvas()
    {
        Canvas[] all = Object.FindObjectsOfType<Canvas>();
        Canvas fallback = null;
        for (int i = 0; i < all.Length; i++)
        {
            Canvas c = all[i];
            if (c == null) continue;
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            if (fallback == null || c.sortingOrder > fallback.sortingOrder) fallback = c;
        }
        return fallback;
    }

    private void Build(RectTransform root)
    {
        StoryChoice.Scene(root,"clockwork");
        var c=Vector2.one*.5f;
        _panel=StoryChoice.Group(root,"Instincts",394,0,836,780);
        UiSkin.CreateText(_panel,"Kicker","钟 表 室     /     本 能",c,c,new Vector2(0,356),new Vector2(720,37),20,
            new Color32(246,199,127,255));
        UiSkin.CreateText(_panel,"Title","选择一项本能",c,c,new Vector2(0,283),new Vector2(756,85),55,UiSkin.Ink);
        _sub=UiSkin.CreateText(_panel,"Sub","",c,c,new Vector2(0,213),new Vector2(780,43),23,UiSkin.Mint);
        StoryChoice.Rule(_panel,145,774);
        _optionRoot=StoryChoice.Group(_panel,"Options",0,-104,836,480);
        Rebuild();
    }

    private void Rebuild()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) { Close(); return; }
        if (gm.PendingTalents() <= 0) { Close(); return; }

        for (int i = _optionRoot.childCount - 1; i >= 0; i--)
            Destroy(_optionRoot.GetChild(i).gameObject);


        int owner = OwnerOf(gm);
        if (_sub != null)
        {
            _sub.text = "本次值班期间持续生效" + (gm.PendingTalents()>1?"    /    还可选 "+gm.PendingTalents()+" 次":"");
        }

        List<string> offers = TalentLibrary.RollChoices(owner, gm.talents,
            new SeededRandom(System.Environment.TickCount), 2);
        if (offers.Count == 0) { Close(); return; }

        float step = 406f;
        float startX = -(offers.Count - 1) * step * 0.5f;
        for (int i = 0; i < offers.Count; i++)
        {
            string id = offers[i];
            TalentDef def = TalentLibrary.Get(id);
            if (def == null) continue;
            BuildOption(def, startX + i * step);
        }
    }

    private void BuildOption(TalentDef def, float x)
    {
        var b=StoryChoice.Watch(_optionRoot,def,x);
        b.onClick.AddListener(()=>{
            if(!b.isActiveAndEnabled||PauseMenu.IsOpen)return;
            foreach(Button old in _optionRoot.GetComponentsInChildren<Button>())old.gameObject.SetActive(false);
            BattleAudio.Ensure().Play("ui_confirm",.84f);
            Pick(def.Id);
        });
    }

    /// <summary>这一局是谁（0 清道夫 / 1 解剖师），本能按角色分池。</summary>
    private static int OwnerOf(GameManager gm)
    {
        if (gm == null || gm.currentCharacter == null) return TalentLibrary.Sweeper;
        return gm.currentCharacter.passiveSkill == PassiveSkillType.Dissector_Tempo
            ? TalentLibrary.Dissector : TalentLibrary.Sweeper;
    }

    private void Pick(string id)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) { Close(); return; }

        if (!gm.AddTalent(id)) { Close(); return; }

        SaveSystem.Save();
        Debug.Log("[天赋] 拿到「" + id + "」，本局共 " + gm.talents.Count + " 条");

        if (gm.PendingTalents() > 0) Rebuild();
        else Close();
    }

    private void Close()
    {
        _instance = null;
        Destroy(gameObject);
    }

    void LateUpdate()
    {
        if(!_panel)return;
        var size=((RectTransform)transform).rect.size;
        float scale=Mathf.Min(1,size.x/1770f,size.y/872f);
        _panel.anchoredPosition=new Vector2(394*scale,0);
        _panel.localScale=Vector3.one*scale;
    }
}

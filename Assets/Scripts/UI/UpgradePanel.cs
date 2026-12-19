using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using System.Collections.Generic;
using static SalvageLayout;

// Both services operate on an exact deck index. Selecting a card is reversible.
public sealed class UpgradePanel : MonoBehaviour
{
    internal static GameObject Open(Transform canvas,bool enhance,int cost,System.Action<GameObject,int,CardData> commit)
    {
        var shade=UiSkin.CreatePanel(canvas,"Workbench",new Color(.01f,.04f,.05f,.75f));
        shade.raycastTarget=true;
        var ui=shade.gameObject.AddComponent<UpgradePanel>();
        ui.Build(enhance,cost,commit);
        return shade.gameObject;
    }

    System.Action refresh;
    internal void SyncFunds()=>refresh?.Invoke();
    void Build(bool enhance,int cost,System.Action<GameObject,int,CardData> commit)
    {
        var gm=GameManager.Instance;
        var page=Surface(transform,"Tools");
        var p=Box(page,"Table",0,0,1560,911);
        InstrumentFace.Add(p,InstrumentFace.Style.Readout,Green);
        Label(p,"Title",enhance?"工作台    /    强化卡牌":"回收箱    /    移除卡牌",-411,382,637,73,37,Gold,TextAlignmentOptions.Left);
        var policy=Label(p,"Cost",cost==0?"免费整备    ·    不消耗补给点":
            "追加整备    ·    支付 "+cost+" 点    ·    余 "+(gm.currentGold-cost)+" 点",351,383,736,55,24,Green,TextAlignmentOptions.Right);
        Rail(p,0,327,1455,Brass);
        Plate(p,"Divider",142,-34,1,642,Brass);
        var clip=Plate(p,"BenchScroll",-294,-6,831,591,Color.clear);
        clip.raycastTarget=true;
        clip.gameObject.AddComponent<RectMask2D>();
        var scroll=clip.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal=false;
        scroll.scrollSensitivity=82;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.viewport=clip.rectTransform;
        var content=Box(clip.transform,"Inventory",0,0,831,Mathf.Max(591,(gm.playerDeck.Count+3)/4*288+8));
        content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
        scroll.content=content;
        var preview=Box(p,"Preview",430,113,548,337);
        var text=Label(p,"Result","",430,-105,522,126,24,UiSkin.Ink);
        var cancel=Key(p,"CancelWork","返回休息室",430,-364,344,61,23);
        cancel.onClick.AddListener(()=>CampfireController.Dismiss());
        var ok=Key(p,"AcceptWork",enhance?"确认强化":"确认移除",430,-264,344,73,25);
        UiSkin.StyleButton(ok,25,enhance?Gold:new Color32(255,157,129,255),Gold,Deep);
        ok.interactable=false;
        int selected=-1;
        refresh=()=>{
            int remaining=gm.currentGold-cost;
            ok.interactable=selected>=0 && remaining>=0;
            if(cost>0)policy.text=remaining<0?"还差 "+(-remaining)+" 点    ·    按 M 打开股市":
                "追加整备    ·    支付 "+cost+" 点    ·    余 "+remaining+" 点";
        };
        CardData original=null;
        FiledCard pinned=null;
        void Inspect(FiledCard picked,int index)
        {
            if(pinned)pinned.Pin(false);
            pinned=picked;
            pinned.Pin(true);
            selected=index;
            original=gm.playerDeck[index];
            var def=DeckNotes.Resolve(original);
            foreach(Transform child in preview){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            void Example(CardDef d,float x)
            {
                var sample=FiledCard.Add(preview,d,1.22f);
                sample.Face.anchoredPosition=new Vector2(x,0);
                sample.GetComponent<CanvasGroup>().blocksRaycasts=false;
            }
            if(enhance)
            {
                Example(def,-145);
                Example(CardLibrary.GetUpgraded(def.Id),145);
                Label(preview,"Arrow","→",0,0,59,80,40,Gold);
                text.text=PreviewText(def.Id);
            }
            else
            {
                Example(def,0);
                int n=DeckNotes.Count(gm,c=>c.Id==def.Id);
                text.text="移除一张「"+def.Name+"」后，这种牌还剩 "+(n-1)+" 张。\n牌组  "+gm.playerDeck.Count+"  →  "+(gm.playerDeck.Count-1)+" 张";
            }
            SyncFunds();
        }
        ok.onClick.AddListener(()=>{if(selected>=0)commit(gameObject,selected,original);});
        for(int i=0;i<gm.playerDeck.Count;i++)
        {
            int index=i;
            var def=DeckNotes.Resolve(gm.playerDeck[i]);
            if(def==null)continue;
            var print=FiledCard.Add(content,def,1.08f);
            print.name="WorkCard"+i;
            print.Face.anchorMin=print.Face.anchorMax=new Vector2(.5f,1);
            print.Face.anchoredPosition=new Vector2((i%4-1.5f)*202,-148-(i/4)*288);
            bool selectable=enhance?!CardLibrary.IsUpgraded(def.Id):gm.playerDeck.Count>1;
            print.Button.interactable=selectable;
            if(!selectable){print.GetComponent<CanvasGroup>().alpha=.47f;continue;}
            print.Button.onClick.AddListener(()=>Inspect(print,index));
        }
        text.text=enhance?"选择左侧一张未强化的牌，查看强化前后效果。":"选择左侧一张牌，确认后从本局牌组中移除。";
        var icon=Plate(preview,"Station",0,0,147,147,Gold);
        icon.sprite=UiSkin.LoadSprite(enhance?"Art/Relics/gloves":"Art/Relics/bucket");
        icon.preserveAspect=true;
        Label(p,"ScrollGuide","共 "+gm.playerDeck.Count+" 张"+(gm.playerDeck.Count>8?"     ·     滚轮或拖动查看更多":""),-299,-375,709,55,22,Grey);
    }

    private static string PreviewText(string id)
    {
        CardDef a = CardLibrary.Get(id);
        CardDef b = CardLibrary.GetUpgraded(id);
        if (a == null || b == null) return "";

        string special = CardLibrary.TimeUpgrade(id);
        if (special != null) return special;
        List<string> parts = new List<string>();
        if (b.Damage != a.Damage)
        {
            parts.Add(a.HitsPerTick > 0
                ? "每格伤害 " + a.Damage + " → " + b.Damage
                : "伤害 " + a.Damage + " → " + b.Damage);
        }
        if (b.Block != a.Block) parts.Add("格挡 " + a.Block + " → " + b.Block);
        if (b.Heal != a.Heal) parts.Add("回复 " + a.Heal + " → " + b.Heal);
        if (b.Draw != a.Draw) parts.Add("抽牌 " + a.Draw + " → " + b.Draw);
        if (b.Cost != a.Cost) parts.Add("灵能消耗 " + a.Cost + " → " + b.Cost);
        if (b.SelfDamage != a.SelfDamage) parts.Add("失去生命 " + a.SelfDamage + " → " + b.SelfDamage);
        if (b.GaugeDamagePercent != a.GaugeDamagePercent)
            parts.Add("回收倍率 " + (a.GaugeDamagePercent / 100f).ToString("0.##") + " → " + (b.GaugeDamagePercent / 100f).ToString("0.##"));

        return parts.Count == 0 ? "强化后数值不变" : string.Join(" · ", parts.ToArray());
    }
}

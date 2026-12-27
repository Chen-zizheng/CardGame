using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using CardCombat;
using static SalvageLayout;

// Links use TMP's laid-out glyphs, so wrapping, hand zoom and canvas scaling agree.
public sealed class CardTerms : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    CardDef card;
    TextMeshProUGUI line;
    RectTransform note, root;
    Camera cameraRef;
    bool over;
    string raw, active, rendered;
    public bool ChainExample { get; set; }
    public void Bind(CardDef def)
    {
        if(card==def)return;
        Hide();
        card=def;
        raw=null;
    }

    static readonly System.Text.RegularExpressions.Regex Words =
        new System.Text.RegularExpressions.Regex("长攻击|单段攻击|废料|反伤|蓄力|回收|清运|灵能|格挡|标记|霸体|卸力|延时|冻结|起手|残影|多段|引爆|过载|截击|铸盾|追击|复制|抽牌|超频|余韵|疾走|护身");

    public static void Set(TextMeshProUGUI text,string value)
    {
        var terms=text.GetComponent<CardTerms>();
        if(!terms)terms=text.gameObject.AddComponent<CardTerms>();
        text.raycastTarget=true;
        terms.Print(text,value);
    }

    public void Print(TextMeshProUGUI text,string value)
    {
        if(line==text && raw==value && text.text==rendered)return;
        Hide();
        line=text;
        raw=value;
        line.richText=true;
        line.text=rendered=Words.Replace(value,"<link=\"$0\"><color=#61F4D1>$0</color></link>").Replace("</link><link=", "</link> <link=");
    }

    string Meaning(string key)
    {
        switch(key)
        {
            case "反伤":return card==null?"挡住攻击时，敌人也会受伤。":"挡下 10 点伤害，敌人受到 5 点伤害。";
            case "蓄力":return "从出手到落锤，每格都能挡伤害。\n最后一格击中敌人。";
            case "回收":
                if(card!=null && card.GaugeDamagePercent>0)
                    return "通常每挡 10 点伤害，存 5 点废料。\n10 点废料增伤 "+(card.GaugeDamagePercent/10)+(card.ConsumeGauge?"，命中清空。":"，打完保留。");
                if(card!=null && card.GaugeGainMul>1f)
                    return "这张牌挡下 10 点伤害，存 "+(int)System.Math.Round(10*card.GaugeGainMul*50/100.0)+" 点废料。\n废料能增强飞轮和清运。";
                return "通常每挡 10 点伤害，存 5 点废料。\n废料能增强飞轮和清运。";
            case "清运":return "一张攻击牌，命中时耗尽废料。\n废料越多，伤害越高。";
            case "单段攻击":return "只命中一次的攻击。";
            case "废料":return "格挡攒下的材料，能给飞轮和清运增伤。";
            case "长攻击":return "至少占 2 格，只打一次。";
            case "灵能":return "打牌用的能量，费用在牌左上角。";
            case "格挡":return "覆盖敌人命中的那一格，抵消伤害。\n每格都能重新挡一次。";
            case "标记":return "留在敌人身上的记号，最多 4 层。"+(ChainExample || GameManager.Instance && GameManager.Instance.style==Discipline.Chain?"\n多段攻击消耗 2 层，强化每一击。":"\n引爆时每层多打 5 点伤害。");
            case "霸体":return "敌招无法打断，仍可格挡。";
            case "卸力":return "对准敌招命中的一格，打断这次攻击。";
            case "延时":case "冻结":return "推迟敌人出手，你照常行动。\n同一招只能推迟一次。";
            case "起手":return "时间轴走进招式的第一格。";
            case "残影":case "复制":return "立即再打出上次攻击的部分伤害。\n多段攻击按总伤害计算。";
            case "多段":return "同一张攻击牌，每格命中一次。";
            case "引爆":return "消耗敌人身上的标记，每层多打 5 点。";
            case "过载":return "废料达到 12 点，清运伤害 +6。\n长夜中命中还回复 5 点生命。";
            case "截击":return "提前一格命中，打断没有霸体的敌招。";
            case "铸盾":return "消耗 6 点废料，挡住下一招的部分伤害。";
            case "追击":return "连招命中后，自动再打敌人一次。";
            case "抽牌":return "从牌堆拿牌，手牌满时停止。";
            case "超频":return "接下来的 3 次长攻击各缩短 1 格。";
            case "余韵":return "下一张攻击牌的第一击伤害提高。";
            case "疾走":return "连续打出两张 1 格牌，回复 2 点生命。";
            case "护身":return "飞轮提前一格命中，替你抵挡 6 点伤害。";
            default:return "";
        }
    }

    void Probe(Vector2 point)
    {
        if(!line || !line.isActiveAndEnabled || PauseMenu.IsOpen || MarketPanel.IsOpen ||
            !RectTransformUtility.RectangleContainsScreenPoint(line.rectTransform,point,cameraRef))
        { Hide();return; }
        int index=TMP_TextUtilities.FindIntersectingLink(line,point,cameraRef);
        if(index<0){Hide();return;}
        string key=line.textInfo.linkInfo[index].GetLinkID();
        if(key==active && note)return;
        Hide();
        var canvas=line.canvas;
        if(!canvas)return;
        active=key;
        string body=Meaning(key);
        root=(RectTransform)canvas.rootCanvas.transform;
        int height=76+32*body.Split('\n').Length;
        var panel=Plate(root,"CardGlossary",0,0,456,height,Deep);
        UiSkin.Frame(panel,new Color32(6,21,26,253),new Color32(142,196,182,255),2,12);
        note=panel.rectTransform;
        note.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
        Label(note,"Term",key,0,height*.5f-26,413,33,25,Green,TextAlignmentOptions.Left);
        Label(note,"Meaning",body,0,-18,413,height-47,23,UiSkin.Ink,TextAlignmentOptions.Left);
        var box=root.rect;
        float scale=Mathf.Min(1,box.width/1100,box.height/700);
        note.localScale=Vector3.one*scale;
        float w=228*scale,h=height*.5f*scale;
        var rt=card==null?line.rectTransform:(RectTransform)transform;
        var top=root.InverseTransformPoint(rt.TransformPoint(rt.rect.center.x,rt.rect.yMax,0));
        var bottom=root.InverseTransformPoint(rt.TransformPoint(rt.rect.center.x,rt.rect.yMin,0));
        // Keep the entire timeline and both lines of the card face unobstructed.
        if(card!=null && GetComponent<CombatCardHover>())
        {
            note.localPosition=new Vector3(box.center.x,box.center.y+60*scale,0);
            return;
        }
        float y=bottom.y-h-9;
        if(card!=null && GetComponent<FiledCard>() && rt.localScale.x>1.5f)
            y=top.y-(top.y-bottom.y)*.31f;
        else if(y-h<box.yMin+12)y=top.y+h+9;
        note.localPosition=new Vector3(Mathf.Clamp(top.x,box.xMin+w+10,box.xMax-w-10),
            Mathf.Clamp(y,box.yMin+h+10,box.yMax-h-10),0);
    }
    void LateUpdate(){if(over)Probe(Input.mousePosition);}
    void Hide()
    {
        active=null;
        if(note){note.gameObject.SetActive(false);Destroy(note.gameObject);note=null;}
    }
    public void OnPointerEnter(PointerEventData e){over=true;cameraRef=e.enterEventCamera;Probe(e.position);}
    public void OnPointerExit(PointerEventData e){over=false;Hide();}
    void OnDisable(){over=false;Hide();}
}

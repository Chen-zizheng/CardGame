using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;

public partial class CodexPanel
{
    private int specimen;
    private static readonly Vector2 Cbook = Vector2.one * .5f;

    private void BuildObservations()
    {
        var gold=new Color32(255,208,139,255);
        var order=EnemyLibrary.Order;
        Tabs(true);
        var list=dossiers[shelf];
        if(System.Array.IndexOf(list,specimen)<0)specimen=list[0];
        for(int j=0;j<list.Length;j++)
        {
            int i=list[j];
            int idx=i;
            bool active = i==specimen;
            string id=order[i];
            var note=ObservationBook.Get(i);
            var btn=UiSkin.CreateButton(_content,"File_"+id,
                EnemyLibrary.Get(id).Name+"     "+ObservationBook.Count(note.pages)+" / 4",
                Cbook,Cbook,new Vector2(-592,214-j*81),new Vector2(247,67),21);
            UiSkin.Frame(btn.GetComponent<Image>(),active ? new Color(.09f,.27f,.26f) : new Color(.05f,.08f,.11f),
                active ? Mint : new Color(.25f,.32f,.34f),1,8);
            btn.GetComponentInChildren<TextMeshProUGUI>().color = active ? Mint : Ink;
            btn.onClick.AddListener(()=>{specimen=idx;Select("observations");});
        }
        var state=ObservationBook.Get(specimen);
        var t=EnemyLibrary.Get(order[specimen]);
        var mount=Cell("Portrait",-239,21,408,512);
        var art=UiSkin.CreatePanel(mount.transform,"Specimen",Color.white);
        UiSkin.SetRect(art.gameObject,Cbook,Cbook,new Vector2(0,8),Vector2.one*338);
        art.sprite=EnemyArt.Load(t.Id);
        art.preserveAspect=true;
        LivingLayer.Add(art.transform,t.Id,true);
        UiSkin.CreateText(mount.transform,"ID","观察档案    /    CT-"+(specimen+1).ToString("00"),Cbook,Cbook,
            new Vector2(0,219),new Vector2(395,30),18,gold);
        UiSkin.CreateText(mount.transform,"Name",t.Name,Cbook,Cbook,new Vector2(0,-183),new Vector2(340,42),31,Ink);
        UiSkin.CreateText(mount.transform,"Counts","遭遇 "+state.visits+" 次    /    清场 "+state.wins+" 次",Cbook,Cbook,
            new Vector2(0,-225),new Vector2(370,28),17,Mint);
        string[] labels={"初次收容","行为记录","交班便笺","未归档的纸条"};
        string[] hints={"完成一次遭遇",ObservationBook.Hints[specimen*2],"累计清场两次",ObservationBook.Hints[specimen*2+1]};
        for(int j=0;j<4;j++)
        {
            bool open=(state.pages & (1<<j))!=0;
            var panel=Cell("Note"+j,353,221-j*133,735,121);
            var line=UiSkin.CreatePanel(panel.transform,"Rule",open ? gold : new Color(.18f,.31f,.32f));
            UiSkin.SetRect(line.gameObject,Cbook,Cbook,new Vector2(-361,0),new Vector2(3,78));
            UiSkin.CreateText(panel.transform,"Header","0"+(j+1)+"    /    "+labels[j],Cbook,Cbook,
                new Vector2(6,33),new Vector2(665,27),18,open?gold:Mint,TextAlignmentOptions.Left);
            var text=UiSkin.CreateText(panel.transform,"Body",open?ObservationBook.Lines[specimen*4+j]:"待观察    ·    "+hints[j],
                Cbook,Cbook,new Vector2(6,-15),new Vector2(665,63),21,open?Ink:Dim,TextAlignmentOptions.Left);
            text.enableWordWrapping=true;
        }
    }
}

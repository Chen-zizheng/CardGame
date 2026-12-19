using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;

// 战斗节点使用对应生物立绘，设施节点用独立的器物轮廓。
public sealed class DoorSeal : BrassPlate
{
    MapNode node;
    public static void Mount(GameObject go,MapNode n,Color accent)
    {
        foreach(var t in go.GetComponentsInChildren<TextMeshProUGUI>(true))t.gameObject.SetActive(false);
        var outline=go.GetComponent<Outline>();if(outline)outline.enabled=false;
        var s=go.AddComponent<DoorSeal>();
        s.node=n;s.trim=accent;
        s.Bind(go.GetComponent<Button>());
        if(n.nodeType==MapNodeType.Normal||n.nodeType==MapNodeType.Elite||n.nodeType==MapNodeType.Boss){
            var portrait=UiSkin.CreatePanel(go.transform,"Specimen",n.isVisited?new Color(.51f,.72f,.68f):Color.white);
            portrait.sprite=EnemyArt.Load(string.IsNullOrEmpty(n.speciesId)?EnemyLibrary.IdForStage(n.layerIndex):n.speciesId);
            portrait.preserveAspect=true;
            UiSkin.SetRect(portrait.gameObject,Vector2.one*.5f,Vector2.one*.5f,new Vector2(0,5),
                Vector2.one*(n.nodeType==MapNodeType.Boss?102:90));
        }
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if(node==null||!IsActive())return;
        mesh=vh;vh.Clear();
        var type=node.nodeType;
        bool elite=type==MapNodeType.Elite,boss=type==MapNodeType.Boss,active=node.isAccessible;
        Color a=node.isVisited?Jade:elite?Rust:trim;
        Color edge=active?Color.Lerp(Gold,Bone,shine):Color.Lerp(Ink,a,node.isVisited?.52f:.74f);
        Color baseColor=Color.Lerp(Ink,a,.20f+.15f*shine);
        if(active){
            for(int j=0;j<5;j++){
                var glow=new Color(.99f,.72f,.34f,.085f-j*.015f);
                Disc(0,0,47+j*4,glow,36);
            }
            foreach(int k in new[]{-1,1}){
                float x=k*(67-5*shine);
                Line(x,12,x-10*k,0,4,Gold);Line(x,-12,x-10*k,0,4,Gold);
            }
        }
        if(type==MapNodeType.Normal||elite||boss){
            int sides=elite?6:boss?8:32;
            float radius=boss?49:43;
            Disc(0,0,radius+4,Ink,sides);Disc(0,0,radius+1,edge,sides);
            Disc(0,0,radius-2,Ink,sides);Disc(0,0,radius-6,baseColor,sides);
            if(elite||boss){
                for(int k=-1;k<=1;k+=2){
                    for(int i=0;i<3;i++)Line(k*(36-i*4),10-i*11,k*(59-i*7),27-i*12,6,a);
                }
                Disc(0,44,9,Ink,4);Disc(0,44,6,Gold,4);
            }
        }else{
            Panel(0,0,47,44,15,Ink,Ink);
            Panel(0,0,44,41,14,Color.Lerp(edge,Ink,.45f),edge);
            Panel(0,0,41,38,12,Ink,baseColor);
            for(int k=-1;k<=1;k+=2)Disc(k*35,0,2.4f,edge,4);
            switch(type){
                case MapNodeType.Campfire:
                    // 热茶与杯托
                    Disc(17,-2,11,Gold);Disc(17,-2,7,Ink);
                    Panel(-3,-6,18,12,6,Gold,Bone);Line(-25,-22,23,-22,4,Gold);
                    for(int i=-1;i<=1;i++){
                        float x=i*10-3;
                        Line(x,10,x-3,17,3,Gold);Line(x-3,17,x+1,26,3,Bone);
                    }break;
                case MapNodeType.Shop:
                    Panel(0,-6,22,17,1,Gold,Gold);Panel(0,-6,18,13,0,Ink,Ink);
                    Panel(8,-10,6,10,1,Gold,Gold);Line(-15,-8,-2,-8,3,Gold);
                    for(int i=-2;i<=2;i++){
                        Color col=i%2==0?Gold:Rust;
                        Line(i*8,20,i*10,6,10,col);Disc(i*10,6,5,col);
                    }
                    Line(-22,23,22,23,4,Bone);break;
                case MapNodeType.ClockRoom:
                    Disc(0,-2,24,a);Disc(0,-2,20,Ink);
                    Line(-7,26,7,26,5,a);
                    for(int i=0;i<12;i++){
                        float r=i*Mathf.PI/6;
                        Disc(Mathf.Cos(r)*17,Mathf.Sin(r)*17-2,i%3==0?2:1,Gold,8);
                    }
                    Line(0,-2,-9,6,4,Bone);Line(0,-2,8,11,3,Bone);Disc(0,-2,4,Gold);
                    break;
                case MapNodeType.Lab:
                    Line(-11,24,11,24,5,Bone);
                    for(int i=-1;i<=1;i+=2){
                        Line(i*7,23,i*7,7,4,Bone);Line(i*7,7,i*22,-20,4,Bone);
                    }
                    Line(-23,-21,23,-21,4,Bone);
                    Quad(new Vector2(-18,-18),new Vector2(-10,-3),new Vector2(10,-6),new Vector2(18,-18),Jade,a);
                    Disc(0,1,3,Bone);Disc(1,13,2,Jade);Disc(6,-12,3,Ink);break;
                default:
                    Panel(0,0,26,18,3,a,Bone);
                    Line(-25,15,0,-5,3,Ink);Line(25,15,0,-5,3,Ink);
                    Line(-25,-16,-7,-1,2,Ink);Line(25,-16,7,-1,2,Ink);
                    Disc(0,-3,9,Ink);Disc(0,-3,7,Rust);Disc(0,-3,3,Bone,4);break;
            }
        }
        if(node.isVisited){
            Disc(40,26,14,Ink);Disc(40,26,11,Jade);
            Line(34,26,39,21,3,Ink);Line(38,21,46,31,3,Ink);
        }
    }
}

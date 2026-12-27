using CardCombat;
using UnityEngine;

// Optional branch in the ten-floor facility. The map stays on B08 until
// the player chooses a normal exit, so the detour never settles a second day.
[System.Serializable]
public sealed class Spillway
{
    public int keyFloor, shipmentFloor, outcome, starter;
    public string shipment;
    public int[] bends;
    public bool HasKey=>keyFloor>0;
    public bool Supplied=>!string.IsNullOrEmpty(shipment);
    public bool Door=>HasKey && Supplied && outcome==0;
    public static Spillway Run=>GameManager.Instance?.water;
    public static int Floor=>MapManager.Instance ? MapManager.Instance.VisitedDepth+1 : 0;
    public static bool FacilityMap=>MapManager.Instance && (MapManager.Instance.mapConfig.totalLayers==10 || LongShift.Active) &&
        MapManager.Instance.GetNodesByLayer(5).Exists(n=>n.nodeType==MapNodeType.Lab);
    public static bool IsCareerEvent(string id)=>id=="water_2_sweeper" || id=="water_2_doctor" ||
        id=="water_4_sweeper" || id=="water_4_doctor";
    public static bool Career(int floor)=>FacilityMap && floor==4 && !Run.HasKey;
    public static string CareerTitle=>GameManager.Instance.IsDissector?"会呼吸的玻片":"下水道里的手";
    public static string Support(string id)=>id=="glue"?"开场多抽 1 张牌":id=="ore"?"初始灵能 +1":"自动抽牌间隔缩短 1 格";
    public static string Material(string id)=>id=="glue"?"密封胶":id=="ore"?"矿石":"蛾粉";
    public static string Use(string id)=>id=="glue"?"封住泵体裂口":id=="ore"?"重铸传动齿轮":"照亮进水暗渠";
    public int FixedValve=>shipment=="glue"?0:shipment=="ore"?2:4;
    public static bool Window=>FacilityMap && Floor>=2 && Floor<=7 && MarketSystem.Layer==Floor;
    public bool DemandDue(string id,int layer)=>Supplied && shipment==id && shipmentFloor==layer;

    public void Validate()
    {
        if(keyFloor!=2 && keyFloor!=4 && keyFloor!=6 && keyFloor!=8)keyFloor=0;
        if(shipmentFloor<2 || shipmentFloor>7 || (shipment!="moth" && shipment!="ore" && shipment!="glue"))
        {shipment=null;shipmentFloor=0;}
        if(!HasKey || !Supplied || outcome<0 || outcome>2)outcome=0;
        if(starter<0 || starter>3)starter=0;
        if(bends!=null && (bends.Length!=6 || System.Array.Exists(bends,n=>n<0 || n>3)))bends=null;
    }

    public bool Deliver(MarketAsset a)
    {
        if(!Window || Supplied || a==null || a.units<=0 || MarketSystem.Find(a.id)!=a)return false;
        int basis=a.longCost;
        a.ReduceLong(1);
        a.units--;
        shipment=a.id;
        shipmentFloor=Floor;
        if(SaveSystem.Save())return true;
        a.units++;a.longCost=basis;
        shipment=null;shipmentFloor=0;
        return false;
    }

    public void SupportBattle(CombatConfig c)
    {
        if(!Supplied || c.FacilityFloor<8)return;
        switch(shipment)
        {
            case "glue": c.StartHand=Mathf.Min(c.HandCap,c.StartHand+1);break;
            case "ore": c.StartEnergy=Mathf.Min(c.EnergyCap,c.StartEnergy+1);break;
            case "moth": c.DrawEveryTicks=Mathf.Max(2,c.DrawEveryTicks-1);break;
        }
    }

    // From inlet to outlet, indexed along the pipe. A bend connects side n
    // and (n+1)%4. The sides are up, right, down and left.
    public static readonly int[] Path={2,0,3,1,2,0};
    public void Prime(int seed)
    {
        if(bends!=null)return;
        bends=new int[6];
        var random=new System.Random(seed ^ 7357);
        for(int i=0;i<6;i++)bends[i]=(Path[i]+(i==FixedValve?0:random.Next(1,4)))%4;
    }
    public int Flow
    {
        get
        {
            if(bends==null)return 0;
            int n=0;
            while(n<6 && bends[n]==Path[n])n++;
            return n;
        }
    }
    public bool Turn(int i)
    {
        if(!Door || bends==null || i<0 || i>=6 || i==FixedValve || Flow==6)return false;
        bends[i]=(bends[i]+1)%4;
        return true;
    }
    public bool Resolve(int choice)
    {
        if(!Door || Floor!=8 || Flow!=6 || choice<1 || choice>2)return false;
        outcome=choice;
        if(SaveSystem.Save())return true;
        outcome=0;
        return false;
    }

    // A bit per discovered ending. Never saved in a run or lost on a new shift.
    const string Archive="Shift.Water.Endings.v1";
    public static readonly string[] Titles={"照常交班","放流之夜","全站广播"};
    public static readonly string[] Cards={CardLibrary.Rewind,CardLibrary.Freeze,CardLibrary.Afterimage};
    public static readonly string[] Help={"撤回末张未起手的牌，退还灵能","冻结敌人 4 格，抽 1 张牌","复制上次攻击的一半伤害"};
    public static bool Known(int i)=>(PlayerPrefs.GetInt(Archive,0)&(1<<i))!=0;
    public string Record()
    {
        bool fresh=!Known(outcome);
        if(fresh)
        {
            PlayerPrefs.SetInt(Archive,PlayerPrefs.GetInt(Archive,0)|(1<<outcome));
            PlayerPrefs.Save();
        }
        return (fresh?"新解锁":"已收录")+"    /    "+CardLibrary.Get(Cards[outcome]).Name+"    ·    下次可在首层换入";
    }
    public string Epilogue=>outcome==1?
        (GameManager.Instance.IsDissector?"玻片上的小鳃张开了。天台的雨里，它第一次不用隔着玻璃呼吸。":"你掀开天台的雨篦子。那只小手松开你的手套，带着整群幼体游了出去。"):
        outcome==2?"喇叭念完最后一个编号，井下传来一声「到」。整座培育所开始点名。":
        "十分钟到了。你把表拨回去五分钟。天台上，还有一半没轮到淋雨。";
    public bool Equip(int i)
    {
        var gm=GameManager.Instance;
        if(Floor!=1 || starter!=0 || i<0 || i>=Cards.Length || !Known(i))return false;
        int idx=gm.playerDeck.FindIndex(c=>c!=null && c.id==CardLibrary.Basic);
        if(idx<0)return false;
        var old=gm.playerDeck[idx];
        var replacement=DeckFactory.FromId(Cards[i]);
        if(replacement==null)return false;
        gm.playerDeck[idx]=replacement;
        starter=i+1;
        if(SaveSystem.Save())return true;
        gm.playerDeck[idx]=old;starter=0;
        return false;
    }
}

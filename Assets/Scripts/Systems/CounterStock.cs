using System.Collections.Generic;
using CardCombat;
using UnityEngine;

// A quote belongs to one run and floor. Opening the panel doesn't advance the market.
internal sealed class CounterStock
{
    internal sealed class Item
    {
        public CardData card;
        public RelicDef relic;
        public int heal,price;
        public string asset;
        public bool Exchange=>asset!=null;
        public bool sold;
        public string Name => card!=null?card.cardName:relic!=null?relic.Name:"热饮";
    }

    public readonly List<Item> items=new List<Item>();
    public readonly int floor,quote,delta;
    public readonly bool vending;
    readonly GameManager gm;
    public bool Closed => vending && gm.supplyFloor>=floor;
    public static int Floor => MapManager.Instance==null ? 0 : MapManager.Instance.VisitedDepth+1;
    public static bool Available => Floor>=6 && MapManager.Instance.mapConfig!=null &&
        Floor<=MapManager.Instance.mapConfig.totalLayers && MarketSystem.Ready && MarketSystem.Layer==Floor;

    public CounterStock(GameManager owner,ShopController room=null)
    {
        gm=owner;
        vending=room==null;
        var map=MapManager.Instance;
        floor=vending?Floor:(map?map.VisitedDepth:5);
        var powder=MarketSystem.Ready?MarketSystem.Find("moth"):null;
        quote=powder?.price??100;
        delta=MarketSystem.Offset("moth");
        var rng=new System.Random(unchecked((map?map.mapSeed:0) ^ (floor*786433) ^ (vending?911:233)));
        var pool=new List<CardData>(gm.allAvailableCards);
        if(vending)
        {
            items.Add(new Item{heal=12,price=40+MarketSystem.Offset("glue")});
            pool.RemoveAll(c=>!DeckFactory.ClassOnly(c.id,gm.IsDissector));
        }
        int count=vending?1:3;
        for(int i=0;i<count && pool.Count>0;i++)
        {
            int pick=rng.Next(pool.Count);
            var card=pool[pick];
            pool.RemoveAt(pick);
            items.Add(new Item{card=vending?DeckFactory.FromId(CardLibrary.UpgradeOf(card.id)):card,
                price=(vending?90:rng.Next(50,81))+delta});
        }
        var relics=new List<RelicDef>();
        foreach(var r in RelicLibrary.All)if(!gm.HasRelic(r.Id) && RelicDraft.Fits(gm,r))relics.Add(r);
        int slots=vending?1:Mathf.Clamp(room.relicSlots,0,2);
        for(int i=0;i<slots && relics.Count>0;i++)
        {
            int pick=rng.Next(relics.Count);
            if (i==0 && gm.style==Discipline.Salvage)
            {
                int bucket=relics.FindIndex(r=>r.Id==RelicLibrary.Bucket);
                if (bucket>=0) pick=bucket;
            }
            items.Add(new Item{relic=relics[pick],price=Mathf.Max(1,(vending?160:rng.Next(room.relicPriceMin,room.relicPriceMax))+MarketSystem.Offset("ore"))});
            relics.RemoveAt(pick);
        }
        if(!vending)items.Add(new Item{heal=room.healAmount,price=Mathf.Max(1,room.healPrice+MarketSystem.Offset("glue"))});
    }

    public readonly List<Item> swaps=new List<Item>();
    public void ListSwaps()
    {
        swaps.Clear();
        if(!vending || !LongShift.Active)return;
        swaps.Add(new Item{asset="glue",heal=32});
        var style=StyleDef.Get(gm.style);
        if(style==null)return;
        string core=style.Card;
        int Copies(string id)=>gm.playerDeck.FindAll(c=>CardLibrary.BaseId(c.id)==id).Count;
        if(style.Id==Discipline.Chain || style.Id==Discipline.Hunt)
        {
            int finishers=style.Id==Discipline.Chain?Copies(CardLibrary.Combo)+Copies(CardLibrary.Flay):Copies(CardLibrary.Rupture);
            if(Copies(CardLibrary.Trace)<finishers)core=CardLibrary.Trace;
        }
        else if(style.Id==Discipline.Hammer && Copies(CardLibrary.Quick)==0)core=CardLibrary.Quick;
        else if(style.Id==Discipline.Salvage)core=Copies(CardLibrary.Haul)==0?CardLibrary.Haul:CardLibrary.Compact;
        else if(style.Id==Discipline.Riposte && 3*gm.playerDeck.FindAll(c=>c.kind==CardKind.Guard).Count>=gm.playerDeck.Count)core=CardLibrary.Quick;
        else if(style.Id==Discipline.Chime && Copies(CardLibrary.Afterimage)>0)core=CardLibrary.Freeze;
        swaps.Add(new Item{asset="moth",card=DeckFactory.FromId(CardLibrary.UpgradeOf(core))});
        swaps.Add(new Item{asset="ore",relic=RelicLibrary.Get(style.Relic)});
    }

    public int Recovery(Item item)=>Mathf.Clamp(gm.playerMaxHp-gm.currentPlayerHp,0,item.heal);

    public string Problem(Item item)
    {
        if(item==null || !(items.Contains(item) || swaps.Contains(item)) || gm!=GameManager.Instance || item.price<0)return "商品已失效";
        if(vending && (!Available || Floor!=floor))return "本层已结束";
        if(Closed)return "本层已取货";
        if(item.sold || (item.relic!=null && gm.HasRelic(item.relic.Id)))return "已售出";
        if(item.heal>0 && Recovery(item)==0)return "生命已满";
        if(item.Exchange && MarketSystem.UnitsOf(item.asset)<1)return "需持有 1 份"+MarketSystem.Find(item.asset).name;
        if(gm.currentGold<item.price)return "还差 "+(item.price-gm.currentGold)+" 点";
        return null;
    }

    public bool Buy(Item item,out string receipt)
    {
        receipt=Problem(item);
        if(receipt!=null)return false;
        int hp=gm.currentPlayerHp,previous=gm.supplyFloor;
        if(item.card!=null)gm.AddCardToDeck(item.card);
        else if(item.relic!=null)
        {
            if(!gm.AddRelic(item.relic.Id)){receipt="已持有";return false;}
        }
        else gm.currentPlayerHp+=Recovery(item);
        var share=item.Exchange?MarketSystem.Find(item.asset):null;
        int basis=share?.longCost??0;
        if(share!=null){share.ReduceLong(1);share.units--;}
        item.sold=true;
        gm.currentGold-=item.price;
        if(vending)gm.supplyFloor=floor;
        if(!SaveSystem.Save())
        {
            gm.currentGold+=item.price;
            gm.currentPlayerHp=hp;
            gm.supplyFloor=previous;
            if(item.card!=null)gm.playerDeck.RemoveAt(gm.playerDeck.Count-1);
            if(item.relic!=null)gm.relics.Remove(item.relic.Id);
            if(share!=null){share.units++;share.longCost=basis;}
            item.sold=false;
            receipt="存档未写入，已取消交易";
            return false;
        }
        receipt=(item.heal>0?"生命 +"+(gm.currentPlayerHp-hp):"获得「"+item.Name+"」")+
            (share==null?"    ·    支付 "+item.price+" 点":"    ·    用掉 1 份"+share.name);
        return true;
    }
}

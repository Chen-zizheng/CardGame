using System;

namespace CardCombat
{
    // One inventory, one flag set. Legacy save IDs keep the same spelling.
    public static partial class RelicLibrary
    {
        public const string Brace="brace";
        public const int FlagBrace=1<<6;
        public const string Counter="counter";
        public const int FlagCounter=1<<7;
        public const string Scavenge="scavenge";
        public const int FlagScavenge=1<<8;
        public const string Stock="stock";
        public const int FlagStock=1<<9;
        public const string Interrupt="interrupt";
        public const int FlagInterrupt=1<<10;
        public const string Tempo="tempo";
        public const int FlagTempo=1<<11;
        public const string Light="light";
        public const int FlagLight=1<<12;
        public const string Multi="multi";
        public const int FlagMulti=1<<13;
        public const string Echo="echo";
        public const int FlagEcho=1<<14;
        public const string Read="read";
        public const int FlagRead=1<<15;
        public const string Sprint="sprint";
        public const int FlagSprint=1<<16;
        public const string Piston="piston";
        public const int FlagPiston=1<<17;
        public const string Tank="tank";
        public const int FlagTank=1<<18;
        public const string Anvil="anvil";
        public const int FlagAnvil=1<<19;
        public const string Spool="spool";
        public const int FlagSpool=1<<20;
        public const string Lens="lens";
        public const int FlagLens=1<<21;
        public const string Bell="bell";
        public const int FlagBell=1<<22;
        public const string Glass="glass";
        public const int FlagGlass=1<<23;
        public const int StockBonus = 15;
        /// <summary>回击：完整挡住一次攻击后反多少伤。</summary>
        public const int CounterDamage = 5;
        /// <summary>精准卸力：打断一招后反多少伤。</summary>
        public const int InterruptDamage = 7;
        /// <summary>拾荒：每次吸收伤害，回收值额外加多少。</summary>
        public const int ScavengeBonus = 2;
        /// <summary>轻装：只占 1 格的攻击牌加多少伤害。</summary>
        public const int LightBonus = 2;
        /// <summary>连击：多段牌每一段加多少伤害。</summary>
        public const int MultiBonus = 1;
        /// <summary>余韵：抽牌后下一次攻击的首段加成。</summary>
        public const int EchoBonus = 4;
        /// <summary>疾走：连续两张短牌的回复量。</summary>
        public const int SprintHeal = 2;

    }

    public sealed partial class CombatSim
    {
        int counterUntil=-1;
        bool Equipped(int flag)=>RelicLibrary.Has(_cfg.Relics,flag);
        void Signal(string id,string hint)
        {
            Push(CombatEventKind.Relic,ActOwner.Player,Tick,0,RelicLibrary.Get(id).Name+"  "+hint);
        }
        void RelicDraw(string id)
        {
            if(_hand.Count>=_cfg.HandCap)return;
            int before=_hand.Count;
            DrawOne();
            if(_hand.Count>before)Signal(id,"抽 1");
        }
        int AttackRelics(Act a,bool multi)
        {
            int amount=0;
            if(counterUntil>=Tick)
            {
                counterUntil=-1;
                amount+=4;
                a.RelicNote="活塞 +4";
                Signal(RelicLibrary.Piston,"伤害 +4");
            }
            if(!multi && Equipped(RelicLibrary.FlagAnvil) &&
                CardLibrary.Get(a.CardId)?.Duration>=3)
            {
                amount+=5;
                a.RelicNote=amount==5?"落锤 +5":"活塞与落锤 +9";
                Signal(RelicLibrary.Anvil,"伤害 +5");
            }
            return amount;
        }
        bool BellReady()
        {
            if(!Equipped(RelicLibrary.FlagBell))return false;
            var move=Incoming();
            return move!=null && move.End>Tick && move.End<=Tick+2;
        }
    }
}

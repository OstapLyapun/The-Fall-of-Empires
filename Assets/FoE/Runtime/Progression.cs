using System;
using System.Collections.Generic;
using System.Linq;
namespace FoE {
 public partial class Settlement {
    public static readonly string[] Ages={"Кам’яна доба","Бронзова доба","Середньовіччя","Доба пороху","Промислова доба","Атомна доба"};
    // 12-14 came in 0.18 and shipbuilding (15) in alpha 1.0; they stay at the end so older saves keep their progress.
    public static readonly string[] Tech={"Рільництво","Знаряддя","Бронзові списи","Іригація","Млини","Сталь","Друкарство","Порох","Парові машини","Нарізна зброя","Атомна енергія","Атомна бомба","Гірництво","Лиття бронзи","Обмін","Кораблебудування"};
    public static readonly int[] Duration={150,200,250,180,220,230,260,300,330,360,450,600,150,250,100,300};
    public const int Shipbuilding=15;
    // Ages read from Order: the first row is the economy, the second the army.
    public static readonly int[] Order={0,3,4,6,8,10,1,2,5,7,9,11};
    // The third row of the tree: the two roads to bronze, then shipbuilding under gunpowder.
    public static readonly int[] Crafts={12,13,14,15};
    public static readonly int[][] Needs={new int[0],new int[0],new[]{1,13},new[]{0},new[]{3},new[]{2},new[]{4},new[]{5},new[]{6},new[]{7},new[]{8},new[]{9,10},new int[0],new[]{12},new[]{0},new[]{7}};
    public static readonly string[] Effects={"Відкриває млини з полями","Збір ресурсів 5 → 7","Списники за 1 бронзу","Урожай 10 → 15","Їжі потрібно на 25% менше","Удар списом 45 → 65","Дослідження на 50% швидші","Відкриває мушкетерів","Збір ресурсів 7 → 12","Стрільці б’ють далі й сильніше","Навчання за 3 секунди","Один удар по ворожій фортеці","Копальня біля покладу (9) видобуває мідь і олово","Ливарня (0): 2 міді, 1 олово й 1 деревина → 2 бронзи","Купівля олова в сусідів за їжу","Порт (B) будує фрегат: 40 дощок, 10 бронзи, 30 деревини, 30 монет"};
    public int[] Science=new int[16];
    public bool BombSpent;
    // The first own bronze opens the bronze age, and every later age waits for it, as the design document asks.
    public int Era {get{if(!Smelted)return 0;for(int i=5;i>1;i--)if(Known(Order[i])||Known(Order[i+6]))return i;return 1;}}
    // Exchange needs agriculture or mining; bronze spears also need the bronze age.
    public bool Available(int i){
        if(i==14)return Known(0)||Known(12);
        return Needs[i].All(Known)&&(i!=2||Smelted);
    }
    public string Missing(int i){
        if(Available(i))return null;
        if(i==14)return Tech[0]+" або "+Tech[12];
        var names=Needs[i].Where(n=>!Known(n)).Select(n=>Tech[n]).ToList();
        if(i==2&&!Smelted)names.Add("перша бронза з ливарні");
        return string.Join(", ",names.ToArray());
    }
    public int GunDelay {get{return Known(9)?24:32;}}
    public int TrainTime {get{return Known(10)?30:60;}}
    public int Seconds(int i){return (int)Math.Ceiling((Duration[i]-Science[i])/(Known(6)?15.0:10.0));}
    // Research is paid when a topic is first taken up, and every technology already known makes the
    // next one dearer. Coin is asked only where there is a treasury; the towns' own scholars are not paid. A topic once paid for stays paid,
    // so changing the topic and coming back costs nothing.
    public List<int> Funded=new List<int>();
    public int Learnt {get{int n=0;for(int i=0;i<Tech.Length;i++)if(Known(i))n++;return n;}}
    public int StudyFood {get{return 30+20*Learnt;}}
    public int StudyWood {get{return 20+20*Learnt;}}
    public int StudyGold {get{return Hardship?10*Learnt:0;}}
    public bool Paid(int i){return Science[i]>0||Funded.Contains(i);}
    public string StudyPrice {get{return StudyFood+" їжі, "+StudyWood+" деревини"+(StudyGold>0?", "+StudyGold+" монет":"");}}
    public bool CanAffordStudy {get{return Food>=StudyFood&&Wood>=StudyWood&&Gold>=StudyGold;}}
    public void RestoreTech(){
        // Saves before 0.18 had at most 12 technologies.
        bool legacy=Science.Length==3,early=Science.Length<=Crafts[0];
        Array.Resize(ref Science,Tech.Length);
        if(legacy&&(QueueSize>0||People.Any(u=>u.Musket)))foreach(int i in new[]{1,2,5,7})Science[i]=Duration[i];
        // Saves before 0.18 keep their age and their bronze spears.
        if(early){
            if(Known(2))foreach(int i in new[]{12,13})Science[i]=Duration[i];
            if(Order.Skip(1).Take(5).Concat(Order.Skip(7)).Any(Known))Smelted=true;
        }
        if(Research<0||Research>=Tech.Length||Known(Research)||!Available(Research))Research=-1;
        // A topic begun before research was paid for counts as paid.
        if(Funded==null)Funded=new List<int>();
        Funded.RemoveAll(i=>i<0||i>=Tech.Length||Known(i));
        if(Research>=0&&!Funded.Contains(Research))Funded.Add(Research);
    }
    public void Advance(){
        if(Research<0||!Learned)return;
        int i=Research;
        Science[i]+=Known(6)&&Tick%2==0?2:1;
        if(Known(i)){Science[i]=Duration[i];Research=-1;Funded.Remove(i);Note("Відкрито — "+Tech[i]);}
    }
    public const int MeltTime=300;
    // Each finished foundry casts 2 bronze from 2 copper, 1 tin and 1 timber in 30 seconds.
    void Smelt(){
        foreach(var a in Sites){
            if(a.K!=Foundry||!a.Ready)continue;
            if(a.Melt==0){
                if(!Known(13)||Copper<2||Tin<1||Wood<1)continue;
                Copper-=2;Tin--;Wood--;a.Melt=1;continue;
            }
            if(++a.Melt<MeltTime)continue;
            a.Melt=0;Bronze+=2;
            if(!Smelted){Smelted=true;Note("Перша бронза! Настала бронзова доба");}
        }
    }
    public int BlastX,BlastY,BlastUntil;
    public bool Strike(Town town){
        if(!Known(11)||BombSpent||!Towns.Contains(town)||town.Status!=Treaty.War||Won)return false;
        BombSpent=true;BlastX=town.X;BlastY=town.Y;BlastUntil=Tick+18;
        for(int i=Raiders.Count-1;i>=0;i--)if(town.Dist(Raiders[i])<=9)RemoveEnemy(i);
        People.RemoveAll(u=>u.Soldier&&town.Dist(u)<=9);
        town.Stock=town.Reserve=town.Siege=0;town.Next=Tick+600;town.Level=1;
        town.DisabledUntil=Tick+600;
        Note(town.Name+" — гарнізон знищено. Ведіть військо для захоплення");return true;
    }
 }
}

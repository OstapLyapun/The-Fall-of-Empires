using System;
using System.Linq;
namespace FoE {
 public partial class Settlement {
    public static readonly string[] Ages={"Кам’яна доба","Бронзова доба","Середньовіччя","Доба пороху","Промислова доба","Атомна доба"};
    public static readonly string[] Tech={"Рільництво","Знаряддя","Бронзові списи","Іригація","Млини","Сталь","Друкарство","Порох","Парові машини","Нарізна зброя","Атомна енергія","Атомна бомба"};
    public static readonly int[] Duration={150,200,250,180,220,230,260,300,330,360,450,600};
    public static readonly int[] Order={0,3,4,6,8,10,1,2,5,7,9,11};
    public static readonly int[][] Needs={new int[0],new int[0],new[]{1},new[]{0},new[]{3},new[]{2},new[]{4},new[]{5},new[]{6},new[]{7},new[]{8},new[]{9,10}};
    public static readonly string[] Effects={"Відкриває поля","Збір ресурсів 5 → 7","Відкриває списників","Урожай 10 → 15","Їжі потрібно на 25% менше","Удар списом 45 → 65","Дослідження на 50% швидші","Відкриває мушкетерів","Збір ресурсів 7 → 12","Стрільці б’ють далі й сильніше","Навчання за 3 секунди","Один удар по ворожій фортеці"};
    public int[] Science=new int[12];
    public bool BombSpent;
    public int Era {get{for(int i=5;i>0;i--)if(Known(Order[i])||Known(Order[i+6]))return i;return 0;}}
    public bool Available(int i){return Needs[i].All(Known);}
    public int GunDelay {get{return Known(9)?24:32;}}
    public int TrainTime {get{return Known(10)?30:60;}}
    public int Seconds(int i){return (int)Math.Ceiling((Duration[i]-Science[i])/(Known(6)?15.0:10.0));}
    public void RestoreTech(){
        bool legacy=Science.Length==3;
        Array.Resize(ref Science,Tech.Length);
        if(legacy&&(QueueSize>0||People.Any(u=>u.Musket)))foreach(int i in new[]{1,2,5,7})Science[i]=Duration[i];
        if(Research<0||Research>=Tech.Length||Known(Research)||!Available(Research))Research=-1;
    }
    public void Advance(){
        if(Research<0)return;
        int i=Research;
        Science[i]+=Known(6)&&Tick%2==0?2:1;
        if(Known(i)){Science[i]=Duration[i];Research=-1;Note("Відкрито — "+Tech[i]);}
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

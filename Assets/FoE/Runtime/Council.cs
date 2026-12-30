using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    bool council,market; Town armed;
    static int Banner(Town t){
        switch(t.Status){
            case Treaty.War:return 0xe65038;
            case Treaty.Truce:return 0xeac36c;
            case Treaty.Owned:return 0x54adf5;
            case Treaty.Ally:return 0x52c491;
            default:return 0xe2dab9;
        }
    }
    static Color Ink(Town t){
        int c=Banner(t);return new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
    }
    void CouncilToggle(){armed=null;market=false;council=!council;build=-1;science=drag=journal=false;}
    Rect CouncilBox(float w){return new Rect(w-382,55,372,401);}
    void Borders(){
        foreach(var t in s.Towns){
            var ink=Ink(t);
            if(council||t.Status==Treaty.War){
                for(int i=-10;i<=10;i++)for(int j=0;j<4;j++){
                    float x=t.X+(j<2?i:j==2?-10.5f:10.5f);
                    float y=t.Y+(j>=2?i:j==0?-10.5f:10.5f);
                    var dot=eye.WorldToScreenPoint(new V(x,Height(x,y),-y));
                    Fill(new Rect(dot.x-2,Screen.height-dot.y-2,4,4),ink);
                }
            }
            var p=eye.WorldToScreenPoint(new V(t.X,Height(t.X,t.Y)+5.6f,-t.Y));
            float top=Screen.height-p.y-33;
            if(top<48||top>Screen.height-140||p.x<0||p.x>Screen.width)continue;
            var r=new Rect(p.x-88,top,176,29);
            Fill(r,new Color(.04f,.09f,.09f,.95f));
            GUI.color=ink;GUI.Label(new Rect(r.x+7,top+4,170,24),t.Name+"   ·   "+t.State);GUI.color=Color.white;
            Fill(new Rect(r.x,top+26,t.Siege>0?1.76f*t.Siege:176,3),t.Siege>0?Color.cyan:ink);
        }
    }
    void MarketRow(Town t,float x,float y){
        if(!s.MarketOpen(t)){
            Label(new Rect(x,y+55,344,33),t.Status==Treaty.Owned?"Місто вже сплачує данину":t.DisabledUntil>s.Tick?"Місто відновлюється":"Для торгівлі укладіть мир",14,ivory);
            return;
        }
        int wait=(t.TradeAfter-s.Tick+9)/10;
        if(wait>0||t.Stock<Settlement.MarketStock){
            Label(new Rect(x,y+56,344,30),wait>0?"Наступний обмін через "+wait+" с":"Очікуємо поповнення запасів міста",14,ivory);
        }else{
            string cost=t.Status==Treaty.Ally?"12":"15";
            if(Button(new Rect(x,y+49,110,43),cost+" деревини\n→ 12 їжі"))s.Exchange(t,0);
            if(Button(new Rect(x+115,y+49,113,43),cost+" їжі\n→ 12 деревини"))s.Exchange(t,1);
            if(Button(new Rect(x+233,y+49,111,43),cost+" їжі\n→ 6 каменю"))s.Exchange(t,2);
        }
        if(t.Status==Treaty.Ally){
            var reason=s.AidBlock(t);
            if(reason!=null)Label(new Rect(x,y+93,344,32),reason,14,ivory);
            else if(Button(new Rect(x,y+93,344,32),"2 списники від союзника • один раз")&&s.CallAid(t)){
                center=new V(t.X,0,-t.Y);zoom=14;yaw=0;market=false;
            }
        }else Label(new Rect(x,y+93,344,31),"Союз дає знижку й відкриває підкріплення",14,ivory);
    }
    void Council(float w){

        if(s.Won){
            Fill(new Rect(w*.5f-175,88,350,33),new Color(.04f,.14f,.14f,.96f));
            GUI.color=new Color(1,.85f,.48f);GUI.Label(new Rect(w*.5f-154,95,320,26),"ПЕРЕМОГА    /    Усі землі під вашим контролем");GUI.color=Color.white;
        }
        if(!council)return;
        var panel=CouncilBox(w);float x=panel.x+13;
        Frame(panel,iron,true);
        if(Button(new Rect(x,62,100,27),"Договори",!market)){market=false;armed=null;}
        if(Button(new Rect(x+104,62,158,27),"Торгівля й допомога",market)){market=true;armed=null;}
        if(Button(new Rect(x+266,62,80,27),"Додому")){center=new V(30,0,-34);zoom=12;council=false;}
        for(int i=0;i<s.Towns.Count;i++){
            var t=s.Towns[i];float y=99+i*145;
            Fill(new Rect(x,y,344,2),Ink(t));GUI.color=Ink(t);
            GUI.Label(new Rect(x,y+6,345,24),t.Name+"    /    "+t.State+(t.Status==Treaty.Truce?"   "+((t.Until-s.Tick+9)/10)+" с":"")+"     •     Рівень "+t.Level);
            GUI.color=Color.white;
            GUI.Label(new Rect(x,y+29,346,24),t.Status==Treaty.Owned?"Кожні 10 с    +5 їжі   +4 дерева   +1 каменю":"Запаси  "+t.Stock+"      Резерв  "+t.Reserve+"      Захоплення  "+t.Siege+"%");
            if(market){MarketRow(t,x,y);continue;}
            if(Button(new Rect(x,y+56,94,32),"Оглянути")){center=new V(t.X+6,0,-t.Y);zoom=14;yaw=0;}
            if(Button(new Rect(x+98,y+56,115,32),"Вести загін"))s.March(t);
            if(s.Won||t.Status==Treaty.Owned)continue;
            if(t.Status==Treaty.Peace){
                if(Button(new Rect(x+217,y+56,127,32),"Почати війну"))s.Negotiate(t,Treaty.War);
                if(Button(new Rect(x,y+93,344,31),"Союз за 25 дер.  •  +3 їжі, +2 дер. / 10 с"))s.Negotiate(t,Treaty.Ally);
            }else if(t.Status==Treaty.War){
                if(Button(new Rect(x+217,y+56,127,32),"Перемир’я 45 с")){armed=null;s.Negotiate(t,Treaty.Truce);}
                if(s.Known(11)&&!s.BombSpent){
                    if(Button(new Rect(x,y+93,344,34),armed==t?"Підтвердити удар • свої війська теж загинуть":"Атомний удар   /   один за гру")){
                        if(armed==t){s.Strike(t);armed=null;center=new V(t.X+6,0,-t.Y);zoom=14;}else armed=t;
                    }
                }else GUI.Label(new Rect(x,y+97,345,25),"Здолайте варту й тримайте позицію біля фортеці 10 с");
            }else if(Button(new Rect(x+217,y+56,127,32),t.Status==Treaty.Ally?"Вийти із союзу":"Укласти мир"))s.Negotiate(t,Treaty.Peace);
        }
        GUI.Label(new Rect(x,393,345,53),market?"Обмін раз на 20 с за 10 запасів міста. Загін прибуде до фортеці союзника.":"Для перемоги захопіть обидві фортеці або одну, якщо друга належить вашому союзнику.");
    }
 }
}


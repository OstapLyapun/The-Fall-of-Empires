using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    bool council,market,inbox; Town armed;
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
    int OfferCount(){
        int count=0;
        foreach(var town in s.Towns)if(s.Proposal(town).HasValue)count++;
        return count;
    }
    int ledger=-1;
    void TradeLedger(Town town,float x){
        Label(new Rect(x,98,344,26),town.Name+"   •   Останні обміни",16,ivory,true,true);
        if(town.Trades.Count==0)Label(new Rect(x,190,344,36),"З цим містом ще не торгували",14,muted,true);
        for(int i=0;i<town.Trades.Count;i++){
            var t=town.Trades[town.Trades.Count-i-1];float y=128+26*i;
            if(i%2==0)Fill(new Rect(x,y,344,25),Hex(0x38271c));
            Label(new Rect(x+6,y,65,25),string.Format("{0:00}:{1:00}",t.Tick/600,t.Tick/10%60),13,muted);
            Label(new Rect(x+73,y,135,25),"−"+t.Paid+"  "+t.Gave,14,ivory);
            Label(new Rect(x+209,y,132,25),"+"+t.Received+"  "+t.Got,14,mint);
        }
        if(Button(new Rect(x,399,344,34),"До торгівлі"))ledger=-1;
    }
    void CouncilToggle(){
        ledger=rallySite=-1;
        if(council&&!inbox&&OfferCount()>0){inbox=true;market=false;armed=null;return;}
        armed=null;market=false;council=!council;inbox=council&&OfferCount()>0;
        build=-1;science=drag=journal=false;
    }
    void Letter(Town t,float x,float y){
        var offer=s.Proposal(t);
        var panel=new Rect(x,y+3,344,135);
        Fill(panel,Hex(0x241b15));
        Fill(new Rect(x,y+3,344,2),offer.HasValue?brass:Ink(t));
        Label(new Rect(x+9,y+9,196,22),t.Name+"   •   "+t.State,14,Ink(t),false,true);
        if(!offer.HasValue){
            Label(new Rect(x+9,y+34,320,24),"Нових пропозицій немає",14,muted);
            Label(new Rect(x+9,y+62,320,24),"Резерв  "+t.Reserve+"     Мури  "+t.Walls+"     Втрати  "+t.Losses,13,muted);
            if(Button(new Rect(x+8,y+95,328,32),"Перейти до договорів"))inbox=false;
            return;
        }
        int left=t.OfferUntil-s.Tick;
        bool ally=offer==Treaty.Ally,truce=offer==Treaty.Truce;
        Color accent=left<=80?Hex(0xff946c):Hex(0xffcf76);
        Label(new Rect(x+214,y+9,120,22),"Ще "+((left+9)/10)+" с",14,accent,true,true);
        Label(new Rect(x+9,y+32,328,24),ally?"Військовий союз":truce?"Перемир’я на 45 секунд":"Мирний договір",17,ivory,false,true);
        string terms=ally?(s.Wood<25?"Бракує "+(25-s.Wood)+" деревини для союзу":"Вартість 25 деревини • знижка на обмін"):
            truce?"Місто відкличе військо на час перемир’я":"Після перемир’я війна не відновиться";
        Label(new Rect(x+9,y+56,328,24),terms,13,ally&&s.Wood<25?accent:muted);
        Fill(new Rect(x+9,y+83,326,4),iron);
        Fill(new Rect(x+9,y+83,326*Mathf.Clamp01((float)left/Settlement.OfferTime),4),accent);
        if(Button(new Rect(x+8,y+95,159,34),ally?"Прийняти • 25 дер.":"Прийняти",!ally||s.Wood>=25)){
            if(s.Accept(t)&&OfferCount()==0)inbox=false;
        }else if(Button(new Rect(x+175,y+95,161,34),"Відхилити")){
            s.Reject(t);if(OfferCount()==0)inbox=false;
        }
    }
    // One card of 145 px per town.
    Rect CouncilBox(float w){return new Rect(w-382,55,372,111+145*s.Towns.Count);}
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
        var first=s.QuoteExchange(t,0);
        if(first.Wait>0||t.Village==null&&t.Stock<Settlement.MarketStock){
            Label(new Rect(x,y+56,344,30),first.Wait>0?"Наступний обмін через "+first.WaitSeconds+" с":first.Reason,14,ivory);
        }else{
            for(int i=0;i<Settlement.Offers;i++){
                var q=i==0?first:s.QuoteExchange(t,i);
                var rect=new Rect(x+i*87,y+49,83,43);
                string text=q.Cost+" "+q.Pay+"\n→ "+q.Gain+" "+q.Get;
                if(q.Ready){if(Button(rect,text)){s.Exchange(t,i);break;}}
                else Label(rect,rect.Contains(Event.current.mousePosition)?q.Reason:text,13,muted,true);
            }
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
        Fill(Inset(panel,5),iron);
        int offers=OfferCount();
        if(Button(new Rect(x,62,86,29),"Договори",!market&&!inbox)){market=inbox=false;armed=null;}
        if(Button(new Rect(x+89,62,85,29),"Торгівля",market)){market=true;inbox=false;armed=null;ledger=-1;}
        if(Button(new Rect(x+177,62,94,29),"Посли  "+offers,inbox||offers>0)){inbox=true;market=false;armed=null;}
        if(Button(new Rect(x+274,62,71,29),"Додому")){center=new V(30,0,-34);zoom=12;council=false;}
        if(market&&ledger>=0&&ledger<s.Towns.Count){TradeLedger(s.Towns[ledger],x);return;}
        if(inbox){
            for(int i=0;i<s.Towns.Count&&inbox;i++)Letter(s.Towns[i],x,96+i*145);
            Label(new Rect(x,99+145*s.Towns.Count-9,344,51),"Пробіл — пауза для переговорів. Без відповіді пропозиція втратить чинність.",14,ivory,true);
            return;
        }
        for(int i=0;i<s.Towns.Count;i++){
            var t=s.Towns[i];float y=99+i*145;
            Color banner=Ink(t);
            Fill(new Rect(x,y,344,51),enamel);
            Fill(new Rect(x,y,4,51),banner);
            Label(new Rect(x+10,y+2,139,24),t.Name,16,ivory,false,true);
            Label(new Rect(x+149,y+3,69,22),t.Village!=null?t.Character:"Рівень "+t.Level,12,muted,true);
            Fill(new Rect(x+219,y+4,121,21),iron);
            string status=t.State+(t.Status==Treaty.Truce?"  "+((t.Until-s.Tick+9)/10)+" с":t.Status==Treaty.Owned&&t.Counter>s.Tick?"  "+((t.Counter-s.Tick+9)/10)+" с":"");
            Label(new Rect(x+219,y+4,121,21),status,12,banner,true,true);
            Label(new Rect(x+9,y+26,332,22),t.Village!=null?t.Village.TownReport():(t.Era>0&&t.Status!=Treaty.Owned?"Бронза   ":"")+(t.Status==Treaty.Owned&&t.Counter<0?"Ворог біля укріплення. Відбиває місто: "+t.Siege+"%":t.Status==Treaty.Owned?"Кожні 10 с    +5 їжі   +4 дерева   +1 каменю":"Запаси "+t.Stock+"    Резерв "+t.Reserve+"    Мури "+t.Walls+"    Облога "+t.Siege+"%"),12,ivory);
            if(t.Siege>0)Fill(new Rect(x+4,y+49,340*Mathf.Clamp01(t.Siege/100f),2),brass);
            if(market){MarketRow(t,x,y);continue;}
            if(Button(new Rect(x,y+56,94,32),"Оглянути")){center=new V(t.X,0,-t.Y-2);zoom=t.Village==null?14:10;yaw=0;council=false;}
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
        float foot=99+145*s.Towns.Count;
        if(market){
            float bw=(344f-3*(s.Towns.Count-1))/s.Towns.Count;
            for(int i=0;i<s.Towns.Count;i++)if(Button(new Rect(x+i*(bw+3),foot+10,bw,34),(s.Towns.Count>2?"":"Історія • ")+s.Towns[i].Name))ledger=i;
            return;
        }
        GUI.Label(new Rect(x,foot+4,345,53),"Для перемоги захопіть усі фортеці, крім союзної. Союзник сам посилає загони на ваших ворогів.");
    }
 }
}


using System.Linq;
using UnityEngine;
namespace FoE {
 public sealed partial class VillageScene {
    // Draw the small emblems only while the research panel is visible.
    void TechEmblem(Rect r,int n){
        GUI.DrawTexture(r,seal);
        var c=r.center;var gold=brass;var light=ivory;
        switch(n){
            case 3: // Irrigation channels
                for(int i=-1;i<=1;i++){
                    var p=c+Vector2.up*(i*6);
                    Line(p+new Vector2(-10,2),p+new Vector2(0,-2),2,mint);
                    Line(p+new Vector2(0,-2),p+new Vector2(10,2),2,mint);
                }
                break;
            case 4: // Windmill
                Fill(new Rect(c.x-3,c.y,6,12),gold);
                for(int i=0;i<4;i++){
                    float a=(i+.5f)*Mathf.PI/2;
                    var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    Line(c,c+11*d,2,light);Line(c+6*d,c+12*d,4,light);
                }
                break;
            case 5: // Steel shield
                for(int i=0;i<10;i++){
                    float b=9-Mathf.Max(0,i-5)*1.8f;
                    Fill(new Rect(c.x-b,c.y-9+i*2,b*2,2),i<2?gold:tinTint);
                }
                Fill(new Rect(c.x-1,c.y-6,2,13),iron);break;
            case 7: // Powder keg
                Fill(new Rect(c.x-7,c.y-9,14,18),Hex(0x985730));
                for(int i=-1;i<=1;i++)Fill(new Rect(c.x-8,c.y+i*7-1,16,2),gold);
                break;
            case 8: // Flywheel
            case 10: // Atom
                for(int i=0;i<3;i++){
                    float a=i*Mathf.PI/3;
                    var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var v=new Vector2(-d.y,d.x);
                    if(n==8)Line(c-10*d,c+10*d,2,gold);
                    else for(int j=-1;j<=1;j+=2){
                        Line(c-11*d,c+5*j*v,1.5f,mint);
                        Line(c+5*j*v,c+11*d,1.5f,mint);
                    }
                }
                if(n==8)for(int i=0;i<12;i++){
                    float a=i*Mathf.PI/6;
                    Line(c+10*new Vector2(Mathf.Cos(a),Mathf.Sin(a)),c+10*new Vector2(Mathf.Cos(a+.524f),Mathf.Sin(a+.524f)),3,light);
                }
                Fill(new Rect(c.x-2,c.y-2,4,4),gold);break;
            case 9:
                Line(c+new Vector2(-10,9),c+new Vector2(10,-10),3,tinTint);
                Line(c+new Vector2(-10,9),c+new Vector2(-2,1),5,gold);break;
            case 11:
                for(int i=0;i<3;i++){
                    float a=i*Mathf.PI*2/3;
                    var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    Line(c+4*d,c+11*d,6,gold);
                }
                Fill(new Rect(c.x-2,c.y-2,4,4),light);break;
            case 15: // A ship under sail
                Fill(new Rect(c.x-11,c.y+5,22,3),Hex(0x985730));Fill(new Rect(c.x-8,c.y+8,16,3),Hex(0x985730));
                Fill(new Rect(c.x-1,c.y-11,2,16),gold);
                Fill(new Rect(c.x-8,c.y-9,7,11),light);Fill(new Rect(c.x+1,c.y-7,6,9),light);
                break;
            case 14:
                for(int i=-1;i<=1;i+=2){
                    var p=c+new Vector2(9*i,-4*i);
                    Line(p-Vector2.right*(18*i),p,2,mint);
                    Line(p,p+new Vector2(-5*i,-4),2,mint);
                    Line(p,p+new Vector2(-5*i,4),2,mint);
                }
                break;
            default: Insignia(Inset(r,6),n==0?2:n==12?8:n==13?9:n==2?3:n==1?6:4);break;
        }
    }
    void Tree(float w,float h){
        Fill(new Rect(0,0,w,h),new Color(.025f,.018f,.01f,.68f));
        float width=Mathf.Min(1380,w-28),height=Mathf.Min(720,h-28);
        float left=(w-width)/2,top=(h-height)/2;
        Frame(new Rect(left,top,width,height),iron,true);
        Frame(new Rect(left+10,top+10,width-20,height-20),iron);
        Label(new Rect(left+28,top+20,width-220,37),"ДЕРЕВО ТЕХНОЛОГІЙ     /     "+Settlement.Ages[s.Era],width<1040?17:22,ivory,false,true);
        if(Button(new Rect(left+width-148,top+21,120,35),"Esc   Закрити")){science=false;return;}
        float col=(width-44)/6,row=(height-165)/3;
        int focus=s.Research,completed=0;
        for(int i=0;i<Settlement.Tech.Length;i++)if(s.Known(i))completed++;
        if(width>960)Label(new Rect(left+width-350,top+23,187,30),"Відкрито   "+completed+" / "+Settlement.Tech.Length,15,brass,true,true);
        for(int k=0;k<6;k++){
            float x=left+22+col*k;
            if(k==s.Era){
                Fill(new Rect(x+3,top+61,col-6,38),sea);
                Fill(new Rect(x+3,top+100,col-6,row*2-4),new Color(.1f,.52f,.55f,.12f));
            }
            Label(new Rect(x,top+63,col,32),Settlement.Ages[k],col<165?12:15,k<=s.Era?ivory:muted,true,true);
            Fill(new Rect(x+7,top+98,col-14,2),k<=s.Era?brass:Hex(0x604b34));
        }
        // Two rows by age, then the craft row under the stone and bronze ages: mining, casting, exchange,
        // and shipbuilding under gunpowder.
        for(int j=0;j<12+Settlement.Crafts.Length;j++){
            int n=j<12?Settlement.Order[j]:Settlement.Crafts[j-12];
            bool done=s.Known(n),ready=s.Available(n),active=s.Research==n;
            float x=left+30+col*(j<12?j%6:j-12),y=top+112+row*(j<12?j/6:2);
            Rect r=new Rect(x,y,col-16,row-20);
            if(j%6>0&&j<14)Fill(new Rect(x-16,r.center.y-2,16,4),ready?brass:Hex(0x594938));
            if(n==11)Fill(new Rect(r.center.x-2,y-20,4,20),s.Known(10)?brass:Hex(0x594938));
            if(n==Settlement.Shipbuilding)Fill(new Rect(r.center.x-2,y-20,4,20),s.Known(7)?brass:Hex(0x594938));
            if(n==2){var cast=new Rect(left+30+col,top+112+row*2,col-16,row-20);Fill(new Rect(r.center.x-2,r.yMax,4,cast.y-r.yMax),s.Known(13)?brass:Hex(0x594938));}
            bool hot=r.Contains(Event.current.mousePosition);
            if(hot)focus=n;
            if(spearGuide&&n==(!s.Known(12)?12:!s.Known(13)?13:s.Known(1)?2:1)&&!done){
                Fill(Inset(r,-3),Hex(0xffce6a));
                Fill(Inset(r,-1),iron);
            }
            bool paper=ready&&!active&&!done;
            Color ink=paper?Hex(0x352516):ivory;
            Color accent=done?mint:active?brass:paper?Hex(0x684420):muted;
            Frame(r,done?Hex(0x20443e):active?Hex(0x204567):paper?Hex(0xe8d4a6):hot?enamel:Hex(0x1a2936));
            if(hot||active)Fill(new Rect(x+2,y+2,r.width-4,3),brass);
            bool tall=r.height>=148&&col>=178;
            float start=tall?y+43:y+5;
            if(tall){
                TechEmblem(new Rect(r.center.x-19,y+5,38,38),n);
            }
            Label(new Rect(x+3,start,r.width-6,32),Settlement.Tech[n],col<166?12:15,!ready?muted:ink,true,true);
            // An open topic not yet paid for shows its price, red while the stores cannot pay it.
            bool priced=ready&&!done&&!s.Paid(n);
            if(r.height>=118&&col>=140)Label(new Rect(x+4,start+32,r.width-8,r.yMax-start-(priced?85:67)),Settlement.Effects[n],12,paper?Hex(0x49331d):muted,true);
            if(priced)Label(new Rect(x+3,r.yMax-50,r.width-6,18),s.StudyFood+" їжі · "+s.StudyWood+" дер."+(s.StudyGold>0?" · "+s.StudyGold+" мон.":""),11,s.CanAffordStudy?ink:Hex(0xc0553c),true,true);
            string state=done?"Відкрито":active?"Ще "+s.Seconds(n)+" с":ready?"Вивчити • "+s.Seconds(n)+" с":"Закрито";
            Label(new Rect(x+3,r.yMax-32,r.width-6,21),state,col<145?11:13,accent,true,true);
            Fill(new Rect(x+6,r.yMax-10,r.width-12,4),Hex(0x10202b));
            Fill(new Rect(x+6,r.yMax-10,(r.width-12)*s.Science[n]/Settlement.Duration[n],4),done?mint:brass);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)&&!done&&ready){s.Study(n);focus=n;}
        }
        // The free half of the craft row shows the selected technology at a glance.
        var detail=new Rect(left+30+4*col,top+112+2*row,2*col-16,row-20);
        Frame(detail,enamel);
        int shown=focus>=0?focus:s.Research;
        string title=shown>=0?Settlement.Tech[shown]:"Рада вчених";
        string info=shown<0?"Оберіть світлу картку. Кожне відкриття дорожчає. Прогрес і оплата зберігаються, якщо змінити тему.":
            !s.Available(shown)?"Потрібно — "+s.Missing(shown):Settlement.Effects[shown]+
            (s.Known(shown)?"":s.Paid(shown)?"\nОплачено":"\nЦіна: "+s.StudyPrice+(s.CanAffordStudy?"":"\n"+s.Shortage(s.StudyFood,s.StudyWood,0,0,0,s.StudyGold)));
        Label(new Rect(detail.x+14,detail.y+6,detail.width-28,24),title,16,brass,false,true);
        Label(new Rect(detail.x+14,detail.y+31,detail.width-28,Mathf.Max(25,detail.height-47)),info,14,ivory);
        for(int i=0;i<Settlement.Tech.Length;i++){
            float unit=(detail.width-28)/Settlement.Tech.Length;
            Fill(new Rect(detail.x+14+i*unit,detail.yMax-12,unit-3,5),s.Known(i)?mint:i==s.Research?brass:iron);
        }
        string tip="Світлі картки — доступні     •     Сині — поточна тема     •     Зелені — відкриті     •     Кожне відкриття дорожчає";
        if(spearGuide&&!s.Known(2)&&focus<0)tip="Списники    •    Гірництво → Лиття бронзи → перша бронза з ливарні (0) → Бронзові списи    •    Казарма (6), потім 4";
        Label(new Rect(left+25,top+height-58,width-50,42),tip,15,ivory,true);
    }
 }
}

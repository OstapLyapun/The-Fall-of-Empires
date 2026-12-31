using System.Linq;
using UnityEngine;
namespace FoE {
 public sealed partial class VillageScene {
    void Tree(float w,float h){
        Fill(new Rect(0,0,w,h),new Color(.025f,.018f,.01f,.68f));
        float width=Mathf.Min(1380,w-28),height=Mathf.Min(555,h-28);
        float left=(w-width)/2,top=(h-height)/2;
        Frame(new Rect(left,top,width,height),iron,true);
        Frame(new Rect(left+10,top+10,width-20,height-20),Hex(0x211d18));
        Label(new Rect(left+28,top+20,width-220,37),"ДЕРЕВО ТЕХНОЛОГІЙ     /     "+Settlement.Ages[s.Era],width<1040?17:22,ivory,false,true);
        if(Button(new Rect(left+width-148,top+21,120,35),"Esc   Закрити")){science=false;return;}
        float col=(width-44)/6,row=(height-165)/2;
        int focus=s.Research;
        for(int k=0;k<6;k++){
            float x=left+22+col*k;
            Label(new Rect(x,top+63,col,32),Settlement.Ages[k],col<165?12:15,k<=s.Era?ivory:muted,true,true);
            Fill(new Rect(x+7,top+98,col-14,2),k<=s.Era?brass:Hex(0x604b34));
        }
        for(int j=0;j<12;j++){
            int n=Settlement.Order[j];
            bool done=s.Known(n),ready=s.Available(n),active=s.Research==n;
            float x=left+30+col*(j%6),y=top+112+row*(j/6);
            Rect r=new Rect(x,y,col-16,row-20);
            if(j%6>0)Fill(new Rect(x-16,r.center.y-2,16,4),ready?brass:Hex(0x594938));
            if(n==11)Fill(new Rect(r.center.x-2,y-20,4,20),s.Known(10)?brass:Hex(0x594938));
            bool hot=r.Contains(Event.current.mousePosition);
            if(hot)focus=n;
            if(spearGuide&&n==(s.Known(1)?2:1)&&!done){
                Fill(Inset(r,-3),Hex(0xffce6a));
                Fill(Inset(r,-1),iron);
            }
            Frame(r,done?Hex(0x284333):active?Hex(0x76532f):hot?Hex(0x583e26):ready?Hex(0x39332a):Hex(0x252528));
            if(!ready)Fill(Inset(r,1),new Color(.11f,.11f,.12f,.68f));
            Label(new Rect(x+4,y+6,r.width-8,22),done?"Відкрито":active?"Досліджуємо":ready?"Доступно":"Закрито",12,done?mint:muted,true);
            Label(new Rect(x+4,y+26,r.width-8,36),Settlement.Tech[n],col<166?13:16,ready?ivory:muted,true,true);
            if(r.height>=121)Label(new Rect(x+7,y+61,r.width-14,r.height-96),Settlement.Effects[n],13,muted,true);
            Label(new Rect(x+5,r.yMax-32,r.width-10,22),done?"100%":s.Seconds(n)+" с",13,done?mint:ivory,true);
            Fill(new Rect(x+5,r.yMax-10,(r.width-10)*s.Science[n]/Settlement.Duration[n],5),done?mint:brass);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)&&!done&&ready){s.Study(n);focus=n;}
        }
        string tip=focus<0?"Виберіть дослідження. Після зміни теми попередній прогрес зберігається.":Settlement.Tech[focus]+"   •   "+Settlement.Effects[focus];
        if(focus>=0&&!s.Available(focus))tip+="   •   Потрібно  "+string.Join(", ",Settlement.Needs[focus].Where(i=>!s.Known(i)).Select(i=>Settlement.Tech[i]).ToArray());
        if(spearGuide&&!s.Known(2)&&focus<0)tip="Списники    •    Знаряддя → Бронзові списи    •    Потім виберіть робітника й натисніть 4";
        Label(new Rect(left+25,top+height-58,width-50,42),tip,15,ivory,true);
    }
 }
}

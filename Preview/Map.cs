using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using FoE;
class Map : Form {
 Valley v;
 Bitmap terrain;
 Timer timer=new Timer();
 Session game;
 bool journal;
 readonly System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
 string slot=Session.Slot;
 void FileAction(bool save){
  try{
   if(save){game.Save(slot);msg="Партію збережено";}
   else{
    bool backup;game=game.Load(slot,out backup);v=game.World;
    drag=false;Landscape();msg=backup?"Відновлено резервну копію":"Партію завантажено";
   }
  }catch(Exception){msg=save?"Не вдалося зберегти":"Немає справної копії";}
  watch.Restart();Invalidate();
 }
 bool drag;
 Point anchor,cur;
 float zoom=1,fx=64,fy=48;
 float S {get{return zoom*Math.Min(ClientSize.Width/128f,(ClientSize.Height-120)/96f);}}
 float X {get{return ClientSize.Width*.5f-fx*S;}}
 float Y {get{return ClientSize.Height*.5f-fy*S;}}
 string msg="Переведіть загін на східний берег";
 Font head=new Font("Georgia",16,FontStyle.Bold),body=new Font("Segoe UI",10),small=new Font("Segoe UI",9,FontStyle.Bold);
 static Color C(int hex){return Color.FromArgb(hex>>16,(hex>>8)&255,hex&255);}
 static Brush B(int c){return new SolidBrush(C(c));}
 Brush gold=B(0xf7ce7d),bg=B(0x122729),pale=B(0xdae6df),blue=B(0x133c77),light=B(0x83cbff),dark=B(0x102c3a);
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
  using(Map m=new Map()){
   if(args.Length==1&&args[0]=="--check"){
    using(Bitmap b=new Bitmap(1100,760))using(Graphics g=Graphics.FromImage(b)){m.PaintBoard(g);b.Save("preview.png");m.OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,760,380,0));m.game.Advance(9.55);m.slot=System.IO.Path.GetFullPath("test-"+Guid.NewGuid().ToString("N")+".sav");m.OnKeyDown(new KeyEventArgs(Keys.F5));m.OnKeyDown(new KeyEventArgs(Keys.T));m.OnKeyDown(new KeyEventArgs(Keys.F9));System.IO.File.Delete(m.slot);if(m.v.Units.Length!=100||m.game.Tick!=95)return;m.OnKeyDown(new KeyEventArgs(Keys.J));m.PaintBoard(g);b.Save("crossing02.png");m.game.Advance(31);if(!m.v.Orders.Any()&&m.v.Units.All(p=>p%128>66)){m.PaintBoard(g);b.Save("arrival.png");}}
    return;
   }
   Application.Run(m);
  }
 }
 public Map(){
  Text="The Fall of Empires   /   Олов’яний брід   •   0.2";
  ClientSize=new Size(1100,760);MinimumSize=new Size(940,650);DoubleBuffered=true;
  StartPosition=FormStartPosition.CenterScreen;ResizeRedraw=true;BackColor=C(0x263c37);
  ResetBoard(100);
  timer.Interval=40;timer.Tick+=(s,e)=>{double dt=watch.Elapsed.TotalSeconds;watch.Restart();if(game.Paused)return;int tick=game.Tick;game.Advance(Math.Min(dt,.25));if(game.Tick!=tick||v.Moving>0)Invalidate();};timer.Start();
 }
 void ResetBoard(int n){
  v=new Valley(128,96,61,66,new[]{46,49,80,81},n);
  TerrainPlan.Create(v,new[]{new[]{16,48},new[]{111,48}});v.Spawn(19,48);
  game=new Session(v);fx=64;fy=48;zoom=1;drag=false;msg="Переведіть загін на східний берег";Landscape();watch.Restart();
 }
 void Landscape(){
  if(terrain!=null)terrain.Dispose();terrain=new Bitmap(2048,1536);
  using(Graphics g=Graphics.FromImage(terrain)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   var rng=new Random(884);
   g.Clear(C(0x9daa64));
   using(var turf=B(0xa9b775))using(var wood=B(0x405e35))using(var shade=B(0x627941))using(var leaf=B(0x688845))using(var glint=B(0x80a156))
   using(var river=B(0x337d87))using(var shallow=B(0x54a49d))using(var edge=B(0xc5bd81))using(var ripple=B(0x87c7bb))using(var sand=B(0xd7bb80)){
    for(int i=0;i<3400;i++){
     int x=rng.Next(2048),y=rng.Next(1536);
     g.FillEllipse(turf,x,y,rng.Next(20,120),rng.Next(6,35));
    }
    using(Pen road=new Pen(C(0xbfaa6d),33))g.DrawBezier(road,260,780,680,650,1420,892,1784,780);
    g.FillRectangle(edge,950,0,148,1536);g.FillRectangle(shallow,976,0,96,1536);g.FillRectangle(river,987,0,74,1536);
    for(int i=0;i<230;i++)g.FillEllipse(ripple,980+rng.Next(68),rng.Next(1536),rng.Next(4,20),2);
    for(int j=0;j<2;j++){
     int y=v.Crossings[j*2]*16,h=16*(v.Crossings[j*2+1]-v.Crossings[j*2]+1);
     g.FillRectangle(v.Closed[j]?dark:sand,962,y,124,h);
     for(int x=973;x<1081;x+=16)g.FillRectangle(v.Closed[j]?Brushes.IndianRed:edge,x,y+4,6,h-8);
    }
    for(int i=0;i<33000;i++)g.FillRectangle(i%3==0?shade:turf,rng.Next(2)==0?rng.Next(945):1105+rng.Next(940),rng.Next(1536),rng.Next(1,6),2);
    for(int p=0;p<v.At.Length;p++){
     if(!v.Blocked[p])continue;
     int x=(p%128)*16+rng.Next(-6,7),y=(p/128)*16+rng.Next(-6,7);
     int sz=rng.Next(16,31);g.FillEllipse(wood,x-4,y,sz+5,sz);g.FillEllipse(leaf,x-5,y-4,sz,sz);g.FillEllipse(glint,x-3,y-3,sz*.6f,sz*.6f);
    }
    foreach(int x in new[]{264,1784}){
     g.FillEllipse(edge,x-54,722,108,108);
     for(int k=-1;k<=1;k++){
      int a=x+k*29,b=770+(k==0?-16:13);
      g.FillRectangle(Brushes.Bisque,a-14,b,28,30);
      g.FillPolygon(Brushes.Sienna,new[]{new Point(a-21,b+6),new Point(a,b-21),new Point(a+21,b+6)});
      g.FillRectangle(dark,a-5,b+14,10,16);
     }
     g.FillRectangle(dark,x-2,686,4,51);g.FillRectangle(x<500?blue:Brushes.Firebrick,x,686,39,23);
    }
   }
  }
  Invalidate();
 }
 Rectangle Selection(){return Rectangle.FromLTRB(Math.Min(anchor.X,cur.X),Math.Min(anchor.Y,cur.Y),Math.Max(anchor.X,cur.X),Math.Max(anchor.Y,cur.Y));}
 PointF Unit(int i){
  int p=v.Units[i],q=v.Previous[i];float t=game.Blend;
  return new PointF(X+S*(.5f+p%128*t+q%128*(1-t)),Y+S*(.5f+p/128*t+q/128*(1-t)));
 }
 void Label(Graphics g,string s,int x,int y,int w){
  g.FillRectangle(bg,x,y,w,25);g.DrawString(s,small,gold,x+7,y+3);
 }
 void PaintBoard(Graphics g){
  int w=ClientSize.Width,h=ClientSize.Height;
  g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(C(0x263c37));
  g.DrawImage(terrain,X,Y,128*S,96*S);
  foreach(var o in v.Orders)foreach(int p in o.Slots)g.FillRectangle(gold,X+S*(p%128+.35f),Y+S*(p/128+.35f),S*.3f,S*.3f);
  for(int i=0;i<v.Units.Length;i++){
   PointF pt=Unit(i);float x=pt.X,y=pt.Y,r=S*.47f;
   g.FillEllipse(v.Selected[i]?gold:dark,x-r,y-r,2*r,2*r);
   g.FillEllipse(blue,x-r*.77f,y-r*.77f,r*1.54f,r*1.54f);
   g.FillEllipse(light,x-r*.44f,y-r*.65f,r*.89f,r*.89f);
  }
  if(drag)g.DrawRectangle(Pens.White,Selection());
  for(int j=0;j<2;j++)Label(g,(j==0?"1   БРІД":"2   ОБХІД")+(v.Closed[j]?"    ×":""),(int)(X+64*S)-43,(int)(Y+v.Crossings[j*2]*S)-61,89);
  g.FillRectangle(bg,0,0,w,54);g.FillRectangle(bg,0,h-58,w,58);
  g.DrawString("Олов’яний брід",head,gold,18,13);
  g.DrawString("Вибрано   "+v.Selected.Count(z=>z)+" / "+v.Units.Length,body,pale,245,19);
  g.DrawString(v.Stalled?"Шлях перекрито":msg,body,gold,415,19);
    g.DrawString(game.Clock,small,gold,w-105,20);
  if(journal){
   int left=w-307;
   g.FillRectangle(bg,left,65,297,62+24*Math.Max(1,Math.Min(7,game.Sequence)));
   g.DrawString("ЖУРНАЛ НАКАЗІВ    /    "+game.Sequence,small,gold,left+14,78);
   int row=108;
   if(game.Sequence==0)g.DrawString("Ще немає наказів",body,pale,left+14,row);
   foreach(string line in game.Recent){g.DrawString(line,body,pale,left+14,row);row+=24;}
  }
  g.DrawString("ЛКМ   вибір      ПКМ   рух      F   усі      X   стій      1 / 2   переправи      Пробіл   пауза      R   спочатку",body,pale,18,h-52);
  g.DrawString("F5   зберегти     F9   відновити     J   журнал     V   швидкість     T   100 / 1 000     WASD   камера     Колесо   масштаб",body,pale,18,h-29);
 }
 protected override void OnPaint(PaintEventArgs e){PaintBoard(e.Graphics);}
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Y<54||e.Y>ClientSize.Height-58||journal&&e.X>=ClientSize.Width-307&&e.Y<127+24*Math.Max(1,Math.Min(7,game.Sequence)))return;
  if(e.Button==MouseButtons.Left){drag=true;cur=anchor=e.Location;}
  if(e.Button==MouseButtons.Right){
   int n=v.Selected.Count(b=>b);
   msg=n==0?"Виберіть загін":game.Move((int)Math.Floor((e.X-X)/S),(int)Math.Floor((e.Y-Y)/S),(int)Math.Ceiling(Math.Sqrt(n)))?"Наказ прийнято":"Оберіть вільну клітинку";
  }
  Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){if(drag){cur=e.Location;Invalidate();}}
 protected override void OnMouseUp(MouseEventArgs e){
  if(!drag||e.Button!=MouseButtons.Left)return;
  drag=false;cur=e.Location;var r=Selection();int nearest=-1;float best=256;
  for(int i=0;i<v.Units.Length;i++){
   PointF p=Unit(i);if((ModifierKeys&Keys.Shift)==0)v.Selected[i]=false;
   if(r.Width+r.Height<7){float d=(p.X-cur.X)*(p.X-cur.X)+(p.Y-cur.Y)*(p.Y-cur.Y);if(d<best){best=d;nearest=i;}}
   else if(r.Contains(Point.Round(p)))v.Selected[i]=true;
  }
  if(nearest>=0)v.Selected[nearest]=true;
  Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  float x=(e.X-X)/S,y=(e.Y-Y)/S;zoom=Math.Min(5,Math.Max(1,zoom*(e.Delta>0?1.2f:1/1.2f)));
  fx+=x-(e.X-X)/S;fy+=y-(e.Y-Y)/S;Clamp();
 }
 void Clamp(){
  fx=Math.Min(128-64/zoom,Math.Max(64/zoom,fx));fy=Math.Min(96-48/zoom,Math.Max(48/zoom,fy));Invalidate();
 }
 protected override void OnKeyDown(KeyEventArgs e){
  switch(e.KeyCode){
   case Keys.T:ResetBoard(v.Units.Length==100?1000:100);break;
      case Keys.Space:game.Pause();watch.Restart();break;
   case Keys.V:game.Speed();break;
   case Keys.J:journal=!journal;break;
   case Keys.F5:FileAction(true);break;
   case Keys.F9:FileAction(false);break;
   case Keys.X:game.Stop();msg="Загін зупинено";break;
   case Keys.R:ResetBoard(v.Units.Length);break;
   case Keys.F:for(int i=0;i<v.Units.Length;i++)v.Selected[i]=true;break;
   case Keys.A:fx-=4/zoom;break;case Keys.D:fx+=4/zoom;break;
   case Keys.W:fy-=4/zoom;break;case Keys.S:fy+=4/zoom;break;
   case Keys.D1:case Keys.D2:
    msg=game.Toggle(e.KeyCode==Keys.D1?0:1)?"Карту оновлено":"На переправі є бійці";Landscape();break;
  }
  Clamp();
 }
}






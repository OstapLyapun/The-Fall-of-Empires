using FoE;
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Diagnostics;

class VillageView:Form {
 Settlement s=Settlement.New();
 Timer timer=new Timer();
 Stopwatch sw=Stopwatch.StartNew();
 double elapsed;
 float size=32, cx=31,cy=35;
 int mode=-1;
 bool drag,journal,tech;
 PointF anchor,mouse;
 HashSet<Keys> keys=new HashSet<Keys>();
 float sx{get{return ClientSize.Width/1280f;}}
 float sy{get{return ClientSize.Height/800f;}}
 float X(float x){return 640+(x-cx)*size;}
 float Y(float y){return 366+(y-cy)*size*.655f;}
 int MX{get{return (int)Math.Round((mouse.X-640)/size+cx);}}
 int MY{get{return (int)Math.Round((mouse.Y-366)/(.655f*size)+cy);}}
 static Color C(int n){return Color.FromArgb(n>>16,(n>>8)&255,n&255);}
 static Brush B(int n){return new SolidBrush(C(n));}
 static Bitmap Img(string name){using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png"))using(var b=new Bitmap(r))return new Bitmap(b);}
 Bitmap grass=Img("Grass"),sheet=Img("Village"),people=Img("People");
 Bitmap[] sprites=new Bitmap[13];
 Bitmap terrain;
 Font label=new Font("Segoe UI",12,FontStyle.Regular,GraphicsUnit.Pixel),normal=new Font("Segoe UI",15,FontStyle.Regular,GraphicsUnit.Pixel),bold=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel),heading=new Font("Georgia",23,FontStyle.Bold,GraphicsUnit.Pixel);
 Brush gold=B(0xeac283),ivory=B(0xfff6dc),muted=B(0xc1caba),dark=B(0x172724),panel=B(0x223631),accent=B(0x35564c);
 Pen line=new Pen(C(0x796d50)),goldpen=new Pen(C(0xffda8a),1.6f);
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  try{
   using(var m=new VillageView()){
    if(args.Length>0&&args[0]=="--check"){
      using(Bitmap b=new Bitmap(1280,800))using(Graphics g=Graphics.FromImage(b)){
       m.Draw(g);b.Save("village.png");
              m.tech=true;m.Draw(g);b.Save("research.png");
       m.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,905,410,0));
       for(int j=0;j<160;j++)m.s.Step();
       m.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,495,686,0));
       m.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,704,534,0));
       for(int j=0;j<160;j++)m.s.Step();
       if(!m.s.Sites.Any(a=>a.K==8&&a.Ready))throw new Exception("Field test");
       m.s.Study(1);for(int j=0;j<200;j++)m.s.Step();m.s.Study(2);for(int j=0;j<250;j++)m.s.Step();
       m.s.Stop();m.s.Recruit();m.s.Recruit();
       m.Draw(g);b.Save("farm.png");
      }
      return 0;
    }
    Application.Run(m);
   }
   return 0;
  }catch(Exception ex){if(args.Length>0)File.WriteAllText("error.txt",ex.ToString());else MessageBox.Show(ex.Message);return 1;}
 }
 VillageView(){
  Text="The Fall of Empires   /   Олов’яний брід   0.3";
  ClientSize=new Size(1280,800);MinimumSize=new Size(980,650);DoubleBuffered=true;ResizeRedraw=true;StartPosition=FormStartPosition.CenterScreen;
  var rects=new[]{new Rectangle(10,10,451,383),new Rectangle(470,52,344,324),new Rectangle(824,60,424,337),
   new Rectangle(6,424,436,415),new Rectangle(477,411,309,430),new Rectangle(874,404,347,437),
   new Rectangle(7,889,402,301),new Rectangle(413,882,429,325),new Rectangle(844,890,405,317)};
  for(int i=0;i<13;i++){
   var r=i<9?rects[i]:new Rectangle((i-9)*543,0,543,724);
   int max=i<3?360:i<9?240:120;
   sprites[i]=new Bitmap(max,max*r.Height/r.Width);
   using(var g=Graphics.FromImage(sprites[i])){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(i<9?sheet:people,new Rectangle(0,0,max,sprites[i].Height),r,GraphicsUnit.Pixel);
   }
  }
  MakeTerrain();
  timer.Interval=32;
  timer.Tick+=(sender,e)=>{
   var dt=Math.Min(.25,sw.Elapsed.TotalSeconds);sw.Restart();
   if(!s.Paused){elapsed+=dt*s.Rate;while(elapsed>=.1){s.Step();elapsed-=.1;}}
   float d=(float)dt*510/size;
   if(keys.Contains(Keys.A))cx-=d;if(keys.Contains(Keys.D))cx+=d;
   if(keys.Contains(Keys.W))cy-=d;if(keys.Contains(Keys.S))cy+=d;
   Clamp();Invalidate();
  };
  sw.Restart();timer.Start();
 }
 protected override void Dispose(bool disposing){
  if(disposing){timer.Dispose();if(terrain!=null)terrain.Dispose();foreach(var b in sprites)if(b!=null)b.Dispose();sheet.Dispose();grass.Dispose();people.Dispose();}
  base.Dispose(disposing);
 }
 void MakeTerrain(){
  const int k=40;terrain=new Bitmap(96*k,76*k);
  var rng=new Random(225);
  using(var g=Graphics.FromImage(terrain)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var tex=new TextureBrush(grass,WrapMode.TileFlipXY))g.FillRectangle(tex,0,0,terrain.Width,terrain.Height);
   using(var tint=new SolidBrush(Color.FromArgb(42,146,142,90)))g.FillRectangle(tint,0,0,terrain.Width,terrain.Height);
   for(int i=0;i<105000;i++){
    float x=(float)rng.NextDouble()*96,y=(float)rng.NextDouble()*76;
    double d=Math.Min(Math.Abs(y-35-1.4*Math.Sin(x*.43)),Math.Min(Math.Abs(x-30+(y-35)*.42)+Math.Max(0,Math.Abs(y-35)-7),Math.Abs(y-34+.23*(x-16))+Math.Max(0,Math.Abs(x-22)-6)));
    if(d<rng.NextDouble()*1.45+.35){
     using(var brush=new SolidBrush(Color.FromArgb(44+rng.Next(45),194+rng.Next(33),154+rng.Next(30),101+rng.Next(30))))g.FillEllipse(brush,x*k,y*k,rng.Next(9,39),rng.Next(6,28));
    }
   }
   for(int i=0;i<17000;i++){
    double x=rng.NextDouble()*96,y=rng.NextDouble()*76;
    if(Math.Abs(y-35-1.4*Math.Sin(x*.43))<.96)
     using(var brush=new SolidBrush(Color.FromArgb(90,90,74,43)))g.FillEllipse(brush,(float)x*k,(float)y*k,5,4);
   }
   for(int j=0;j<terrain.Height;j++){
    double y=(double)j/k;
    int x=(int)(Settlement.Bank(y)*k);
    bool ford=Math.Abs(y-35)<2.5||Math.Abs(y-61)<1.5;
    using(var p=new Pen(Color.FromArgb(165,164,144,95)))g.DrawLine(p,x-26-rng.Next(14),j,x+268+rng.Next(14),j);
        if(ford){
      using(var gravel=new Pen(Color.FromArgb(95,184,165,116)))g.DrawLine(gravel,x,j,x+240,j);
      using(var pool=new Pen(Color.FromArgb(45+rng.Next(35),67,122,120)))g.DrawLine(pool,x+rng.Next(25),j,x+240-rng.Next(25),j);
      continue;
    }
    using(var p=new Pen(C(0x639788)))g.DrawLine(p,x-rng.Next(6),j,x+240+rng.Next(6),j);
    using(var p=new Pen(C(0x396f73)))g.DrawLine(p,x+9+rng.Next(5),j,x+222+rng.Next(5),j);
    using(var p=new Pen(C(0x285766)))g.DrawLine(p,x+42+rng.Next(8),j,x+195+rng.Next(8),j);
   }
   for(int i=0;i<5200;i++){
    double y=rng.NextDouble()*76;int x=(int)(Settlement.Bank(y)*k);
    using(var b=new SolidBrush(Color.FromArgb(rng.Next(12,84),189,207,179)))g.FillEllipse(b,x+rng.Next(226),(float)y*k,rng.Next(3,26),rng.Next(1,5));
   }
  }
 }
 void Shadow(Graphics g,float x,float y,float w,float h){
  for(int i=0;i<5;i++){
   using(var brush=new SolidBrush(Color.FromArgb(28,27,24,14)))g.FillEllipse(brush,x-w*.38f,y-h*.45f,w,h);
   w*=.86f;h*=.84f;
  }
 }
 void Sprite(Graphics g,int k,float x,float y,float width){
  var b=sprites[k];float h=width*b.Height/b.Width;
  g.DrawImage(b,x-width*.5f,y-h,width,h);
 }
 float WidthOf(Place p){
  float f=(p.X*19+p.Y*7)%13/13f;
  return size*(p.K==0?8.6f:p.K==1?5.4f:p.K==2?5.7f:p.K==8?6:p.K==6?2.25f:p.K==7?2.05f:p.K==4?2.7f+f:3.5f+f*1.4f);
 }
 void ShowPlace(Graphics g,Place p){
  float x=X(p.X),y=Y(p.Y),w=WidthOf(p);
  float foot=y+(p.Radius>0?w*.24f:w*.12f);
  if(x< -w||x>1280+w||foot<50||foot>700+w*1.7f)return;
  Shadow(g,x,y,w*1.15f,w*.41f);
  if(p.Ready)Sprite(g,p.K,x,foot,w);
  else{
   using(var timber=new Pen(C(0x684225),4)){
    for(int i=-2;i<=2;i++)g.DrawLine(timber,x+i*w/5,y-w*.3f,x+i*w/5,y+w*.12f);
    g.DrawLine(timber,x-w*.4f,y-w*.26f,x+w*.4f,y-w*.26f);
    g.DrawLine(timber,x-w*.4f,y+w*.1f,x+w*.4f,y+w*.1f);
   }
   g.FillRectangle(dark,x-42,y-26,84,10);g.FillRectangle(gold,x-40,y-24,80*(1-p.Work/(p.K==2?300f:200f)),6);
  }
 }
 PointF Pos(Villager a){return new PointF(X((float)a.X),Y((float)a.Y));}
 void Person(Graphics g,Villager a){
  var p=Pos(a);float x=p.X,y=p.Y;
  if(x< -50||x>1330||y<50||y>800)return;
  Shadow(g,x,y,size*1.1f,size*.41f);
  if(a.Selected)g.DrawEllipse(goldpen,x-size*.5f,y-size*.21f,size,size*.42f);
  int image=a.Soldier?11:a.Job>=0?s.Sites[a.Job].K>=7?9:10:s.People.IndexOf(a)%3==0?9:10;
  Sprite(g,image,x,y+size*.04f,size*(a.Soldier?1.48f:1.26f));
  if(a.Carry>0)g.FillEllipse(gold,x+size*.32f,y-size*1.4f,6,6);
 }
 void Draw(Graphics g){
  g.ResetTransform();g.ScaleTransform(sx,sy);
  g.Clear(C(0x2c4534));g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBilinear;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  g.DrawImage(terrain,X(0),Y(0),size*96,size*.655f*76);
  var ppl=s.People.OrderBy(a=>a.Y).ToArray();int i=0;
  foreach(var p in s.Sites.Where(s.Exists).OrderBy(a=>a.Y+a.Radius*.6)){
   while(i<ppl.Length&&ppl[i].Y<p.Y+p.Radius*.6)Person(g,ppl[i++]);
   ShowPlace(g,p);
  }
  while(i<ppl.Length)Person(g,ppl[i++]);
  if(mode>=0&&mouse.Y>63&&mouse.Y<650){
   float x=X(MX),y=Y(MY);bool ok=s.Fit(MX,MY);
   using(var b=new SolidBrush(Color.FromArgb(118,ok?Color.PaleGreen:Color.IndianRed)))g.FillRectangle(b,x-size*2.5f,y-size*1.64f,5*size,3.28f*size);
   if(ok)Sprite(g,mode,x,y+size,4*size);
  }
  if(drag){var r=Box();g.DrawRectangle(goldpen,r.X,r.Y,r.Width,r.Height);}
  Hud(g);
 }
 void Hud(Graphics g){
  g.FillRectangle(dark,0,0,1280,62);g.DrawLine(goldpen,0,61,1280,61);
  g.DrawString("Олов’яний брід",heading,gold,20,15);
  string[] names={"ЇЖА","ДЕРЕВИНА","КАМІНЬ","ЖИТЕЛІ","СПИСНИКИ"};
  string[] val={s.Food.ToString(),s.Wood.ToString(),s.Stone.ToString(),s.People.Count+" / "+s.Capacity,s.Troops.ToString()};
  int[] icons={7,3,6,9,11};
  for(int j=0;j<5;j++){
   int x=254+j*161;
   g.DrawLine(line,x-12,11,x-12,51);
   Sprite(g,icons[j],x+19,48,j>=3?33:42);
   g.DrawString(names[j],label,muted,x+47,8);g.DrawString(val[j],bold,ivory,x+47,27);
  }
  g.DrawString(s.Clock,bold,gold,1095,19);g.DrawString(s.Paused?"▶":"Ⅱ",heading,ivory,1223,15);
  g.FillRectangle(dark,0,650,1280,150);g.DrawLine(goldpen,0,650,1280,650);
  g.DrawString("ГРОМАДА",label,gold,20,663);
  g.DrawString("Вибрано   "+s.Selected,bold,ivory,20,684);
  g.DrawString("Вільні   "+s.People.Count(a=>a.Destination==-1&&!a.Soldier),normal,muted,20,708);
  g.FillRectangle(panel,21,738,146,6);g.FillRectangle(gold,21,738,146*s.Growth/900,6);
  string[] actions={"Житло","Склад","Поле","Списник","Наука"};
  string[] costs={"25 дерева","35 дер. + 5 кам.",s.Known(0)?"20 дерева":"Рільництво",s.Known(2)?"10 їжі + 4 дер.":"Бронзові списи",s.Research<0?"Дерево знань":Settlement.Tech[s.Research]};
  int[] icon={1,2,8,11,0};
  for(int j=0;j<5;j++){
   int x=190+130*j;bool active=mode==icon[j]||j==4&&tech;
   g.FillRectangle(active||mouse.X>=x&&mouse.X<x+123&&mouse.Y>=661&&mouse.Y<756?accent:panel,x,661,123,95);
   g.DrawRectangle(active?goldpen:line,x,661,123,95);
   Sprite(g,icon[j],x+61,710,j==3?36:54);
   g.DrawString((j+1).ToString(),label,gold,x+6,666);
   Center(g,actions[j],bold,ivory,x+61,711);Center(g,costs[j],label,muted,x+61,734);
  }
  g.DrawString("НАКАЗИ",label,gold,856,665);
  g.DrawString(mode<0?s.Notice:"ЛКМ — розмістити. ПКМ — скасувати.",normal,ivory,new RectangleF(854,687,413,56));
  if(s.Research>=0)g.FillRectangle(gold,856,744,390*s.Science[s.Research]/Settlement.Duration[s.Research],4);
  g.DrawLine(line,16,765,1264,765);
  g.DrawString("ЛКМ  вибір      ПКМ  робота / рух      F  робітники      X  стоп      WASD  огляд      V  темп      Пробіл  пауза      F5 / F9  запис / читання      J  журнал      F10  полігон",normal,muted,18,771);
  if(tech){
   g.FillRectangle(dark,824,332,435,301);g.DrawRectangle(goldpen,824,332,435,301);
   g.DrawString("Дослідження",heading,gold,844,345);g.DrawString("×",heading,ivory,1215,342);
   string[] effect={"Відкриває будівництво полів","7 ресурсів за рейс замість 5","Потребує знарядь. Відкриває призов"};
   for(int j=0;j<3;j++){
    int top=391+j*76;g.FillRectangle(j==s.Research?accent:panel,842,top,397,68);
    g.DrawString(Settlement.Tech[j],bold,ivory,852,top+7);
    g.DrawString(s.Known(j)?"Готово":((Settlement.Duration[j]-s.Science[j]+9)/10)+" с",normal,gold,1159,top+7);
    g.DrawString(effect[j],normal,muted,852,top+31);
    g.FillRectangle(gold,842,top+64,397*s.Science[j]/Settlement.Duration[j],3);
   }
  }
  if(journal){
   g.FillRectangle(dark,20,81,437,206);g.DrawString("ЖУРНАЛ",bold,gold,37,94);
   int j=0;foreach(var e in s.Log.Skip(Math.Max(0,s.Log.Count-6)))g.DrawString(e,normal,ivory,37,126+24*j++);
  }
 }
 void Center(Graphics g,string t,Font f,Brush b,float x,float y){g.DrawString(t,f,b,x-g.MeasureString(t,f).Width*.5f,y);}
 protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics);}
 void Clamp(){cx=Math.Max(640/size,Math.Min(96-640/size,cx));cy=Math.Max(310/(size*.655f),Math.Min(76-290/(size*.655f),cy));}
 RectangleF Box(){return RectangleF.FromLTRB(Math.Min(anchor.X,mouse.X),Math.Min(anchor.Y,mouse.Y),Math.Max(anchor.X,mouse.X),Math.Max(anchor.Y,mouse.Y));}
 void Action(int i){
  mode=-1;
  if(i==4){tech=!tech;return;}
  tech=false;
  if(i==3){s.Recruit();return;}
  if(i==2&&!s.Known(0)){tech=true;s.Notice="Спочатку дослідіть рільництво";return;}
  mode=new[]{1,2,8}[i];
 }
 void Pointer(MouseEventArgs e){mouse=new PointF(e.X/sx,e.Y/sy);}
 protected override void OnMouseMove(MouseEventArgs e){Pointer(e);}
 protected override void OnMouseWheel(MouseEventArgs e){
  Pointer(e);float x=(mouse.X-640)/size,y=(mouse.Y-366)/(.655f*size);
  size=Math.Max(14,Math.Min(65,size*(e.Delta>0?1.12f:.893f)));
  cx+=x-(mouse.X-640)/size;cy+=y-(mouse.Y-366)/(.655f*size);Clamp();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  Pointer(e);var x=mouse.X;var y=mouse.Y;
  if(e.Button==MouseButtons.Right&&mode>=0){mode=-1;return;}
  if(y<62){if(x>1200)s.Paused=!s.Paused;else if(x>1055)Speed();return;}
  if(y>=650){if(y>=661&&y<757&&x>=190&&x<840)Action((int)(x-190)/130);return;}
  if(tech&&x>=824&&y>=332){if(y>=391&&y<619)s.Study((int)(y-391)/76);tech=false;return;}
  if(mode>=0){if(s.Build(mode,MX,MY))mode=-1;return;}
  if(e.Button==MouseButtons.Left){drag=true;anchor=mouse;}
  if(e.Button==MouseButtons.Right){
   int site=-1;double best=double.MaxValue;
   for(int i=0;i<s.Sites.Count;i++){
    var a=s.Sites[i];if(!s.Exists(a))continue;
    var w=WidthOf(a);var foot=Y(a.Y)+w*(a.Radius>0?.24f:.12f);
    float h=w*sprites[a.K].Height/sprites[a.K].Width;
    double score=Math.Abs(X(a.X)-x)+Math.Abs(foot-h*.4-y);
    if(Math.Abs(x-X(a.X))<w*.47&&y>foot-h&&y<foot+6&&score<best){site=i;best=score;}
   }
   s.Command(MX,MY,site);
  }
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(!drag)return;Pointer(e);drag=false;var box=Box();float distance=size*1.2f;Villager nearest=null;
  foreach(var u in s.People){
   if((ModifierKeys&Keys.Shift)==0)u.Selected=false;
   var pt=Pos(u);pt.Y-=size*.65f;
   if(box.Width+box.Height<8){
    float d=Math.Abs(mouse.X-pt.X)+Math.Abs(mouse.Y-pt.Y);
    if(d<distance){distance=d;nearest=u;}
   }else if(box.Contains(pt))u.Selected=true;
  }
  if(nearest!=null)nearest.Selected=true;
 }
 void Speed(){s.Rate=s.Rate==4?1:s.Rate*2;}
 protected override void OnDeactivate(EventArgs e){keys.Clear();drag=false;base.OnDeactivate(e);}
 protected override void OnKeyUp(KeyEventArgs e){keys.Remove(e.KeyCode);}
 protected override void OnKeyDown(KeyEventArgs e){
  if(!keys.Add(e.KeyCode))return;
  if(e.KeyCode>=Keys.D1&&e.KeyCode<=Keys.D5){Action((int)e.KeyCode-(int)Keys.D1);return;}
  switch(e.KeyCode){
   case Keys.F:s.All();break;
   case Keys.X:s.Stop();break;
   case Keys.J:journal=!journal;break;
   case Keys.Escape:mode=-1;tech=false;journal=false;break;
   case Keys.Space:s.Paused=!s.Paused;break;
   case Keys.V:Speed();break;
   case Keys.Home:size=32;cx=31;cy=35;break;
   case Keys.F5:try{s.Save(Settlement.Slot);s.Notice="Поселення збережено";}catch(Exception ex){s.Notice=ex.Message;}break;
   case Keys.F9:try{try{s=Settlement.Load(Settlement.Slot);s.Notice="Поселення відновлено";}catch{s=Settlement.Load(Settlement.Slot+".bak");s.Notice="Відновлено резервну копію";}mode=-1;elapsed=0;}catch{s.Notice="Немає збереженої партії";}break;
   case Keys.F10:e.SuppressKeyPress=true;timer.Stop();using(var m=new Map())m.ShowDialog(this);sw.Restart();timer.Start();break;
  }
 }
}


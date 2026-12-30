using System;
using System.Collections.Generic;
namespace FoE {
    // Integer cells. One call to Step moves the front by at most one cell.
    public sealed partial class Valley {
        public readonly int W,H,L,R;
        public readonly int[] Crossings;
        public readonly bool[] Closed = new bool[2];
        public readonly bool[] Blocked;
        public readonly int[] At;
        public readonly int[] Units,Previous;
        public readonly bool[] Selected;
        readonly int[] queue,dist,delta,dead;
        readonly List<Order> orders=new List<Order>();
        public int Steps,Moving;
        public bool Stalled;
        public class Order {
            public List<int> Members=new List<int>();
            public SortedSet<int> Slots=new SortedSet<int>();
            public int Target;
        }
        readonly Order[] owner;
        public IEnumerable<Order> Orders { get { return orders; } }
        public int Index(int x,int y){return x+y*W;}
        public bool Water(int p){return p%W>=L && p%W<=R;}
        public int Crossing(int p){
            if(!Water(p))return -1;
            for(int i=0;i<2;i++) if(p/W>=Crossings[i*2] && p/W<=Crossings[i*2+1])return i;
            return -1;
        }
        public bool Walk(int p){
            if(p<0||p>=At.Length||Blocked[p])return false;
            if(!Water(p))return true;
            int k=Crossing(p);return k>=0&&!Closed[k];
        }
        public Valley(int w,int h,int l,int r,int[] crossings,int count){
            W=w;H=h;L=l;R=r;Crossings=crossings;
            dead=new int[W*H];Blocked=new bool[W*H];At=new int[W*H];dist=new int[W*H];queue=new int[W*H];
            delta=new int[]{1,-1,W,-W};
            Units=new int[count];Previous=new int[count];Selected=new bool[count];owner=new Order[count];
            for(int i=0;i<At.Length;i++) At[i]=-1;
            for(int i=0;i<count;i++)Units[i]=-1;
        }
        public void Spawn(int x,int y){
            int n=0;
            if(Units.Length==100){
                for(int j=-5;j<5;j++)for(int i=2;i<12;i++){
                    int p=Index(x+i,y+j);
                    if(!Walk(p)||At[p]!=-1)continue;
                    At[p]=n;Selected[n]=true;Units[n]=Previous[n]=p;n++;
                }
            }
            for(int radius=0;radius<Math.Max(W,H)&&n<Units.Length;radius++)
                for(int j=-radius;j<=radius&&n<Units.Length;j++)
                    for(int i=-radius;i<=radius&&n<Units.Length;i++){
                        if(Math.Max(Math.Abs(i),Math.Abs(j))!=radius||x+i<0||x+i>=L||y+j<0||y+j>=H)continue;
                        int p=Index(x+i,y+j);if(!Walk(p)||At[p]!=-1)continue;
                        At[p]=n;Selected[n]=true;Units[n]=Previous[n]=p;n++;
                    }
            if(n!=Units.Length)throw new InvalidOperationException("Not enough spawn cells");
        }
        public bool Toggle(int k){
            if(!Closed[k])foreach(int p in Units)if(Crossing(p)==k)return false;
            Closed[k]=!Closed[k];return true;
        }
        public void Stop(){
            foreach(var o in orders) o.Members.RemoveAll(delegate(int u){if(!Selected[u])return false;owner[u]=null;return true;});
            orders.RemoveAll(o=>o.Members.Count==0);Stalled=false;
        }
        public bool Move(int x,int y,int columns){
            if(x<0||x>=W||y<0||y>=H||!Walk(Index(x,y)))return false;
            var o=new Order();o.Target=Index(x,y);
            for(int i=0;i<Units.Length;i++)if(Selected[i])o.Members.Add(i);
            int count=o.Members.Count;if(count==0)return false;
            columns=Math.Max(1,Math.Min(columns,count));
            int rows=(count+columns-1)/columns;
            for(int pad=0;pad<Math.Max(W,H)&&o.Slots.Count<count;pad++)
              for(int j=-rows/2-pad;j<rows-rows/2+pad&&o.Slots.Count<count;j++)
               for(int i=-columns/2-pad;i<columns-columns/2+pad&&o.Slots.Count<count;i++){
                if(x+i<0||x+i>=W||y+j<0||y+j>=H)continue;
                int p=Index(x+i,y+j);
                if(Water(p)&&p!=o.Target||!Walk(p)||At[p]>=0&&!Selected[At[p]])continue;
                if(x<L&&x+i>=L||x>R&&x+i<=R)continue;
                bool taken=false;foreach(var old in orders)if(old.Slots.Contains(p)&&old.Members.Exists(u=>!Selected[u]))taken=true;
                if(!taken)o.Slots.Add(p);
               }
            if(o.Slots.Count<count)return false;
            Stop();orders.Add(o);foreach(int u in o.Members)owner[u]=o;
            return true;
        }
        bool Done(Order o){
            foreach(int u in o.Members)if(!o.Slots.Contains(Units[u]))return false;
            foreach(int u in o.Members)owner[u]=null;
            return true;
        }
        // Multi-source breadth-first field. The queue visits nearer cells first,
        // so followers can take the cell just vacated by the unit ahead.
        void Advance(Order o){
            for(int p=0;p<dist.Length;p++)dist[p]=-1;
            int tail=0;
            foreach(int p in o.Slots)if(At[p]<0&&Walk(p)){dist[p]=0;queue[tail++]=p;}
            int moves=0;
            for(int head=0;head<tail;head++){
                int p=queue[head];
                foreach(int d in delta){
                    int q=p+d;
                    if(!Walk(q)||Math.Abs(p%W-q%W)>1)continue;
                    if(dist[q]<0&&(At[q]<0||owner[At[q]]==o)){
                        dist[q]=dist[p]+1;queue[tail++]=q;
                    }
                }
            }
            // Follow descending paths from outside the formation. Only shift
            // settled ranks if a trailing soldier needs to pass through them.
            for(int h=0;h<tail;h++){
                int p=queue[h],u=At[p];
                if(u<0||owner[u]!=o||o.Slots.Contains(p)||Previous[u]!=p)continue;
                if(Shift(p,o))moves++;
            }
            Moving+=moves;
            if(moves==0)Stalled=true;
        }
        bool Shift(int p, Order o){
            if(dead[p]==Steps)return false;
            int u=At[p];
            foreach(int d in delta){
                int q=p+d;
                if(q<0||q>=At.Length||Math.Abs(p%W-q%W)>1||dist[q]!=dist[p]-1)continue;
                int a=At[q];
                if(a>=0&&(owner[a]!=o||Previous[a]!=q||!o.Slots.Contains(q)||!Shift(q,o)))continue;
                Units[u]=q;At[q]=u;At[p]=-1;return true;
            }
            dead[p]=Steps;return false;
        }
        public void Step(){
            Steps++;Moving=0;Stalled=false;
            Array.Copy(Units,Previous,Units.Length);
            for(int i=orders.Count-1;i>=0;i--){
                Order o=orders[i];
                if(!Done(o)){Advance(o);if(!Done(o))continue;}
                orders.RemoveAt(i);
            }
        }
    }
}






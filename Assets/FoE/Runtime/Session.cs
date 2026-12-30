using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace FoE {
 public sealed partial class Valley {
    internal void WriteState(BinaryWriter w){
        w.Write(Units.Length);w.Write(Moving);w.Write(Stalled);
        foreach(bool b in Closed)w.Write(b);
        for(int i=0;i<Units.Length;i++){w.Write(Units[i]);w.Write(Previous[i]);w.Write(Selected[i]);}
        w.Write(orders.Count);
        foreach(Order o in orders){
            w.Write(o.Target);w.Write(o.Members.Count);
            foreach(int u in o.Members)w.Write(u);
            w.Write(o.Slots.Count);foreach(int p in o.Slots)w.Write(p);
        }
    }
    internal static Valley ReadState(BinaryReader r,Valley template,int steps){
        int n=Session.Range(r,1,1000);
        Valley v=new Valley(template.W,template.H,template.L,template.R,template.Crossings,n);
        Array.Copy(template.Blocked,v.Blocked,v.Blocked.Length);
        v.Steps=steps;v.Moving=Session.Range(r,0,n);v.Stalled=r.ReadBoolean();
        for(int i=0;i<2;i++)v.Closed[i]=r.ReadBoolean();
        int max=v.At.Length-1;
        for(int u=0;u<n;u++){
            int p=Session.Range(r,0,max);
            if(!v.Walk(p)||v.At[p]>=0)throw new InvalidDataException();
            v.Units[u]=p;v.At[p]=u;v.Previous[u]=Session.Range(r,0,max);v.Selected[u]=r.ReadBoolean();
        }
        int count=Session.Range(r,0,n);
        for(int i=0;i<count;i++){
            Order o=new Order();o.Target=Session.Range(r,0,max);
            int members=Session.Range(r,1,n);
            for(int j=0;j<members;j++){
                int u=Session.Range(r,0,n-1);if(v.owner[u]!=null)throw new InvalidDataException();
                o.Members.Add(u);v.owner[u]=o;
            }
            int slots=Session.Range(r,members,n);
            for(int j=0;j<slots;j++)if(!o.Slots.Add(Session.Range(r,0,max)))throw new InvalidDataException();
            v.orders.Add(o);
        }
        return v;
    }
 }
 public sealed class Session {
    public readonly Valley World;
    public int Tick {get;private set;}
    public int Rate {get;private set;}
    public bool Paused {get;private set;}
    public int Sequence {get;private set;}
    double fraction;
    readonly List<string> events=new List<string>();
    public IEnumerable<string> Recent {get{return events.Skip(Math.Max(0,events.Count-7));}}
    public string Clock {get{return string.Format("{0:00}:{1:00}   {2}",Tick/600,Tick/10%60,Paused?"Ⅱ":Rate+"×");}}
    public float Blend {get{return (float)((Tick%2+fraction)*.5);}}
    public Session(Valley world){World=world;Rate=1;}
    void Log(string action){
        Sequence++;
        events.Add(string.Format("{0:00}:{1:00}   {2}",Tick/600,Tick/10%60,action));
        if(events.Count>256)events.RemoveAt(0);
    }
    public void Pause(){Paused=!Paused;Log(Paused?"Пауза":"Гра триває");}
    public void Speed(){Rate=Rate==4?1:Rate*2;Log("Швидкість ×"+Rate);}
    public void Stop(){World.Stop();Log("Зупинка загону");}
    public bool Toggle(int i){
        if(!World.Toggle(i))return false;
        Log((i==0?"Брід":"Обхід")+(World.Closed[i]?" закрито":" відкрито"));return true;
    }
    public bool Move(int x,int y,int columns){
        if(!World.Move(x,y,columns))return false;
        Log(string.Format("Рух до ({0}, {1})   ·   {2} бійців",x,y,World.Selected.Count(b=>b)));return true;
    }
    public void Advance(double seconds){
        if(Paused)return;
        fraction+=seconds*10*Rate;
        while(fraction>=1-1e-9){
            fraction=Math.Max(0,fraction-1);
            Tick++;if(Tick%2==0)World.Step();
        }
    }
    internal static int Range(BinaryReader r,int lo,int hi){
        int v=r.ReadInt32();if(v<lo||v>hi)throw new InvalidDataException();return v;
    }
    static byte[] MapKey(Valley v){
        using(var s=new MemoryStream())using(var w=new BinaryWriter(s))using(var hash=SHA256.Create()){
            w.Write(v.W);w.Write(v.H);w.Write(v.L);w.Write(v.R);
            foreach(int x in v.Crossings)w.Write(x);
            foreach(bool b in v.Blocked)w.Write(b);
            return hash.ComputeHash(s.ToArray());
        }
    }
    public byte[] Snapshot(){
        using(var s=new MemoryStream())using(var w=new BinaryWriter(s))using(var sha=SHA256.Create()){
            w.Write("FoE.TinFord.2");w.Write(MapKey(World));w.Write(Tick);w.Write(fraction);
            w.Write(Paused);w.Write(Rate);w.Write(Sequence);
            w.Write(events.Count);foreach(string e in events)w.Write(e);
            World.WriteState(w);w.Write(sha.ComputeHash(s.ToArray()));return s.ToArray();
        }
    }
    public static Session Restore(byte[] bytes,Valley map){
        if(bytes.Length<64||bytes.Length>1048576)throw new InvalidDataException();
        int size=bytes.Length-32;
        using(var hash=SHA256.Create())if(!hash.ComputeHash(bytes,0,size).SequenceEqual(bytes.Skip(size)))throw new InvalidDataException();
        using(var s=new MemoryStream(bytes,0,size))using(var r=new BinaryReader(s)){
            if(r.ReadString()!="FoE.TinFord.2"||!r.ReadBytes(32).SequenceEqual(MapKey(map)))throw new InvalidDataException();
            int t=Range(r,0,int.MaxValue-1);double f=r.ReadDouble();bool paused=r.ReadBoolean();int rate=Range(r,1,4);
            if(!(f>=0&&f<1)||rate==3)throw new InvalidDataException();
            int seq=Range(r,0,int.MaxValue),count=Range(r,0,Math.Min(256,seq));
            var list=new List<string>();for(int i=0;i<count;i++)list.Add(r.ReadString());
            var result=new Session(Valley.ReadState(r,map,t/2));
            if(s.Position!=size)throw new InvalidDataException();
            result.Tick=t;result.fraction=f;result.Rate=rate;result.Paused=paused;result.Sequence=seq;
            result.events.AddRange(list);return result;
        }
    }
    public static string Slot {get{
        string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(string.IsNullOrEmpty(root))root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local/share");
        return Path.Combine(root,"TheFallOfEmpires","TinFord-v2.sav");
    }}
    public void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(tmp,Snapshot());Restore(File.ReadAllBytes(tmp),World);
            if(File.Exists(path)){
                bool valid=true;
                try{Restore(File.ReadAllBytes(path),World);}catch(InvalidDataException){valid=false;}
                File.Replace(tmp,path,valid?path+".bak":null);
            }else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public Session Load(string path,out bool backup){
        backup=false;
        try{return Restore(File.ReadAllBytes(path),World);}
        catch(Exception e){
            if(!(e is InvalidDataException||e is IOException)||!File.Exists(path+".bak"))throw;
            backup=true;return Restore(File.ReadAllBytes(path+".bak"),World);
        }
    }
 }
}

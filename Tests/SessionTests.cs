using System;
using System.IO;
using System.Linq;
using FoE;
class SessionTests {
 static void Assert(bool b,string name){if(!b)throw new Exception(name);}
 static Session New(int n){
    var v=new Valley(128,96,61,66,new[]{46,49,80,81},n);
    TerrainPlan.Create(v,new[]{new[]{16,48},new[]{111,48}});v.Spawn(19,48);return new Session(v);
 }
 static void Match(Session a,Session b){
    Assert(a.Snapshot().SequenceEqual(b.Snapshot()),"different snapshots at "+a.Tick);
 }
 static void Test(string path){
    var a=New(100);
    a.Pause();a.Advance(10);Assert(a.Tick==0,"pause");a.Pause();
    a.Speed();a.Advance(.5);Assert(a.Tick==10,"2x");
    a.Speed();a.Advance(.25);Assert(a.Tick==20,"4x");a.Speed();
    Assert(a.Toggle(1)&&a.Move(95,48,10),"order");
    a.Advance(9.55);Assert(a.World.Units.Any(p=>a.World.Water(p)),"in river");
    a.World.Selected[30]=false;a.Pause();a.Save(path);
    bool backup;var copy=New(1000).Load(path,out backup);Assert(!backup,"primary");Match(a,copy);
    a.Pause();copy.Pause();
    for(int i=0;i<90;i++){a.Advance(.2);copy.Advance(.2);Match(a,copy);}
    Assert(!copy.World.Orders.Any()&&copy.World.Units.All(p=>p%128>66),"arrived");
    Console.WriteLine("PASS 10 Hz, rates, paused crossing, selection, restore 100 over 1000, 90 subsequent comparisons");
    var saved=File.ReadAllBytes(path);a.Save(path);a.Save(path);
    byte[] bytes=File.ReadAllBytes(path);bytes[25]^=1;File.WriteAllBytes(path,bytes);
    var recovered=a.Load(path,out backup);Assert(backup,"backup");Match(a,recovered);
    a.Save(path);Match(a,a.Load(path,out backup));Assert(!backup,"repaired");
    saved[5]^=2;
    try{Session.Restore(saved,a.World);throw new Exception("corruption");}catch(InvalidDataException){}
    var different=New(100);different.World.Blocked[20]=!different.World.Blocked[20];
    try{Session.Restore(a.Snapshot(),different.World);throw new Exception("map");}catch(InvalidDataException){}
    var large=New(1000);large.Move(95,48,32);large.Advance(2.2);Match(large,Session.Restore(large.Snapshot(),a.World));
    Console.WriteLine("PASS backup recovery, overwrite, corruption, map mismatch and 1000-unit snapshot");
    using(var host=new LocalHost(New(100)))
    using(var c1=new LocalClient(host.Port))
    using(var c2=new LocalClient(host.Port)){
        host.Join(0);host.Join(1);
        for(int i=0;i<2;i++){
            c1.Move(1,95,48,10);host.ReceiveMove(0);Assert(c1.Result(),"ack");
        }
        c2.Move(1,8,8,10);host.ReceiveMove(1);Assert(!c2.Result()&&host.Game.Sequence==1,"observer/duplicate");
        var one=New(100);var two=New(100);
        for(int i=0;i<22;i++){
            host.Game.Advance(.5);host.Publish();
            one=c1.Receive(one.World);two=c2.Receive(two.World);Match(host.Game,one);Match(one,two);
        }
        c2.Dispose();
        host.Game.Advance(15);
        using(var rejoin=new LocalClient(host.Port)){
            host.Join(1);host.Publish();one=c1.Receive(one.World);two=rejoin.Receive(two.World);
            Match(host.Game,one);Match(one,two);Assert(two.World.Units.All(p=>p%128>66),"client arrival");
        }
        Console.WriteLine("PASS two loopback TCP clients, duplicate suppression, observer, 23 paired states including reconnect");
    }
 }
 static int Main(){
    string dir=Path.Combine(Path.GetTempPath(),"FoE-"+Guid.NewGuid().ToString("N"));
    string path=Path.Combine(dir,"test.sav");
    try{Test(path);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
    finally{File.Delete(path);File.Delete(path+".bak");if(Directory.Exists(dir))Directory.Delete(dir);}
 }
}

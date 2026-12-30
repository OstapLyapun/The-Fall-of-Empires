using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
namespace FoE {
 // Local test transport. The host owns the clock. Only the first seat can move troops.
 public sealed class LocalHost : IDisposable {
    readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
    readonly List<TcpClient> peers=new List<TcpClient>();
    public readonly Session Game;
    int latest;
    bool accepted;
    public LocalHost(Session game){Game=game;listener.Start(2);}
    public int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
    public void Join(int seat){
        if(seat<0||seat>1||seat>peers.Count)throw new ArgumentException();
        var socket=listener.AcceptTcpClient();socket.NoDelay=true;
        socket.ReceiveTimeout=5000;socket.SendTimeout=5000;
        if(seat==peers.Count)peers.Add(socket);
        else{peers[seat].Close();peers[seat]=socket;}
    }
    public void ReceiveMove(int seat){
        var stream=peers[seat].GetStream();
        var r=new BinaryReader(stream);int id=r.ReadInt32(),x=r.ReadInt32(),y=r.ReadInt32(),width=r.ReadInt32();
        bool result=false;
        if(seat==0&&id>0){
            if(id==latest+1){latest=id;accepted=Game.Move(x,y,width);}
            if(id==latest)result=accepted;
        }
        new BinaryWriter(stream).Write(result);
    }
    public void Publish(){
        byte[] data=Game.Snapshot();
        foreach(var peer in peers){
            var w=new BinaryWriter(peer.GetStream());w.Write(data.Length);w.Write(data);
        }
    }
    public void Dispose(){foreach(var p in peers)p.Close();listener.Stop();}
 }
 public sealed class LocalClient : IDisposable {
    readonly TcpClient socket=new TcpClient();
    readonly BinaryReader reader;
    readonly BinaryWriter writer;
    public LocalClient(int port){
        socket.Connect(IPAddress.Loopback,port);socket.NoDelay=true;
        socket.ReceiveTimeout=5000;socket.SendTimeout=5000;
        reader=new BinaryReader(socket.GetStream());writer=new BinaryWriter(socket.GetStream());
    }
    public void Move(int sequence,int x,int y,int columns){
        writer.Write(sequence);writer.Write(x);writer.Write(y);writer.Write(columns);
    }
    public bool Result(){return reader.ReadBoolean();}
    public Session Receive(Valley map){
        int size=Session.Range(reader,64,1048576);
        return Session.Restore(reader.ReadBytes(size),map);
    }
    public void Dispose(){socket.Close();}
 }
}

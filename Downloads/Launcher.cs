using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
[assembly: AssemblyTitle("The Fall of Empires alpha 1.6")]
[assembly: AssemblyVersion("1.6.0.0")]
class Launcher {
    [STAThread]
    static int Main(string[] args){
        try{
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TheFallOfEmpires","Windows");
            bool extract=args.Length==2 && args[0]=="--extract";
            string dir=extract?Path.GetFullPath(args[1]):Path.Combine(root,"alpha-1.6-"+typeof(Launcher).Module.ModuleVersionId.ToString("N").Substring(0,8));
            string game=Path.Combine(dir,"TheFallOfEmpires.exe");
            if(extract||!File.Exists(game)){
                if(Directory.Exists(dir))throw new IOException("Папка вже існує. Виберіть іншу папку для розпакування.");
                string temp=dir+"-"+Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(temp);
                using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("game.zip"))
                using(var zip=new ZipArchive(data,ZipArchiveMode.Read))zip.ExtractToDirectory(temp);
                Directory.Move(temp,dir);
            }
            if(!extract)Process.Start(new ProcessStartInfo(game){WorkingDirectory=dir,UseShellExecute=false});
            return 0;
        }catch(Exception e){
            if(args.Length==0)MessageBox.Show(e.Message,"The Fall of Empires alpha 1.6");
            return 1;
        }
    }
}
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Threading.Tasks;
using System.Windows;
using D=System.Drawing;
using F=System.Windows.Forms;

class VaultChecks{
 [DllImport("user32")]static extern IntPtr WindowFromPoint(D.Point pt);
 [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32")]static extern void mouse_event(int flags,int x,int y,int data,int extra);
 static Nest app;
 static string path,dir;
 static void Log(string s){File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vault-checks.txt"),s+Environment.NewLine);}
 static bool Self(D.Point p){int id;GetWindowThreadProcessId(WindowFromPoint(p),out id);return id==System.Diagnostics.Process.GetCurrentProcess().Id;}
 static async Task Pair(D.Point p){
  if(!Native.Blank(p))throw new Exception("not blank");
  F.Cursor.Position=p;await Task.Delay(80);
  for(int i=0;i<2;i++){
   if(F.Cursor.Position!=p||!Native.Blank(p))throw new Exception("focus changed");
   mouse_event(2,0,0,0,0);await Task.Delay(30);mouse_event(4,0,0,0,0);await Task.Delay(68);
  }
  await Task.Delay(920);
 }
 static async Task Drag(D.Point start,D.Point end,bool into,bool desktop=false){
  await Task.Run(()=>{
   F.Cursor.Position=start;System.Threading.Thread.Sleep(110);
   if(F.Cursor.Position!=start||(into||desktop?WindowFromPoint(start)!=Native.Icons():!Self(start)))throw new Exception("start obstructed");
   mouse_event(2,0,0,0,0);
   try{
    System.Threading.Thread.Sleep(70);
    for(int n=1;n<=28;n++){
     F.Cursor.Position=new D.Point(start.X+(end.X-start.X)*n/28,start.Y+(end.Y-start.Y)*n/28);
     System.Threading.Thread.Sleep(20);
    }
    System.Threading.Thread.Sleep(130);
    if(F.Cursor.Position!=end||(into?!Self(end):!Native.Blank(end)))F.Cursor.Position=start;
   }finally{mouse_event(4,0,0,0,0);}
   if(!into){
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var list=Native.Icons();
    long covered=-1,visible=-1;
    while(watch.ElapsedMilliseconds<1100){
     if(covered<0&&WindowFromPoint(start)!=list)covered=watch.ElapsedMilliseconds;
     if(WindowFromPoint(end)==list){visible=watch.ElapsedMilliseconds;break;}
     System.Threading.Thread.Sleep(1);
    }
    Log((desktop?"desktop":"panel")+" ms source covered="+covered+" target exposed="+visible);
   }
  });
  await Task.Delay(1200);
 }

 static void Check(bool condition,string label){Log(label+"="+condition);if(!condition)throw new Exception(label);}
 static async Task Run(){
  var desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  string key="DN-"+Guid.NewGuid().ToString("N").Substring(0,10);
  path=Path.Combine(desk,key+".txt");
  string folder=Path.Combine(desk,key+"-dir"),link=Path.Combine(desk,key+".lnk");
  string probe=Path.Combine(dir,"Probe.exe");
  File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Probe.exe"),probe);
  byte[] bytes=null;
  app.db.dir=dir;app.db.Set("selective",1);app.db.Set("moveItems",1);app.db.EnsureVault();
  string stored=Path.Combine(app.db.Vault,Path.GetFileName(path));
  try{
   File.WriteAllText(path,key);
   app.Init();app.Open();await Task.Delay(1800);
   var shell=new DesktopView();var at=shell.Read()[path];
   var icon=new D.Point(at.X+30,at.Y+30);
   var view=app.views[0];var pt=view.PointToScreen(new Point(65,100));var dest=new D.Point((int)pt.X,(int)pt.Y);
   var landing=new[]{new D.Point(1000,400),new D.Point(1250,355),new D.Point(1400,280),new D.Point(850,185)}.First(p=>Native.Blank(p)&&WindowFromPoint(p)==Native.Icons());
   Check(Native.Blank(landing),"landing blank");
   await Drag(icon,dest,true);
   Check(!File.Exists(path)&&File.ReadAllText(stored)==key&&!shell.Read().ContainsKey(path),"real drag in removed native item");
   var moved=app.db.items.Single(e=>e.path==stored);moved.pin=true;moved.uses=7;app.db.Save();
   var reload=new Store{dir=dir};reload.Load();
   Check(reload.items.Any(e=>e.path==stored&&e.pin&&e.uses==7&&reload.Included(e)),"reload and pin");
   File.WriteAllText(path,key+"-conflict");
   try{reload.Release(new[]{reload.items.Single(e=>e.path==stored)});}catch(IOException){}
   Check(File.ReadAllText(path)==key+"-conflict"&&File.ReadAllText(stored)==key,"collision preserved both");
   File.Delete(path);await Task.Delay(1000);
   await Drag(dest,landing,false);await Task.Delay(1100);
   Check(File.Exists(path)&&File.ReadAllText(path)==key&&!File.Exists(stored),"real drag back");
   var actual=shell.Read()[path];
   Check(Math.Abs(actual.X+30-landing.X)<50&&Math.Abs(actual.Y+30-landing.Y)<65,"returned near pointer");
   Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"inner.txt"),key);
   dynamic wsh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic sc=wsh.CreateShortcut(link);sc.TargetPath=probe;sc.Save();bytes=File.ReadAllBytes(link);
   app.db.Scan();var pair=app.db.items.Where(e=>e.path==folder||e.path==link).ToArray();
   Check(pair.Length==2,"test inputs");
   app.db.Take(pair);
   var lnk=pair.Single(e=>e.group==0);var sub=pair.Single(e=>e.group==1);
   Check(File.ReadAllText(Path.Combine(sub.path,"inner.txt"))==key&&!Directory.Exists(folder)&&!File.Exists(link),"folder and shortcut moved");
   app.Launch(lnk,false);await Task.Delay(1400);
   Check(File.ReadAllText(Path.Combine(dir,"ran.txt"))=="ok","launch moved shortcut");
   app.db.Release(pair);
   Check(File.ReadAllText(Path.Combine(folder,"inner.txt"))==key&&File.Exists(link),"restored folder and shortcut");
   Check(Directory.GetFileSystemEntries(desk,key+"*").Length==3,"no copies");
   Log("complete");
  }finally{
   foreach(var root in new[]{desk,app.db.Vault}){
    var text=Path.Combine(root,Path.GetFileName(path));var shortcut=Path.Combine(root,Path.GetFileName(link));
    var d=Path.Combine(root,Path.GetFileName(folder));var inner=Path.Combine(d,"inner.txt");
    if(File.Exists(text)&&new[]{key,key+"-conflict"}.Contains(File.ReadAllText(text)))File.Delete(text);
    if(File.Exists(inner)&&File.ReadAllText(inner)==key)File.Delete(inner);
    if(Directory.Exists(d)&&!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
    if(bytes!=null&&File.Exists(shortcut)&&bytes.SequenceEqual(File.ReadAllBytes(shortcut)))File.Delete(shortcut);
   }
  }
 }
 [STAThread]static void Main(string[] args){
  if(args.Length==4&&args[0]=="/collection"){DesktopMask.Run(args,args[3]);return;}
  dir=Path.Combine(Path.GetTempPath(),"DeskNest-VaultTest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  var was=F.Cursor.Position;
  app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{try{await Run();}catch(Exception ex){Log(ex.ToString());}finally{F.Cursor.Position=was;app.Shutdown();}};
  app.Run();
 }
}

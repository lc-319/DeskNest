using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Threading.Tasks;
using System.Windows;
using D=System.Drawing;
using F=System.Windows.Forms;

partial class Island{
 internal D.Point GatherPoint(){
  var p=gatherText.PointToScreen(new Point(8,8));return new D.Point((int)p.X,(int)p.Y);
 }
 internal D.Point TestFile(string path){
  var box=grid.Children.OfType<System.Windows.Controls.Border>().First(b=>((Entry)b.Tag).path==path);
  var p=box.PointToScreen(new Point(35,35));return new D.Point((int)p.X,(int)p.Y);
 }
}
class GatherChecks{
 [DllImport("user32")]static extern IntPtr WindowFromPoint(D.Point pt);
 [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32")]static extern void mouse_event(int flags,int x,int y,int data,int extra);
 static Nest app;
 static D.Point original,second;
 static D.Color[] sample;
 static D.Color[] Patch(D.Bitmap b,int offset){
  var a=new D.Color[100];for(int i=0;i<100;i++)a[i]=b.GetPixel(10+4*(i%10),offset+10+4*(i/10));
  return a;
 }
 static bool Match(D.Color[] colors){
  int n=0;for(int i=0;i<100;i++){
   var a=colors[i];var b=sample[i];
   if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)<48)n++;
  }
  return n>=80;
 }
 static void Observe(){
  int samples=0,flash=0;
  using(var b=new D.Bitmap(60,120))using(var g=D.Graphics.FromImage(b)){
   var watch=System.Diagnostics.Stopwatch.StartNew();
   while(watch.ElapsedMilliseconds<500){
    g.CopyFromScreen(original,D.Point.Empty,new D.Size(60,60));
    g.CopyFromScreen(second,new D.Point(0,60),new D.Size(60,60));
    if(Match(Patch(b,0))||Match(Patch(b,60)))flash++;
    samples++;System.Threading.Thread.Sleep(3);
   }
  }
  Log("screen samples="+samples+" folder matches="+flash);
 }
 static string path,dir;
 static void Log(string s){File.AppendAllText(Path.Combine(dir,"checks.txt"),s+Environment.NewLine);}
 static bool Self(D.Point p){int id;GetWindowThreadProcessId(WindowFromPoint(p),out id);return id==System.Diagnostics.Process.GetCurrentProcess().Id;}
 static async Task Pair(D.Point p){
  if(!Native.Blank(p)||WindowFromPoint(p)!=Native.Icons())throw new Exception("not blank");
  F.Cursor.Position=p;await Task.Delay(80);
  for(int i=0;i<2;i++){
   if(F.Cursor.Position!=p||WindowFromPoint(p)!=Native.Icons())throw new Exception("focus changed");
   mouse_event(2,0,0,0,0);await Task.Delay(30);mouse_event(4,0,0,0,0);await Task.Delay(68);
  }
  await Task.Delay(920);
 }
 static async Task Drag(D.Point start,D.Point end,bool into,bool desktop=false){
  await Task.Run(()=>{
   F.Cursor.Position=start;System.Threading.Thread.Sleep(110);
   if(F.Cursor.Position!=start||(into||desktop?WindowFromPoint(start)!=Native.Icons():!Self(start)))throw new Exception("start obstructed");
   Task observe=null;
   mouse_event(2,0,0,0,0);
   try{
    System.Threading.Thread.Sleep(70);
    for(int n=1;n<=28;n++){
     F.Cursor.Position=new D.Point(start.X+(end.X-start.X)*n/28,start.Y+(end.Y-start.Y)*n/28);
     System.Threading.Thread.Sleep(20);
    }
    if(desktop){
     var targets=new System.Collections.Generic.HashSet<IntPtr>();
     int hits=0,steps=0;
     for(int pass=0;pass<4;pass++){
      for(int j=0;j<=26;j++){
       var pt=new D.Point(end.X+(pass%2==0?j:26-j)*21,end.Y);
       F.Cursor.Position=pt;System.Threading.Thread.Sleep(11);
       var hit=WindowFromPoint(pt);targets.Add(hit);steps++;
       if(hit==Native.Icons())hits++;
      }
     }
     Log("route="+start+" -> "+end+" panel hits="+targets.Count(h=>{int id;GetWindowThreadProcessId(h,out id);return id==System.Diagnostics.Process.GetCurrentProcess().Id;}));
     Log("held drag samples="+steps+" distinct windows="+targets.Count+" Explorer hits="+hits);
    }
    System.Threading.Thread.Sleep(130);
    observe=Task.Run((Action)Observe);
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
   if(observe!=null)observe.Wait();
  });
  await Task.Delay(900);
 }
 static async Task Run(){
  string key="DN-"+Guid.NewGuid().ToString("N").Substring(0,10);
  path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),key+".txt");
  string folder=Path.Combine(Path.GetDirectoryName(path),key+"-folder");
  Directory.CreateDirectory(folder);
  string link=folder+".lnk";byte[] originalLink=null;
  try{
   app.db.dir=dir;app.db.Set("selective",1);app.Init();app.Open();
   await Task.Delay(1550);
   var list=Native.Icons();var shell=new DesktopView();var pos=shell.Read()[folder];
   Log("original folder="+pos);
   if(pos.X>1000||pos.Y>560){
    var vacant=new D.Point(905,275);
    if(!Native.Blank(vacant)||!DesktopView.Drop(new[]{folder},vacant,new System.Collections.Generic.HashSet<string>()))return;
    await Task.Delay(450);pos=shell.Read()[folder];
   }
   var corner=new D.Point(pos.X+30,pos.Y+30);
   using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))using(var sw=new StreamWriter(file))sw.Write(key);
   await Task.Delay(1450);
   original=pos;second=shell.Read()[path];
   using(var b=new D.Bitmap(60,60))using(var g=D.Graphics.FromImage(b)){
    g.CopyFromScreen(original,D.Point.Empty,b.Size);sample=Patch(b,0);
    g.CopyFromScreen(second,D.Point.Empty,b.Size);if(Match(Patch(b,0)))throw new Exception("ambiguous pixels");
    g.CopyFromScreen(original,D.Point.Empty,b.Size);Log("visible reference="+Match(Patch(b,0)));
   }
   var v=app.views[0];var button=v.GatherPoint();
   if(!Self(button)||WindowFromPoint(corner)!=list)throw new Exception("obstructed");
   if(File.Exists(link))return;
   dynamic wsh=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic shortcut=wsh.CreateShortcut(link);shortcut.TargetPath=folder;shortcut.Save();originalLink=File.ReadAllBytes(link);
   await Task.Delay(1400);
   var linkPt=new D.Point(995,155);
   if(!Native.Blank(linkPt)||!DesktopView.Drop(new[]{link},linkPt,new System.Collections.Generic.HashSet<string>()))return;
   await Task.Delay(550);
   var lp=shell.Read()[link];linkPt=new D.Point(lp.X+30,lp.Y+30);
   var panel=v.PointToScreen(new Point(60,100));var drop=new D.Point((int)panel.X,(int)panel.Y);
   await Drag(linkPt,drop,true);
   Log("shortcut collected="+app.db.chosen.Contains(link)+" original hidden="+(WindowFromPoint(linkPt)!=list)+" folder still visible="+(WindowFromPoint(corner)==list));
   if(WindowFromPoint(corner)!=list)return;
   await Drag(corner,drop,true);
   Log("folder collected="+app.db.chosen.Contains(folder)+" original hidden="+(WindowFromPoint(corner)!=list)+" same label shortcut hidden="+(WindowFromPoint(linkPt)!=list));
   Log("same prefix entries="+Directory.GetFileSystemEntries(Path.GetDirectoryName(path),key+"*").Length+" shortcut unchanged="+originalLink.SequenceEqual(File.ReadAllBytes(link)));
   F.Cursor.Position=button;await Task.Delay(120);
   if(!Self(button)||F.Cursor.Position!=button)return;
   mouse_event(2,0,0,0,0);await Task.Delay(45);mouse_event(4,0,0,0,0);
   await Task.Delay(1000);
   Log("one click="+app.db.chosen.Count+" folder hidden="+(WindowFromPoint(corner)!=list));
   if(!app.db.chosen.Contains(folder)||!app.db.chosen.Contains(path)||WindowFromPoint(corner)==list)return;
   app.db.items.First(x=>x.path==path).pin=true;app.db.Sort();v.Select(2);await Task.Delay(500);
   await Drag(v.TestFile(path),corner,false);
   var check=shell.Read();
   Log("panel returned="+(!app.db.chosen.Contains(path)&&check[path]==pos&&WindowFromPoint(corner)==list));
   if(check[path]!=pos||WindowFromPoint(corner)!=list)return;
   app.HideAll();await Task.Delay(510);
   var other=new D.Point(check[folder].X+30,check[folder].Y+30);
   if(!Native.Blank(other))return;
   await Drag(corner,other,false,true);
   if(!File.Exists(path)||shell.Read()[folder]!=pos)return;
   await Drag(other,corner,false,true);
   Log("desktop returned="+(File.Exists(path)&&shell.Read()[path]==pos&&WindowFromPoint(corner)==list));
   if(File.Exists(path)&&shell.Read()[path]==pos&&Native.Blank(linkPt)){
    await Drag(corner,linkPt,false,true);
    Log("land on shortcut cell="+(File.Exists(path)&&shell.Read()[path]==lp)+" shortcut intact="+originalLink.SequenceEqual(File.ReadAllBytes(link)));
   }
   Log("intact="+(File.Exists(path)&&File.ReadAllText(path)==key&&!Directory.EnumerateFileSystemEntries(folder).Any()));
  }finally{
   if(originalLink!=null&&File.Exists(link)&&originalLink.SequenceEqual(File.ReadAllBytes(link)))File.Delete(link);
   string nested=Path.Combine(folder,Path.GetFileName(path));
   if(File.Exists(nested)&&File.ReadAllText(nested)==key)File.Delete(nested);
   if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
   if(File.Exists(path)&&File.ReadAllText(path)==key)File.Delete(path);
  }
 }
 [STAThread]static void Main(string[] args){
  dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"uniform16");
  if(args.Length>=3&&args[0]=="/collection"){DesktopMask.trace=m=>File.AppendAllText(Path.Combine(dir,"trace.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+m+Environment.NewLine);DesktopMask.Run(args,dir);return;}
  Directory.CreateDirectory(dir);
  var was=F.Cursor.Position;
  app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{try{await Run();}catch(Exception ex){Log(ex.ToString());}finally{F.Cursor.Position=was;app.Shutdown();}};
  app.Run();
 }
}

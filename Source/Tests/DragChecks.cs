using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Threading.Tasks;
using System.Windows;
using D=System.Drawing;
using F=System.Windows.Forms;

class DragChecks{
 [DllImport("user32")]static extern IntPtr WindowFromPoint(D.Point pt);
 [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32")]static extern void mouse_event(int flags,int x,int y,int data,int extra);
 static Nest app;
 static string path,dir;
 static void Log(string s){File.AppendAllText(Path.Combine(dir,"checks.txt"),s+Environment.NewLine);}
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
 static async Task Run(){
  string key="DN-"+Guid.NewGuid().ToString("N").Substring(0,10);
  path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),key+".txt");
  using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))using(var sw=new StreamWriter(file))sw.Write(key);
  string folder=Path.Combine(Path.GetDirectoryName(path),key+"-folder");
  Directory.CreateDirectory(folder);
  try{
   app.db.dir=dir;app.db.chosen.Add(folder);app.db.Set("selective",1);app.db.Set("view0transparency",100);app.Init();
   await Task.Delay(1800);
   var list=Native.Icons();
   var row=AutomationElement.FromHandle(list).FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem)).Cast<AutomationElement>().First(x=>x.Current.Name==key||x.Current.Name==key+".txt");
   var r=row.Current.BoundingRectangle;var icon=new D.Point((int)(r.X+r.Width/2),(int)(r.Y+r.Height/3));
   Log("icon excluded="+!Native.Blank(icon));
   var empty=new D.Point(1000,400);
   await Pair(empty);Log("opened="+(app.views.Count>0));
   if(app.views.Count==0)return;
   var v=app.views[0];var p=v.PointToScreen(new Point(65,100));var dest=new D.Point((int)p.X,(int)p.Y);
   await Drag(icon,dest,true);
   Log("drag in="+app.db.chosen.Contains(path)+" panel="+app.views.Count+" masked="+(WindowFromPoint(icon)!=list));
   if(!app.db.chosen.Contains(path)||app.views.Count==0)return;
   await Drag(dest,empty,false);
   Log("drag back="+!app.db.chosen.Contains(path)+" visible="+(WindowFromPoint(icon)==list));
   Log("file intact="+(File.Exists(path)&&File.ReadAllText(path)==key)+" count="+Directory.GetFiles(Path.GetDirectoryName(path),key+"*").Length);
   var shell=new DesktopView();
   var placed=shell.Read()[path];Log("placed="+placed+" target="+empty);
   var f=shell.Read()[folder];
   var from=new D.Point(placed.X+30,placed.Y+30);var to=new D.Point(f.X+30,f.Y+30);
   Log("folder position="+f+" masked="+(WindowFromPoint(to)!=list));
   if(WindowFromPoint(to)==list||WindowFromPoint(from)!=list||Native.Blank(from))return;
   await Drag(from,to,false,true);
   for(int j=0;j<2;j++){
    if(WindowFromPoint(to)!=list||WindowFromPoint(from)==list){Log("miss at target "+j+" file on desktop="+File.Exists(path));return;}
    await Drag(to,from,false,true);
    if(WindowFromPoint(from)!=list||WindowFromPoint(to)==list)return;
    await Drag(from,to,false,true);
   }
   var after=shell.Read();
   Log("still on desktop="+File.Exists(path)+" folder empty="+!Directory.EnumerateFileSystemEntries(folder).Any());
   if(after.ContainsKey(path))Log("after="+after[path]+" folder now="+after[folder]+" visible="+(WindowFromPoint(to)==list));
   if(!after.ContainsKey(path)||after[path]!=f||after[folder]!=placed)return;
   await Drag(to,dest,true);
   if(!app.db.chosen.Contains(path))return;
   await Drag(dest,from,false);
   var direct=shell.Read();
   Log("panel to hidden slot="+(!app.db.chosen.Contains(path)&&direct[path]==placed&&direct[folder]==f&&WindowFromPoint(from)==list));
   Log("content intact="+(File.Exists(path)&&File.ReadAllText(path)==key&&!Directory.EnumerateFileSystemEntries(folder).Any()));
   empty=new D.Point(900,550);
   await Pair(empty);Log("hidden="+(app.views.Count==0));
   await Pair(empty);Log("reopened="+(app.views.Count>0));
  }finally{
   string nested=Path.Combine(folder,Path.GetFileName(path));
   if(File.Exists(nested)&&File.ReadAllText(nested)==key)File.Delete(nested);
   if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
   if(File.Exists(path)&&File.ReadAllText(path)==key)File.Delete(path);
  }
 }
 [STAThread]static void Main(string[] args){
  dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"drop13-session");
  if(args.Length>=3&&args[0]=="/collection"){DesktopMask.trace=m=>File.AppendAllText(Path.Combine(dir,"trace.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+m+Environment.NewLine);DesktopMask.Run(args,dir);return;}
  Directory.CreateDirectory(dir);
  var was=F.Cursor.Position;
  app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{try{await Run();}catch(Exception ex){Log(ex.ToString());}finally{F.Cursor.Position=was;app.Shutdown();}};
  app.Run();
 }
}

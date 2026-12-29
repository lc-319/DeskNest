using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Threading.Tasks;
using System.Windows;
using D=System.Drawing;
using F=System.Windows.Forms;

class BinChecks{
 [DllImport("user32")]static extern IntPtr WindowFromPoint(D.Point pt);
 [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32")]static extern void mouse_event(int flags,int x,int y,int data,int extra);
 static Nest app;
 static string dir;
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
 static async Task Drag(D.Point start,D.Point end,bool into){
  await Task.Run(()=>{
   F.Cursor.Position=start;System.Threading.Thread.Sleep(110);
   if(F.Cursor.Position!=start||(into?WindowFromPoint(start)!=Native.Icons():!Self(start)))throw new Exception("start obstructed");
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
  });
  await Task.Delay(1200);
 }
 static bool HasImage(DependencyObject parent){
  var im=parent as System.Windows.Controls.Image;
  if(im!=null&&im.Source!=null&&im.IsVisible)return true;
  for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
   if(HasImage(System.Windows.Media.VisualTreeHelper.GetChild(parent,i)))return true;
  return false;
 }
 static async Task Run(){
  app.db.dir=dir;app.db.Set("original",1);app.db.Set("selective",1);app.db.Set("view0transparency",100);app.Init();
  await Task.Delay(1400);
  var bin=app.db.items.FirstOrDefault(x=>x.Bin);
  Log("desktop bin="+(bin!=null));if(bin==null)return;
  var list=Native.Icons();
  var row=AutomationElement.FromHandle(list).FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem)).Cast<AutomationElement>().First(x=>x.Current.Name==bin.title);
  var r=row.Current.BoundingRectangle;var icon=new D.Point((int)(r.X+r.Width/2),(int)(r.Y+r.Height/3));
  Log("icon excluded="+!Native.Blank(icon));
  var empty=new D.Point(1000,400);
  await Pair(empty);Log("opened="+(app.views.Count>0));
  if(app.views.Count==0)return;
  var v=app.views[0];var p=v.PointToScreen(new Point(65,100));var dest=new D.Point((int)p.X,(int)p.Y);
  if(Native.Blank(empty)){
   F.Cursor.Position=empty;
   mouse_event(2,0,0,0,0);await Task.Delay(35);mouse_event(4,0,0,0,0);await Task.Delay(680);
  }
  Log("single retained="+(app.views.Count>0));
  if(app.views.Count==0)return;
  string formats="";
  v.PreviewDragEnter+=(s,e)=>{if(formats==""){
   formats=String.Join(",",e.Data.GetFormats(false));Log("formats "+formats+" effects="+e.AllowedEffects);
   try{var d=e.Data.GetData("Shell IDList Array",false) as MemoryStream;
   if(d!=null)Log("data length="+d.Length+" recognized="+Recycle.IsBinDrop(d.ToArray()));}catch{}
  }};
  await Drag(icon,dest,true);
  Log("drag in="+app.db.chosen.Contains(bin.path)+" panel="+app.views.Count+" masked="+(WindowFromPoint(icon)!=list));
  if(app.db.chosen.Contains(bin.path)){
   await Task.Delay(650);
   var xy=v.PointToScreen(new Point(15,60));
   using(var b=new D.Bitmap(120,108))using(var g=D.Graphics.FromImage(b)){
    g.CopyFromScreen((int)xy.X,(int)xy.Y,0,0,b.Size);b.Save(Path.Combine(dir,"recycle.png"),D.Imaging.ImageFormat.Png);
   }
   Log("actual icon="+HasImage(v));
   Log("shell icon="+(Art.Get(bin,true,app.db.dir,true,53,null)!=null));
   await Drag(dest,empty,false);
   Log("drag back="+!app.db.chosen.Contains(bin.path)+" visible="+(WindowFromPoint(icon)==list));
  }
  app.AutoDismiss();await Task.Delay(300);Log("launch dismissal suppressed="+(app.views.Count==1));
  await Pair(empty);Log("hidden="+(app.views.Count==0));
  await Pair(empty);Log("reopened="+(app.views.Count>0));
 }
 [STAThread]static void Main(string[] args){
  dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bin-session");
  if(args.Length>=3&&args[0]=="/collection"){DesktopMask.Run(args,dir);return;}
  Directory.CreateDirectory(dir);
  var was=F.Cursor.Position;
  app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{try{await Run();}catch(Exception ex){Log(ex.ToString());}finally{F.Cursor.Position=was;app.Shutdown();}};
  app.Run();
 }
}

using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using P=System.IntPtr;
class CollectionChecks{
 [DllImport("user32")]static extern int GetWindowRgn(P h,P r);
 [DllImport("user32")]static extern bool GetWindowRect(P h,out System.Drawing.Rectangle rect);
 [DllImport("gdi32")]static extern bool PtInRegion(P r,int x,int y);
 [DllImport("gdi32")]static extern P CreateRectRgn(int a,int b,int c,int d);
 [DllImport("gdi32")]static extern bool DeleteObject(P r);
 internal static string dir;
 static void Log(string s){File.AppendAllText(Path.Combine(dir,"probe.log"),s+Environment.NewLine);}
 static void CheckUI(){
  var app=new Nest{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{
   try{
    app.db.dir=dir;app.Init(false);app.Open();
    await System.Threading.Tasks.Task.Delay(850);
    var first=app.db.items.First();
    app.db.Collect(new[]{first});app.CollectionMode(true);
    var restored=new Store{dir=dir};restored.Load();
    Log("save and filter="+(restored.Selective&&restored.items.Count(restored.Included)==1));
    app.StartDragMode();Log("no dialog="+(app.Windows.OfType<System.Windows.Window>().Count(w=>w.IsVisible)==1));
    app.Gather();Log("one click="+app.db.items.All(app.db.Included));
    app.ReturnToDesktop(first);Log("return="+!app.db.Included(first));
    var another=new Entry{path="new"};Log("selective new left out="+!app.db.Included(another));
    app.CollectionMode(false);Log("full includes new="+app.db.Included(another));
    app.CollectionMode(true);Log("preserved selection="+!app.db.Included(first));
   }catch(Exception ex){Log(ex.ToString());}finally{app.Shutdown();}
  };
  app.Run();
 }
 [STAThread]static void Main(string[] args){
  if(args.Length==4){DesktopMask.Run(args,args[3]);return;}
  dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"collection-"+DateTime.Now.ToString("HHmmss"));
  Directory.CreateDirectory(dir);
  if(args.Length==1&&args[0]=="ui"){CheckUI();return;}
  var store=new Store{dir=dir};store.Load();
  var list=Native.Icons();if(list==P.Zero){Log("no desktop");return;}
  Log("visible before="+Native.IsWindowVisible(list));
  var r=CreateRectRgn(0,0,0,0);
  if(GetWindowRgn(list,r)!=0){Log("existing region, skipped");return;}
  string name=@"Local\DNCheck."+Guid.NewGuid();
  store.Set("selective",1);
  using(var quit=new EventWaitHandle(false,EventResetMode.ManualReset,name)){
   var proc=Process.Start(System.Windows.Forms.Application.ExecutablePath,"/collection "+Process.GetCurrentProcess().Id+" "+name+" \""+dir+"\"");
   try{
    Thread.Sleep(950);
    Log("visible during="+Native.IsWindowVisible(list));
    var listElement=AutomationElement.FromHandle(list);
    var icons=listElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem)).Cast<AutomationElement>().ToList();
    Log("desktop entries="+icons.Count);
    var matches=store.items.Select(e=>new{e,icon=icons.FirstOrDefault(x=>x.Current.Name==e.title||x.Current.Name==Path.GetFileName(e.path))}).Where(x=>x.icon!=null).ToList();
    Log("matches="+matches.Count);
    if(matches.Count<2)return;
    var one=matches.First();var two=matches.Last();
    var a=one.icon.Current.BoundingRectangle;var b=two.icon.Current.BoundingRectangle;
    System.Drawing.Rectangle rect;GetWindowRect(list,out rect);
    store.Collect(new[]{one.e});Thread.Sleep(1500);
    int kind=GetWindowRgn(list,r);
    Log("region="+kind+" chosen excluded="+(kind>0&&!PtInRegion(r,(int)(a.X+a.Width/2)-rect.X,(int)(a.Y+a.Height/2)-rect.Y))+" other retained="+PtInRegion(r,(int)(b.X+b.Width/2)-rect.X,(int)(b.Y+b.Height/2)-rect.Y));
    Thread.Sleep(2000);Log("stable="+GetWindowRgn(list,r));
    store.chosen.Clear();store.Save();Thread.Sleep(800);Log("clear="+GetWindowRgn(list,r));
    store.Collect(new[]{one.e});Thread.Sleep(900);Log("again="+GetWindowRgn(list,r));
   }finally{
    quit.Set();proc.WaitForExit(3500);Thread.Sleep(250);
    Log("visible after="+Native.IsWindowVisible(list)+" region after="+GetWindowRgn(list,r));
    DeleteObject(r);
   }
  }
 }
}

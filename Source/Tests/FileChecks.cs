using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using D=System.Drawing;

class FileChecks {
 static Nest app;
 static string dir;
 static Window peer;
 static Island v;
 static void Log(string text){File.AppendAllText(Path.Combine(dir,"checks.txt"),text+Environment.NewLine);}
 static void Check(string action,bool ok){Log((ok?"PASS ":"FAIL ")+action);}
 [DllImport("user32")]static extern IntPtr WindowFromPoint(D.Point pt);
 [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32")]static extern void mouse_event(int f,int x,int y,int d,int e);
 static D.Point PointAt(Window w,double x,double y){
  var p=w.PointToScreen(new Point(x,y));return new D.Point((int)p.X,(int)p.Y);
 }
 static async Task Drag(D.Point start,D.Point end){
  int me=System.Diagnostics.Process.GetCurrentProcess().Id;
  await Task.Run(()=>{
   var saved=System.Windows.Forms.Cursor.Position;
   try{
    System.Windows.Forms.Cursor.Position=start;System.Threading.Thread.Sleep(120);
    int id;GetWindowThreadProcessId(WindowFromPoint(start),out id);
    if(id!=me||System.Windows.Forms.Cursor.Position!=start){Log("skipped unsafe start");return;}
    mouse_event(2,0,0,0,0);
    try{
     System.Threading.Thread.Sleep(85);
     for(int i=1;i<=16;i++){
      System.Windows.Forms.Cursor.Position=new D.Point(start.X+(end.X-start.X)*i/16,start.Y+(end.Y-start.Y)*i/16);
      System.Threading.Thread.Sleep(18);
     }
     System.Threading.Thread.Sleep(100);
     GetWindowThreadProcessId(WindowFromPoint(end),out id);
     if(id!=me||System.Windows.Forms.Cursor.Position!=end)System.Windows.Forms.Cursor.Position=start;
    }finally{mouse_event(4,0,0,0,0);}
    System.Threading.Thread.Sleep(140);
   }finally{System.Windows.Forms.Cursor.Position=saved;}
  });
  await Task.Delay(550);
 }
 static async Task Run(){
  string desk=Directory.CreateDirectory(Path.Combine(dir,"Desktop")).FullName;
  string outside=Directory.CreateDirectory(Path.Combine(dir,"Outside")).FullName;
  string box=Directory.CreateDirectory(Path.Combine(desk,"Folder")).FullName;
  foreach(string f in new[]{"A.txt","B.txt","C.txt"})File.WriteAllText(Path.Combine(desk,f),f);
  string incoming=Path.Combine(outside,"input.txt");File.WriteAllText(incoming,"input");
  string[] received=null;
  peer=new Window{WindowStyle=WindowStyle.None,ShowInTaskbar=false,Topmost=true,Width=280,Height=105,Left=400,Top=115,Background=Brushes.Teal,AllowDrop=true,
   Content=new TextBlock{Text="拾岛 · 临时拖放测试",Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
  peer.MouseLeftButtonDown+=(s,e)=>DragDrop.DoDragDrop(peer,new DataObject(DataFormats.FileDrop,new[]{incoming}),DragDropEffects.Copy);
  peer.DragOver+=(s,e)=>{e.Effects=DragDropEffects.Copy;e.Handled=true;};
  peer.Drop+=(s,e)=>{received=e.Data.GetData(DataFormats.FileDrop,false) as string[];e.Effects=DragDropEffects.Copy;e.Handled=true;};
  peer.Show();
  app.db.dir=dir;app.db.roots=new[]{desk};app.db.prefs["desktopMode"]=0;app.db.prefs["view0transparency"]=100;
  app.Init();app.Open();v=app.views.First();v.Select(2);app.busy=true;
  await Task.Delay(900);
  var hwnd=new WindowInteropHelper(v).Handle;
  ShellFiles.Action(hwnd,Path.Combine(desk,"A.txt"),null,h=>{
   var labels=ShellFiles.Labels(h);
   Log("menu count "+labels.Length);
   Check("no panel desktop paste command",!labels.Any(x=>x.Contains("粘贴到桌面")));
   Check("native copy verb",labels.Any(x=>x.Contains("复制")||x.Contains("Copy")));
   Check("native properties verb",labels.Any(x=>x.Contains("属性")||x.Contains("Properties")));
   return 0;
  });
  ShellFiles.Action(hwnd,box,null,h=>{
   var labels=ShellFiles.Labels(h);
   Check("folder paste retained",labels.Any(x=>x.Contains("粘贴到此文件夹"))&&!labels.Any(x=>x.Contains("粘贴到桌面")));
   return 0;
  });
  ShellFiles.Action(hwnd,box,null,h=>{
   Check("desktop menu unchanged",ShellFiles.Labels(h).Any(x=>x.Contains("粘贴到桌面")));return 0;
  },true);
  if(Environment.GetCommandLineArgs().Contains("/menus")){
   foreach(var name in new[]{"BackgroundMenu","ItemMenu"}){
    var method=typeof(Island).GetMethod(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
    method.Invoke(v,name=="ItemMenu"?new object[]{app.db.items.First(x=>x.group==1)}:null);
    await Task.Delay(120);
    Check(name+" no desktop paste",!v.activeMenu.Items.OfType<MenuItem>().Any(x=>x.Header.ToString().Contains("粘贴到桌面")));
    v.activeMenu.IsOpen=false;await Task.Delay(100);
   }
   Log("complete");return;
  }
  app.busy=false;var first=PointAt(v,60,100);var third=PointAt(v,240,100);var target=PointAt(peer,115,50);
  await Drag(first,third);
  Check("swap A and C",String.Join(",",app.db.items.Where(x=>x.group==2).Select(x=>x.title))=="C.txt,B.txt,A.txt");
  var reload=new Store{dir=dir,roots=new[]{desk}};reload.Load();
  Check("order saved",reload.items.First(x=>x.group==2).title=="C.txt");
  await Drag(first,target);
  Check("outbound file drop",received!=null&&received.Length==1&&Path.GetFileName(received[0])=="C.txt"&&File.Exists(received[0]));
  await Drag(target,PointAt(v,550,130));
  Check("incoming to transparent blank",File.Exists(Path.Combine(desk,"input.txt"))&&File.Exists(incoming));
  Check("kept open",v.IsVisible);
  Check("import selection",v.marked.Count==1&&v.marked.First().title=="input.txt");
  v.Select(1);await Task.Delay(200);await Drag(target,first);
  Check("drop into directory",File.Exists(Path.Combine(box,"input.txt")));
  var data=Island.Transfer(new[]{Path.Combine(desk,"A.txt"),Path.Combine(desk,"B.txt")});
  v.PasteData(data,box);Check("paste two",File.Exists(Path.Combine(box,"A.txt"))&&File.Exists(Path.Combine(box,"B.txt")));
  File.WriteAllText(Path.Combine(box,"A.txt"),"protected");
  v.PasteData(Island.Transfer(new[]{Path.Combine(desk,"A.txt")}),box);
  Check("collision retained",File.ReadAllText(Path.Combine(box,"A.txt"))=="protected"&&Directory.GetFiles(box).Length==4);
  Check("source intact",File.ReadAllText(Path.Combine(desk,"A.txt"))=="A.txt"&&File.ReadAllText(incoming)=="input");
  string pasted=Path.Combine(outside,"Pasted.txt");File.WriteAllText(pasted,"new");
  v.PasteData(Island.Transfer(new[]{pasted}),desk);await Task.Delay(350);
  Check("paste to desktop and reveal",File.Exists(Path.Combine(desk,"Pasted.txt"))&&v.marked.Count==1&&v.marked.First().title=="Pasted.txt");
  Log("complete");
 }
 [STAThread]static void Main(){
  dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"files-"+DateTime.Now.ToString("HHmmss"));
  Directory.CreateDirectory(dir);app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{try{await Run();}catch(Exception ex){Log(ex.ToString());}finally{app.Shutdown();}};
  app.Run();
 }
}

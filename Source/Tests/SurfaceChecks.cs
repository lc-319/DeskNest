using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using D=System.Drawing;
using F=System.Windows.Forms;
class SurfaceChecks {
 [DllImport("user32")]static extern void mouse_event(int flag,int a=0,int b=0,int c=0,int d=0);
 [DllImport("user32")]static extern int GetClassName(IntPtr h,System.Text.StringBuilder b,int size);
 static void Check(bool ok,string note){Console.WriteLine(note+" "+ok);if(!ok)throw new Exception(note);}
 static async Task Click(D.Point p){F.Cursor.Position=p;await Task.Delay(80);mouse_event(2);await Task.Delay(50);mouse_event(4);await Task.Delay(60);}
 static async Task Drag(D.Point p,D.Point q){
  F.Cursor.Position=p;await Task.Delay(120);
  await Task.Run(()=>{
   mouse_event(2);
   try{for(int i=1;i<=30;i++){System.Threading.Thread.Sleep(22);F.Cursor.Position=new D.Point(p.X+(q.X-p.X)*i/30,p.Y+(q.Y-p.Y)*i/30);}
   System.Threading.Thread.Sleep(180);}finally{mouse_event(4);}
  });
  await Task.Delay(550);
 }
 static Border Find(DependencyObject node,Entry e){
  var b=node as Border;if(b!=null&&b.Tag==e)return b;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var hit=Find(VisualTreeHelper.GetChild(node,i),e);if(hit!=null)return hit;}
  return null;
 }
 static void Capture(D.Point p,string name){
  using(var bmp=new D.Bitmap(148,180))using(var g=D.Graphics.FromImage(bmp)){
   g.CopyFromScreen(Math.Max(0,p.X-74),Math.Max(0,p.Y-60),0,0,bmp.Size);bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));
  }
 }
 [DllImport("user32")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 static D.Point Position(Border box,double part){
  var pt=box.PointToScreen(new Point(box.ActualWidth*part,box.ActualHeight/2));
  return new D.Point((int)pt.X,(int)pt.Y);
 }
 static async Task Verify(Nest app){
  var db=app.db;
  db.items.Clear();db.chosen.Clear();
  for(int i=0;i<5;i++){
   var e=new Entry{group=0,title="Sample "+i,path=Path.Combine(db.dir,"sample"+i+".exe")};
   db.items.Add(e);db.chosen.Add(e.path);
  }
  db.SetSorting(1);app.Open();await Task.Delay(550);
  var v=app.views[0];var first=db.items[0];var third=db.items[2];
  var src=Position(Find(v,first),.5);var dst=Position(Find(v,third),.78);
  Check(v.OwnsPoint(src)&&v.OwnsPoint(dst),"drag exposed");
  await Drag(src,dst);Check(db.items[2]==first&&db.items[1]==third,"drag after third");
  await Drag(Position(Find(v,first),.5),Position(Find(v,db.items[0]),.22));
  Check(db.items[0]==first,"drag before first");
  app.HideAll();await Task.Delay(500);
  using(var other=System.Diagnostics.Process.Start(F.Application.ExecutablePath,"/stripes")){
   try{
    await Task.Delay(900);other.Refresh();var handle=other.MainWindowHandle;var covered=new D.Point(905,830);
    Check(handle!=IntPtr.Zero&&Native.WindowFromPoint(covered)==handle,"external window visible");
    var spot=new D.Point(135,165);
    Check(Surface.IsSurface(Native.WindowFromPoint(spot)),"surface exposed");
    await Click(spot);await Task.Delay(450);
    Check(Native.WindowFromPoint(covered)==handle,"desktop remains below other window");
    db.Set("view0blur",0);db.Set("view0theme",1);db.Set("view0blackAlpha",55);
    await Click(spot);await Click(spot);await Task.Delay(680);
    Check(app.views.Count>0&&app.views[0].OwnsPoint(covered),"opened over app");
    v=app.views[0];Capture(covered,"blur-off");
    db.Set("view0blur",1);v.Tint();await Task.Delay(750);Capture(covered,"blur-on");
    Console.WriteLine("Frost error "+v.FrostError);
    Check(!v.Topmost,"temporary topmost released");
    var outside=new D.Point(410,395);
    Check(Native.WindowFromPoint(outside)==handle,"other clickable");
    await Click(outside);await Task.Delay(400);
    Check(Native.WindowFromPoint(covered)==handle&&app.views.Count==1,"active app above open panel");
    app.HideAll();await Task.Delay(430);
    for(int i=0;i<4;i++){
     app.Switch(i);await Task.Delay(550);
     Check(app.views.All(x=>!x.Topmost),"layout "+i+" released");
     var safe=new D.Point(948,315);if(Native.WindowFromPoint(safe)==handle)await Click(safe);await Task.Delay(300);
     Check(app.views.All(x=>!x.Topmost),"layout "+i+" ordinary");
    }
   }finally{other.Refresh();if(!other.HasExited)PostMessage(other.MainWindowHandle,16,IntPtr.Zero,IntPtr.Zero);}
  }
 }
 [STAThread]static int Main(string[] args){
  if(args.Length==1&&args[0]=="/stripes"){
   var form=new F.Form{Text="DeskNest layer test",StartPosition=F.FormStartPosition.Manual,FormBorderStyle=F.FormBorderStyle.None,Bounds=new D.Rectangle(200,300,1520,705),BackColor=D.Color.White};
   form.Paint+=(s,a)=>{for(int x=0;x<1520;x+=14)a.Graphics.FillRectangle(D.Brushes.Black,x,0,7,705);};
   var timer=new F.Timer{Interval=30000};timer.Tick+=(s,a)=>form.Close();timer.Start();
   F.Application.Run(form);return 0;
  }
  if(args.Length==3&&args[0]=="/guard"){Native.Guard(args);return 0;}
  if(args.Length!=1||args[0]!="/test")return 2;
  Console.SetOut(new StreamWriter(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"check21.txt")){AutoFlush=true});bool original=Native.IsWindowVisible(Native.Icons());var app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var db=app.db;db.dir=Path.Combine(Path.GetTempPath(),"NestCheck"+Guid.NewGuid());
  db.Load();db.Set("selective",1);db.Collect(db.items);
  string path=Path.Combine(db.roots[0],"拾格桌面拖放测试文件-"+Guid.NewGuid()+".xlsx");
  using(File.Create(path)){}
  var cursor=F.Cursor.Position;int code=1;
  app.Startup+=async (s,a)=>{
   try{
    app.Init();var e=db.items.Single(x=>x.path==path);
    app.Place(new[]{e},new D.Point(327,405));await Task.Delay(1300);
    var start=app.spots[path];Console.WriteLine("tile "+start);
    Check(!Native.IsWindowVisible(Native.Icons()),"Explorer hidden");
    var cls=new System.Text.StringBuilder(250);GetClassName(Native.WindowFromPoint(start),cls,250);Console.WriteLine(cls);Console.WriteLine("hit "+Native.WindowFromPoint(start)+" expected "+new System.Windows.Interop.WindowInteropHelper(app.desktops[0]).Handle);Capture(start,"before");Check(Surface.IsSurface(Native.WindowFromPoint(start))&&!Native.Blank(start),"tile visible");
    var h=new System.Windows.Interop.WindowInteropHelper(app.desktops[0]).Handle;
    ShellFiles.Action(h,null,null,menu=>{Check(ShellFiles.Labels(menu).Length>5,"shell background menu");return 0;});
    ShellFiles.Action(h,path,null,menu=>{Check(ShellFiles.Labels(menu).Length>6,"shell file menu");return 0;},true);
    F.Cursor.Position=new D.Point(10,10);await Task.Delay(110);mouse_event(2);
    try{await Task.Delay(100);F.Cursor.Position=new D.Point(257,234);await Task.Delay(460);
     Capture(new D.Point(104,80),"marquee");
    }finally{mouse_event(4);}await Task.Delay(250);
    await Click(start);await Task.Delay(1500);Capture(start,"selected");
    var dest=new D.Point(48,42);Check(Native.Blank(dest),"old cell empty");
    await Drag(start,dest);var after=app.spots[path];Console.WriteLine("after "+after);
    Check(Native.Blank(start)&&!Native.Blank(dest)&&after!=start,"desktop drop");
    F.Cursor.Position=new D.Point(570,190);await Task.Delay(350);Capture(after,"dropped");
    var blank=F.Cursor.Position;
    Check(Native.Blank(blank),"blank");await Click(blank);await Click(blank);await Task.Delay(680);
    Check(app.views.Count>0,"open");var v=app.views[0];v.Select(2);await Task.Delay(450);
    var mid=v.PointToScreen(new Point(v.Width/2,v.Height/2));
    await Drag(after,new D.Point((int)mid.X,(int)mid.Y));
    Check(db.Included(e)&&Native.Blank(after)&&File.Exists(path),"collect without move");
    v.Select(2);await Task.Delay(350);var tile=Find(v,e);Check(tile!=null,"panel tile");
    tile.BringIntoView();await Task.Delay(300);
    var pt=tile.PointToScreen(new Point(tile.ActualWidth/2,tile.ActualHeight/2));
    await Drag(new D.Point((int)pt.X,(int)pt.Y),start);
    Check(!db.Included(e)&&!Native.Blank(start)&&File.Exists(path),"release to cursor");
    await Click(blank);await Click(blank);await Task.Delay(650);
    Check(app.views.Count==0,"close");
    await Verify(app);code=0;
   }catch(Exception ex){Console.WriteLine(ex);}
   finally{app.Shutdown();}
  };
  try{app.Run();}finally{F.Cursor.Position=cursor;if(File.Exists(path)&&new FileInfo(path).Length==0)File.Delete(path);}
  System.Threading.Thread.Sleep(650);
  Console.WriteLine("Explorer restored "+(original==Native.IsWindowVisible(Native.Icons())));if(original!=Native.IsWindowVisible(Native.Icons()))return 3;
  return code;
 }
}

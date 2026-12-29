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
class DropChecks {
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
 static D.Point Position(Border box,double part){
  var pt=box.PointToScreen(new Point(box.ActualWidth*part,box.ActualHeight/2));
  return new D.Point((int)pt.X,(int)pt.Y);
 }
 [STAThread]static int Main(string[] args){
  if(args.Length!=1||args[0]!="/test")return 2;
  Console.SetOut(new StreamWriter(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"drop-check.txt")){AutoFlush=true});
  var app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DeskNestDrop-"+Guid.NewGuid())).FullName;
  var db=app.db;db.dir=folder;db.roots=new[]{Directory.CreateDirectory(Path.Combine(folder,"sample")).FullName};
  var file=Path.Combine(db.roots[0],"Drop-"+Guid.NewGuid()+".txt");
  File.WriteAllText(file,"test");File.WriteAllText(Path.Combine(db.roots[0],"Z.txt"),"test");
  int code=1;var old=F.Cursor.Position;
  app.Startup+=async (s,a)=>{
   try{
    app.Init(false);app.Open();var v=app.views[0];v.Select(2);await Task.Delay(750);
    var e=db.items[0];var tile=Find(v,e);var p=Position(tile,.5);var dest=new D.Point(145,195);
    string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    var path=Path.Combine(desktop,Path.GetFileName(file));
    Check(!db.Selective&&v.OwnsPoint(p)&&Native.DesktopDrop(dest)&&!File.Exists(path),"all mode, panel and desktop exposed");
    bool cancelled=false;
    var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
    timer.Tick+=(t,b)=>{
     if(app.dragged==null)return;
     timer.Stop();tile.AddHandler(DragDrop.PreviewQueryContinueDragEvent,new QueryContinueDragEventHandler((o,q)=>{
      if(q.Action==DragAction.Cancel&&q.Handled)cancelled=true;
     }),true);
    };
    timer.Start();await Drag(p,dest);timer.Stop();
    Check(cancelled&&!app.busy&&db.Included(e)&&File.Exists(file)&&!File.Exists(path),"cancelled before shell drop, original retained, no desktop copy");
    var panelDest=Position(Find(v,db.items[1]),.8);
    Check(v.OwnsPoint(p)&&v.OwnsPoint(panelDest),"panel exposed");
    await Drag(p,panelDest);Check(db.items[1]==e,"panel reorder");
    bool received=false;
    var other=new Window{WindowStyle=WindowStyle.None,Left=75,Top=90,Width=200,Height=160,AllowDrop=true,Background=Brushes.LightGray};
    other.DragOver+=(o,b)=>{b.Effects=DragDropEffects.Copy;b.Handled=true;};
    other.Drop+=(o,b)=>{received=((string[])b.Data.GetData(DataFormats.FileDrop)).Contains(file);b.Handled=true;};
    other.Show();await Task.Delay(350);
    p=Position(Find(v,e),.5);Check(v.OwnsPoint(p)&&!Native.DesktopDrop(dest),"ordinary target exposed");
    await Drag(p,dest);Check(received,"ordinary window received file");other.Close();code=0;
   }catch(Exception ex){Console.WriteLine(ex);}
   finally{F.Cursor.Position=old;app.Shutdown();}
  };
  app.Run();return code;
 }
}

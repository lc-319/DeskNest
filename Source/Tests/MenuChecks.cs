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
class MenuChecks {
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

 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr p,IntPtr prev,string cls,string text);
 [DllImport("user32")]static extern bool GetWindowRect(IntPtr h,out D.Rectangle r);
 [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32")]static extern void keybd_event(byte key,byte scan,int flags,int data);
 static string home=AppDomain.CurrentDomain.BaseDirectory;
 static async Task Popup(D.Point pt,string name,bool shift=false){
  int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
  int owner;GetWindowThreadProcessId(Native.WindowFromPoint(pt),out owner);
  Check(owner==pid,"target "+name);
  F.Cursor.Position=pt;await Task.Delay(150);
  await Task.Run(()=>{
   if(shift)keybd_event(16,0,0,0);
   try{
    mouse_event(8);System.Threading.Thread.Sleep(70);mouse_event(16);
    for(int i=0;i<40;i++){
     System.Threading.Thread.Sleep(95);
     var h=IntPtr.Zero;
     while((h=FindWindowEx(IntPtr.Zero,h,"#32768",null))!=IntPtr.Zero){
      int process;GetWindowThreadProcessId(h,out process);if(process!=pid||!Native.IsWindowVisible(h))continue;
      System.Threading.Thread.Sleep(350);
      try{
       D.Rectangle r;GetWindowRect(h,out r);
       using(var bitmap=new D.Bitmap(r.Width-r.X,r.Height-r.Y))using(var g=D.Graphics.FromImage(bitmap)){
        g.CopyFromScreen(r.X,r.Y,0,0,bitmap.Size);
        bitmap.Save(Path.Combine(home,name+".png"),D.Imaging.ImageFormat.Png);
       }
      }finally{keybd_event(27,0,0,0);System.Threading.Thread.Sleep(40);keybd_event(27,0,2,0);}
      return;
     }
    }
    throw new Exception("native menu missing");
   }finally{if(shift)keybd_event(16,0,2,0);}
  });await Task.Delay(400);
  Console.WriteLine("PASS "+name);
 }
 static async Task Verify(Nest app){
  var db=app.db;string pc="::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
  var sample=DesktopView.VisibleObjects();sample[pc]="此电脑";db.shellSource=()=>sample;db.UpdateShell();
  foreach(var id in new[]{Recycle.Id,pc}){
   var item=db.items.Single(x=>x.path==id);
   string label=item.Bin?"bin":"pc";
   var p=new D.Point(333,284);app.PutBack(new[]{item},p);await Task.Delay(640);
   Check(Surface.IsSurface(Native.WindowFromPoint(p))&&!Native.Blank(p),"surface");
   await Popup(p,label+"-desktop");
   app.Open();await Task.Delay(640);
   var panel=app.views[0];var target=panel.PointToScreen(new Point(panel.Width/2,panel.Height/2));
   await Drag(p,new D.Point((int)target.X,(int)target.Y));
   Check(db.Included(item),"collected by drag");panel.Select(0);var tile=Find(panel,item);
   tile.BringIntoView();await Task.Delay(380);var xy=tile.PointToScreen(new Point(tile.ActualWidth/2,tile.ActualHeight/2));
   var point=new D.Point((int)xy.X,(int)xy.Y);Check(panel.OwnsPoint(point),"panel");
   await Popup(point,label+"-panel");
   if(!item.Bin)await Popup(point,"pc-shift",true);

   panel.Select(0);tile=Find(panel,item);tile.BringIntoView();await Task.Delay(320);
   for(int pass=0;pass<2;pass++){
    var before=item.pin;
    var xy2=tile.PointToScreen(new Point(tile.ActualWidth/2,tile.ActualHeight/2));
    await Drag(new D.Point((int)xy2.X,(int)xy2.Y),panel.PinSpot());
    Check(item.pin!=before,"drag pin toggle");
    tile=Find(panel,item);tile.BringIntoView();await Task.Delay(320);
   }
   xy=tile.PointToScreen(new Point(tile.ActualWidth/2,tile.ActualHeight/2));point=new D.Point((int)xy.X,(int)xy.Y);
   await Drag(point,p);Check(!db.Included(item)&&!Native.Blank(p),"returned by drag");
   app.HideAll();await Task.Delay(520);db.Take(new[]{item});app.Refresh();
  }
 }
 [STAThread]static int Main(string[] args){
  if(args.Length==3&&(args[0]=="/guard"||args[0]=="/showIcons")){Native.Guard(args);return 0;}
  if(args.Length!=1||args[0]!="/test")return 2;
  Console.SetOut(new StreamWriter(Path.Combine(home,"menus.txt")){AutoFlush=true});
  var original=Native.IsWindowVisible(Native.Icons());var cursor=F.Cursor.Position;
  var app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var db=app.db;db.dir=Path.Combine(Path.GetTempPath(),"ShidaoTest"+Guid.NewGuid());
  db.Load();db.Set("selective",1);db.Collect(db.items);int code=1;
  app.Startup+=async(s,e)=>{try{app.Init();await Task.Delay(1100);await Verify(app);code=0;}catch(Exception ex){Console.WriteLine(ex);}finally{app.Shutdown();}};
  try{app.Run();}finally{F.Cursor.Position=cursor;}
  System.Threading.Thread.Sleep(500);Check(original==Native.IsWindowVisible(Native.Icons()),"restored");
  return code;
 }
}


partial class Island{
 internal D.Point PinSpot(){
  var pt=tabs.Children[0].PointToScreen(new Point(18,15));
  return new D.Point((int)pt.X,(int)pt.Y);
 }
}

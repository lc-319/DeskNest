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
class ReleaseChecks {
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

 static string home=AppDomain.CurrentDomain.BaseDirectory;
 static D.Point At(Window v,double x,double y){
  var pt=v.PointToScreen(new Point(x,y));return new D.Point((int)pt.X,(int)pt.Y);
 }
 static void Shot(Island v,string name){
  var a=At(v,0,0);var b=At(v,v.ActualWidth,v.ActualHeight);
  using(var bmp=new D.Bitmap(b.X-a.X,b.Y-a.Y))using(var g=D.Graphics.FromImage(bmp)){
   g.CopyFromScreen(a.X,a.Y,0,0,bmp.Size);bmp.Save(Path.Combine(home,name+".png"));
  }
 }
 static async Task Verify(Nest app){
  var db=app.db;
  Check(!db.shellFailed&&db.items.Any(x=>x.Bin),"Explorer desktop contains recycle bin");
  var bin=db.items.Single(x=>x.Bin);
  var spot=new D.Point(237,282);
  app.PutBack(new[]{bin},spot);await Task.Delay(650);
  Check(!Native.Blank(spot)&&Surface.IsSurface(Native.WindowFromPoint(spot)),"native bin on independent desktop");
  Capture(spot,"bin");
  var blank=new D.Point(620,115);
  Check(Native.Blank(blank),"empty");await Click(blank);await Click(blank);await Task.Delay(700);
  Check(app.views.Count==1,"double click");var panel=app.views[0];
  var center=At(panel,panel.ActualWidth/2,panel.ActualHeight/2);
  Check(panel.OwnsPoint(center),"panel ready");
  await Drag(spot,center);Check(db.Included(bin)&&Native.Blank(spot),"collect bin by drag");
  var tile=Find(panel,bin);tile.BringIntoView();await Task.Delay(320);
  var start=Position(tile,.5);Check(panel.OwnsPoint(start),"bin source");
  await Drag(start,spot);Check(!db.Included(bin)&&!Native.Blank(spot),"return bin by drag");
  app.CollectionMode(false);Check(db.items.All(db.Included),"all mode");app.CollectionMode(true);
  Check(!db.Included(bin),"selection survives");
  app.Gather();Check(db.items.All(db.Included),"gather");
  app.ReleaseAll();Check(db.items.All(x=>!db.Included(x)),"release all");app.Gather();
  string[] ids={Recycle.Id,"::{20D04FE0-3AEA-1069-A2D8-08002B30309D}","::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}","::{26EE0668-A00A-44D7-9371-BEB064C98683}","::{59031A47-3F72-44A7-89C5-5595FE6B30EE}"};
  foreach(var id in ids)Check(Art.Shell(id,60)!=null,"Shell image "+id);
  var sample=ids.ToDictionary(x=>x,x=>"Sample "+x.Substring(3,4));
  db.shellSource=()=>sample;db.UpdateShell();Check(db.items.Count(x=>x.Virtual)==5,"fixture enable");
  var pc=db.items.Single(x=>x.path==ids[1]);db.Take(new[]{pc});pc.pin=true;db.Save();
  sample.Remove(pc.path);await Task.Delay(6400);Check(!db.items.Contains(pc),"fixture disable via automatic refresh");
  sample[ids[1]]="Renamed";db.UpdateShell();Check(db.Included(pc)&&pc.pin&&pc.title=="Renamed","fixture return");
  app.Refresh();app.views[0].Select(3);app.views[0].SearchFor("Renamed");await Task.Delay(300);
  Check(Find(app.views[0],pc)!=null,"search system item");
  app.views[0].Select(0);
  Check(!db.Stored(pc.path)&&!db.Personal(pc.path),"not a filesystem path");
  db.shellSource=()=>{throw new IOException();};db.UpdateShell();app.Refresh();
  Check(app.desktops.Count==0&&db.shellFailed,"fallback");
  db.shellSource=DesktopView.VisibleObjects;db.UpdateShell();app.Refresh();
  Check(!db.shellFailed&&app.desktops.Count>0,"recovered");
  app.HideAll();await Task.Delay(500);
  db.roots=new[]{Directory.CreateDirectory(Path.Combine(db.dir,"samples")).FullName};
  db.items.Clear();db.chosen.Clear();
  for(int j=0;j<3;j++)for(int i=0;i<18;i++){
   var item=new Entry{title="Test "+i.ToString("00"),path=Path.Combine(db.dir,j+"-"+i+".txt"),group=j};
   db.items.Add(item);db.chosen.Add(item.path);
  }
  db.SetSorting(1);db.Set("view3theme",1);db.Set("view3blackAlpha",58);db.Set("view3blur",1);
  app.Switch(3);await Task.Delay(720);
  var widths=app.views.Select(x=>x.ActualWidth).ToArray();
  for(int i=0;i<3;i++){
   var v=app.views[i];double w=v.ActualWidth,h=v.ActualHeight;
   var from=At(v,w-5,h-5);Check(v.OwnsPoint(from),"corner "+i);
   await Drag(from,new D.Point(from.X-65-i*10,from.Y-47+i*9));
   Console.WriteLine("size "+v.ActualWidth+" "+v.ActualHeight);
   Check(v.ActualWidth<w-20&&v.ActualHeight<h-10&&!app.busy,"resize "+i);
   widths[i]=v.ActualWidth;Check(app.views.Select(x=>x.ActualWidth).SequenceEqual(widths),"independent");
   var set=db.items.Where(x=>x.group==i).ToArray();
   Check(Position(Find(v,set[3]),.5).Y>Position(Find(v,set[0]),.5).Y,"wrap");
   Check(v.GlassMatches(),"composition size");
   Shot(v,"partition"+i);
   var a=Position(Find(v,set[0]),.5);var b=Position(Find(v,set[2]),.82);
   Check(v.OwnsPoint(a)&&v.OwnsPoint(b),"tiles exposed");
   await Drag(a,b);
   Check(db.items.Where(x=>x.group==i).ElementAt(2)==set[0],"reorder "+i);
   Find(v,set[17]).BringIntoView();await Task.Delay(200);Check(v.OwnsPoint(Position(Find(v,set[17]),.5)),"scroll");
  }
  var left=app.views[0];var initial=left.TestBounds();db.Set("doubleToggle",0);
  var edge=At(left,4,4);Check(left.OwnsPoint(edge),"top left exposed");
  await Drag(edge,new D.Point(edge.X-84,edge.Y-54));
  var larger=left.TestBounds();
  Check(app.views.Count==3&&!app.busy&&larger.Width>initial.Width+60&&larger.Left<initial.Left&&left.GlassMatches(),"grow from top left with auto dismiss");
  db.Set("doubleToggle",1);left.Select(0);await Task.Delay(350);
  var apps=db.items.Where(x=>x.group==0).ToArray();
  Check(Position(Find(left,apps[3]),.5).Y==Position(Find(left,apps[0]),.5).Y,"wrap after enlarging");
  await Drag(Position(Find(left,apps[0]),.5),Position(Find(left,apps[3]),.8));
  Check(db.items[3]==apps[0],"fourth column reorder");
  var before=app.views.Select(x=>x.TestBounds()).ToArray();
  app.Switch(0);await Task.Delay(500);app.Switch(3);await Task.Delay(600);
  Check(app.views.Select(x=>x.TestBounds()).Zip(before,(a,b)=>Math.Abs(a.Width-b.Width)<=2&&Math.Abs(a.Height-b.Height)<=2&&Math.Abs(a.Left-b.Left)<=2&&Math.Abs(a.Top-b.Top)<=2).All(x=>x),"restore");
  var read=new Store{dir=db.dir,roots=db.roots};read.Load();Check(read.prefs.Keys.Count(x=>x.StartsWith("view3\\")&&x.EndsWith("w"))==3,"disk reload");
  var child=System.Diagnostics.Process.Start(F.Application.ExecutablePath,"/restore \""+db.dir+"\"");
  while(!child.HasExited)await Task.Delay(100);
  Check(child.ExitCode==0,"fresh process layout restore");
  app.views[0].ResetBounds();await Task.Delay(500);Check(app.views.All(x=>x.ActualWidth>360),"reset");
 }
 [STAThread]static int Main(string[] args){
  if(args.Length==3&&(args[0]=="/guard"||args[0]=="/showIcons")){Native.Guard(args);return 0;}
  if(args.Length==2&&args[0]=="/restore"){
   var check=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   check.db.dir=args[1];check.db.roots=new[]{Path.Combine(args[1],"samples")};int ok=1;
   check.Startup+=async(s,e)=>{
    check.Init(false);check.Open();await Task.Delay(500);
    if(check.views.Count==3&&check.views.All(v=>v.SavedMatches(check.db)))ok=0;
    check.Shutdown();
   };check.Run();return ok;
  }
  if(args.Length==1&&args[0]=="/computer"){
   var a=new Nest();a.db.dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"ShidaoTest"+Guid.NewGuid())).FullName;
   a.Launch(new Entry{path="::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"},false);return 0;
  }
  if(args.Length!=1||args[0]!="/test")return 2;
  Console.SetOut(new StreamWriter(Path.Combine(home,"release.txt")){AutoFlush=true});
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
 internal void SearchFor(string value){search.Text=value;}
 internal bool SavedMatches(Store store){
  var r=BoundsPixels();var m=F.Screen.FromRectangle(r);var a=m.WorkingArea;string k="view3"+m.DeviceName+id;
  return Math.Abs(r.Width-store.Get(k+"w")*scale)<2&&Math.Abs(r.Height-store.Get(k+"h")*scale)<2&&Math.Abs(r.X-a.Left-store.Get(k+"x")*scale)<2&&Math.Abs(r.Y-a.Top-store.Get(k+"y")*scale)<2;
 }
 internal D.Rectangle TestBounds(){return BoundsPixels();}
 internal bool GlassMatches(){var r=BoundsPixels();return frost!=null&&FrostError==""&&Math.Abs(frost.Size.X-r.Width)<=1&&Math.Abs(frost.Size.Y-r.Height)<=1;}
}

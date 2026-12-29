using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;
using F=System.Windows.Forms;
using D=System.Drawing;

class Settings {
 static Nest app;
 static string dir;
 static Island view{get{return app.views[0];}}
 static void Log(string s){File.AppendAllText(Path.Combine(dir,"results.txt"),s+Environment.NewLine);}
 static void Check(string label,bool ok){Log((ok?"PASS ":"FAIL ")+label);}
 static async Task Click(string name){
  var v=view;v.Options();await Task.Delay(80);
  var m=v.activeMenu;
  var i=m.Items.OfType<MenuItem>().First(x=>x.Header as string==name);
  i.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,i));
  await Task.Delay(480);
  Check(name,!m.IsOpen&&!app.busy&&app.views.Count>0);
 }
 static async Task Tray(string label){
  var m=app.tray.ContextMenuStrip;app.Populate(m);
  m.Items.OfType<F.ToolStripMenuItem>().First(x=>x.Text==label).PerformClick();
  await Task.Delay(600);
 }
 static void Snap(string file,int width=0,int height=0){
  var pt=view.PointToScreen(new Point());var dpi=VisualTreeHelper.GetDpi(view).DpiScaleX;
  int w=width>0?width:(int)(view.Width*dpi),h=height>0?height:(int)(view.Height*dpi);
  using(var b=new D.Bitmap(w,h))using(var g=D.Graphics.FromImage(b)){
   g.CopyFromScreen((int)pt.X,(int)pt.Y,0,0,b.Size);
   b.Save(Path.Combine(dir,file+".png"),D.Imaging.ImageFormat.Png);
  }
 }
 static async Task Run(){
  var bg=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Topmost=false,ShowInTaskbar=false,Left=345,Top=550,Width=840,Height=245};
  var lines=new DrawingGroup();
  using(var g=lines.Open()){
   g.DrawRectangle(new LinearGradientBrush(Colors.OrangeRed,Colors.DodgerBlue,0),null,new Rect(0,0,1200,800));
   for(int i=0;i<1200;i+=24)g.DrawRectangle(Brushes.Black,null,new Rect(i,0,9,800));
  }
  bg.Topmost=false;bg.Background=new DrawingBrush(lines);bg.Show();
  bool orig=Native.IsWindowVisible(Native.Icons());Log("original "+orig);
  var root=Directory.CreateDirectory(Path.Combine(dir,"sample")).FullName;
  app.db.roots=new[]{root};
  app.db.dir=dir;app.db.prefs["desktopMode"]=0;
  app.startupKey=@"Software\DeskNestTest-"+Guid.NewGuid();
  app.Init(false);app.Open();await Task.Delay(1250);
  Check("opened",view.IsVisible&&view.Frames>1);Snap("normal");
  await Click("黑色 → 透明");
  foreach(int tone in new[]{1,2}){
   if(tone==2)await Click("白色 → 透明");
   foreach(int percent in new[]{0,50,90,98,99,100}){
    app.Transparency(percent);await Task.Delay(400);
    Snap("tone"+tone+"-"+percent);if(view.FrostError!="")Log(view.FrostError);
    Check("tone "+tone+" "+percent,view.Transparency==percent);
   }
  }
  await Click("黑色 → 透明");
  await Click("保留细边框");Snap("outline");
  Check("outline100",view.Transparency==100&&((Border)view.Content).BorderBrush!=Brushes.Transparent);
  await Click("保留细边框");Check("outline off",((Border)view.Content).BorderBrush==Brushes.Transparent);
  await Click("单击外部自动收起");Check("auto dismiss mode",!app.DoubleToggle&&!view.Topmost);
  await Tray("单击外部自动收起");Check("double toggle",app.DoubleToggle&&!view.Topmost);
  app.Transparency(65);await Task.Delay(400);
  view.Options();await Task.Delay(260);
  var m=view.activeMenu;
  var pos=m.PointToScreen(new Point());double dpi=VisualTreeHelper.GetDpi(m).DpiScaleX;
  using(var b=new D.Bitmap((int)(m.ActualWidth*dpi),(int)(m.ActualHeight*dpi)))using(var g=D.Graphics.FromImage(b)){
   g.CopyFromScreen((int)pos.X,(int)pos.Y,0,0,b.Size);b.Save(Path.Combine(dir,"menu.png"),D.Imaging.ImageFormat.Png);
  }
  foreach(int n in new[]{1,50,100,72}){
   view.slider.Value=n;await Task.Delay(230);
   Check("slider "+n,view.Transparency==n&&Math.Abs(((Border)view.Content).Background.Opacity-(100-n)*.01)<.01);
   var blur=m.Items.OfType<MenuItem>().First(x=>(x.Header as string??"").StartsWith("背景模糊"));
   Check("blur available "+n,blur.IsEnabled==(n>0&&n<100));
   Snap("glass"+n);
  }
  m.IsOpen=false;await Task.Delay(200);
  var test=new Store{dir=dir};test.Load();Check("reload",test.Get("view0transparency")==72);
  await Click("白色 → 透明");Check("light",app.db.Get("view0theme")==2);Snap("light");
  await Click("黑色 → 透明");Check("dark",app.db.Get("view0theme")==1);
  await Click("跟随系统");Check("auto",app.db.Get("view0theme")==0);
  await Click("背景模糊");Check("frost",app.db.Get("view0blur")==0);Snap("frost");
  await Click("背景模糊");
  double w=view.Width;
  await Click("反转文字颜色");Check("invert",app.db.Get("view0invert")==1);await Click("反转文字颜色");
  await Click("大图标");Check("size",view.Width>w);await Click("大图标");
  await Click("流畅动画");Check("motion off",!view.Motion);
  await Click("流畅动画");Check("motion on",view.Motion);
  await Click("使用系统原始图标");Check("shell",app.db.Get("original")==1);
  await Click("使用系统原始图标");Check("vectors",app.db.Get("original")==0);
  for(int j=1;j<=4;j++){
   await Click("面板排序 · "+Store.SortNames[app.db.Sorting]+"  ›");
   var opt=view.activeMenu.Items.OfType<MenuItem>().First(item=>item.Header as string==Store.SortNames[j%4]);
   opt.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,opt));await Task.Delay(250);
   Check("sort "+j,app.db.Sorting==j%4);
  }
  string k="view0"+F.Screen.FromPoint(app.anchor).DeviceName+"0x";app.db.Set(k,5);
  app.Open();await Task.Delay(450);double oldX=view.Left;
  await Click("重置面板位置");Check("position",view.Left!=oldX&&!app.db.prefs.ContainsKey(k));
  foreach(int n in new[]{1,2,3,0}){
   await Click(Nest.modes[n]);var v=view;
   Check("layout "+n,app.mode==n&&app.views.Count==(n==3?3:1)&&app.views.All(a=>a.Frames>=2));
   Log("open frames "+String.Join(",",app.views.Select(a=>a.Frames)));
   if(n==1){double right=v.Left;await Click("靠左展开");Check("left",view.Left<right);await Click("靠左展开");Check("right",view.Left==right);}
   if(n==3){
    view.Options();view.slider.Value=39;view.activeMenu.IsOpen=false;await Task.Delay(200);
    Check("shared 3",app.views.All(a=>Math.Abs(((Border)a.Content).Background.Opacity-.61)<.01));
   }
   if(n==0)Check("independent",view.Transparency==72);
   var before=app.views.ToArray();app.HideAll();await Task.Delay(420);
   Log("close frames "+String.Join(",",before.Select(a=>a.Frames)));
   Check("close "+n,app.views.Count==0&&before.All(b=>b.Frames>=2));
   await Tray("打开拾格");
  }
  await Click("拖入收纳");Check("selective",app.db.Selective);
  view.Options();await Task.Delay(200);
  Check("no legacy vault actions",!view.activeMenu.Items.OfType<MenuItem>().Any(x=>(x.Header as string??"").Contains("收纳目录")||(x.Header as string??"").Contains("移动收纳")));
  view.activeMenu.IsOpen=false;await Task.Delay(200);
  await Click("全部收纳");Check("all",!app.db.Selective);
  Log("complete");bg.Close();
  var menu=app.tray.ContextMenuStrip;app.Populate(menu);menu.Items.OfType<F.ToolStripMenuItem>().First(t=>t.Text=="退出拾格").PerformClick();
 }
 [STAThread]static void Main(string[] args){
  if(args.Length==3){Native.Guard(args);return;}
  dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"checks-"+DateTime.Now.ToString("HHmmss"));
  Directory.CreateDirectory(dir);
  app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(s,e)=>{try{await Run();}catch(Exception ex){Log(ex.ToString());app.Shutdown();}};
  app.Run();
 }
}

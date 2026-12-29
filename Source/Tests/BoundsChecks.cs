using System;
using System.IO;
using System.Threading;
using System.Drawing;
using System.Runtime.InteropServices;
using F=System.Windows.Forms;
class BoundsChecks{
 [DllImport("user32")]static extern void mouse_event(int f,int a,int b,int c,int d);
 [STAThread]static void Main(string[] args){
  var old=F.Cursor.Position;
  string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"长文件名选中状态测试-项目明细汇总资料-"+Guid.NewGuid().ToString("N").Substring(0,6)+".xlsx");
  using(File.Open(path,FileMode.CreateNew)){}
  try{
   Thread.Sleep(1000);
   var pt=new Point(237,887);
   if(!Native.Blank(pt)||!DesktopView.Drop(new[]{path},pt,new System.Collections.Generic.HashSet<string>()))return;
   Thread.Sleep(2900);
   var pos=new DesktopView().Read()[path];Console.WriteLine(pos);
   var p=new Point(pos.X+30,pos.Y+30);
   if(Native.WindowFromPoint(p)!=Native.Icons())throw new Exception("not visible");
   F.Cursor.Position=p;Thread.Sleep(80);
   if(F.Cursor.Position!=p||Native.WindowFromPoint(p)!=Native.Icons())return;
   mouse_event(2,0,0,0,0);Thread.Sleep(45);mouse_event(4,0,0,0,0);
   using(var b=new Bitmap(130,225))using(var g=Graphics.FromImage(b)){
    foreach(int wait in new[]{130,450,2450}){
     Thread.Sleep(wait);g.CopyFromScreen(pos.X-35,pos.Y-64,0,0,b.Size);
     b.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,args[0]+wait+".png"));
    }
   }
  }finally{F.Cursor.Position=old;if(File.Exists(path)&&new FileInfo(path).Length==0)File.Delete(path);}
 }
}

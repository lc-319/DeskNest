using System;
using System.Runtime.InteropServices;
using System.Threading;
using D=System.Drawing;
using F=System.Windows.Forms;
class GestureChecks{
 [DllImport("user32")]static extern IntPtr WindowFromPoint(D.Point p);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32")]static extern void mouse_event(int flags,int a,int b,int c,int d);
 [DllImport("user32")]static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int size);
 static string Name(IntPtr h){var b=new System.Text.StringBuilder(128);GetClassName(h,b,128);return b.ToString();}
 static void State(){
 var h=FindWindow(null,"拾格 · 底部浮岛0");
 Console.WriteLine("at panel="+Name(WindowFromPoint(new D.Point(850,820)))+" panel="+h+" visible="+Native.IsWindowVisible(h)+" minimized="+IsIconic(h)+" fg="+Name(Native.GetForegroundWindow()));}
 [STAThread]static void Main(string[] args){
 int dx=args.Length>0?int.Parse(args[0]):4;
 var old=F.Cursor.Position;try{
 State();
 foreach(var p in new[]{new D.Point(1000,400),new D.Point(1000,400),new D.Point(1000,400),new D.Point(1000,400),new D.Point(237,276),new D.Point(237,276)}){
 var h=WindowFromPoint(p);Console.Write(p+" "+Name(h)+" blank="+Native.Blank(p)+" ");
 if(!Native.Blank(p)) {Console.WriteLine("skipped");continue;}
 F.Cursor.Position=p;Thread.Sleep(70);
 for(int i=0;i<2;i++){
 if(!Native.Blank(p)||F.Cursor.Position!=p)break;
 if(i==1){var offset=new D.Point(p.X+dx,p.Y+(dx==0?0:1));if(!Native.Blank(offset))break;F.Cursor.Position=offset;Thread.Sleep(35);}
 mouse_event(2,0,0,0,0);Thread.Sleep(55);mouse_event(4,0,0,0,0);Thread.Sleep(85);}
 Thread.Sleep(580);State();
 }
 }finally{F.Cursor.Position=old;}}
}

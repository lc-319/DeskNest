using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Threading;
using F=System.Windows.Forms;
using D=System.Drawing;
using P=System.IntPtr;

static class Native {
 [DllImport("user32")] static extern P FindWindowEx(P h,P after,string cls,string title);
 [DllImport("user32")] static extern int GetClassName(P h,StringBuilder b,int n);
 [DllImport("user32")] public static extern bool IsWindowVisible(P h);
 [DllImport("user32")] static extern bool IsIconic(P h);
 [DllImport("user32")] static extern bool ShowWindowAsync(P h,int cmd);
 [DllImport("user32")] internal static extern P WindowFromPoint(D.Point p);
 [DllImport("user32")] static extern P GetAncestor(P h,int k);
 [DllImport("user32")] public static extern P GetForegroundWindow();
 [DllImport("user32")] public static extern bool SetForegroundWindow(P h);
 [DllImport("user32")] public static extern bool SetWindowPos(P h,P after,int x,int y,int w,int height,int flags);
 [DllImport("user32")] public static extern uint GetDoubleClickTime();
 [DllImport("user32")] static extern bool GetWindowRect(P h,out RectI r);
 [DllImport("user32")] static extern P MonitorFromPoint(D.Point p,int f);
 [DllImport("shcore")] static extern int GetDpiForMonitor(P m,int t,out uint x,out uint y);
 [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(P h,int key,ref int v,int n);
 [DllImport("dwmapi")] static extern int DwmExtendFrameIntoClientArea(P h,ref RectI r);
 [DllImport("user32")] static extern int SetWindowCompositionAttribute(P h,ref Attr a);
 [DllImport("user32")] static extern bool RegisterRawInputDevices(ref Device d,uint count,int size);
 [DllImport("user32")] static extern uint GetRawInputData(P p,uint cmd,out Raw data,ref uint size,uint header);
 [StructLayout(LayoutKind.Sequential)] struct RectI {public int l,t,r,b;}
 [StructLayout(LayoutKind.Sequential)] struct Attr {public int id;public P data;public int size;}
 [StructLayout(LayoutKind.Sequential)] struct Device {public ushort page,usage;public uint flags;public P h;}
 [StructLayout(LayoutKind.Explicit,Size=48)] struct Raw {[FieldOffset(0)]public int type;[FieldOffset(28)] public ushort buttons;}
 public static bool Listen(P h){var d=new Device{page=1,usage=2,flags=256,h=h};return RegisterRawInputDevices(ref d,1,Marshal.SizeOf(d));}
 public static int Buttons(P p){uint n=48; Raw r;return GetRawInputData(p,0x10000003,out r,ref n,24)==48 && r.type==0?r.buttons:0;}
 public static double Scale(D.Point p){uint x,y;return GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0?x/96.0:1;}
 static string Class(P h){var b=new StringBuilder(128);GetClassName(h,b,128);return b.ToString();}
 [DllImport("user32")] static extern short GetAsyncKeyState(int key);
 static readonly int ownId=Process.GetCurrentProcess().Id;
 public static bool OtherAppActive(){
  P fg=GetForegroundWindow();int id;
  if(fg==P.Zero||GetWindowThreadProcessId(fg,out id)==0||id==ownId)return false;
  string c=Class(fg);
  return c!="Progman"&&c!="WorkerW"&&c!="SysListView32"&&c!="SHELLDLL_DefView"&&c!="360DirectUICls";
 }
 public static bool DesktopEscape(){
  if(GetAsyncKeyState(27)>=0)return false;
  if(Surface.IsSurface(GetForegroundWindow()))return true;
  string c=Class(GetForegroundWindow());
  return c=="Progman"||c=="WorkerW"||c=="360DirectUICls";
 }
 [DllImport("user32")]static extern bool PostMessage(P h,uint message,P wParam,P lParam);
 public static bool ShowDesktopMenu(D.Point point){
  // Route WM_CONTEXTMENU to Explorer's background view, never to a hidden icon.
  P list=Icons();
  if(list==P.Zero)return false;
  P view=GetAncestor(list,1);
  if(view==P.Zero||Class(view)!="SHELLDLL_DefView")return false;
  P root=GetAncestor(view,2);
  if(root==P.Zero)return false;
  SetForegroundWindow(root);
  int xy=unchecked((point.X&0xffff)|(point.Y<<16));
  return PostMessage(view,0x007B,view,new P(xy));
 }
 public static P Icons(){
  foreach(string cls in new[]{"Progman","WorkerW"}){
   P w=P.Zero;
   while((w=FindWindowEx(P.Zero,w,cls,null))!=P.Zero){
    P v=FindWindowEx(w,P.Zero,"SHELLDLL_DefView",null);
    if(v!=P.Zero)return FindWindowEx(v,P.Zero,"SysListView32",null);
   }
  }return P.Zero;
 }
 [DllImport("user32")] static extern int GetWindowThreadProcessId(P h,out int id);
 static bool Assistant(P h,D.Point p){
  int id;GetWindowThreadProcessId(h,out id);RectI r;var area=F.Screen.FromPoint(p).WorkingArea;
  try{
   using(var proc=Process.GetProcessById(id))if(!proc.ProcessName.StartsWith("360DesktopLite",StringComparison.OrdinalIgnoreCase))return false;
   if(!GetWindowRect(h,out r)||r.l>area.Left||r.t>area.Top||r.r<area.Right||r.b<area.Bottom)return false;
   var item=AutomationElement.FromPoint(new Point(p.X,p.Y)).Current;
   return item.NativeWindowHandle==h.ToInt32()&&(item.ControlType==ControlType.Window||item.ControlType==ControlType.Pane);
  }catch{return false;}
 }
 [DllImport("user32",EntryPoint="GetMessageTime")]public static extern int EventTime();
 [DllImport("user32")]static extern uint GetMessagePos();
 public static D.Point EventPoint(){
  uint xy=GetMessagePos();return new D.Point(unchecked((short)xy),unchecked((short)(xy>>16)));
 }
 [DllImport("user32")]static extern P SendMessageTimeout(P h,int msg,P w,P l,uint flags,uint timeout,out P result);
 public static bool DesktopListBlank(P h,D.Point p){
  if(h!=Icons())return false;
  try{
   P count;
   if(SendMessageTimeout(h,0x1004,P.Zero,P.Zero,2,80,out count)==P.Zero)return false;
   if(count==P.Zero)return true;
   var list=AutomationElement.FromHandle(h);
   var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
   cache.Add(AutomationElement.BoundingRectangleProperty);
   using(cache.Activate()){
    var cells=list.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem));
    if(cells.Count!=count.ToInt32())return false;
    foreach(AutomationElement cell in cells){
     var r=cell.Cached.BoundingRectangle;
     if(r.Contains(p.X,p.Y))return false;
    }
   }
   return true;
  }catch{return false;}
 }
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(P h,StringBuilder title,int n);
 public static bool DesktopDrop(D.Point p){
  P h=WindowFromPoint(p);
  if(Surface.IsSurface(h))return true;
  string root=Class(GetAncestor(h,2));
  // A folder window may show the Desktop folder too. Only intercept the shell desktop.
  return root=="Progman"||root=="WorkerW"||root=="360DirectUICls";
 }
 public static bool Blank(D.Point p,bool surfaceOnly=false){
  P h=WindowFromPoint(p),root=GetAncestor(h,2);
  if(Surface.IsSurface(h))return Surface.Blank(h,p);
  string top=Class(root),c=Class(h);
  if(c.StartsWith("WindowsForms10.")&&h==root){
   var title=new StringBuilder(100);GetWindowText(h,title,100);return title.ToString()==DropShield.Title;
  }
  if(top=="360DirectUICls"&&h==root)return Assistant(h,p);
  if(top!="Progman"&&top!="WorkerW")return false;
  if(c!="Progman"&&c!="WorkerW"&&c!="SHELLDLL_DefView"&&c!="SysListView32")return false;
  P fg=GetForegroundWindow();RectI r;var screen=F.Screen.FromPoint(p).Bounds;
  if(fg!=root && IsWindowVisible(fg)&&!IsIconic(fg)&&Class(fg)!="Progman" && Class(fg)!="WorkerW" && GetWindowRect(fg,out r)
    && r.l<=screen.Left&&r.t<=screen.Top&&r.r>=screen.Right&&r.b>=screen.Bottom)return false;
  if(surfaceOnly||c!="SysListView32")return true;
  return DesktopListBlank(h,p);
 }
 // The helper owns the temporary change. It never changes Explorer preferences.
 public static void Guard(string[] args){
  try{using(var parent=Process.GetProcessById(int.Parse(args[1])))
  using(var quit=EventWaitHandle.OpenExisting(args[2])){
   P list=Icons();bool show=args[0]=="/showIcons";
   bool restore=false;
   try{
    while(!parent.HasExited&&!quit.WaitOne(0)){
     var current=Icons();
     if(current!=list){list=current;restore=false;}
     if(list!=P.Zero&&IsWindowVisible(list)!=show)restore=ShowWindowAsync(list,show?8:0)||restore;
     if(parent.WaitForExit(350))break;
    }
   }finally{if(restore&&list!=P.Zero&&Icons()==list)ShowWindowAsync(list,show?0:8);}
  }}catch{}
 }
}

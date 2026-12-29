using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using P=System.IntPtr;

// Temporary Explorer view clipping. No file attributes are modified.
static class DesktopMask {
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int l,t,r,b;}
 [DllImport("user32")]static extern bool GetWindowRect(P hwnd,out Rect rect);
 [DllImport("user32")]static extern bool ShowWindowAsync(P h,int cmd);
 [DllImport("user32")]static extern int GetWindowRgn(P h,P region);
 [DllImport("user32")]static extern int SetWindowRgn(P h,P region,bool redraw);
 [DllImport("gdi32")]static extern P CreateRectRgn(int x,int y,int r,int b);
 [DllImport("gdi32")]static extern int CombineRgn(P dst,P a,P b,int op);
 [DllImport("gdi32")]static extern bool DeleteObject(P obj);
 [DllImport("gdi32")]static extern bool EqualRgn(P a,P b);
 internal static Action<string> trace=delegate{};
 static P last;
 static DropShield shield;
 static System.Windows.Rect[] active=new System.Windows.Rect[0];
 // During a swap, exclude the old and new cell until the positions are verified.
 internal static Action Prepare(List<string> displaced,Dictionary<string,System.Drawing.Point> old,Dictionary<string,System.Drawing.Point> next,int radius){
  var h=Native.Icons();Rect area;
  if(last==P.Zero||!GetWindowRect(h,out area))return null;
  var keep=active.ToList();
  foreach(string key in displaced){
   var p=next[key];
   keep.RemoveAll(r=>r.Contains(area.l+p.X+radius,area.t+p.Y+radius));
  }
  if(!Apply(h,area,keep.ToArray()))return null;
  return ()=>Mask(h,shield.hidden);
 }
 static void Restore(P h){
  if(shield!=null&&!shield.IsDisposed)shield.Hide();
  if(last==P.Zero)return;
  P test=CreateRectRgn(0,0,0,0);
  try{
   if(Native.Icons()==h&&GetWindowRgn(h,test)!=0&&EqualRgn(test,last))SetWindowRgn(h,P.Zero,true);
  }finally{DeleteObject(test);DeleteObject(last);last=P.Zero;}
 }
 // The native list owns only real, uncollected icon cells. The entire remaining
 // desktop is one stable input and selection surface, even before a drag starts.
 static void Mask(P h,HashSet<string> hidden){
  if(hidden.Count==0){Restore(h);return;}
  Rect area;if(!GetWindowRect(h,out area))return;
  var locations=DesktopView.Locations();
  var points=locations.Where(x=>hidden.Contains(x.Key)).Select(x=>x.Value).ToArray();
  if(points.Length==0){Restore(h);return;}
  var list=AutomationElement.FromHandle(h);
  var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
  cache.Add(AutomationElement.BoundingRectangleProperty);
  AutomationElementCollection children;
  using(cache.Activate())children=list.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem));
  var visible=new List<System.Windows.Rect>();
  foreach(AutomationElement element in children){
   var b=element.Cached.BoundingRectangle;
   if(b.IsEmpty||b.Width<=1||b.Height<=1||b.Width>700||b.Height>700)continue;
   if(!points.Any(pt=>b.Contains(area.l+pt.X+8,area.t+pt.Y+8)))visible.Add(b);
  }
  Apply(h,area,visible.ToArray());
 }
 static bool Apply(P h,Rect area,System.Windows.Rect[] cells){
  P shape=CreateRectRgn(0,0,0,0),test=CreateRectRgn(0,0,0,0);
  try{
   if(shape==P.Zero||test==P.Zero)return false;
   bool existing=GetWindowRgn(h,test)!=0;
   if(existing&&(last==P.Zero||!EqualRgn(test,last)))return false;
   foreach(var r in cells){
    P cell=CreateRectRgn((int)Math.Floor(r.Left)-area.l,(int)Math.Floor(r.Top)-area.t,(int)Math.Ceiling(r.Right)-area.l,(int)Math.Ceiling(r.Bottom)-area.t);
    try{if(cell==P.Zero||CombineRgn(shape,shape,cell,2)==0)return false;}finally{DeleteObject(cell);}
   }
   if(existing&&EqualRgn(shape,test)){active=cells;return true;}
   P background=CreateRectRgn(0,0,area.r-area.l,area.b-area.t);
   try{
    if(background==P.Zero||CombineRgn(background,background,shape,4)<=1)return false;
    shield.Cover(System.Drawing.Rectangle.FromLTRB(area.l,area.t,area.r,area.b),background);
   }finally{if(background!=P.Zero)DeleteObject(background);}
   if(CombineRgn(test,shape,P.Zero,5)==0||Native.Icons()!=h)return false;
   if(SetWindowRgn(h,shape,true)==0){Restore(h);return false;}
   shape=P.Zero;
   if(last!=P.Zero)DeleteObject(last);
   last=test;test=P.Zero;active=cells;return true;
  }finally{if(shape!=P.Zero)DeleteObject(shape);if(test!=P.Zero)DeleteObject(test);}
 }
 internal static void Run(string[] args,string config=null){
  try{using(var parent=Process.GetProcessById(int.Parse(args[1])))
  using(var quit=EventWaitHandle.OpenExisting(args[2])){
   using(shield=new DropShield()){
   var store=new Store();if(config!=null)store.dir=config;string state=Path.Combine(store.dir,"state.tsv");
   while(!quit.WaitOne(0)&&!parent.HasExited){
    var h=Native.Icons();if(h==P.Zero){quit.WaitOne(750);continue;}
    bool orig=Native.IsWindowVisible(h);
    try{
     if(!orig)ShowWindowAsync(h,8);
     DateTime previous=DateTime.MinValue;int elapsed=0;
     using(var timer=new System.Windows.Forms.Timer{Interval=150}){
     bool running=false;
     Action tick=()=>{
      if(running||shield.changing)return;
      running=true;
      try{
      if(quit.WaitOne(0)||parent.HasExited||Native.Icons()!=h){System.Windows.Forms.Application.ExitThread();return;}
      var stamp=File.GetLastWriteTimeUtc(state);
      if(stamp!=previous){
       var rows=File.ReadAllLines(state);
       if(!rows.Contains("selective\t1")){System.Windows.Forms.Application.ExitThread();return;}
       shield.hidden=new HashSet<string>(rows.Where(x=>x.StartsWith("@item\t")).Select(x=>x.Substring(6)),StringComparer.OrdinalIgnoreCase);
       elapsed=0;previous=stamp;
      }
      if(shield.changed){elapsed=0;shield.changed=false;}
      if(elapsed--<=0&&Native.IsWindowVisible(h)){
       try{Mask(h,shield.hidden);}catch{elapsed=0;return;}
       elapsed=14;
      }
      }catch(IOException){elapsed=0;}catch{System.Windows.Forms.Application.ExitThread();}finally{running=false;}
     };
     shield.refresh=()=>{elapsed=0;tick();};
     timer.Tick+=(sender,ev)=>tick();
     timer.Start();System.Windows.Forms.Application.Run();
     }
    }finally{
     Restore(h);
     if(!orig&&Native.Icons()==h&&Native.IsWindowVisible(h))ShowWindowAsync(h,0);
    }
   }
  }}}catch{}
 }
}

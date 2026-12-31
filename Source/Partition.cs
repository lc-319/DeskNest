using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using D=System.Drawing;
using F=System.Windows.Forms;

partial class Island {
 static double Limit(double value,double min,double max){return Math.Max(min,Math.Min(value,max));}
 int edges;
 D.Rectangle initial,workArea;
 D.Point origin;
 int EdgeAt(Point p){
  return (p.X<8?1:p.X>=ActualWidth-8?2:0)|(p.Y<8?4:p.Y>=ActualHeight-8?8:0)|
    (p.X>=ActualWidth-16&&p.Y>=ActualHeight-16?10:0);
 }
 void EnableSizing(){
  SizeChanged+=(s,e)=>Reflow();
  scroll.SizeChanged+=(s,e)=>Reflow();
  SourceInitialized+=(s,e)=>System.Windows.Interop.HwndSource.FromHwnd(hwnd).AddHook(DisplayMessage);
  PreviewMouseMove+=(s,e)=>{
   if(edges!=0){ResizeAt(F.Cursor.Position);e.Handled=true;return;}
   int side=EdgeAt(e.GetPosition(this));
   Cursor=side==0?null:side<4?Cursors.SizeWE:side==4||side==8?Cursors.SizeNS:side==5||side==10?Cursors.SizeNWSE:Cursors.SizeNESW;
  };
  MouseLeave+=(s,e)=>{if(edges==0)Cursor=null;};
  PreviewMouseLeftButtonDown+=(s,e)=>{
   if(app.busy||app.closing)return;
   int side=EdgeAt(e.GetPosition(this));if(side==0)return;
   e.Handled=true;FinishOpening();if(!CaptureMouse())return;
   initial=BoundsPixels();origin=F.Cursor.Position;workArea=F.Screen.FromRectangle(initial).WorkingArea;
   edges=side;app.busy=true;app.pendingOutside=false;
  };
  PreviewMouseLeftButtonUp+=(s,e)=>{if(edges!=0){e.Handled=true;ResizeAt(F.Cursor.Position);ReleaseMouseCapture();}};
  LostMouseCapture+=(s,e)=>{if(edges==0||IsMouseCaptured)return;edges=0;Cursor=null;app.busy=false;app.pendingOutside=false;SaveBounds();};
 }
 IntPtr DisplayMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x7e||msg==0x2e0||(msg==26&&wp.ToInt32()==47))
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(IsVisible&&edges==0){SaveBounds();Reflow();}}));
  return IntPtr.Zero;
 }
 void Reflow(){
  if(grid==null)return;
  double available=scroll.ActualWidth>0?scroll.ActualWidth:ActualWidth-32;
  cols=Math.Max(1,(int)Math.Floor(available/cell));
  grid.Width=cols*cell;
  if(frost!=null)frost.Sync();
 }
 D.Rectangle BoundsPixels(){
  var pt=PointToScreen(new Point());var dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
  return new D.Rectangle((int)pt.X,(int)pt.Y,(int)Math.Round(ActualWidth*dpi),(int)Math.Round(ActualHeight*dpi));
 }
 internal static D.Rectangle Fit(D.Rectangle r,D.Rectangle area,double dpi){
  int w=(int)Limit(r.Width,Math.Min(area.Width,Math.Ceiling(300*dpi)),area.Width);
  int h=(int)Limit(r.Height,Math.Min(area.Height,Math.Ceiling(235*dpi)),area.Height);
  return new D.Rectangle((int)Limit(r.X,area.Left,area.Right-w),(int)Limit(r.Y,area.Top,area.Bottom-h),w,h);
 }
 void ResizeAt(D.Point p){
  var r=initial;var a=workArea;int dx=p.X-origin.X,dy=p.Y-origin.Y;
  int w=(int)Math.Ceiling(MinWidth*scale),h=(int)Math.Ceiling(MinHeight*scale);
  int l=r.Left,t=r.Top,b=r.Bottom,right=r.Right;
  if((edges&1)!=0)l=(int)Limit(l+dx,a.Left,right-w);
  if((edges&2)!=0)right=(int)Limit(right+dx,l+w,a.Right);
  if((edges&4)!=0)t=(int)Limit(t+dy,a.Top,b-h);
  if((edges&8)!=0)b=(int)Limit(b+dy,t+h,a.Bottom);
  Native.SetWindowPos(hwnd,IntPtr.Zero,l,t,right-l,b-t,0x214);
  if(frost!=null)frost.Sync();
 }
 void SaveBounds(){
  if(!IsVisible)return;
  var r=BoundsPixels();var screen=F.Screen.FromRectangle(r);var a=screen.WorkingArea;
  scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
  MinWidth=Math.Min(300,a.Width/scale);MinHeight=Math.Min(235,a.Height/scale);
  var bounds=Fit(r,a,scale);
  if(r!=bounds)Native.SetWindowPos(hwnd,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x214);
  string pos=key+screen.DeviceName+id,home=key+"home"+id;
  foreach(string k in db.prefs.Keys.Where(x=>x.StartsWith(home,StringComparison.Ordinal)).ToArray())db.prefs.Remove(k);
  db.prefs[home+screen.DeviceName]=1;
  db.prefs[pos+"x"]=(int)Math.Round((bounds.Left-a.Left)/scale);
  db.prefs[pos+"y"]=(int)Math.Round((bounds.Top-a.Top)/scale);
  db.prefs[pos+"w"]=(int)Math.Round(bounds.Width/scale);
  db.prefs[pos+"h"]=(int)Math.Round(bounds.Height/scale);
  db.Save();Reflow();
 }
 internal void ResetBounds(){
  foreach(string k in db.prefs.Keys.Where(x=>x.StartsWith(@"view3\\.\",StringComparison.OrdinalIgnoreCase)||x.StartsWith("view3home",StringComparison.Ordinal)).ToArray())db.prefs.Remove(k);
  db.Save();app.Open();
 }
}

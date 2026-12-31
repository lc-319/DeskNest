using System;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using System.Numerics;

sealed class Frost:IDisposable {
 [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface DesktopInterop{void CreateDesktopWindowTarget(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)] bool top,out IntPtr target);}
 [StructLayout(LayoutKind.Sequential)]struct Options{public int size,thread,apartment;}
 [DllImport("CoreMessaging")]static extern int CreateDispatcherQueueController(Options options,out IntPtr controller);
 [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
 static IntPtr queue;
 static Compositor compositor;
 CompositionTarget target;
 SpriteVisual visual;
 CompositionRoundedRectangleGeometry shape;
 internal Vector2 Size{get{return visual.Size;}}
 CompositionBackdropBrush brush;
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int style,string cls,string name,int flags,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
 [DllImport("user32")]static extern bool DestroyWindow(IntPtr hwnd);
 [DllImport("user32")]static extern bool GetWindowRect(IntPtr hwnd,out Bounds b);
 [DllImport("user32")]static extern bool ShowWindow(IntPtr hwnd,int cmd);
 struct Bounds{public int x,y,r,b;}
 IntPtr host,front;
 float strength;
 internal void Sync(){
  if(host==IntPtr.Zero||!Native.IsWindowVisible(front))return;
  Bounds b;
  if(strength<=0){ShowWindow(host,0);return;}
  if(GetWindowRect(front,out b)){
   var size=new Vector2(b.r-b.x,b.b-b.y);
   if(size.X<=0||size.Y<=0)return;
   if(visual!=null&&shape!=null&&visual.Size!=size){
    shape.Size=visual.Size=size;
    shape.CornerRadius=new Vector2((float)(8*Native.Scale(new System.Drawing.Point(b.x,b.y))));
   }
   Native.SetWindowPos(host,front,b.x,b.y,b.r-b.x,b.b-b.y,0x10|0x40|0x200);
  }
 }
 internal Frost(IntPtr island,int width,int height,double scale){
  front=island;
  if(compositor==null){
   if(queue==IntPtr.Zero)CreateDispatcherQueueController(new Options{size=12,thread=2,apartment=2},out queue);
   compositor=new Compositor();
  }
  host=CreateWindowEx(0x00200000|0x08000000|0x80|0x20,"Static","",unchecked((int)0x80000000),0,0,width,height,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
  if(host==IntPtr.Zero)throw new InvalidOperationException("Glass surface");
  try{
  IntPtr hwnd=host;
  int yes=1;
  Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(hwnd,17,ref yes,4));
  IntPtr raw;
  ((DesktopInterop)(object)compositor).CreateDesktopWindowTarget(hwnd,false,out raw);
  try{target=(CompositionTarget)Marshal.GetObjectForIUnknown(raw);}finally{Marshal.Release(raw);}
  visual=compositor.CreateSpriteVisual();
  brush=compositor.CreateHostBackdropBrush();
  visual.Brush=brush;visual.Opacity=0;
  shape=compositor.CreateRoundedRectangleGeometry();
  shape.Size=visual.Size=new Vector2(width,height);
  shape.CornerRadius=new Vector2((float)(8*scale));
  visual.Clip=compositor.CreateGeometricClip(shape);
  target.Root=visual;
  }catch{Dispose();throw;}
 }
 internal void Set(float value){if(strength==value)return;bool change=(strength==0)!=(value==0);visual.Opacity=strength=value;if(change)Sync();}
 public void Dispose(){
  if(host!=IntPtr.Zero){DestroyWindow(host);host=IntPtr.Zero;}
  if(target!=null){target.Root=null;target.Dispose();target=null;}
  if(visual!=null){visual.Dispose();visual=null;}
  if(brush!=null){brush.Dispose();brush=null;}
 }
}

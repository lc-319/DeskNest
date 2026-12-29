using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using F=System.Windows.Forms;

// During a drag use one continuous background. Only visible icons remain native targets.
// Keep the shield below ordinary windows, including a non-topmost launcher.
sealed class DropShield:F.Form {
 [ComImport,Guid("4657278B-411B-11D2-839A-00C04FD918D0"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface DragImage{
  void Enter(IntPtr hwnd,[MarshalAs(UnmanagedType.Interface)]System.Runtime.InteropServices.ComTypes.IDataObject obj,ref Point pt,int effect);
  void Leave();void Over(ref Point pt,int effect);
  void Drop([MarshalAs(UnmanagedType.Interface)]System.Runtime.InteropServices.ComTypes.IDataObject obj,ref Point pt,int effect);
  void Show(bool visible);
 }
 DragImage image;

 Region idle;
 bool tracking,external,pressed;
 Point? rightStart;
 bool OnBackground(Point p){
  return idle!=null&&idle.IsVisible(PointToClient(p))&&(Native.WindowFromPoint(p)==Handle||Native.Blank(p,true));
 }
 void BackgroundMenu(Point p){
  var list=Native.Icons();
  if(list==IntPtr.Zero||!OnBackground(p))return;
  DesktopView.ClearSelection();
  if(!Native.DesktopListBlank(list,p)){
   // Never direct a shell context command at a clipped folder or shortcut.
   var area=F.Screen.FromPoint(p).WorkingArea;
   var empty=new Point(area.Right-8,area.Bottom-8);
   if(!Native.DesktopListBlank(list,empty))return;
   p=empty;
  }
  PostMessage(list,0x7b,list,new IntPtr((p.X&65535)|(p.Y<<16)));
 }
 Point origin;
 readonly Marquee marquee=new Marquee();
 F.Timer release=new F.Timer{Interval=15};
 void CheckDrag(){
  var p=F.Cursor.Position;var drag=F.SystemInformation.DragSize;
  if(Math.Abs(p.X-origin.X)>=drag.Width||Math.Abs(p.Y-origin.Y)>=drag.Height){
   tracking=true;pressed=false;marquee.Draw(origin,p,this,idle);
  }
 }
 protected override void Dispose(bool disposing){
  if(disposing){marquee.Dispose();release.Dispose();if(idle!=null){idle.Dispose();idle=null;}}
  base.Dispose(disposing);
 }
 internal bool changed;
 internal Action refresh;
 const int Sync=0x8000+219;
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
 [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
 internal static void Notify(int guard){
  int id;var h=FindWindow(null,Title);
  if(h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out id)!=0&&id==guard)PostMessage(h,Sync,IntPtr.Zero,IntPtr.Zero);
 }
 internal const string Title="DeskNest.Desktop.DropShield";
 internal HashSet<string> hidden=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override F.CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}}
 [DllImport("user32")]static extern short GetAsyncKeyState(int key);
 protected override void WndProc(ref F.Message m){
  if(m.Msg==255&&Visible){
   int buttons=Native.Buttons(m.LParam);
   if((buttons&4)!=0){
    var q=F.Cursor.Position;rightStart=OnBackground(q)?(Point?)q:null;
   }
   if((buttons&8)!=0&&rightStart.HasValue){
    var q=F.Cursor.Position;var begin=rightStart.Value;rightStart=null;
    if(Math.Abs(q.X-begin.X)<6&&Math.Abs(q.Y-begin.Y)<6)BackgroundMenu(q);
   }
   if((buttons&1)!=0){
    pressed=true;origin=F.Cursor.Position;marquee.Begin(origin,this,idle);release.Start();
   }else if((buttons&2)!=0){
    pressed=false;if(tracking)release.Start();
   }else if(pressed&&!tracking)CheckDrag();
  }
  if(m.Msg==Sync){if(refresh!=null)refresh();return;}
  if(m.Msg==0x84&&GetAsyncKeyState(1)>=0){m.Result=new IntPtr(-1);return;}
  base.WndProc(ref m);
 }
 public DropShield(){
  Text=Title;FormBorderStyle=F.FormBorderStyle.None;ShowInTaskbar=false;StartPosition=F.FormStartPosition.Manual;
  AutoScaleMode=F.AutoScaleMode.None;Opacity=0.004;AllowDrop=true;
  Native.Listen(Handle);
  release.Tick+=(s,e)=>{
   if(changing)return;
   if(GetAsyncKeyState(1)<0){if(pressed&&!tracking)CheckDrag();else if(tracking)marquee.Draw(origin,F.Cursor.Position,this,idle);return;}
   if(!tracking&&marquee.selecting&&(ModifierKeys&(F.Keys.Control|F.Keys.Shift))==0)DesktopView.ClearSelection();
   release.Stop();pressed=false;marquee.End(this,idle,tracking);
   tracking=false;
  };
  try{image=(DragImage)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("4657278A-411B-11D2-839A-00C04FD918D0")));}catch{}
  DragEnter+=(s,e)=>{
   if(pressed&&!tracking)CheckDrag();
   marquee.End(this,idle,false);
   DesktopMask.trace("enter");
   external=false;
   try{
    var files=e.Data.GetData(F.DataFormats.FileDrop,false) as string[];
    external=files!=null&&files.Length>0&&files.All(x=>!OnDesktop(x));
   }catch{}
   Over(s,e);
   var pt=new Point(e.X,e.Y);
   try{if(image!=null)image.Enter(Handle,(System.Runtime.InteropServices.ComTypes.IDataObject)e.Data,ref pt,(int)e.Effect);}catch{}
  };
  DragLeave+=(s,e)=>{DesktopMask.trace("leave");try{if(image!=null)image.Leave();}catch{}};
  DragOver+=(s,e)=>{
   Over(s,e);var pt=new Point(e.X,e.Y);
   try{if(image!=null)image.Over(ref pt,(int)e.Effect);}catch{}
  };
  DragDrop+=(s,e)=>{
   DesktopMask.trace("received");e.Effect=F.DragDropEffects.None;
   try{
    var paths=e.Data.GetData(F.DataFormats.FileDrop,false) as string[];
    if(external&&paths!=null&&paths.Length>0&&paths.All(x=>!OnDesktop(x))&&(e.AllowedEffect&F.DragDropEffects.Copy)!=0){
     if(ShellFiles.Copy(Handle,paths,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))){e.Effect=F.DragDropEffects.Copy;changed=true;}
    }else if(paths!=null&&paths.Length>0&&!paths.Any(hidden.Contains)&&paths.All(OnDesktop))
    {
     changing=true;
     try{
      if(DesktopView.Drop(paths,new Point(e.X,e.Y),hidden,true))
       e.Effect=(e.AllowedEffect&F.DragDropEffects.Link)!=0?F.DragDropEffects.Link:e.AllowedEffect&F.DragDropEffects.Copy;
     }finally{DesktopMask.trace("result "+e.Effect);changing=false;changed=true;}
    }
   }catch(Exception ex){DesktopMask.trace(ex.GetType().Name);}
   finally{
    var pt=new Point(e.X,e.Y);
    try{if(image!=null)image.Drop((System.Runtime.InteropServices.ComTypes.IDataObject)e.Data,ref pt,(int)e.Effect);}catch{}
    if(tracking){release.Stop();tracking=false;}
   }
  };
 }
 static bool OnDesktop(string path){
  var parent=System.IO.Path.GetDirectoryName(path);
  return String.Equals(parent,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),StringComparison.OrdinalIgnoreCase)
   ||String.Equals(parent,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),StringComparison.OrdinalIgnoreCase);
 }
 internal bool changing;
 void Over(object s,F.DragEventArgs e){
  e.Effect=e.Data.GetDataPresent(F.DataFormats.FileDrop,false)?e.AllowedEffect&(external?F.DragDropEffects.Copy:F.DragDropEffects.Move):F.DragDropEffects.None;
 }
 public void Cover(Rectangle area,IntPtr holes){
  Bounds=area;if(idle!=null)idle.Dispose();idle=System.Drawing.Region.FromHrgn(holes);Region=idle.Clone();
  if(!Visible)Show();
  Native.SetWindowPos(Handle,new IntPtr(1),area.Left,area.Top,area.Width,area.Height,0x10);
 }
}

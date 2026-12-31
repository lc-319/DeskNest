using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using D=System.Drawing;
using F=System.Windows.Forms;

partial class Nest {
 internal readonly List<Surface> desktops=new List<Surface>();
 internal readonly Dictionary<string,D.Point> spots=new Dictionary<string,D.Point>(StringComparer.OrdinalIgnoreCase);
 internal Entry[] moving;
 string positions{get{return Path.Combine(db.dir,"positions.tsv");}}
 void LoadSpots(){
  try{
   if(File.Exists(positions)){
    foreach(string line in File.ReadAllLines(positions)){
     string[] row=line.Split('\t');int x,y;
     if(row.Length==3&&int.TryParse(row[1],out x)&&int.TryParse(row[2],out y))spots[row[0]]=new D.Point(x,y);
    }
   }else{
    var origin=F.SystemInformation.VirtualScreen;
    foreach(var item in DesktopView.Locations())spots[item.Key]=new D.Point(item.Value.X+origin.Left+30,item.Value.Y+origin.Top+30);
   }
  }catch{}
 }
 void SaveSpots(){
  try{
   File.WriteAllLines(positions+".new",spots.Select(k=>k.Key+"\t"+k.Value.X+"\t"+k.Value.Y));
   if(File.Exists(positions))File.Replace(positions+".new",positions,null);else File.Move(positions+".new",positions);
  }catch{}
 }
 internal void Place(IEnumerable<Entry> set,D.Point point){
  int index=0;
  foreach(var e in set){spots[e.path]=new D.Point(point.X,point.Y+index++*100);}
  SyncDesktop();SaveSpots();
 }
 internal void SyncDesktop(){
  if(desktops.Count==0)return;
  var shown=db.items.Where(e=>!db.Included(e)).OrderByDescending(e=>spots.ContainsKey(e.path)).ToList();
  foreach(var s in desktops)s.Reset();
  bool changed=false;
  foreach(var entry in shown){
   D.Point pt;bool known=spots.TryGetValue(entry.path,out pt);
   var surface=desktops.FirstOrDefault(w=>known&&w.area.Contains(pt))??desktops[0];
   if(!known||!surface.area.Contains(pt))pt=surface.area.Location;
   var result=surface.Add(entry,pt);
   if(!known||result!=pt){spots[entry.path]=result;changed=true;}
  }
  if(changed)SaveSpots();
 }
 internal void ArrangeDesktop(){
  spots.Clear();
  if(desktops.Count==0)return;
  var area=desktops[0].area;int i=0;
  foreach(var e in db.items.Where(x=>!db.Included(x)).OrderBy(x=>x.title)){
   int rows=Math.Max(1,(int)(area.Height/(98*Native.Scale(area.Location))));
   spots[e.path]=new D.Point(area.Left+(int)((i/rows*76+38)*Native.Scale(area.Location)),area.Top+(int)((i%rows*98+33)*Native.Scale(area.Location)));i++;
  }
  SyncDesktop();SaveSpots();
 }
 void CreateSurfaces(){
  foreach(var s in desktops)s.Close();
  desktops.Clear();
  if(!manageDesktop||!db.Selective)return;
  if(spots.Count==0)LoadSpots();
  foreach(var screen in F.Screen.AllScreens.OrderByDescending(s=>s.Primary)){
   var view=new Surface(this,screen.WorkingArea);desktops.Add(view);view.Display();
  }
  SyncDesktop();
 }
}

sealed class Surface:Window {
 internal D.Rectangle area;
 readonly Nest app;
 readonly Canvas canvas=new Canvas{Background=new SolidColorBrush(Color.FromArgb(1,0,0,0)),ClipToBounds=true};
 readonly Dictionary<Entry,Border> tiles=new Dictionary<Entry,Border>();
 readonly HashSet<Entry> selected=new HashSet<Entry>();
 readonly Border box=new Border{Background=new SolidColorBrush(Color.FromArgb(52,0,120,215)),BorderBrush=SystemColors.HighlightBrush,BorderThickness=new Thickness(1),IsHitTestVisible=false};
 Point start;Entry pressed;bool down,boxing;IntPtr handle;
 const double W=76,H=98;
 static readonly Dictionary<IntPtr,Surface> all=new Dictionary<IntPtr,Surface>();
 public Surface(Nest owner,D.Rectangle rect){
  app=owner;area=rect;Title="Shidao.Surface";WindowStyle=WindowStyle.None;AllowsTransparency=true;
  ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Background=Brushes.Transparent;
  Content=canvas;UseLayoutRounding=true;AllowDrop=true;Left=rect.X/Native.Scale(rect.Location);Top=rect.Y/Native.Scale(rect.Location);
  Width=rect.Width/Native.Scale(rect.Location);Height=rect.Height/Native.Scale(rect.Location);
  Activated+=(s,e)=>Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(Lower));
  StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized)Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible){WindowState=WindowState.Normal;Lower();}}));};
  Closed+=(s,e)=>{all.Remove(handle);if(all.Count==0)StopTracking();};
  PreviewMouseLeftButtonDown+=Down;PreviewMouseMove+=Move;PreviewMouseLeftButtonUp+=Up;
  LostMouseCapture+=(s,e)=>{down=false;boxing=false;canvas.Children.Remove(box);};
  PreviewMouseRightButtonUp+=(s,e)=>{var p=e.GetPosition(canvas);e.Handled=true;Context(Hit(p));};
  PreviewKeyDown+=KeyDownOnDesktop;
  DragEnter+=Over;DragOver+=Over;Drop+=Dropped;
  DragLeave+=(s,e)=>ClearPreview();
 }
 [DllImport("user32")]static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32")]static extern int SetWindowLong(IntPtr h,int index,int value);
 internal void Display(){
  handle=new WindowInteropHelper(this).EnsureHandle();all[handle]=this;
  // A shared hidden WPF owner can raise its owned windows as a group.
  SetWindowLongPtr(handle,-8,IntPtr.Zero);
  HwndSource.FromHwnd(handle).AddHook(KeepBelow);
  SetWindowLong(handle,-20,GetWindowLong(handle,-20)|128);Show();Lower();UpdateLayout();
  if(all.Count==1)StartTracking();
 }
 [DllImport("user32",EntryPoint="SetWindowLongPtrW")]static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
 // Show Desktop raises the Explorer desktop above ordinary windows without
 // minimizing our tool window. Follow its Z order, never the foreground app.
 [DllImport("user32")]static extern IntPtr GetWindow(IntPtr h,int direction);
 [DllImport("user32")]static extern IntPtr GetAncestor(IntPtr h,int flag);
 [DllImport("user32")]static extern bool IsWindow(IntPtr h);
 delegate void WinEvent(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint time);
 [DllImport("user32")]static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEvent fn,uint pid,uint tid,uint flags);
 [DllImport("user32")]static extern bool UnhookWinEvent(IntPtr hook);
 static readonly WinEvent foregroundChanged=OnForeground;
 static IntPtr eventHook,desktopRoot;
 static DispatcherTimer audit;
 static void StartTracking(){
  eventHook=SetWinEventHook(3,3,IntPtr.Zero,foregroundChanged,0,0,0);
  audit=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(300)};
  audit.Tick+=(s,e)=>Align();audit.Start();
 }
 static void StopTracking(){
  if(audit!=null){audit.Stop();audit=null;}
  if(eventHook!=IntPtr.Zero){UnhookWinEvent(eventHook);eventHook=IntPtr.Zero;}
  desktopRoot=IntPtr.Zero;
 }
 static void OnForeground(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint time){
  if(audit!=null)audit.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(Align));
 }
 static IntPtr Root(){
  if(desktopRoot==IntPtr.Zero||!IsWindow(desktopRoot)){
   var icons=Native.Icons();
   desktopRoot=icons==IntPtr.Zero?IntPtr.Zero:GetAncestor(icons,2);
  }
  return desktopRoot;
 }
 static void Align(){
  if(all.Count==0)return;
  var root=Root();
  if(root==IntPtr.Zero||!Native.IsWindowVisible(root))return;
  var prev=GetWindow(root,3);
  int count=0;
  while(all.ContainsKey(prev)&&count<all.Count){count++;prev=GetWindow(prev,3);}
  if(count==all.Count)return;
  foreach(var surface in all.Values.ToArray())surface.Dock(root,false);
 }
 bool placing;
 // Preserve position during mouse activation. Only Dock may change Z order.
 IntPtr KeepBelow(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
  if(!placing&&msg==0x46&&l!=IntPtr.Zero)
   Marshal.WriteInt32(l,32,Marshal.ReadInt32(l,32)|0x204);
  return IntPtr.Zero;
 }
 void Dock(IntPtr root,bool resize){
  if(handle==IntPtr.Zero||!IsVisible||placing)return;
  var prev=root==IntPtr.Zero?new IntPtr(1):GetWindow(root,3);
  if(prev==handle&&!resize)return;
  int flags=0x210|(resize?0:3);
  if(prev==handle)flags|=4;
  // HWND_TOP places a normal window below the topmost band.
  if(prev!=new IntPtr(1)&&(GetWindowLong(prev,-20)&8)!=0)prev=IntPtr.Zero;
  placing=true;
  try{Native.SetWindowPos(handle,prev,area.X,area.Y,area.Width,area.Height,flags);}
  finally{placing=false;}
 }
 void Lower(){Dock(Root(),true);}
 internal static bool IsSurface(IntPtr h){return all.ContainsKey(h);}
 internal static bool Blank(IntPtr h,D.Point p){
  Surface surface;
  return all.TryGetValue(h,out surface)&&surface.Hit(surface.PointFromScreen(new Point(p.X,p.Y)))==null;
 }
 internal void Reset(){
  canvas.Children.Clear();tiles.Clear();selected.RemoveWhere(x=>!app.db.items.Contains(x)||app.db.Included(x));
 }
 Rect Bounds(Border b){return new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),W,H);}
 Entry Hit(Point p){foreach(var kv in tiles)if(Bounds(kv.Value).Contains(p))return kv.Key;return null;}
 internal D.Point Add(Entry e,D.Point point){
  var p=canvas.PointFromScreen(new Point(point.X,point.Y));
  int nx=Math.Max(1,(int)(canvas.ActualWidth/W)),ny=Math.Max(1,(int)(canvas.ActualHeight/H));
  int col=Math.Max(0,Math.Min(nx-1,(int)(p.X/W))),row=Math.Max(0,Math.Min(ny-1,(int)(p.Y/H)));
  int slot=col*ny+row;
  for(int i=0;i<nx*ny;i++){
   int n=(slot+i)%(nx*ny);col=n/ny;row=n%ny;
   if(Hit(new Point(col*W+10,row*H+10))==null)break;
  }
  var tile=new Border{Width=W,Height=H,CornerRadius=new CornerRadius(3),Background=Brushes.Transparent,ToolTip=e.title};
  var stack=new StackPanel{Margin=new Thickness(2,4,2,0)};
  var icon=new Image{Width=48,Height=48,Stretch=Stretch.Uniform};
  RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
  icon.Source=Art.Get(e,true,app.db.dir,true,(int)Math.Ceiling(48*Native.Scale(area.Location)),im=>icon.Source=im);
  stack.Children.Add(icon);
  var title=new TextBlock{Text=e.title,FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),FontSize=12,Foreground=Brushes.White,TextAlignment=TextAlignment.Center,
   TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,LineHeight=16,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,MaxHeight=32,Margin=new Thickness(0,3,0,0),
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=3,ShadowDepth=1,Opacity=.92}};
  stack.Children.Add(title);tile.Child=stack;
  Canvas.SetLeft(tile,col*W);Canvas.SetTop(tile,row*H);canvas.Children.Add(tile);tiles[e]=tile;
  tile.MouseEnter+=(s,a)=>ColorsForSelection();tile.MouseLeave+=(s,a)=>ColorsForSelection();
  if(selected.Contains(e))tile.Background=chosen;
  var screen=canvas.PointToScreen(new Point(col*W+W/2,row*H+30));
  return new D.Point((int)screen.X,(int)screen.Y);
 }
 static readonly Brush chosen=new SolidColorBrush(Color.FromArgb(94,96,166,226)),hover=new SolidColorBrush(Color.FromArgb(43,220,237,255));
 void ColorsForSelection(){foreach(var pair in tiles)pair.Value.Background=selected.Contains(pair.Key)?chosen:pair.Value.IsMouseOver?hover:Brushes.Transparent;}
 void Down(object sender,MouseButtonEventArgs a){
  start=a.GetPosition(canvas);pressed=Hit(start);a.Handled=true;
  if(pressed!=null&&a.ClickCount==2){app.Launch(pressed,false);return;}
  bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
  if(!ctrl&&(pressed==null||!selected.Contains(pressed)))selected.Clear();
  if(pressed!=null&&!selected.Add(pressed)&&ctrl)selected.Remove(pressed);
  ColorsForSelection();down=canvas.CaptureMouse();
 }
 void Move(object sender,MouseEventArgs a){
  if(!down||a.LeftButton!=MouseButtonState.Pressed)return;
  var pt=a.GetPosition(canvas);if(!boxing&&(pt-start).Length<4)return;
  if(pressed==null){
   if(!boxing){boxing=true;canvas.Children.Add(box);}
   var r=new Rect(start,pt);Canvas.SetLeft(box,r.Left);Canvas.SetTop(box,r.Top);box.Width=r.Width;box.Height=r.Height;
   selected.Clear();foreach(var pair in tiles)if(r.IntersectsWith(Bounds(pair.Value)))selected.Add(pair.Key);
   ColorsForSelection();return;
  }
  down=false;canvas.ReleaseMouseCapture();
  var first=pressed;app.moving=new[]{first}.Concat(selected.Where(x=>x!=first)).ToArray();app.busy=true;
  try{
   var payload=app.moving.Any(x=>x.Virtual)?new DataObject("DeskNest.Recycle",new MemoryStream(new byte[]{1})):Island.Transfer(app.moving.Select(x=>x.path).ToArray());
   DragDrop.DoDragDrop(canvas,payload,DragDropEffects.Copy);
  }catch(Exception ex){Error(ex);}finally{app.moving=null;app.busy=false;ClearPreview();}
 }
 void Up(object s,MouseButtonEventArgs a){down=false;boxing=false;canvas.Children.Remove(box);canvas.ReleaseMouseCapture();}
 void ClearPreview(){foreach(var tile in tiles.Values){tile.RenderTransform=Transform.Identity;tile.Opacity=1;}}
 void Over(object sender,DragEventArgs a){
  a.Handled=true;a.Effects=(app.moving!=null||a.Data.GetDataPresent(DataFormats.FileDrop,false))?a.AllowedEffects&DragDropEffects.Copy:DragDropEffects.None;
  if(app.moving==null)return;
  Border tile;if(!tiles.TryGetValue(app.moving[0],out tile))return;
  var p=a.GetPosition(canvas);tile.RenderTransform=new TranslateTransform(p.X-Canvas.GetLeft(tile)-W/2,p.Y-Canvas.GetTop(tile)-30);tile.Opacity=.75;
 }
 void Dropped(object sender,DragEventArgs a){
  a.Handled=true;a.Effects=DragDropEffects.None;ClearPreview();
  var point=F.Cursor.Position;var target=Hit(a.GetPosition(canvas));
  try{
   if(app.moving!=null){
    if(target!=null&&target.group==1&&!app.moving.Contains(target)&&!app.moving.Any(x=>x.Virtual)){
     ShellFiles.Copy(handle,app.moving.Select(x=>x.path).ToArray(),target.path);
    }else{
     if(target!=null&&!app.moving.Contains(target))app.spots[target.path]=app.spots[app.moving[0].path];
     app.Place(app.moving,point);
    }
    a.Effects=DragDropEffects.Copy;return;
   }
   if(app.dragged!=null&&(app.dragged.Virtual||target==null||target.group!=1))return;
   var paths=a.Data.GetData(DataFormats.FileDrop,false) as string[];
   if(paths==null||paths.Length==0||paths.Any(Entry.IsVirtual)||paths.Any(app.db.Stored))return;
   string dest=target!=null&&target.group==1?target.path:app.db.roots[0];
   var before=new HashSet<Entry>(app.db.items);
   if(ShellFiles.Copy(handle,paths,dest)){
    a.Effects=DragDropEffects.Copy;app.db.Scan();app.Place(app.db.items.Where(x=>!before.Contains(x)),point);app.Refresh();
   }
  }catch(Exception ex){Error(ex);}
 }
 void Error(Exception ex){MessageBox.Show(ex.Message,"拾岛 · 桌面");}
 void Paste(string dest){
  if(!Clipboard.ContainsFileDropList())return;
  var effect=Clipboard.GetData("Preferred DropEffect") as MemoryStream;
  if(effect!=null&&effect.Length>=4&&(BitConverter.ToInt32(effect.ToArray(),0)&2)!=0)ShellFiles.Action(handle,dest,"paste");
  else ShellFiles.Copy(handle,Clipboard.GetFileDropList().Cast<string>().ToArray(),dest);
 }
 void Copy(){var files=selected.Where(x=>!x.Virtual).Select(x=>x.path).ToArray();if(files.Length>0)Clipboard.SetDataObject(Island.Transfer(files),true);}
 void Context(Entry e){
  if(e==null){
   selected.Clear();ColorsForSelection();app.busy=true;
   try{
    if(Native.ShowDesktopMenu(F.Cursor.Position))return;
    int command=ShellFiles.Action(handle,null);
    if(command==0x7001)app.ArrangeDesktop();
    if(command==0x7002)Paste(app.db.roots[0]);
   }catch{
    var menu=new ContextMenu();
    var paste=new MenuItem{Header="粘贴到桌面"};paste.Click+=(s,a)=>Paste(app.db.roots[0]);menu.Items.Add(paste);
    var arrange=new MenuItem{Header="按名称排列"};arrange.Click+=(s,a)=>app.ArrangeDesktop();menu.Items.Add(arrange);menu.IsOpen=true;
   }finally{app.busy=false;Lower();}
   return;
  }
  selected.Clear();selected.Add(e);ColorsForSelection();
  app.busy=true;
  try{
   int id=ShellFiles.Action(handle,e.path,null,null,true);
   if(e.Virtual)return;
   if(id==0x7001){app.db.Take(new[]{e});app.Refresh();}
   if(id==0x7002)Paste(app.db.roots[0]);if(id==0x7003)Paste(e.path);
  }catch(Exception ex){Error(ex);}finally{app.busy=false;Lower();}
 }
 void KeyDownOnDesktop(object s,KeyEventArgs a){
  try{
   var one=selected.Count==1?selected.First():null;
   if(a.Key==Key.F5){app.db.Scan();app.Refresh();}
   if(a.Key==Key.Enter&&one!=null)app.Launch(one,false);
   if(a.Key==Key.Escape){selected.Clear();ColorsForSelection();app.HideAll();}
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(a.Key==Key.A){selected.UnionWith(tiles.Keys);ColorsForSelection();}
   if(a.Key==Key.C)Copy();
   if(a.Key==Key.X&&one!=null&&!one.Virtual)ShellFiles.Action(handle,one.path,"cut");
   if(a.Key==Key.V)Paste(app.db.roots[0]);
  }catch(Exception ex){Error(ex);}
 }
}

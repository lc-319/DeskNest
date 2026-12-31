using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using F=System.Windows.Forms;
using D=System.Drawing;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyVersion("0.22.3.0")]
[assembly:System.Reflection.AssemblyInformationalVersion("1.0.1")]
[assembly:System.Reflection.AssemblyTitle("拾岛 Shidao · 桌面收纳")]
[assembly:System.Reflection.AssemblyProduct("拾岛 Shidao")]
[assembly:System.Reflection.AssemblyDescription("给桌面，留点空白")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

partial class Nest:Application {
 public Store db=new Store();
 public int mode;
 public List<Island> views=new List<Island>();
 public bool busy,closing;
 public bool DoubleToggle{get{return db.Get("doubleToggle",1)==1;}}
 public void ToggleGesture(){db.Set("doubleToggle",DoubleToggle?0:1);last=0;pendingOutside=false;}
 public void AutoDismiss(){if(!DoubleToggle)HideAll();}
 public D.Point anchor;
 public static string[] modes={"底部浮岛","侧边抽屉","居中悬浮","自由分区"};
 internal F.NotifyIcon tray;
 [System.Runtime.InteropServices.DllImport("user32",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint PrivateExtractIcons(string file,int index,int w,int h,out IntPtr icon,IntPtr ids,uint count,uint flags);
 [System.Runtime.InteropServices.DllImport("user32")]static extern bool DestroyIcon(IntPtr icon);
 internal static D.Icon TrayIcon(string file){
  IntPtr h;int size=F.SystemInformation.SmallIconSize.Width;
  if(PrivateExtractIcons(file,0,size,size,out h,IntPtr.Zero,1,0)==1&&h!=IntPtr.Zero){
   try{return (D.Icon)D.Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
  }
  return D.Icon.ExtractAssociatedIcon(file);
 }
 internal string startupKey=run, startupName="DeskNest4";
 public int IconMode {get{return db.Selective?2:1;}}
 public bool StartupEnabled {get{
  string v=Registry.GetValue(@"HKEY_CURRENT_USER\"+startupKey,startupName,"") as string;
  return string.Equals(v,"\""+exe+"\" /silent",StringComparison.OrdinalIgnoreCase);
 }}
 public void SetStartup(bool enabled){
  try{using(var k=Registry.CurrentUser.CreateSubKey(startupKey)){
   if(enabled)k.SetValue(startupName,"\""+exe+"\" /silent");else k.DeleteValue(startupName,false);
  }}catch{}
  if(StartupEnabled!=enabled)MessageBox.Show("无法更新登录启动设置，请检查当前用户的写入权限。","拾岛");
 }
 public void ToggleOriginal(){db.Set("original",1-db.Get("original"));Art.Clear();Refresh();}
 internal void Populate(F.ContextMenuStrip menu){BuildMenu(menu);}
 Action<F.ContextMenuStrip> BuildMenu;
 HwndSource sink;
 EventWaitHandle guardStop;
 Process guard;
 List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
 DispatcherTimer escape=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
 DispatcherTimer debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
 string exe=F.Application.ExecutablePath;
 const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string signal=@"Local\DeskNest4.Show";
 [STAThread]static void Main(string[] args){
  if(args.Length==3&&(args[0]=="/guard"||args[0]=="/showIcons")){Native.Guard(args);return;}
  bool first;
  using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,signal,out first)){
   if(!first){if(args.Contains("/quit")){try{using(var ev=EventWaitHandle.OpenExisting(signal+".Exit"))ev.Set();}catch{}return;}if(!args.Contains("/silent"))show.Set();return;}
   if(args.Contains("/quit"))return;
   var app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   app.Startup+=(s,e)=>{
    app.Init();
    var quit=new EventWaitHandle(false,EventResetMode.AutoReset,signal+".Exit");
    ThreadPool.RegisterWaitForSingleObject(quit,(o,t)=>app.Dispatcher.BeginInvoke(new Action(app.Shutdown)),null,-1,false);
    ThreadPool.RegisterWaitForSingleObject(show,(o,t)=>app.Dispatcher.BeginInvoke(new Action(app.Open)),null,-1,false);
    if(args.Contains("/show"))app.Open();
   };
   app.Run();
  }
 }
 internal void Init(bool listen=true){
  escape.Tick+=(s,e)=>{
   if(views.Count>0&&views[0].Topmost&&(Native.OtherAppActive()||DateTime.UtcNow>=raiseUntil))ReleaseTop();
   if(busy||closing)return;
   if(Native.DesktopEscape()){HideAll();return;}
  };
  db.Load();if(db.Moving)db.Set("moveItems",0);mode=Math.Max(0,Math.Min(3,db.Get("layout")));
  sink=new HwndSource(new HwndSourceParameters("Shidao.Input"){Width=0,Height=0,WindowStyle=0});
  sink.AddHook(Input);
  bool ok=listen&&Native.Listen(sink.Handle);
  tray=new F.NotifyIcon{Text=ok?"拾岛 Shidao  ·  双击桌面空白处":"拾岛 Shidao  ·  点击打开",Icon=TrayIcon(exe),Visible=true};
  tray.MouseClick+=(s,e)=>{if(e.Button==F.MouseButtons.Left)Open();};
  var menu=tray.ContextMenuStrip=new F.ContextMenuStrip();
  menu.Opening+=(s,e)=>{Populate(menu);e.Cancel=false;};
  BuildMenu=target=>{
   menu.Items.Clear();
   Action<string,Action,bool> add=(name,act,check)=>{var t=new F.ToolStripMenuItem(name){Checked=check};t.Click+=(a,b)=>Dispatcher.BeginInvoke(act);menu.Items.Add(t);};
   add("打开拾岛",Open,false);
   add("单击外部自动收起",ToggleGesture,!DoubleToggle);
   menu.Items.Add(new F.ToolStripSeparator());
   for(int i=0;i<4;i++){int n=i;add(modes[i],()=>Switch(n),mode==i);}
   menu.Items.Add(new F.ToolStripSeparator());
   add("全部收纳",()=>CollectionMode(false),!db.Selective);
   add("拖入收纳",StartDragMode,db.Selective);
   StorageMenu(add);
   if(db.Selective)add("桌面按名称排列",ArrangeDesktop,false);
   if(db.Selective)add("全部放回桌面",ReleaseAll,false);
   if(db.Selective)add("一键收纳",Gather,false);
   menu.Items.Add(new F.ToolStripSeparator());
   bool startup=StartupEnabled;
   add("登录时静默启动",()=>SetStartup(!startup),startup);
   add("使用系统原始图标",ToggleOriginal,db.Get("original")==1);
   var sort=new F.ToolStripMenuItem("排序方式");menu.Items.Add(sort);
   Sorting((label,act,on)=>{var entry=new F.ToolStripMenuItem(label){Checked=on};entry.Click+=(a,b)=>act();sort.DropDownItems.Add(entry);});
   add("退出拾岛",()=>Shutdown(),false);
  };
  debounce.Tick+=(s,e)=>{if(busy)return;debounce.Stop();Art.Clear();db.Scan();Refresh();};
  WatchStorage();
  manageDesktop=listen&&String.Equals(db.roots[0],Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),StringComparison.OrdinalIgnoreCase);
  Art.StartWorker();
  Protect();WatchShell();
  Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{

   var dpi=Native.Scale(F.Cursor.Position);
   bool dark=db.Get("view"+mode+"theme")==1||(db.Get("view"+mode+"theme")==0&&(int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0);
   foreach(var item in db.items.Where(x=>x.group==0&&db.Included(x)).Take(36))
    Art.Get(item,dark,db.dir,db.Get("original")==1,(int)Math.Ceiling((db.Get("view"+mode+"large")==1?52:42)*dpi),null);
  }));
  Exit+=(s,e)=>{tray.Visible=false;tray.Dispose();foreach(var w in watchers)w.Dispose();StopGuard();sink.Dispose();};
 }
 void Change(object sender,FileSystemEventArgs e){Dispatcher.BeginInvoke(new Action(()=>{debounce.Stop();debounce.Start();}));}
 void StopGuard(){
  if(guardStop==null)return;
  guardStop.Set();if(guard!=null){guard.WaitForExit(2200);guard.Dispose();guard=null;}
  guardStop.Dispose();guardStop=null;
 }
 void Protect(){
  if(!manageDesktop)return;
  if(db.shellFailed){EnsureShell();return;}
  CreateSurfaces();StartGuard(false);
 }
 void StartGuard(bool show){
  if(guard!=null&&!guard.HasExited)return;
  StopGuard();
  string name=@"Local\Nest."+Guid.NewGuid();
  try{guardStop=new EventWaitHandle(false,EventResetMode.ManualReset,name);
   guard=Process.Start(exe,(show?"/showIcons ":"/guard ")+Process.GetCurrentProcess().Id+" "+name);}catch{StopGuard();}
 }
 public void Sorting(Action<string,Action,bool> add){
  for(int i=0;i<Store.SortNames.Length;i++){
   int mode=i;add(Store.SortNames[i],()=>{db.SetSorting(mode);Refresh();},db.Sorting==i);
  }
 }
 public void Transparency(int number){
  db.prefs["view"+mode+"transparency"]=Math.Max(0,Math.Min(100,number));
  db.prefs["view"+mode+(views[0].IsBlack?"blackAlpha":"whiteAlpha")]=db.Get("view"+mode+"transparency");
  foreach(var v in views)v.Tint();
 }
 public void Refresh(){EnsureShell();SyncDesktop();foreach(var v in views)v.Fill();}
 public void Switch(int n){mode=n;db.Set("layout",n);Open();}
 public void Reopen(){busy=false;Open();}
 DateTime raiseUntil;
 void ReleaseTop(){
  if(views.Count==0||!views[0].Topmost)return;
  var foreground=Native.OtherAppActive()?Native.GetForegroundWindow():IntPtr.Zero;
  foreach(var v in views)v.ReleaseTop(foreground);
 }
 public void Open(){
  if(busy)return;Destroy();anchor=F.Cursor.Position;db.Sort();
  for(int i=0;i<(mode==3?3:1);i++)views.Add(new Island(this,i));
  foreach(var v in views){v.Closed+=(s,e)=>{if(views.Contains(v))Dispatcher.BeginInvoke(new Action(Destroy));};v.Reveal();}
  raiseUntil=DateTime.UtcNow.AddMilliseconds(300);escape.Start();{views[0].Activate();Native.SetForegroundWindow(new WindowInteropHelper(views[0]).Handle);}
 }
 void Destroy(){pendingOutside=false;escape.Stop();var old=views.ToArray();views.Clear();closing=false;foreach(var v in old)v.Close();}
 public void HideAll(){
  if(closing||views.Count==0||busy)return;closing=true;
  var old=views[0];int remaining=views.Count;
  Action finish=()=>{if(--remaining==0&&views.Contains(old))Dispatcher.BeginInvoke(new Action(()=>{if(views.Contains(old))Destroy();}));};
  foreach(var v in views)v.Animate(false,finish);
 }
 public void Launch(Entry e,bool locate){
  try{
   if(e.Virtual)Process.Start("explorer.exe","shell:"+e.path);
   else if(locate)Process.Start("explorer.exe","/select,\""+e.path+"\"");
   else{Process.Start(new ProcessStartInfo(e.path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(e.path)});
   }
   if(!locate){e.uses++;e.last=DateTime.UtcNow.Ticks;db.Save();}
   AutoDismiss();
  }catch{db.Scan();Refresh();}
 }
 internal Entry dragged;
 internal Entry[] dragSelection;
 internal bool pendingOutside;
 D.Point previous;int last;bool dismiss;
 static bool NearClick(D.Point first,D.Point second){
  var size=F.SystemInformation.DoubleClickSize;
  int tolerance=(int)Math.Ceiling(5*Native.Scale(first));
  return Math.Abs(first.X-second.X)<=Math.Max(tolerance,size.Width/2)
      &&Math.Abs(first.Y-second.Y)<=Math.Max(tolerance,size.Height/2);
 }
 IntPtr Input(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg!=255)return IntPtr.Zero;
  int buttons=Native.Buttons(lp);
  if((buttons&23)==0)return IntPtr.Zero;
  if(busy){last=0;pendingOutside=false;return IntPtr.Zero;}
  int now=Native.EventTime();
  var p=Native.EventPoint();
  // Some devices deliver stale WM_INPUT coordinates on the first click after moving.
  if(unchecked((uint)(Environment.TickCount-now))<=45)p=F.Cursor.Position;
  bool inside=views.Any(v=>v.OwnsPoint(p));
  if((buttons&2)!=0){
   if(last!=0&&!NearClick(previous,p))last=0;
   if(pendingOutside&&!inside)AutoDismiss();
   pendingOutside=false;return IntPtr.Zero;
  }
  pendingOutside=false;
  if(!inside)ReleaseTop();
  if(inside){last=0;return IntPtr.Zero;}
  bool visible=views.Count>0&&!closing;
  if(visible&&!DoubleToggle){
   if((buttons&1)!=0)pendingOutside=true;else AutoDismiss();
  }
  if((buttons&1)==0||!Native.Blank(p,true)){last=0;return IntPtr.Zero;}
  if(last!=0&&unchecked((uint)(now-last))<=Native.GetDoubleClickTime()&&NearClick(previous,p)){
   last=0;
   var first=previous;bool autoDismissed=dismiss;
   Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
    if(busy||!Native.Blank(p)||(first!=p&&!Native.Blank(first)))return;
    if(DoubleToggle){
     if(!closing&&views.Any(v=>v.IsVisible&&v.WindowState!=WindowState.Minimized&&(v.Topmost||v.Exposed())))HideAll();
     else Open();
    }else if(!autoDismissed&&(closing||views.Count==0))Open();
   }));
  }else{last=now;previous=p;dismiss=visible;}
  return IntPtr.Zero;
 }
}

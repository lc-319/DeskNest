using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using F=System.Windows.Forms;
using Microsoft.Win32;

partial class Island:Window {
 Nest app;Store db;
 int id,page,layout,cols,rows;
 double scale,cell;
 bool dark,black;
 string key;
 IntPtr hwnd;
 Border root;
 StackPanel tabs;
 TextBox search;
 ScrollViewer scroll;
 WrapPanel grid;
 Entry first;
 Brush ink,muted,selected,hover;
 string[] labels={"常用应用","文件夹","文件","搜索"};
 static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
 TextBlock Text(string str,double size,Brush b){return new TextBlock{Text=str,FontSize=size,Foreground=b,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 TextBlock Symbol(string glyph,double size){var t=Text(glyph,size,muted);t.FontFamily=new FontFamily("Segoe Fluent Icons");t.HorizontalAlignment=HorizontalAlignment.Center;return t;}
 Border ButtonLike(UIElement child,bool on,Action click){
  var box=new Border{Child=child,CornerRadius=new CornerRadius(8),Padding=new Thickness(11,0,11,0),Height=32,Background=on?selected:B("#01000000"),Cursor=Cursors.Hand};
  box.MouseEnter+=(s,e)=>box.Background=hover;box.MouseLeave+=(s,e)=>box.Background=on?selected:B("#01000000");
  box.MouseLeftButtonDown+=(s,e)=>e.Handled=true;box.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;click();};return box;
 }
 public Island(Nest a,int index){
  app=a;db=a.db;layout=a.mode;page=id=index;
  scale=Native.Scale(a.anchor);
  var screen=F.Screen.FromPoint(a.anchor);
  if(layout==3){
   screen=F.Screen.AllScreens.FirstOrDefault(m=>db.Get("view3home"+id+m.DeviceName)==1)??screen;
   scale=Native.Scale(screen.WorkingArea.Location);
  }
  var area=screen.WorkingArea;
  key="view"+layout;int theme=db.Get(key+"theme");
  black=theme==0?(int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0:theme==1;
  dark=db.Get(key+"invert")==0?black:!black;
  ink=dark?Brushes.White:B("#18202A");muted=B(dark?"#DAEDF3FD":"#C12C3440");
  selected=B(dark?"#30FFFFFF":"#BFFFFFFF");hover=B(dark?"#26FFFFFF":"#92FFFFFF");
  cell=db.Get(key+"large")==1?106:90;
  double aw=area.Width/scale,ah=area.Height/scale;
  cols=new[]{9,3,6,4}[layout];rows=new[]{2,6,4,3}[layout];
  if(layout==3){cols=Math.Max(2,Math.Min(4,(int)((aw-140)/3/cell)));rows=id==0?4:3;}
  cols=Math.Max(2,Math.Min(cols,(int)((aw-56)/cell)));
  rows=Math.Max(1,Math.Min(rows,(int)((ah-116)/cell)));
  Width=cols*cell+32;Height=rows*cell+76;
  if(layout==3){Width=Math.Max(Width,300);Height=Math.Max(Height,235);}
  double x=(aw-Width)/2,y=(ah-Height)/2;
  if(layout==0)y=ah-Height-14;
  if(layout==1)x=db.Get("left")==1?14:aw-Width-14;
  if(layout==3){x+=(id-1)*(Width+14);y+=(id==0?0:14);}
  string pos=key+screen.DeviceName+id;
  if(layout==3){
   MinWidth=Math.Min(300,aw);MinHeight=Math.Min(235,ah);
   Width=Limit(db.Get(pos+"w",(int)Width),MinWidth,aw);
   Height=Limit(db.Get(pos+"h",(int)Height),MinHeight,ah);
  }
  x=Math.Max(0,Math.Min(aw-Width,db.Get(pos+"x",(int)x)));y=Math.Max(0,Math.Min(ah-Height,db.Get(pos+"y",(int)y)));
  Left=area.Left/scale+x;Top=area.Top/scale+y;
  Title="拾岛 · "+Nest.modes[layout]+id;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
  AllowsTransparency=true;ShowInTaskbar=false;Topmost=true;ShowActivated=id==0;Background=Brushes.Transparent;
  FontFamily=new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI");UseLayoutRounding=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  root=new Border{Padding=new Thickness(15,12,15,12),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),
   BorderBrush=new LinearGradientBrush(C(dark?"#42FFFFFF":"#EEFFFFFF"),C("#0EFFFFFF"),90)};
  Content=root;
  var dock=new DockPanel();root.Child=dock;
  var head=new DockPanel{Height=34,Margin=new Thickness(0,0,0,10),Background=B("#01000000")};
  DockPanel.SetDock(head,Dock.Top);dock.Children.Add(head);
  head.MouseLeftButtonDown+=(s,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed)return;
   FinishOpening();DragMove();if(layout==3){SaveBounds();return;}var loc=PointToScreen(new Point());var work=F.Screen.FromPoint(new System.Drawing.Point((int)loc.X,(int)loc.Y));
   string k=key+work.DeviceName+id;
   double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
   db.Set(k+"x",(int)((loc.X-work.WorkingArea.X)/dpi));db.Set(k+"y",(int)((loc.Y-work.WorkingArea.Y)/dpi));
  };
  var more=ButtonLike(Symbol("\uE712",17),false,Options);more.ToolTip="布局与外观";DockPanel.SetDock(more,Dock.Right);head.Children.Add(more);
  if(id==0&&db.Selective){
   gatherText=layout==3||Width<425?Symbol("\uE896",15):Text("一键收纳",13,ink);
   var gather=ButtonLike(gatherText,false,app.Gather);
   gather.ToolTip="一键收纳当前桌面全部项目";DockPanel.SetDock(gather,Dock.Right);head.Children.Add(gather);
  }
  var grip=Symbol("\uE76F",12);grip.Margin=new Thickness(6,0,13,0);grip.Cursor=Cursors.SizeAll;grip.ToolTip="拖动面板";head.Children.Add(grip);
  tabs=new StackPanel{Orientation=Orientation.Horizontal};head.Children.Add(tabs);
  search=new TextBox{Background=hover,Foreground=ink,CaretBrush=ink,FontSize=14,Height=34,Padding=new Thickness(9,4,9,4),BorderThickness=new Thickness(0),Margin=new Thickness(6,0,6,8),Visibility=Visibility.Collapsed};
  search.TextChanged+=(s,e)=>Fill();DockPanel.SetDock(search,Dock.Top);dock.Children.Add(search);
  grid=new WrapPanel{ItemWidth=cell,ItemHeight=cell,Width=cols*cell+1,UseLayoutRounding=false,HorizontalAlignment=HorizontalAlignment.Center};
  scroll=new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
  dock.Children.Add(scroll);
  scroll.PreviewMouseWheel+=(s,e)=>{scroll.ScrollToVerticalOffset(scroll.VerticalOffset-(e.Delta>0?cell:-cell));e.Handled=true;};
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)app.HideAll();if(e.Key==Key.Enter&&first!=null&&page==3)app.Launch(first,false);};
  PreviewTextInput+=(s,e)=>{if(page!=3&&id==0&&e.Text.Length>0&&!char.IsControl(e.Text[0])){Select(3);search.Text=e.Text;search.CaretIndex=search.Text.Length;e.Handled=true;}};
  SourceInitialized+=(s,e)=>{
   hwnd=new WindowInteropHelper(this).Handle;

   Tint();
  };
  SourcePos=new System.Drawing.Point(area.X+(int)(x*scale),area.Y+(int)(y*scale));
  EnableFiles();Select(page);if(layout==3)EnableSizing();
 }
 System.Drawing.Point SourcePos;
 public void Reveal(){
  if(Motion)root.Opacity=0;
  new WindowInteropHelper(this).EnsureHandle();
  Show();Native.SetWindowPos(hwnd,new IntPtr(-1),SourcePos.X,SourcePos.Y,(int)Math.Round(Width*scale),(int)Math.Round(Height*scale),0x10);
  Animate(true);
 }
 internal void ReleaseTop(IntPtr foreground){
  Topmost=false;
  if(foreground!=IntPtr.Zero&&Native.OtherAppActive()&&foreground==Native.GetForegroundWindow())Native.SetWindowPos(hwnd,foreground,0,0,0,0,0x213);
  if(frost!=null)frost.Sync();
 }
 internal bool Exposed(){
  if(!IsVisible||WindowState==WindowState.Minimized||hwnd==IntPtr.Zero)return false;
  foreach(double x in new[]{.5,.15,.85}){
   var p=PointToScreen(new Point(ActualWidth*x,ActualHeight*.5));
   if(Native.WindowFromPoint(new System.Drawing.Point((int)p.X,(int)p.Y))==hwnd)return true;
  }
  return false;
 }
 internal bool OwnsPoint(System.Drawing.Point p){
  return IsVisible&&hwnd!=IntPtr.Zero&&Native.WindowFromPoint(p)==hwnd;
 }
 public bool ContainsPoint(System.Drawing.Point p){
  if(!IsVisible)return false;var pt=PointFromScreen(new Point(p.X,p.Y));return pt.X>=0&&pt.Y>=0&&pt.X<ActualWidth&&pt.Y<ActualHeight;
 }
 internal ContextMenu activeMenu;
 void Menu(Action<Action<string,Action,bool>> populate,bool settings=false){
  var m=new ContextMenu{FontFamily=FontFamily,FontSize=13,Padding=new Thickness(6),Background=B(dark?"#27282C":"#FBFBFC"),Foreground=ink};
  StyleMenu(m);activeMenu=m;
  if(settings)AddSlider(m);
  Action chosen=null;
  populate((name,action,on)=>{
   if(name=="单击外部自动收起"||name=="全部收纳"||name=="跟随系统"||name=="背景模糊"||name.StartsWith("重置面板位置"))m.Items.Add(new Separator());
   var it=new MenuItem{Header=name,IsChecked=on,Padding=new Thickness(9,6,14,6)};
   if(name=="背景模糊"){blurOption=it;UpdateBlurOption();}
   it.Click+=(s,e)=>{chosen=action;m.IsOpen=false;DispatchMenu(m,ref chosen);};m.Items.Add(it);
  });
  foreach(var entry in m.Items.OfType<MenuItem>())entry.Template=entry.Header is string?optionTemplate:sliderTemplate;
  app.busy=true;
  m.Closed+=(s,e)=>{app.busy=false;if(settings)db.Save();DispatchMenu(m,ref chosen);};
  m.IsOpen=true;
 }
 void DispatchMenu(ContextMenu m,ref Action next){
  if(next==null)return;
  var action=next;next=null;
  Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{app.busy=false;action();}));
 }
 internal void Options(){
  Menu(add=>{
   for(int i=0;i<4;i++){int n=i;add(Nest.modes[n],()=>app.Switch(n),layout==i);}
   Action reset=()=>{if(layout==3){ResetBounds();return;}foreach(string k in db.prefs.Keys.Where(x=>x.StartsWith(key+@"\\.\DISPLAY",StringComparison.OrdinalIgnoreCase)&& (x.EndsWith("x")||x.EndsWith("y"))).ToArray())db.prefs.Remove(k);db.Save();app.Open();};
   add("全部收纳",()=>app.CollectionMode(false),!db.Selective);
   add("拖入收纳",app.StartDragMode,db.Selective);
   app.StorageMenu(add);
   var bin=db.items.FirstOrDefault(e=>e.Bin);
   if(db.Selective&&bin!=null)add("收纳回收站",()=>ToggleBin(bin),db.Included(bin));
   if(db.Selective)add("全部放回桌面",app.ReleaseAll,false);
   add("面板排序 · "+Store.SortNames[db.Sorting]+"  ›",()=>Menu(app.Sorting),false);
   if(layout==1)add("靠左展开",()=>{db.Set("left",1-db.Get("left"));reset();},db.Get("left")==1);
   for(int i=0;i<3;i++){int n=i;add(new[]{"跟随系统","黑色 → 透明","白色 → 透明"}[i],()=>{db.Set(key+"theme",n);app.Open();},db.Get(key+"theme")==i);}
   add("背景模糊",()=>{db.Set(key+"blur",1-db.Get(key+"blur",1));foreach(var v in app.views)v.Tint();},db.Get(key+"blur",1)==1);
   add("保留细边框",()=>{db.Set(key+"outline",1-db.Get(key+"outline"));foreach(var v in app.views)v.Tint();},db.Get(key+"outline")==1);
   add("单击外部自动收起",app.ToggleGesture,!app.DoubleToggle);
   add("反转文字颜色",()=>{db.Set(key+"invert",1-db.Get(key+"invert"));app.Open();},db.Get(key+"invert")==1);
   add("大图标",()=>{db.Set(key+"large",1-db.Get(key+"large"));app.Open();},db.Get(key+"large")==1);
   add("流畅动画",()=>{db.Set("motion",1-db.Get("motion",1));app.Open();},db.Get("motion",1)==1);
   add("使用系统原始图标",app.ToggleOriginal,db.Get("original")==1);
   add(layout==3?"重置面板位置与大小":"重置面板位置",reset,false);
  },true);
 }
 internal void Select(int n){
  page=n;marked.Clear();tabs.Children.Clear();
  for(int i=0;i<4;i++){
   if(layout==3&&i!=id&&(id!=0||i!=3))continue;
   int j=i;bool on=n==i;
   var t=Text(labels[i],13,on?ink:muted);if(on)t.FontWeight=FontWeights.SemiBold;
   var tab=ButtonLike(Width<425&&(layout!=3||Width<275)?(UIElement)Symbol(new[]{"\uE71D","\uE8B7","\uE8A5","\uE721"}[i],16):t,on,()=>Select(j));
   if(Width<340)tab.Padding=new Thickness(6,0,6,0);tab.ToolTip=labels[i];tabs.Children.Add(tab);
  }
  search.Visibility=n==3?Visibility.Visible:Visibility.Collapsed;
  if(n==3)search.Focus();else search.Clear();
  scroll.ScrollToTop();Fill();
 }
 public void Fill(){
  marked.RemoveWhere(x=>!db.items.Contains(x));grid.Children.Clear();first=null;
  var list=db.items.Where(db.Included).Where(x=>page==3?x.title.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0:x.group==page).ToList();
  foreach(var e in list){
   if(first==null)first=e;
   double size=cell==90?42:52;
   var box=new Border{Width=cell-5,Height=cell-5,Margin=new Thickness(2),CornerRadius=new CornerRadius(12),Background=B("#01000000"),ToolTip=e.title+"\n拖到图标左侧或右侧插入 · Shift 拖动交换",Cursor=Cursors.Hand};
   var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var slot=new Grid{Height=size};
   Action<ImageSource> paint=im=>{
    slot.Children.Clear();
    if(im==null)slot.Children.Add(Symbol(e.group==1?"\uE8B7":"\uE8A5",36));
    else{
     var bmp=im as BitmapSource;
     double w=bmp==null?size:Math.Min(size,bmp.PixelWidth/scale);
     var image=new Image{Source=im,Width=w,Height=w,Stretch=Stretch.Uniform};
     RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);slot.Children.Add(image);
    }
   };
   paint(Art.Get(e,dark,db.dir,db.Get("original")==1,(int)Math.Ceiling(size*scale),paint));
   var wrapper=new Grid();wrapper.Children.Add(slot);   if(e.pin){var pin=Symbol("\uE718",10);pin.HorizontalAlignment=HorizontalAlignment.Right;pin.VerticalAlignment=VerticalAlignment.Top;pin.Margin=new Thickness(0,0,6,0);wrapper.Children.Add(pin);}
   panel.Children.Add(wrapper);string caption=e.title;
   if(e.group==0)switch(e.title.ToLowerInvariant()){
    case "google chrome":caption="Chrome";break;
    case "microsoft edge":caption="Edge";break;
    case "visual studio code":caption="VS Code";break;
    case "potplayer 64 bit":caption="PotPlayer";break;
   }
   var title=Text(caption,12,ink);title.TextAlignment=TextAlignment.Center;
   title.Margin=new Thickness(3,8,3,0);panel.Children.Add(title);box.Child=panel;
   var lift=new TranslateTransform();wrapper.RenderTransform=lift;
   box.MouseEnter+=(s,a)=>{box.Background=marked.Contains(e)?selected:hover;if(SystemParameters.ClientAreaAnimation)lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-2,TimeSpan.FromMilliseconds(105)));};
   box.MouseLeave+=(s,a)=>{box.Background=Idle(e);lift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(115)));};
   BindItem(box,e);
   grid.Children.Add(box);
  }
  marked.RemoveWhere(x=>!list.Contains(x));
  if(first==null&&page!=3&&db.Selective){
   var hint=Text("将桌面图标拖到这里",13,muted);
   hint.Margin=new Thickness(10,18,0,0);grid.Children.Add(hint);
  }else if(first==null){var empty=Text(page==3?"没有匹配的桌面项目":"桌面暂无此类项目",13,muted);empty.Margin=new Thickness(14,18,0,0);grid.Children.Add(empty);}
 }
 void Replace(Entry e){
  app.busy=true;
  try{var file=new OpenFileDialog{Filter="SVG |*.svg"};
   if(file.ShowDialog(this)==true&&new FileInfo(file.FileName).Length<524288){
    string dir=Path.Combine(db.dir,"icons");Directory.CreateDirectory(dir);File.Copy(file.FileName,Path.Combine(dir,e.title+".svg"),true);db.Set("original",0);Art.Clear();app.Refresh();
   }
  }catch{}finally{app.busy=false;}
 }
}

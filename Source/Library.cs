using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using System.Xml;

static class Recycle {
 public const string Id="::{645FF040-5081-101B-9F08-00AA002F954E}";
 // Enumerate the virtual desktop only. Never enumerate the contents of the bin.
 public static string DesktopName(){
  dynamic shell=null,desktop=null,items=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   desktop=shell.NameSpace(0);items=desktop.Items();
   int count=items.Count;
   for(int i=0;i<count;i++){
    dynamic item=items.Item(i);
    if(item==null)continue;
    try{if(string.Equals((string)item.Path,Id,StringComparison.OrdinalIgnoreCase))return (string)item.Name;}
    finally{Marshal.ReleaseComObject(item);}
   }
  }catch{}finally{
   if(items!=null)Marshal.ReleaseComObject(items);
   if(desktop!=null)Marshal.ReleaseComObject(desktop);
   if(shell!=null)Marshal.ReleaseComObject(shell);
  }
  return null;
 }
 public static bool IsBinDrop(byte[] bytes){
  // A CIDA with one child relative to the desktop. Accept only the known Shell CLSID.
  if(bytes==null||bytes.Length<36||BitConverter.ToInt32(bytes,0)!=1)return false;
  int parent=BitConverter.ToInt32(bytes,4),child=BitConverter.ToInt32(bytes,8);
  if(parent<12||parent>bytes.Length-2||child<12||child>bytes.Length-22||BitConverter.ToUInt16(bytes,parent)!=0)return false;
  int length=BitConverter.ToUInt16(bytes,child);
  if(length<20||length>bytes.Length-child-2||BitConverter.ToUInt16(bytes,child+length)!=0)return false;
  var guid=new Guid(Id.Substring(2)).ToByteArray();
  return Enumerable.Range(0,16).All(i=>bytes[child+4+i]==guid[i]);
 }
}
class Entry {
 public bool Bin{get{return path==Recycle.Id;}}
 public string path,title;
 public int group,uses,order;
 public bool pin;
 public long last;
 public int Score {get{
  double days=Math.Max(0,(DateTime.UtcNow.Ticks-last)/(double)TimeSpan.TicksPerDay);
  return (int)(Math.Log(1+uses,2)*1.7+2*Math.Exp(-days/7));
 }}
}
partial class Store {
 public string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskNest4");
 public string[] roots={Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)};
 Dictionary<string,Entry> history=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
 public Dictionary<string,int> prefs=new Dictionary<string,int>();
 public readonly HashSet<string> chosen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public static bool AtRoot(string path,string[] roots){
  try{
   string parent=Path.GetDirectoryName(Path.GetFullPath(path.TrimEnd('\\')));
   return roots.Any(root=>String.Equals(parent,root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase));
  }catch{return false;}
 }
 public bool Selective{get{return Get("selective")==1;}}
 public bool Included(Entry e){return !Selective||Stored(e.path)||chosen.Contains(e.path);}
 public void Collect(IEnumerable<Entry> set){
  foreach(var item in set)chosen.Add(item.path);
  Save();
 }
 public List<Entry> items=new List<Entry>();
 public int Get(string k,int fallback=0){int x;return prefs.TryGetValue(k,out x)?x:fallback;}
 public void Set(string k,int v){prefs[k]=v;Save();}
 public void Load(){
  Directory.CreateDirectory(dir);
  try{foreach(var line in File.ReadLines(Path.Combine(dir,"state.tsv"))){
   var f=line.Split('\t');
   if(f.Length==2&&f[0]=="@item"){chosen.Add(f[1]);continue;}
   if(f.Length==2)prefs[f[0]]=int.Parse(f[1]);
   if(f.Length==5)history[f[0]]=new Entry{path=f[0],uses=int.Parse(f[1]),last=long.Parse(f[2]),pin=f[3]=="1",order=int.Parse(f[4])};
  }}catch{}
  if(!prefs.ContainsKey("sort")&&history.Values.Any(e=>e.order>0))prefs["sort"]=1;
  Scan();
 }
 public void Save(){
  try{Commit();}catch{}
 }
 internal void Commit(){
   string p=Path.Combine(dir,"state.tsv");
   File.WriteAllLines(p+".new",prefs.Select(x=>x.Key+"\t"+x.Value).Concat(chosen.Select(x=>"@item\t"+x)).Concat(history.Values.Where(x=>x.uses!=0||x.pin||x.order!=0)
    .Select(x=>String.Join("\t",x.path,x.uses,x.last,x.pin?1:0,x.order))));
   if(File.Exists(p))File.Replace(p+".new",p,null);else File.Move(p+".new",p);
 }
 public void Scan(){
  items.Clear();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var root in WatchRoots())try{
   foreach(var f in new DirectoryInfo(root).EnumerateFileSystemInfos()){
    if((f.Attributes&(FileAttributes.Hidden|FileAttributes.System))!=0||!seen.Add(f.FullName))continue;
    Entry e;if(!history.TryGetValue(f.FullName,out e))history[f.FullName]=e=new Entry{path=f.FullName};
    e.group=f is DirectoryInfo?1:new[]{".lnk",".url",".exe",".appref-ms"}.Contains(f.Extension.ToLowerInvariant())?0:2;
    e.title=e.group==0?Path.GetFileNameWithoutExtension(f.Name):f.Name;items.Add(e);
   }
  }catch{}
  if(roots.Contains(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),StringComparer.OrdinalIgnoreCase)){
   var name=Recycle.DesktopName();
   if(!String.IsNullOrEmpty(name)){
    Entry bin;if(!history.TryGetValue(Recycle.Id,out bin))history[Recycle.Id]=bin=new Entry{path=Recycle.Id};
    bin.title=name;bin.group=0;items.Add(bin);
   }
  }
  Sort();
 }
 public static readonly string[] SortNames={"使用频率","自由排序","名称排序","最近使用"};
 public int Sorting{get{return Math.Max(0,Math.Min(3,Get("sort")));}}
 public void SetSorting(int mode){
  if(mode==1&&!items.Any(x=>x.order>0))Remember();
  prefs["sort"]=mode;Sort();Save();
 }
 void Remember(){
  int n=0;foreach(var e in items)e.order=++n;
 }
 public void Sort(){
  var seq=items.OrderBy(e=>e.group).ThenByDescending(e=>e.pin);
  switch(Sorting){
   case 0:seq=seq.ThenByDescending(e=>e.Score);break;
   case 1:seq=seq.ThenBy(e=>e.order==0?int.MaxValue:e.order);break;
   case 3:seq=seq.ThenByDescending(e=>e.last);break;
  }
  items=seq.ThenBy(e=>e.title,StringComparer.CurrentCultureIgnoreCase).ToList();
 }
 public bool InsertSelection(IEnumerable<Entry> selection,Entry anchor,bool after){
  if(anchor==null||!items.Contains(anchor))return false;
  var set=new HashSet<Entry>(selection);
  if(set.Count==0||set.Contains(anchor)||set.Any(x=>x.group!=anchor.group||x.pin!=anchor.pin||!items.Contains(x)))return false;
  var block=items.Where(set.Contains).ToList();
  var next=items.Where(x=>!set.Contains(x)).ToList();
  next.InsertRange(next.IndexOf(anchor)+(after?1:0),block);
  if(items.SequenceEqual(next))return false;
  items=next;prefs["sort"]=1;Remember();Save();return true;
 }
 public void Swap(Entry a,Entry b){
  int i=items.IndexOf(a),j=items.IndexOf(b);
  if(a==b||i<0||j<0||a.group!=b.group)return;
  if(a.pin!=b.pin)return;
  items[i]=b;items[j]=a;
  prefs["sort"]=1;Remember();Save();Sort();
 }
 public void Move(Entry a,Entry b){
  if(a==b||a.group!=b.group)return;
  a.pin=b.pin;int i=items.IndexOf(b);items.Remove(a);items.Insert(i,a);
  prefs["sort"]=1;Remember();Save();Sort();
 }
}
static class Art {
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Factory{[PreserveSig]int GetImage(System.Drawing.Size size,int flags,out IntPtr bmp);}
 [DllImport("shell32",CharSet=CharSet.Unicode)]static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Factory factory);
 [DllImport("gdi32")]static extern bool DeleteObject(IntPtr h);
 static Dictionary<string,string[]> paths=new Dictionary<string,string[]>();
 static Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>();
 static string Key(string s){return new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());}
 static Art(){
  using(var r=new StreamReader(typeof(Art).Assembly.GetManifestResourceStream("marks"))){
   string s;while((s=r.ReadLine())!=null){var a=s.Split('\t');paths[Key(a[1])]=paths[a[0]]=a;}
  }
  foreach(var pair in new[]{"微信:wechat","哔哩哔哩:bilibili","arcgispro:arcgis","nvidiaapp:nvidia","小红书:xiaohongshu","支付宝:alipay","知乎:zhihu","微博:weibo","百度网盘:baidu"}){
   var p=pair.Split(':');if(paths.ContainsKey(p[1]))paths[p[0]]=paths[p[1]];
  }
 }
 static int generation;
 static System.Collections.Concurrent.BlockingCollection<Action> jobs=new System.Collections.Concurrent.BlockingCollection<Action>();
 static HashSet<string> pending=new HashSet<string>();
 static Dictionary<string,List<Action<ImageSource>>> waiting=new Dictionary<string,List<Action<ImageSource>>>();
 public static void Clear(){cache.Clear();generation++;waiting.Clear();pending.Clear();}
 public static void StartWorker(){
  var th=new System.Threading.Thread(()=>{foreach(var task in jobs.GetConsumingEnumerable())try{task();}catch{}});
  th.IsBackground=true;th.SetApartmentState(System.Threading.ApartmentState.STA);th.Start();
 }
 static Brush Paint(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
 static Drawing Shape(string d,string color){return new GeometryDrawing(Paint(color),null,Geometry.Parse("F1 "+d));}
 static ImageSource Vector(Entry e,bool dark,string dir){
  var group=new DrawingGroup();
  string file=Path.Combine(dir,"icons",e.title+".svg");
  if(File.Exists(file)){
   using(var reader=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=524288})){
    var doc=XDocument.Load(reader);
    foreach(var n in doc.Descendants().Where(x=>x.Name.LocalName=="path")){
     string fill=(string)n.Attribute("fill")??(string)doc.Root.Attribute("fill")??(dark?"White":"Black");
     if(fill!="none")group.Children.Add(Shape((string)n.Attribute("d"),fill));
    }
   }
  }else if(e.group==0){
   string k=Key(e.title);string[] a;
   if(k=="googlechrome"||k=="chrome"){
    group.Children.Add(Shape("M12,12 L1.61,6 A12,12 0 0 1 22.39,6 L12,6Z","#EA4335"));
    group.Children.Add(Shape("M12,12 L12,24 A12,12 0 0 1 1.61,6 L8,17 Z","#34A853"));
    group.Children.Add(Shape("M12,6 L22.39,6 A12,12 0 0 1 12,24 L17.2,15 Z","#FBBC04"));
    group.Children.Add(new GeometryDrawing(Paint("#4285F4"),new Pen(Brushes.White,1.1),new EllipseGeometry(new System.Windows.Point(12,12),5.5,5.5)));
   }else if(k=="visualstudiocode"||k=="vscode"){
    group.Children.Add(Shape("M0,7 L3,4 23,19 17,23 Z","#007ACC"));
    group.Children.Add(Shape("M0,17 L3,20 23,5 17,1 Z","#1599E5"));
    group.Children.Add(Shape("M17,1 L23,4 23,20 17,23 Z","#38B4F4"));
   }else if(paths.TryGetValue(k,out a)){
    string color="#"+a[2];var c=((SolidColorBrush)Paint(color)).Color;
    double l=.3*c.R+.6*c.G+.1*c.B;
    if(dark&&l<88)color="#EDF4FF";if(!dark&&l>195)color="#254773";
    group.Children.Add(Shape(a[3],color));
   }
  }
  return group.Children.Count==0?null:new DrawingImage(group);
 }
 static BitmapSource Shell(string p,int size,bool jumbo=true){
  Factory f;Guid id=typeof(Factory).GUID;
  if(SHCreateItemFromParsingName(p,IntPtr.Zero,ref id,out f)!=0)return null;
  IntPtr h=IntPtr.Zero;
  try{
   if(f.GetImage(new System.Drawing.Size(jumbo?256:size,jumbo?256:size),5,out h)!=0||h==IntPtr.Zero)return null;
   var src=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,System.Windows.Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   int w=src.PixelWidth,t=src.PixelHeight;
   if(src.Format.BitsPerPixel!=32)return src;
   byte[] bytes=new byte[w*t*4];src.CopyPixels(bytes,w*4,0);
   if(jumbo&&w>=128){
    int active=0;
    for(int i=3;i<bytes.Length;i+=4)if(bytes[i]>100)active++;
    if(active<w*t/8)return Shell(p,size,false);
   }
   int l=w,r=0,top=t,bottom=0;
   for(int y=0;y<t;y++)for(int x=0;x<w;x++)if(bytes[(y*w+x)*4+3]>3){
    l=Math.Min(l,x);r=Math.Max(r,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
   }
   if(l>r)return src;
   BitmapSource image=BitmapSource.Create(w,t,96,96,PixelFormats.Pbgra32,null,bytes,w*4);
   if(Math.Max(r-l,bottom-top)<w*.8)image=new CroppedBitmap(image,new System.Windows.Int32Rect(l,top,r-l+1,bottom-top+1));
   double factor=Math.Min(1.0,(double)(size*2)/Math.Max(image.PixelWidth,image.PixelHeight));
   if(factor<1)image=new TransformedBitmap(image,new ScaleTransform(factor,factor));
   return image;
  }finally{if(h!=IntPtr.Zero)DeleteObject(h);Marshal.ReleaseComObject(f);}
 }
 public static ImageSource Get(Entry e,bool dark,string dir,bool original,int pixels,Action<ImageSource> update){
  string key=e.path+"|"+dark+original+pixels;ImageSource im;
  if(cache.TryGetValue(key,out im))return im;
  if(!original&&!e.Bin)try{im=Vector(e,dark,dir);}catch{}
  if(im==null){
   if(!waiting.ContainsKey(key))waiting[key]=new List<Action<ImageSource>>();
   if(update!=null)waiting[key].Add(update);
   if(pending.Add(key)){
    int token=generation;var ui=System.Windows.Threading.Dispatcher.CurrentDispatcher;
    jobs.Add(()=>{
     BitmapSource src=null;
     try{src=Shell(e.path,pixels);if(src!=null)src.Freeze();}catch{src=null;}
     ui.BeginInvoke(new Action(()=>{
      if(token!=generation)return;
      pending.Remove(key);cache[key]=src;
      foreach(var cb in waiting[key])cb(src);
      waiting.Remove(key);
     }));
    });
   }
  }
  if(im!=null){im.Freeze();cache[key]=im;}return im;
 }
}

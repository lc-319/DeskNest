using System;
using System.Linq;
using System.Collections.Generic;
using P=System.IntPtr;
using Point=System.Drawing.Point;
using System.Runtime.InteropServices;
internal partial class DesktopView{
 [ComImport,Guid("6d5140c1-7436-11ce-8034-00aa006009fa"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Service{
 void QueryService(ref Guid sid,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out object o);}
 [ComImport,Guid("000214e2-0000-0000-c000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Browser{
 void a();void b();void c();void d();void e();void f();void g();void h();void i();void j();void k();void l();
 void QueryActiveShellView([MarshalAs(UnmanagedType.Interface)]out object v);}
 public static object Desktop(){
 dynamic windows=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
 object loc=0,root=null;int hwnd;
 object desk=windows.FindWindowSW(ref loc,ref root,8,out hwnd,1);
 object b,v;Guid sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(Browser).GUID;
 ((Service)desk).QueryService(ref sid,ref iid,out b);((Browser)b).QueryActiveShellView(out v);return v;
 }
 [ComImport,Guid("cde725b0-ccc9-4519-917e-325d72fab4ce"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Folder{
 void a();void b();void c();void Item(int i,out P pidl);void Count(uint flags,out int n);
 void f();void g();void h();void Position(P pidl,out Point pt);void Spacing(out Point p);void k();
 [PreserveSig]int AutoArrange();void SelectItem(int index,uint flags);
 void Place(uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] P[] items,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)] Point[] points,uint flags);}
 [DllImport("shell32")]static extern int SHGetNameFromIDList(P id,uint kind,[MarshalAs(UnmanagedType.LPWStr)]out string name);
 [DllImport("user32")]static extern bool ScreenToClient(P h,ref Point point);
 Folder view=(Folder)Desktop();
 public bool Auto{get{return view.AutoArrange()==0;}}
 public Point Grid{get{Point p;view.Spacing(out p);return p;}}
 [ThreadStatic]static DesktopView current;
 Dictionary<string,int> indexes=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 Dictionary<string,Point> snapshot;
 internal static Dictionary<string,Point> Locations(){
  try{return (current??(current=new DesktopView())).Read();}
  catch{current=null;throw;}
 }
 public static void Warm(bool renew=false){
  try{
   if(current==null)current=new DesktopView();
   if(renew||current.snapshot==null)current.Read();
  }catch{current=null;}
 }
 // Only use the fast path for an occupied cell. Verify both identities and
 // coordinates against Explorer in case of a refresh, rename or grid change.
 Dictionary<string,Point> Pair(string path,Point start,Point grid,HashSet<string> hidden,Dictionary<string,P> keep){
  if(snapshot==null||!snapshot.ContainsKey(path))return null;
  string target=null;
  foreach(var item in snapshot){
   if(Math.Abs(item.Value.X-start.X)*2>=grid.X||Math.Abs(item.Value.Y-start.Y)*2>=grid.Y)continue;
   if(target!=null||!hidden.Contains(item.Key)||String.Equals(item.Key,path,StringComparison.OrdinalIgnoreCase))return null;
   target=item.Key;
  }
  if(target==null)return null;
  try{
   var result=new Dictionary<string,Point>(StringComparer.OrdinalIgnoreCase);
   foreach(var name in new[]{path,target}){
    P id;view.Item(indexes[name],out id);keep.Add(name,id);
    string actual;Point pos;
    if(SHGetNameFromIDList(id,0x80028000,out actual)!=0||!String.Equals(actual,name,StringComparison.OrdinalIgnoreCase))return null;
    view.Position(id,out pos);if(snapshot[name]!=pos)return null;
    result.Add(name,pos);
   }
   return result;
  }catch{return null;}

 }
 public Dictionary<string,Point> Read(Dictionary<string,P> keep=null){
  var result=new Dictionary<string,Point>(StringComparer.OrdinalIgnoreCase);
  int n;view.Count(2,out n);indexes.Clear();snapshot=null;
   for(int i=0;i<n;i++){
    P id;view.Item(i,out id);
    try{
     string path;if(SHGetNameFromIDList(id,0x80028000,out path)!=0||String.IsNullOrEmpty(path))continue;
     Point pos;view.Position(id,out pos);result[path]=pos;indexes[path]=i;
     if(keep!=null&&!keep.ContainsKey(path)){keep.Add(path,id);id=P.Zero;}
    }finally{Marshal.FreeCoTaskMem(id);}
   }
   snapshot=new Dictionary<string,Point>(result,StringComparer.OrdinalIgnoreCase);
   return result;
 }
 internal static void ClearSelection(){
  try{(current??(current=new DesktopView())).view.SelectItem(-1,4);}catch{current=null;}
 }
 internal static void SelectBox(System.Drawing.Rectangle rect,HashSet<string> hidden,bool extend){
  var shell=current??(current=new DesktopView());
  var locations=shell.Read();var grid=shell.Grid;
  var start=rect.Location;
  if(!ScreenToClient(Native.Icons(),ref start))return;
  rect.Location=start;
  int radius=Math.Max(10,Math.Min(grid.X,grid.Y)/3);
  var hits=new List<int>();
  foreach(var pair in locations){
   if(hidden.Contains(pair.Key))continue;
   var p=pair.Value;
   if(rect.IntersectsWith(new System.Drawing.Rectangle(p.X,p.Y,radius*2,radius*2)))hits.Add(shell.indexes[pair.Key]);
  }
  if(!extend){
   if(hits.Count==0)shell.view.SelectItem(-1,4);
   else shell.view.SelectItem(hits[0],1|4|16);
  }else{
   foreach(var path in hidden){int i;if(shell.indexes.TryGetValue(path,out i))shell.view.SelectItem(i,0);}
  }
  foreach(var i in hits.Skip(extend?0:1))shell.view.SelectItem(i,1);
 }
 public static bool Drop(string[] paths,Point cursor,HashSet<string> hidden,bool protect=false){
  var ids=new Dictionary<string,P>(StringComparer.OrdinalIgnoreCase);
  try{
   var shell=current??(current=new DesktopView());if(shell.Auto||paths.Length==0)return false;
   var grid=shell.Grid;
   int radius=(int)Math.Round(24*Native.Scale(cursor));
   if(grid.X<=0||grid.Y<=0||!ScreenToClient(Native.Icons(),ref cursor))return false;
   var start=new Point(cursor.X-radius,cursor.Y-radius);
   var locations=paths.Length==1?shell.Pair(paths[0],start,grid,hidden,ids):null;
   if(locations==null){
    foreach(var id in ids.Values)Marshal.FreeCoTaskMem(id);ids.Clear();
    locations=shell.Read(ids);
   }
   if(!paths.All(locations.ContainsKey))return false;
   var moves=new Dictionary<string,Point>(StringComparer.OrdinalIgnoreCase);
   var free=new Queue<Point>(paths.Select(x=>locations[x]));
   foreach(var path in paths)locations.Remove(path);
   var targets=new List<Point>();var displaced=new List<string>();
   for(int i=0;i<paths.Length;i++){
    var p=new Point(start.X+i*grid.X,start.Y);
    var hit=locations.Where(x=>Math.Abs(x.Value.X-p.X)*2<grid.X&&Math.Abs(x.Value.Y-p.Y)*2<grid.Y).ToList();
    if(hit.Any(x=>!hidden.Contains(x.Key))||hit.Count>1)return false;
    if(hit.Count==1){p=hit[0].Value;displaced.Add(hit[0].Key);}
    targets.Add(p);moves[paths[i]]=p;
   }
   foreach(var path in displaced){
    while(free.Count>0&&targets.Any(t=>Math.Abs(t.X-free.Peek().X)*2<grid.X&&Math.Abs(t.Y-free.Peek().Y)*2<grid.Y))free.Dequeue();
    if(free.Count==0)return false;
    moves[path]=free.Dequeue();
   }
   var keys=moves.Keys.ToArray();
   var pidls=keys.Select(k=>ids[k]).ToArray();
   var points=keys.Select(k=>moves[k]).ToArray();
   Action commit=null;
   if(protect&&displaced.Count>0){
    commit=DesktopMask.Prepare(displaced,locations,moves,radius);
    if(commit==null)return false;
   }
   shell.view.Place((uint)keys.Length,pidls,points,0x80);
   foreach(var key in keys)shell.snapshot[key]=moves[key];
   if(commit!=null){
    foreach(var key in displaced){
     Point check;shell.view.Position(ids[key],out check);
     if(check!=moves[key])return false;
    }
    commit();
   }
   return true;
  }catch{current=null;return false;}
  finally{foreach(var id in ids.Values)Marshal.FreeCoTaskMem(id);}
 }
}

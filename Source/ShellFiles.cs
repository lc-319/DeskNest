using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using P=System.IntPtr;

// Use the parent shell folder's real context menu for verbs and extensions.
static class ShellFiles {
 [ComImport,Guid("000214E6-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Folder{
  void Parse();void Enum();void Bind();void Storage();void Compare();void View(P hwnd,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Context result);void Attributes();
  void GetUIObjectOf(P hwnd,uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)]P[] children,ref Guid iid,P reserved,[MarshalAs(UnmanagedType.Interface)]out Context result);
 }
 [ComImport,Guid("000214e4-0000-0000-c000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Context{
  [PreserveSig]int QueryContextMenu(P menu,uint index,uint first,uint last,uint flags);
  void InvokeCommand(ref Command command);
  void GetCommandString();
 }
 [ComImport,Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Extended{
  void Query();void Invoke();void String();void Message();
  [PreserveSig]int HandleMenuMsg2(uint msg,P w,P l,out P result);
 }
 [StructLayout(LayoutKind.Sequential)]struct Command{
  public int size,mask;public P hwnd,verb,parameters,directory;public int show,hotkey;public P icon;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode,PreserveSig=false)]static extern void SHParseDisplayName(string name,P ctx,out P pidl,uint attrs,P flags);
 [DllImport("shell32",PreserveSig=false)]static extern void SHBindToParent(P pidl,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Folder parent,out P child);
 [DllImport("user32")]static extern P CreatePopupMenu();
 [DllImport("user32")]static extern bool DestroyMenu(P menu);
 [DllImport("user32")]static extern int TrackPopupMenuEx(P menu,uint flags,int x,int y,P hwnd,P info);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern bool InsertMenu(P menu,uint pos,uint flags,P id,string text);
 [DllImport("user32")]static extern int GetMenuItemCount(P menu);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetMenuString(P menu,uint id,System.Text.StringBuilder s,int len,uint flags);

 [DllImport("shell32",PreserveSig=false)]static extern void SHGetDesktopFolder([MarshalAs(UnmanagedType.Interface)]out Folder folder);
 internal static int Action(P hwnd,string path,string verb=null,Func<P,int> test=null,bool desktop=false){
  P pidl=P.Zero,menu=P.Zero,verbPtr=P.Zero;Folder parent=null;Context context=null;
  try{
   P child;Guid f=typeof(Folder).GUID,c=typeof(Context).GUID;
   if(path==null){SHGetDesktopFolder(out parent);parent.View(hwnd,ref c,out context);}
   else{
   SHParseDisplayName(path,P.Zero,out pidl,0,P.Zero);
   SHBindToParent(pidl,ref f,out parent,out child);
   parent.GetUIObjectOf(hwnd,1,new[]{child},ref c,P.Zero,out context);
   }
   menu=CreatePopupMenu();
   Marshal.ThrowExceptionForHR(context.QueryContextMenu(menu,0,1,0x6FFF,Entry.IsVirtual(path)&&System.Windows.Forms.Control.ModifierKeys.HasFlag(System.Windows.Forms.Keys.Shift)?0x100u:0u));
   int id=0;
   if(verb==null){
    // Keep Shell namespace menus unmodified, both before and after collection.
    if(!Entry.IsVirtual(path)){
    InsertMenu(menu,0,0xC00,P.Zero,null);
    InsertMenu(menu,0,0x400,new P(0x7001),path==null?"拾岛桌面按名称排列":desktop?"收纳到拾岛":"拾岛选项…");
    if(desktop||path==null)InsertMenu(menu,0,0x400,new P(0x7002),"粘贴到桌面\tCtrl+V");
    if(Directory.Exists(path))InsertMenu(menu,0,0x400,new P(0x7003),"粘贴到此文件夹");
    }
    var ext=context as Extended;var src=HwndSource.FromHwnd(hwnd);
    HwndSourceHook hook=delegate(P h,int msg,P w,P l,ref bool handled){
     P result=P.Zero;
     if(ext!=null&&(msg==0x117||msg==0x2b||msg==0x2c||msg==0x120))
      handled=ext.HandleMenuMsg2((uint)msg,w,l,out result)==0;
     return result;
    };
    src.AddHook(hook);
    try{
     Native.SetForegroundWindow(hwnd);
     var p=System.Windows.Forms.Cursor.Position;
     id=test!=null?test(menu):TrackPopupMenuEx(menu,0x102,p.X,p.Y,hwnd,P.Zero);
    }finally{src.RemoveHook(hook);}
    if(id<=0||id>0x6fff)return id;
   }else verbPtr=Marshal.StringToCoTaskMemAnsi(verb);
   var cmd=new Command{size=Marshal.SizeOf(typeof(Command)),hwnd=hwnd,verb=verb==null?new P(id-1):verbPtr,show=1};
   try{context.InvokeCommand(ref cmd);}
   catch(COMException ex){if(ex.ErrorCode!=unchecked((int)0x800704C7))throw;}
   return id;
  }finally{
   if(menu!=P.Zero)DestroyMenu(menu);
   if(context!=null)Marshal.ReleaseComObject(context);
   if(parent!=null)Marshal.ReleaseComObject(parent);
   if(pidl!=P.Zero)Marshal.FreeCoTaskMem(pidl);
   if(verbPtr!=P.Zero)Marshal.FreeCoTaskMem(verbPtr);
  }
 }
 internal static string[] Labels(P menu){
  return Enumerable.Range(0,GetMenuItemCount(menu)).Select(i=>{
   var b=new System.Text.StringBuilder(256);GetMenuString(menu,(uint)i,b,256,0x400);return b.ToString();
  }).ToArray();
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Operation {
  public P hwnd;public uint func;
  public string from,to;
  public ushort flags;
  [MarshalAs(UnmanagedType.Bool)]public bool aborted;
  public P map,title;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode)]static extern int SHFileOperation(ref Operation op);
 internal static bool Copy(P owner,string[] paths,string dest){
  if(!Directory.Exists(dest))throw new DirectoryNotFoundException(dest);
  var source=paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  if(source.Length==0)return false;
  foreach(string path in source){
   if(!Path.IsPathRooted(path)||(!File.Exists(path)&&!Directory.Exists(path)))throw new FileNotFoundException(path);
   string prefix=Path.GetFullPath(path).TrimEnd('\\')+"\\";
   if(Directory.Exists(path)&&(Path.GetFullPath(dest).TrimEnd('\\')+"\\").StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
    throw new IOException("不能把文件夹复制到自身或它的子目录。");
  }
  // FO_COPY, FOF_RENAMEONCOLLISION and FOF_ALLOWUNDO. Never replace an existing desktop file.
  var op=new Operation{hwnd=owner,func=2,from=String.Join("\0",source)+"\0\0",to=dest+"\0\0",flags=0x48};
  int result=SHFileOperation(ref op);
  if(result!=0&&!op.aborted)throw new IOException("Windows 复制失败，错误码 "+result);
  return !op.aborted&&result==0;
 }
}

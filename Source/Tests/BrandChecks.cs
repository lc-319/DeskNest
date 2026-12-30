using System;
using System.IO;
using System.Linq;
using System.Windows;
using F=System.Windows.Forms;
class BrandChecks {
 [STAThread]static int Main(){
  int result=1;
  var app=new Nest{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Shidao-"+Guid.NewGuid())).FullName;
  app.db.dir=dir;app.db.roots=new[]{Directory.CreateDirectory(Path.Combine(dir,"sample")).FullName};
  app.Startup+=(s,e)=>{
   try{
    app.Init(false);
    var m=app.tray.ContextMenuStrip;app.Populate(m);
    var labels=m.Items.OfType<F.ToolStripMenuItem>().Select(x=>x.Text).ToArray();
    var ok=app.tray.Icon!=null&&app.tray.Text.StartsWith("拾岛 Shidao")&&labels.Contains("打开拾岛")&&labels.Contains("退出拾岛")&&!labels.Any(x=>x.Contains("拾格"));
    File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"brand.txt"),new[]{ok?"PASS":"FAIL",app.tray.Text,app.tray.Icon.Size.ToString(),labels.First(),labels.Last()});
    result=ok?0:1;
   }finally{app.Shutdown();}
  };
  app.Run();return result;
 }
}

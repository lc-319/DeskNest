using System.Linq;
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Checks {
 static void Check(bool v){if(!v)throw new Exception("Check failed");}
 [STAThread]static void Main(){
  foreach(double scale in new[]{1,1.25,1.5,1.75,2}){
   foreach(int width in new[]{1280,1920,2560,3840}){
    var area=new System.Drawing.Rectangle(-width,40,width,width*9/16-90);
    foreach(int size in new[]{15,520,9000}){
     var r=Island.Fit(new System.Drawing.Rectangle(999,888,size,size),area,scale);
     Check(area.Contains(r)&&r.Width>=300*scale&&r.Height>=235*scale);
    }
   }
  }
  Console.WriteLine("60 work-area and DPI clamping cases OK");
  var a=new Entry{title="A",uses=4,last=DateTime.UtcNow.Ticks};
  var b=new Entry{title="B",uses=4,last=DateTime.UtcNow.AddDays(-90).Ticks};
  var c=new Entry{title="C",pin=true};
  var d=new Entry{title="D",uses=100};
  var db=new Store();db.items.AddRange(new[]{a,b,c,d});db.Sort();
  Check(db.items[0]==c&&db.items[1]==d&&db.items[2]==a&&db.items[3]==b);
  Console.WriteLine("Pin, frequency, recency OK");
  string tmp=Path.Combine(Path.GetTempPath(),"DeskNestSort-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(tmp);
  try{
   var root=Directory.CreateDirectory(Path.Combine(tmp,"desktop")).FullName;
   foreach(var name in new[]{"a.txt","b.txt","c.txt"})File.WriteAllText(Path.Combine(root,name),"");
   var store=new Store{roots=new[]{root},dir=tmp};store.Load();
   var first=store.items[0];var second=store.items[1];var third=store.items[2];
   third.uses=100;second.last=DateTime.UtcNow.Ticks;store.SetSorting(0);Check(store.items[0]==third);
   store.SetSorting(2);Check(store.items[0]==first);
   store.Swap(first,second);Check(store.Sorting==1&&store.items[0]==second);
   store.SetSorting(3);Check(store.items[0]==second&&store.items[1]==first);
   store.SetSorting(2);Check(store.items[0]==first);
   store.SetSorting(1);Check(store.items[0]==second);
   var restored=new Store{roots=new[]{root},dir=tmp};restored.Load();
   Check(restored.Sorting==1&&restored.items[0].title=="b.txt");
   Check(store.InsertSelection(new[]{third},second,false)&&store.items.SequenceEqual(new[]{third,second,first}));
   Check(store.InsertSelection(new[]{second,third},first,true)&&store.items.SequenceEqual(new[]{first,third,second}));
   first.pin=true;Check(!store.InsertSelection(new[]{third},first,false)&&first.pin&&!third.pin);
   store.Swap(first,third);Check(first.pin&&!third.pin);
   first.pin=false;store.SetSorting(2);store.SetSorting(1);
   var savedOrder=new Store{roots=new[]{root},dir=tmp};savedOrder.Load();
   Check(savedOrder.items.Select(x=>x.title).SequenceEqual(new[]{"a.txt","c.txt","b.txt"}));
   Console.WriteLine("Insert before, multi-insert after, pin protection and persistence OK");
   var common=Directory.CreateDirectory(Path.Combine(tmp,"public")).FullName;
   File.WriteAllText(Path.Combine(common,"a.txt"),"other");
   var roots=new[]{root,common};
   var both=new Store{roots=roots,dir=tmp};both.Load();Check(both.items.Count==4);
   Check(Store.AtRoot(Path.Combine(root,"nonexistent.lnk"),roots));
   Check(Store.AtRoot(Path.Combine(common,"a.txt"),roots));
   Check(!Store.AtRoot(Path.Combine(common,"sub","a.txt"),roots));
   Console.WriteLine("Equal file names across two roots and unknown local shortcut routing OK");
   both.Set("moveItems",1);both.Set("selective",1);
   var user=both.items.Find(x=>x.path==Path.Combine(root,"a.txt"));
   var shared=both.items.Find(x=>x.path==Path.Combine(common,"a.txt"));
   both.Take(new[]{user,shared});
   Check(both.Stored(user.path)&&File.Exists(user.path)&&File.ReadAllText(shared.path)=="other"&&both.chosen.Contains(shared.path));
   var fresh=new Store{roots=roots,dir=tmp};fresh.Load();
   Check(fresh.Moving&&fresh.items.Count==4&&fresh.items.Exists(x=>x.path==user.path&&fresh.Included(x)));
   both.Release(new[]{user,shared});Check(File.Exists(Path.Combine(root,"a.txt"))&&!both.chosen.Contains(shared.path));
   var bfile=both.items.Find(x=>x.path==Path.Combine(root,"b.txt"));
   bool failed=false;
   using(var locked=File.Open(bfile.path,FileMode.Open,FileAccess.Read,FileShare.None)){
    try{both.Take(new[]{user,bfile});}catch(IOException){failed=true;}
   }
   Check(failed&&File.Exists(user.path)&&File.Exists(bfile.path)&&!File.Exists(Path.Combine(both.Vault,"a.txt")));
   Console.WriteLine("Vault reload, separate public item, return and locked batch rollback OK");
   Console.WriteLine("Four modes, manual swap, switch back, reload OK");
  }finally{Directory.Delete(tmp,true);}
  int count=0;
  foreach(var s in File.ReadLines("marks.tsv")){
   var row=s.Split('\t');var g=Geometry.Parse("F1 "+row[3]);Check(!g.Bounds.IsEmpty);count++;
  }
  Console.WriteLine("Valid geometries: "+count);
  foreach(int dpi in new[]{96,120,144,168,192}){
   var v=new DrawingVisual();using(var dc=v.RenderOpen()){
    int i=0;
    foreach(string name in new[]{"ArcGIS Pro","Google Chrome","Visual Studio Code","Steam","微信","哔哩哔哩"}){
     var im=Art.Get(new Entry{title=name,path=name},true,".",false,42,null);
     Check(im is DrawingImage);
     dc.DrawImage(im,new Rect(i++*56+7,7,42,42));
    }
   }
   int w=336*dpi/96,h=56*dpi/96;
   var image=new RenderTargetBitmap(w,h,dpi,dpi,PixelFormats.Pbgra32);image.Render(v);
   byte[] bytes=new byte[w*h*4];image.CopyPixels(bytes,w*4,0);
   for(int i=0;i<6;i++){
    int filled=0;for(int y=0;y<h;y++)for(int x=i*h;x<(i+1)*h;x++)if(bytes[(y*w+x)*4+3]>128)filled++;
    Check(filled>h*h/15);
   }
   Console.WriteLine(dpi+" dpi OK");
  }
 }
}

using System;
using System.Drawing;
using System.Reflection;
using LibrarySearch;
// local.20: model column narrower, grip horizontal unified.
class Local20Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var cw=a.GetType("LibrarySearch.InlineModelResults",true).GetMethod("ColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  var w=(int[])cw.Invoke(null,new object[]{700});
  Check(w[0]<w[1]+60&&w[1]>=88&&w[2]>=80,"model narrower brand/package kept "+string.Join(",",w));
  var grip=a.GetType("LibrarySearch.DragSplitter",true).GetMethod("GripDots",BindingFlags.Static|BindingFlags.NonPublic);
  foreach(bool vert in new[]{true,false}){
   var d=(RectangleF[])grip.Invoke(null,new object[]{vert,40,40,false});
   Check(vert?d[2].Y>d[0].Y&&d[0].X==d[2].X:d[2].X>d[0].X&&d[0].Y==d[2].Y,"grip orientation by splitter vert="+vert);
   var h=(RectangleF[])grip.Invoke(null,new object[]{vert,40,40,true});
   Check(h[0].Width>d[0].Width,"grip hot bigger vert="+vert);
  }
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

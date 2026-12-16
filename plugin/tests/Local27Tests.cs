using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;
// local.27: grip center circle is a true circle within the 8px splitter,
// no WS_EX_COMPOSITED (drag layout delayed to mouse-up), header ink-left
// measurement for exact alignment with the product image left edge.
class Local27Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var circle=a.GetType("LibrarySearch.DragSplitter",true).GetMethod("GripCircle",BindingFlags.Static|BindingFlags.NonPublic);
  foreach(bool vert in new[]{true,false})foreach(bool hot in new[]{false,true}){
   int w=vert?8:400,h=vert?400:8;
   var c=(RectangleF)circle.Invoke(null,new object[]{vert,w,h,hot});
   Check(c.Width==c.Height,"grip circle square vert="+vert+" hot="+hot+" "+c);
   Check(c.Width<=8F,"grip circle diameter <= splitter short side vert="+vert+" hot="+hot+" d="+c.Width);
   Check(c.X>=0&&c.Y>=0&&c.Right<=w&&c.Bottom<=h,"grip circle inside splitter vert="+vert+" hot="+hot);
   Check(Math.Abs(c.X+c.Width/2F-w/2F)<0.01&&Math.Abs(c.Y+c.Height/2F-h/2F)<0.01,"grip circle centered vert="+vert+" hot="+hot);
  }
  // No CreateParams override => no WS_EX_COMPOSITED on panel or results.
  foreach(string name in new[]{"LibrarySearch.LibraryPanel","LibrarySearch.InlineModelResults"}){
   var prop=a.GetType(name,true).GetProperty("CreateParams",BindingFlags.Instance|BindingFlags.NonPublic);
   Check(prop!=null&&prop.DeclaringType!=a.GetType(name,true),"no COMPOSITED CreateParams override "+name);
  }
  // Header ink-left: measured bearing is finite and small; drawing at
  // -InkLeft puts ink at control left edge (= image left edge).
  var ink=a.GetType("LibrarySearch.HeaderLabel",true).GetMethod("InkLeft",BindingFlags.Static|BindingFlags.NonPublic);
  using(var big=new Font("Microsoft YaHei UI",14F,FontStyle.Bold))
  using(var small=new Font("Microsoft YaHei UI",9F)){
   float bigLeft=(float)ink.Invoke(null,new object[]{"STM32F103C8T6",big,96F});
   float smallLeft=(float)ink.Invoke(null,new object[]{"ST · LQFP-48",small,96F});
   Check(!float.IsNaN(bigLeft)&&Math.Abs(bigLeft)<10F,"header model ink-left measured "+bigLeft);
   Check(!float.IsNaN(smallLeft)&&Math.Abs(smallLeft)<10F,"header meta ink-left measured "+smallLeft);
   Check((float)ink.Invoke(null,new object[]{"",big,96F})==0F,"header ink-left empty is zero");
  }
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

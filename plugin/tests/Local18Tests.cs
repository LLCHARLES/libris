using System;
using System.Drawing;
using System.Reflection;
using LibrarySearch;

// local.18 纯逻辑回归：抓手强调加强、Designator 清洗、放置按钮
// Busy 状态、详情表无表头空白带。不显示窗体，Headless 可跑。
class Local18Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 [STAThread] static int Main(string[] args){try{
  var assembly=typeof(ModelSearchClient).Assembly;
  var splitterType=assembly.GetType("LibrarySearch.DragSplitter",true);
  var grip=splitterType.GetMethod("GripDots",BindingFlags.Static|BindingFlags.NonPublic);
  var hot=(RectangleF[])grip.Invoke(null,new object[]{true,8,200,true});
  Check(hot[0].Width==4.5F&&hot[2].Y-hot[0].Y==22F,"grip hot 4.5px spread 11px vertical (small grip, local.32)");
  var resultsType=assembly.GetType("LibrarySearch.InlineModelResults",true);
  var sanitize=resultsType.GetMethod("SanitizeDesignator",BindingFlags.Static|BindingFlags.NonPublic);
  Check((string)sanitize.Invoke(null,new object[]{" TP? "})=="TP?","designator sanitize trims");
  Check(sanitize.Invoke(null,new object[]{"U 1"})==null,"designator sanitize rejects space");
  Check(sanitize.Invoke(null,new object[]{"U|1"})==null,"designator sanitize rejects pipe");
  Check(((string)sanitize.Invoke(null,new object[]{"ABCDEFGHIJKLMNOPQ"})).Length==16,"designator sanitize caps length");
  var buttonType=assembly.GetType("LibrarySearch.PanelButton",true);
  using(var button=(System.Windows.Forms.Control)Activator.CreateInstance(buttonType)){
   var busy=buttonType.GetProperty("Busy");
   busy.SetValue(button,true,null);
   Check((bool)busy.GetValue(button,null),"place button busy state on");
   busy.SetValue(button,false,null);
   Check(!(bool)busy.GetValue(button,null),"place button busy state off");
  }
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

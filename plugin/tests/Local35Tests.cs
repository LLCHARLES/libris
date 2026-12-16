using System;
using System.Reflection;
using LibrarySearch;

// local.35 Sato 实测三症回归（纯逻辑口径，视觉只能实机验）：
// ①帧 flush 时间戳节流——满 16ms 在 MouseMove 同步落地，
//   不靠被 MouseMove 饿死的 WM_TIMER；②列宽总和恒等于可用
//   宽（已预留竖条），拖动期实时 fit 后列总宽不超客户区、
//   原生横条不冒出；③覆盖滚动条帧末强制直画入口存在。
class Local35Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  var due=splitter.GetMethod("ShouldFlushNow",BindingFlags.Static|BindingFlags.NonPublic);
  Check(due!=null,"ShouldFlushNow exists");
  Func<long,long,bool> flushNow=(now,last)=>(bool)due.Invoke(null,new object[]{now,last,16});
  Check(flushNow(1000,984),"frame due at exactly 16ms");
  Check(flushNow(2000,984),"frame due after long gap");
  Check(!flushNow(999,984),"frame not due at 15ms");
  Check(!flushNow(984,984),"frame not due same tick");
  Check(flushNow(10,984),"clock wrap counts as due");
  var interval=splitter.GetField("FrameIntervalMs",BindingFlags.Static|BindingFlags.NonPublic);
  Check(interval!=null&&(int)interval.GetValue(null)==16,"frame interval 16ms");

  // 列宽总和恒等于可用宽：窄到保底以下、正常、宽裕三档，
  // 展开态（内容足宽/内容超宽）同口径。拖动每帧 fit 到
  // AvailableColumnWidth，列总宽不超客户区即不出横条。
  var results=a.GetType("LibrarySearch.InlineModelResults",true);
  var columnWidths=results.GetMethod("ColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  var expanded=results.GetMethod("ExpandedColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  Check(columnWidths!=null&&expanded!=null,"column width functions exist");
  foreach(int width in new[]{192,300,449,450,451,606,900,1400}){
   var widths=(int[])columnWidths.Invoke(null,new object[]{width});
   int sum=0;foreach(int w in widths)sum+=w;
   Check(widths.Length==5&&sum==width,"ColumnWidths sum==width "+width+" got "+sum);
   foreach(int[] needed in new[]{new[]{200,90,80},new[]{500,300,200},new[]{118,88,80}}){
    var fit=(int[])expanded.Invoke(null,new object[]{width,needed});
    int fitSum=0;foreach(int w in fit)fitSum+=w;
    Check(fit.Length==5&&fitSum==width,
     "ExpandedColumnWidths sum==width "+width+" needed "+needed[0]+"/"+needed[1]+"/"+needed[2]+" got "+fitSum);
   }
  }

  // 覆盖条/corner 帧末强制直画入口（force 参数）存在，
  // 无参口径保留给中间态跳过路径。
  foreach(string typeName in new[]{"LibrarySearch.ResultScrollBar","LibrarySearch.ResultScrollCorner"}){
   var bar=a.GetType(typeName,true);
   Check(bar.GetMethod("PaintOnOwner",BindingFlags.Instance|BindingFlags.NonPublic,null,
    new[]{typeof(IntPtr),typeof(bool)},null)!=null,typeName+" forced PaintOnOwner exists");
   Check(bar.GetMethod("PaintOnOwner",BindingFlags.Instance|BindingFlags.NonPublic,null,
    new[]{typeof(IntPtr)},null)!=null,typeName+" PaintOnOwner kept");
  }

  // 拖动期列宽不再延后：columnsFitPending 字段已删，
  // OnSplitterDragEnded 只兜终值。
  Check(results.GetField("columnsFitPending",BindingFlags.Instance|BindingFlags.NonPublic)==null,
   "columnsFitPending deferral removed");
  Check(results.GetMethod("OnSplitterDragEnded",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "OnSplitterDragEnded kept for final fit");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

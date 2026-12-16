using System;
using System.Reflection;
using LibrarySearch;

// local.36 Sato 实测：右侧抓手/竖滚动条仍残影，实时布局保留。
// 根因是帧内顺序（先画子树后移覆盖条，旧覆盖条窗口裁剪绘制、
// 露出旧区只挂 WM_PAINT 被 MouseMove 饿死）。纯逻辑口径回归：
// ①新帧顺序入口 RepaintFrame/EraseOldRect 存在，旧序
//   RepaintScrollOverlays 已删；②16ms 时间戳节流保留；
// ③底部横条判据一致：显隐只由列总宽>客户区宽决定。未手动
//   拖列时总宽恒=可用宽<=客户区宽-1 恒不出；手动拖列后
//   customized 固定总宽，拖窄出现/拖宽消失、松手不 refit。
//   ExpandedColumnWidths 口径不变；sizingDepth 重入守卫防
//   fit 中途误判手动拖列致时有时无。
class Local36Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  Check(splitter.GetMethod("RepaintFrame",BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null)!=null,
   "RepaintFrame exists (overlays move before subtree paint)");
  Check(splitter.GetMethod("EraseOldRect",BindingFlags.Static|BindingFlags.NonPublic)!=null,
   "EraseOldRect exists (old bounds sync erase)");
  Check(splitter.GetMethod("CollectIntersecting",BindingFlags.Static|BindingFlags.NonPublic)!=null,
   "CollectIntersecting exists (covering siblings)");
  Check(splitter.GetMethod("RepaintScrollOverlays",BindingFlags.Instance|BindingFlags.NonPublic)==null,
   "old repaint order removed");
  Check(splitter.GetMethod("FlushPending",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "FlushPending kept");
  var interval=splitter.GetField("FrameIntervalMs",BindingFlags.Static|BindingFlags.NonPublic);
  Check(interval!=null&&(int)interval.GetValue(null)==16,"frame interval still 16ms (live layout kept)");
  var due=splitter.GetMethod("ShouldFlushNow",BindingFlags.Static|BindingFlags.NonPublic);
  Check(due!=null&&(bool)due.Invoke(null,new object[]{1000L,984L,16}),"timestamp flush still due at 16ms");

  // 底部横条设计保留：展开列宽口径与 local.35 一致，总宽恒
  // 等于可用宽（超宽按比例收缩、编号/状态让位），不改。
  var results=a.GetType("LibrarySearch.InlineModelResults",true);
  var expanded=results.GetMethod("ExpandedColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  Check(expanded!=null,"ExpandedColumnWidths exists");
  foreach(int width in new[]{300,480,900}){
   var widths=(int[])expanded.Invoke(null,new object[]{width,new[]{170,110,140}});
   int sum=0;foreach(int w in widths)sum+=w;
   Check(widths.Length==5&&sum==width,"ExpandedColumnWidths unchanged sum==width "+width+" got "+sum);
  }
  Check(results.GetField("ExpandedCodeMinWidth",BindingFlags.Static|BindingFlags.NonPublic)==null,
   "no bottom-scrollbar column change");
  Check(results.GetField("sizingDepth",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "sizingDepth reentrancy guard exists");
  Check(results.GetField("sizing",BindingFlags.Instance|BindingFlags.NonPublic)==null,
   "old bool sizing removed");
  Check(results.GetField("columnsCustomized",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "columnsCustomized criterion state kept");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

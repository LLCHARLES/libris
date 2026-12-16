using System;
using System.Reflection;
using LibrarySearch;

// local.37 Sato 实测 local.36 右侧抓手/竖条残影好一点仍有，
// 实时布局保留。定稿三条：①主：拖动期禁嵌套刷新——
// AnyDragging 时 ResultList.RefreshScrollBars 只置 dirty，
// 帧末 RepaintFrame 统一 Refresh+擦除清 dirty；②旧位
// 非客户区擦除 EraseOldPaintRect（含隐藏路径），在条最后
// 上屏+帧末 PaintOnOwner 之前；③快照提前兜底——
// CaptureFrameSnapshot 在 ApplyPercent 前记 gripOld+
// barOld/cornerOld+旧 paintRect。PaintOnOwner/WM_PRINT 不改。
class Local37Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  Check(splitter.GetMethod("CaptureFrameSnapshot",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "CaptureFrameSnapshot exists (snapshot before ApplyPercent)");
  Check(splitter.GetNestedType("FrameSnapshot",BindingFlags.NonPublic)!=null,
   "FrameSnapshot type exists");
  Check(splitter.GetMethod("RepaintFrame",BindingFlags.Instance|BindingFlags.NonPublic,null,Type.EmptyTypes,null)!=null,
   "RepaintFrame exists (frame-end unified refresh)");
  Check(splitter.GetField("AnyDragging",BindingFlags.Static|BindingFlags.NonPublic)!=null,
   "AnyDragging guard flag kept");
  var interval=splitter.GetField("FrameIntervalMs",BindingFlags.Static|BindingFlags.NonPublic);
  Check(interval!=null&&(int)interval.GetValue(null)==16,"frame interval still 16ms (live layout kept)");

  var list=a.GetType("LibrarySearch.ResultList",true);
  Check(list.GetField("scrollBarsDirty",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "scrollBarsDirty exists (nested refresh deferred during drag)");
  Check(list.GetMethod("ClearScrollBarsDirty",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "ClearScrollBarsDirty exists (frame-end clears dirty)");
  Check(list.GetMethod("RefreshScrollBars",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "RefreshScrollBars kept (non-drag paths unaffected)");

  var bar=a.GetType("LibrarySearch.ResultScrollBar",true);
  Check(bar.GetMethod("EraseOldPaintRect",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "bar EraseOldPaintRect exists (old NC strip sync erase)");
  Check(bar.GetProperty("Owner",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "bar Owner accessor exists");
  Check(bar.GetMethod("PaintOnOwner",BindingFlags.Instance|BindingFlags.NonPublic,null,
   new[]{typeof(IntPtr),typeof(bool)},null)!=null,
   "PaintOnOwner unchanged signature");
  var corner=a.GetType("LibrarySearch.ResultScrollCorner",true);
  Check(corner.GetMethod("EraseOldPaintRect",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "corner EraseOldPaintRect exists");
  Check(corner.GetProperty("PaintRect",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "corner PaintRect accessor exists");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

using System;
using System.Drawing;
using System.Reflection;
using LibrarySearch;

// local.38 Sato 2026-12-16 实机测 local.37：拖 detailSplitter
// 时 rows 自绘竖条仍轻微滞后、停手补齐。按 2026-12-15 定稿
// 下一刀：补画落在 ResultList.WndProc 0xF/0x85 路径，
// PaintOnOwner 拖动期不再整段跳过，当场只填露边差集 N−C
// 轨道色；resize 同步进来只读重读 GetScrollBarInfo 取当前 N
// 且无副作用，帧末补发用已定几何，帧末 force 全画保留，
// local.37 dirty 守卫与实时布局不变。差集纯函数在此回归：
// 正常为空、被裁等于裁掉那截、隐藏为整条、原生不存在为空。
class Local38Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static Rectangle[] Exposed(MethodInfo m,Rectangle n,Rectangle c,Rectangle clip){
  return (Rectangle[])m.Invoke(null,new object[]{n,c,clip});
 }
 static bool Same(Rectangle[] parts,params Rectangle[] expected){
  if(parts.Length!=expected.Length)return false;
  for(int i=0;i<parts.Length;i++)if(parts[i]!=expected[i])return false;
  return true;
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var bar=a.GetType("LibrarySearch.ResultScrollBar",true);
  var exposed=bar.GetMethod("ExposedRects",BindingFlags.Static|BindingFlags.NonPublic);
  Check(exposed!=null,"ExposedRects pure function exists");
  Check(bar.GetMethod("PaintExposedEdge",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "PaintExposedEdge exists (drag-time exposed edge fill)");
  Check(bar.GetMethod("TryReadNativeRect",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "TryReadNativeRect exists (read-only native rect reread)");
  Check(bar.GetMethod("PaintOnOwner",BindingFlags.Instance|BindingFlags.NonPublic,null,
   new[]{typeof(IntPtr),typeof(bool)},null)!=null,
   "PaintOnOwner signature kept (frame-end force retained)");

  var clip=new Rectangle(0,0,400,300);
  var native=new Rectangle(383,0,17,300); /* rows 右侧竖条 */
  Check(Same(Exposed(exposed,native,native,clip)),
   "fully covered: exposed empty");
  Check(Same(Exposed(exposed,native,new Rectangle(383,0,10,300),clip),
    new Rectangle(393,0,7,300)),
   "cover clipped narrower: exposed equals clipped strip");
  Check(Same(Exposed(exposed,native,Rectangle.Empty,clip),native),
   "cover hidden/zero width: exposed is whole native bar");
  Check(Same(Exposed(exposed,Rectangle.Empty,Rectangle.Empty,clip)),
   "native bar absent: exposed empty");
  Check(Same(Exposed(exposed,native,new Rectangle(376,0,17,300),clip),
    new Rectangle(393,0,7,300)),
   "cover lagging left: exposed is right strip only");
  Check(Same(Exposed(exposed,native,new Rectangle(383,40,17,220),clip),
    new Rectangle(383,0,17,40),new Rectangle(383,260,17,40)),
   "cover shorter: exposed top and bottom strips");
  Check(Same(Exposed(exposed,new Rectangle(390,0,17,300),Rectangle.Empty,clip),
    new Rectangle(390,0,10,300)),
   "native clipped by owner window rect first");
  var horizontal=new Rectangle(0,283,400,17);
  Check(Same(Exposed(exposed,horizontal,new Rectangle(0,283,250,17),clip),
    new Rectangle(250,283,150,17)),
   "horizontal bar same difference rule");

  var list=a.GetType("LibrarySearch.ResultList",true);
  Check(list.GetField("scrollBarsDirty",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "local.37 dirty guard kept");

  /* local.38 分页信息合并：分页行中间一处显示页码+总数，
     无「每页 N 条」，详情开/关位置不跳（结构上在分页行内）。 */
  var results=a.GetType("LibrarySearch.InlineModelResults",true);
  var pageText=results.GetMethod("PageLabelText",BindingFlags.Static|BindingFlags.NonPublic);
  Check(pageText!=null,"PageLabelText pure function exists");
  Check((string)pageText.Invoke(null,new object[]{1,234,20})=="第 1 / 12 页 · 共 234 个结果",
   "page label merged text page 1");
  Check((string)pageText.Invoke(null,new object[]{12,234,20})=="第 12 / 12 页 · 共 234 个结果",
   "page label merged text last page");
  Check((string)pageText.Invoke(null,new object[]{1,0,20})=="—",
   "page label empty when no results");
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  var interval=splitter.GetField("FrameIntervalMs",BindingFlags.Static|BindingFlags.NonPublic);
  Check(interval!=null&&(int)interval.GetValue(null)==16,"frame interval still 16ms (live layout kept)");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

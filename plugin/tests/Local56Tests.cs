using System;
using System.Collections.Generic;
using System.Reflection;
using LibrarySearch;

// local.56：Sato local.55 截图引脚与边框断开有缝，问改不了
// 上下层吗。查 src（排除 target）：符号记录无 z-order 字段
// （PrimitiveCommon 只有 owner/index-in-sheet/part/lock/
// disabled/dimmed/unique-id，Pin/Rectangle 无绘制层序字段），
// 且 local.54 已实机证明记录顺序压不住引脚。故 trim 量
// 15mil 改 2mil 贴边框外缘：边框线宽至多 4mil（外观
// LineWidth 2；默认 Modern 2mil）、描边以边为中心，外缘至多
// 在边外 2mil；trim 2mil 时最宽档引脚端点恰落外缘，默认档
// 端点在外缘外 1mil、引脚方线帽（约半个引脚线宽）桥接，
// 无缝且引脚墨不压边框描边。连接点不变（Rust 回归
// symbol.rs：location -302mil/length 198mil/连接点 -500mil）。
// Acquisition bump 到 -14-adblue，local.55 缓存
// （-12-border，15mil 有缝）与贴边前缓存不可复用、强制重新获取。
// 非主体图形 AD 蓝（电阻/电容蓝边框无填充、箭头/二极管
// 蓝边框蓝填充），主体芯片矩形自定义边框/填充，源色不保留；
// 图形边框/图形填充单独设置（默认 AD 蓝、旧设置迁移）。
// 老师性能方案一并纳入：Apply 预览高度快速路径只改
// RowStyles[1]/[3]；Erase+Subtree 合并 Damage Plan
// （旧位只失效、子树一遍绘制）+细粒度计时；Swap 拆
// dwm/copy/validate/present 计时，dragframe 附分段与
// segP95 汇总对照 p95 101.2ms。实时布局/local.44
// 主区覆盖/外观不动。
class Local56Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  Check(ReleaseInfo.Acquisition=="source-pin-width-slot-path-18-filledfirst",
   "acquisition bumped to border-flush trim version");
  var canReuse=typeof(LibraryStore).GetMethod("CanReuseAcquisition",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<string,bool> reuse=version=>(bool)canReuse.Invoke(null,
   new object[]{new LibraryPackage{AcquisitionVersion=version,
    Format=ReleaseInfo.Format,PinGeometryVersion="svg-line-1"}});
  Check(reuse(ReleaseInfo.Acquisition),
   "current acquisition cache reusable");
  Check(!reuse("source-pin-width-slot-path-12-border")
   &&!reuse("source-pin-width-slot-path-13-borderflush"),
   "local.55/pre-adblue acquisition cache not reusable, forces refetch");
  /* 老师性能方案三项接线与判据。 */
  var resultsType=a.GetType("LibrarySearch.InlineModelResults",true);
  var canFast=resultsType.GetMethod("CanPreviewHeightFastPath",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<bool[],bool> fast=v=>(bool)canFast.Invoke(null,
   new object[]{v[0],v[1],v[2],v[3],v[4],v[5],v[6],v[7],v[8]});
  Check(fast(new[]{true,true,true,true,true,true,true,true,true}),
   "preview height fast path when only height changed");
  Check(!fast(new[]{false,true,true,true,true,true,true,true,true})
   &&!fast(new[]{true,false,true,true,true,true,true,true,true})
   &&!fast(new[]{true,true,true,true,true,true,true,false,true})
   &&!fast(new[]{true,true,true,true,true,true,true,true,false}),
   "fast path blocked by unapplied/size/detail-width/hidden preview");
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);
  Check(splitterType.GetNestedType("DamagePlan",
   BindingFlags.NonPublic)!=null,
   "damage plan merges erase and subtree painting");
  foreach(var field in new[]{"frameErasePlanMs","framePaintRectMs",
   "frameSubtreeSelectMs","frameSubtreePaintMs","frameBarPresentMs",
   "frameSwapDwmMs","frameSwapCopyMs","frameSwapValidateMs",
   "frameSwapPresentMs"})
   Check(splitterType.GetField(field,
    BindingFlags.Instance|BindingFlags.NonPublic)!=null,
    "fine-grained timing field "+field);
  var logType=a.GetType("LibrarySearch.DragFrameLog",true);
  logType.GetMethod("RecordSegments",
   BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,
   new object[]{new Dictionary<string,double>{
    {"apply",20},{"erase",1},{"subtree",40},{"swap",20},
    {"dwm",8},{"copy",7},{"validate",1},{"present",4}}});
  string summary=(string)logType.GetMethod("SegmentSummary",
   BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
  Check(summary.Contains("segP95")&&summary.Contains("apply=20.0")
   &&summary.Contains("subtree=40.0")&&summary.Contains("dwm=8.0")
   &&summary.Contains("copy=7.0")&&summary.Contains("validate=1.0")
   &&summary.Contains("present=4.0"),
   "segment p95 summary for 101ms comparison: "+summary);
  /* 图形类颜色：默认 AD 蓝、旧设置迁移、与主体分开。 */
  var modern=new SymbolAppearance();
  Check(modern.GraphicBorderColor=="#0000FF"
   &&modern.GraphicFillColor=="#0000FF",
   "modern graphic colors default AD blue");
  var classic=SymbolAppearance.Classic();
  Check(classic.GraphicBorderColor=="#0000FF"
   &&classic.GraphicFillColor=="#0000FF"
   &&classic.BorderColor=="#800000"&&classic.BodyFill=="#FFFFB0",
   "classic chip yellow/maroon, graphics AD blue");
  var legacy=SymbolAppearance.Effective(new SymbolAppearance{
   Mode="Custom",Background="#FFFFFF",BodyFill="#FFFF00",
   BorderColor="#FF0000",PinColor=null,GraphicBorderColor=null,
   GraphicFillColor=null,TextColor="#000000",
   PinNumberColor="#000000",AccentColor="#9B3030",
   FontFamily="Arial",PinNameSize=8,PinNumberSize=7,LabelSize=9,
   LineWidth=1,CornerRadius=20,FillBody=true});
  Check(legacy.GraphicBorderColor=="#0000FF"
   &&legacy.GraphicFillColor=="#0000FF"
   &&legacy.BorderColor=="#FF0000"&&legacy.BodyFill=="#FFFF00",
   "legacy settings migrate graphic colors to AD blue, body kept");
  var custom=SymbolAppearance.Effective(new SymbolAppearance{
   Mode="Custom",Background="#FFFFFF",BodyFill="#FFFF00",
   BorderColor="#FF0000",PinColor="#111111",
   GraphicBorderColor="#00aa00",GraphicFillColor="#aa00aa",
   TextColor="#000000",PinNumberColor="#000000",
   AccentColor="#9B3030",FontFamily="Arial",PinNameSize=8,
   PinNumberSize=7,LabelSize=9,LineWidth=1,CornerRadius=20,
   FillBody=true});
  Check(custom.GraphicBorderColor=="#00AA00"
   &&custom.GraphicFillColor=="#AA00AA"
   &&custom.Key()!=legacy.Key(),
   "graphic colors separately customizable and in appearance key");
  Console.WriteLine("Local56Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

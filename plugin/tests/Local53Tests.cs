using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.53 两项：
// ①预览拖动闪烁帧成本与交换时序。Sato local.52 日志：
// 覆盖层已启用 frames=125/109 affinity=1 fallback=none
// 仍闪、快拖明显；dragframe apply 中位 24ms、repaint
// 中位 59ms、total p95 92.6/92.0ms，抓屏 captureAvgMs
// 只占 7.6/8.0ms。根因：Apply 后先移覆盖层 bounds 贴
// 旧图（顶部露主题底空带），随后 RepaintRoot=layout
// 整树逐 HWND 同步 Update 约 59ms 跨多个 vsync 分段
// 上屏，空带逐帧出现/消失且换图被推迟到帧末；total
// 量化在 74.7/82.7/91ms≈9/10/11×8.3ms。改法：覆盖层
// 几何+图原子交换（旧矩形+旧图保持到抓到新图同一步
// 换）、覆盖在场子树/擦除只失效由 DWM 合并绘制、抓屏
// 前一次 DwmFlush 等合成、去重复 PerformLayout、
// dragframe 行加 erase/subtree/swap/present 分段。
// ④新搜索词清旧筛选（Sato）：换词清分类/封装/品牌/
// 有库存，同词翻页不清。
// ③封装列右侧细线（Sato 截图）：列总宽=客户区宽-1，
// 列右缘与原生竖条间 1px 条带+竖条左缘系统分隔线，
// 黑底成亮线；原生绘制后条带按列表底色填掉。
// ②符号外观边框与引脚分开设置：新增 PinColor，旧设置
// 无此字段时 Effective 把旧共用 BorderColor 同时赋给
// 两项（迁移不丢）；预览（官方 SVG 引脚组/几何回退/
// GDI/示意预览）与放置符号（转换器 pin.color）都生效。
// 断言：迁移/拆分/预设、原子交换接线（无先移 bounds
// 方法、invalidateOnly 重载在）、示意预览引脚线走
// PinColor 而边框走 BorderColor、local.44/盾牌保留。
class Local53Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(target);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  /* ②迁移：旧自定义只有共用 BorderColor（PinColor
     缺失=null），Effective 后两项同为旧共用色。 */
  var legacy=new SymbolAppearance{Mode="Custom",BorderColor="#123456"};
  Check(legacy.PinColor==null,
   "legacy appearance has no PinColor before migration");
  var migrated=SymbolAppearance.Effective(legacy);
  Check(migrated.BorderColor=="#123456"&&migrated.PinColor=="#123456",
   "legacy shared color migrates to both border and pin");
  /* 拆分：两项独立保存、互不覆盖，大小写归一。 */
  var split=SymbolAppearance.Effective(new SymbolAppearance{
   Mode="Custom",BorderColor="#112233",PinColor="#445566"});
  Check(split.BorderColor=="#112233"&&split.PinColor=="#445566",
   "border and pin colors stay independent");
  Check(SymbolAppearance.Effective(new SymbolAppearance{Mode="Modern"}).PinColor=="#333333",
   "modern preset pin color matches border");
  Check(SymbolAppearance.Classic().PinColor=="#800000"
   &&SymbolAppearance.Classic().BorderColor=="#800000",
   "classic preset pin color matches border");
  /* 外观键含 PinColor：只改引脚色也要重新获取放置符号。 */
  var split2=SymbolAppearance.Effective(new SymbolAppearance{
   Mode="Custom",BorderColor="#112233",PinColor="#778899"});
  Check(split.Key()!=split2.Key(),
   "appearance key changes with pin color only");
  /* 示意预览：引脚线像素=PinColor、主体边框=BorderColor。 */
  var previewType=a.GetType("LibrarySearch.AppearancePreview",true);
  using(var preview=(Control)Activator.CreateInstance(previewType)){
   preview.Size=new Size(320,200);
   var style=SymbolAppearance.Effective(new SymbolAppearance{
    Mode="Custom",BorderColor="#112233",PinColor="#FF0000",
    BodyFill="#FFFFFF",FillBody=true,RoundedCorners=false});
   previewType.GetField("Style").SetValue(preview,style);
   var bodyRect=(Rectangle)previewType.GetMethod("PreviewBodyRect",
    BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)
    .Invoke(null,new object[]{320,200});
   using(var shot=new Bitmap(320,200)){
    preview.DrawToBitmap(shot,new Rectangle(0,0,320,200));
    int pinY=bodyRect.Top+(int)Math.Round(bodyRect.Height*0.22F);
    bool pinRed=false;
    for(int x=Math.Max(0,bodyRect.Left-30);x<bodyRect.Left-2&&!pinRed;x++){
     var px=shot.GetPixel(x,pinY);
     if(px.R>200&&px.G<80&&px.B<80)pinRed=true;
    }
    Check(pinRed,"appearance preview pin line uses PinColor");
    var borderPx=shot.GetPixel(bodyRect.Left+bodyRect.Width/2,bodyRect.Top);
    Check(borderPx.R<60&&borderPx.G>20&&borderPx.G<80&&borderPx.B>30,
     "appearance preview body border uses BorderColor");
   }
  }
  /* ①原子交换接线：先移 bounds 贴旧图的方法已删；
     RepaintFrame/EraseOldRect 有只失效重载。 */
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);
  Check(splitterType.GetMethod("MoveScreenOverlayBounds",
   BindingFlags.Instance|BindingFlags.NonPublic)==null,
   "overlay bounds no longer moved ahead of the image");
  bool repaintOverload=false;
  foreach(var method in splitterType.GetMethods(
   BindingFlags.Instance|BindingFlags.NonPublic))
   if(method.Name=="RepaintFrame"&&method.GetParameters().Length==4)
    repaintOverload=true;
  Check(!repaintOverload,"local.54 RepaintFrame invalidate-only overload removed");
  bool eraseOverload=false;
  foreach(var method in splitterType.GetMethods(
   BindingFlags.Static|BindingFlags.NonPublic))
   if(method.Name=="EraseOldRect"&&method.GetParameters().Length==4)
    eraseOverload=true;
  Check(!eraseOverload,"local.54 EraseOldRect invalidate-only overload removed");
  /* 接线保留：预览抓屏+盾牌+搜索框回调、详情 local.44。 */
  using(var results=(Control)Activator.CreateInstance(
   a.GetType("LibrarySearch.InlineModelResults",true),
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   var previewSplitter=Field(results,"previewSplitter");
   var detailSplitter=Field(results,"detailSplitter");
   Check(Field(previewSplitter,"LiveCaptureHost")!=null
    &&Field(previewSplitter,"ShieldRoot")!=null
    &&Field(previewSplitter,"FramePresented")!=null,
    "preview capture host, shield and search callback kept");
   Check(Field(detailSplitter,"LiveCaptureHost")==null
    &&Field(detailSplitter,"OverlayRoot")!=null,
    "detail splitter local.44 overlay kept, no screen capture");
  }
  /* ③细线条带：列总宽=客户区-1 时条带盖列右缘到轨道内
     3px；沟槽宽时不填；零高不填。 */
  var strip=(Rectangle)typeof(ResultList).GetMethod("RightEdgeStrip",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{499,500,400});
  Check(strip.X==499&&strip.Width==4&&strip.Height==400,
   "right edge strip covers column edge into scrollbar track");
  Check((Rectangle)typeof(ResultList).GetMethod("RightEdgeStrip",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{400,500,400})==Rectangle.Empty,
   "wide gutter left alone");
  Check((Rectangle)typeof(ResultList).GetMethod("RightEdgeStrip",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{499,500,0})==Rectangle.Empty,
   "zero height strip empty");
  /* ④新搜索词清旧筛选：换词+有筛选才清，同词翻页/
     改筛选不清，首搜不清，无筛选不清。 */
  Check((bool)a.GetType("LibrarySearch.InlineModelResults",true).GetMethod("ShouldClearFilters",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{"10k","100nF",true}),
   "new search term clears stale filters");
  Check(!(bool)a.GetType("LibrarySearch.InlineModelResults",true).GetMethod("ShouldClearFilters",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{"10k","10K",true}),
   "same term paging keeps filters");
  Check(!(bool)a.GetType("LibrarySearch.InlineModelResults",true).GetMethod("ShouldClearFilters",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{"","100nF",true}),
   "first search keeps preset filters");
  Check(!(bool)a.GetType("LibrarySearch.InlineModelResults",true).GetMethod("ShouldClearFilters",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{"10k","100nF",false}),
   "no filters nothing to clear");
  Console.WriteLine("Local53Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

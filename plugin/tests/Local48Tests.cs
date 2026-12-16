using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.48 两项实测问题：
// ①拖预览分隔筛选行闪（Sato 视频纠正：闪的是筛选
// 行闪白色，预览区旧尺寸残留叠加）。筛选行几何拖动期不
// 变，但旧呈现每帧锁 layout+全树重排把原生下拉卷
// 入呈现，DWM 抓到白边/白按钮中间态。修法：拖动
// 开始截屏静态图盾牌盖住筛选行，松手撤；预览区
// 预览闪修法 WebView2 DefaultBackgroundColor 未设
// （默认白）+resize 自行合成，修法设主题背景+
// 预览拉伸盾牌（初始图随预览矩形拉伸）。断言：
// previewSplitter 盾牌根=筛选行、拉伸盾牌根=预览
// 区、详情分隔无盾牌、盾牌判据、预览几何判据。
// ②外观 toggle 慢（日志 shown 773-825ms 全在
// toggle，build/layout=0 frozen=1）：冻结只冻
// stack 一层，内层 AutoSize 表格/标签在 Visible
// 切换时递归度量。修法：整树递归冻结 AutoSize+
// AutoSize 行列样式、冻结命中整树挂起切换、重复
// 进入不整树失效。断言：冻结后整树无 AutoSize
// 控件/行列样式、内容完整高度不变、宽度变化解冻
// 重排后重新冻结且内容完整、重复进入标记。
class Local48Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
 }
 static int CountAutoSize(Control control){
  int count=control.AutoSize?1:0;
  var table=control as TableLayoutPanel;
  if(table!=null){
   foreach(RowStyle style in table.RowStyles)
    if(style.SizeType==SizeType.AutoSize)count++;
   foreach(ColumnStyle style in table.ColumnStyles)
    if(style.SizeType==SizeType.AutoSize)count++;
  }
  foreach(Control child in control.Controls)
   count+=CountAutoSize(child);
  return count;
 }
 static int ContentBottom(TableLayoutPanel stack){
  int bottom=0;
  foreach(Control child in stack.Controls)
   if(child.Bottom>bottom)bottom=child.Bottom;
  return bottom+stack.Padding.Bottom;
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;

  /* ① 筛选行盾牌接线与判据。 */
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);
  var usable=splitterType.GetMethod("ShieldUsable",
   BindingFlags.Static|BindingFlags.NonPublic);
  var screen=new Rectangle(0,0,2560,1392);
  Check((bool)usable.Invoke(null,new object[]{
   new Rectangle(1560,230,980,32),screen}),
   "shield usable for on-screen filter row");
  Check(!(bool)usable.Invoke(null,new object[]{
   new Rectangle(2500,230,980,32),screen}),
   "shield rejected when partly off-screen");
  Check(!(bool)usable.Invoke(null,new object[]{
   new Rectangle(0,0,0,32),screen}),
   "shield rejected for empty rect");
  using(var results=(Control)Activator.CreateInstance(
   a.GetType("LibrarySearch.InlineModelResults",true),
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   var previewSplitter=Field(results,"previewSplitter");
   var detailSplitter=Field(results,"detailSplitter");
   var filterRow=Field(results,"filterRow");
   var shieldRoot=(Func<Control>)previewSplitter.GetType()
    .GetField("ShieldRoot").GetValue(previewSplitter);
   Check(shieldRoot!=null&&shieldRoot()==filterRow,
    "preview splitter shield root is filter row");
   Check(previewSplitter.GetType().GetField("OverlayRoot")
    .GetValue(previewSplitter)==null,
    "preview splitter has no snapshot overlay");
   /* local.49 拉伸盾牌已撤：预览改实时 resize
      LiveChildRoot + 旧位同步擦除，盾牌宿主为
      InlineModelResults 本身，帧末回调已接。 */
   Check(previewSplitter.GetType()
    .GetField("StretchShieldRoot")==null,
    "stretch shield removed in local.49");
   var liveRoot=(Func<Control>)previewSplitter.GetType()
    .GetField("LiveChildRoot").GetValue(previewSplitter);
   Check(liveRoot!=null&&liveRoot()==Field(results,"preview"),
    "preview splitter live root is preview pane");
   var shieldHost=(Func<Control>)previewSplitter.GetType()
    .GetField("ShieldHost").GetValue(previewSplitter);
   Check(shieldHost!=null&&shieldHost()==results,
    "shield host is results control not AD host");
   Check(previewSplitter.GetType().GetField("FramePresented")
    .GetValue(previewSplitter)!=null,
    "preview frame presented callback wired");
   Check(detailSplitter.GetType().GetField("ShieldRoot")
    .GetValue(detailSplitter)==null,
    "detail splitter has no shield (local.44 path kept)");
   Check(detailSplitter.GetType().GetField("OverlayRoot")
    .GetValue(detailSplitter)!=null,
    "detail splitter overlay kept");
  }

  /* ①b 外部核对两缺口：露边差集画进快照的入口
     存在（PaintExposedInto，CaptureOverlay 调用）；
     截图比对收紧 4px 采样/1% 阈值且小差异不误禁用。 */
  var barType=a.GetType("LibrarySearch.ResultScrollBar",true);
  Check(barType.GetMethod("PaintExposedInto",
   BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "exposed edge can paint into snapshot");
  var acceptable=splitterType.GetMethod(
   "OverlayCaptureAcceptable",
   BindingFlags.Static|BindingFlags.NonPublic);
  Check((bool)acceptable.Invoke(null,new object[]{0.0})
   &&(bool)acceptable.Invoke(null,new object[]{0.01})
   &&!(bool)acceptable.Invoke(null,new object[]{0.02}),
   "overlay capture threshold tightened to 1 percent");
  var diffRatio=splitterType.GetMethod("BitmapDiffRatio",
   BindingFlags.Static|BindingFlags.NonPublic);
  using(var black=new Bitmap(100,100))
  using(var mostly=new Bitmap(100,100)){
   using(var g=Graphics.FromImage(black))g.Clear(Color.Black);
   using(var g=Graphics.FromImage(mostly)){
    g.Clear(Color.Black);
    g.FillRectangle(Brushes.White,0,0,20,100);
   }
   double ratio=(double)diffRatio.Invoke(null,
    new object[]{black,mostly});
   Check(ratio>0.15&&ratio<0.25,
    "diff ratio samples changed strip ratio="+ratio);
   Check((double)diffRatio.Invoke(null,
    new object[]{black,black})==0,
    "diff ratio zero for identical bitmaps");
  }

  /* ② 设置整树冻结。 */
  var pageType=a.GetType("LibrarySearch.SettingsPage",true);
  var commands=new Dictionary<string,Action>();
  foreach(string key in new[]{"changeRoot","openRoot","reload","repairUnified",
   "adoptUnified","adoptProjectUnified","chooseLocal","scanLocal",
   "checkUpdate","website","help","onlineHelp","notice","feedback",
   "feedbackPage","about"})commands[key]=()=>{};
  Func<Control> makePage=()=>(Control)Activator.CreateInstance(pageType,
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
   new object[]{"C:\\LibrarySearch","",null,null,null,true,false,commands,
    true,true,new UiTheme(),null,null,null},null);
  var show=pageType.GetMethod("ShowSection");
  using(var page=makePage()){
   page.Size=new Size(720,800);
   page.PerformLayout();
   var stacks=(TableLayoutPanel[])Field(page,"sectionStacks");
   var sections=(Panel[])Field(page,"sections");
   var shownOnce=(bool[])Field(page,"sectionShownOnce");
   show.Invoke(page,new object[]{1});
   Check(sections[1].Visible&&!sections[0].Visible,
    "appearance resident single visible");
   Check(CountAutoSize(sections[1])>0,
    "appearance AutoSize intact (no freeze), count="
    +CountAutoSize(sections[1]));
   int height=stacks[1].Height;
   Check(height>200&&ContentBottom(stacks[1])<=height+2,
    "appearance content complete resident height="
    +height);
   Check(shownOnce[1],"appearance marked shown once");
   show.Invoke(page,new object[]{0});
   Check(sections[0].Visible&&!sections[1].Visible
    &&CountAutoSize(sections[0])>0,
    "library resident single visible AutoSize intact");
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height==height
    &&CountAutoSize(sections[1])>0,
    "appearance re-entry height unchanged");
   /* 宽度变化：解冻重排再冻结，内容仍完整，
      AutoSize 恢复后重新冻净（不残留度量源）。 */
   page.Size=new Size(560,800);
   page.PerformLayout();
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height>200
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "appearance complete after width change height="
    +stacks[1].Height);
   Check(sections[1].Visible
    &&CountAutoSize(sections[1])>0,
    "appearance resident after width change");
   /* 四分区逐个进入内容完整（local.47 口径不回归）。 */
   for(int i=0;i<4;i++){
    show.Invoke(page,new object[]{i});
    Check(stacks[i]!=null&&stacks[i].Height>200
     &&ContentBottom(stacks[i])<=stacks[i].Height+2,
     "section "+i+" complete height="
     +(stacks[i]==null?0:stacks[i].Height));
   }
  }
  Console.WriteLine("Local48Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

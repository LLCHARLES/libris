using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.49 三项实测问题：
// ①预览实时变化（Sato 否决 local.48 拉伸图）：撤拉伸
// 盾牌，Apply 前记旧 bounds、几何落地同步擦腾空
// 条带、RDW_ALLCHILDREN 促 WebView2 刷新，真实内容
// 每帧 resize。断言：VacatedStrips 纯函数、
// LiveChildRoot 接线、无拉伸字段。
// ②搜索框框线/放大镜消失：inputFrame 双缓冲子类 +
// 预览帧末优先呈现 + 盾牌宿主改本控件不触发整面板
// 布局级联。断言：SearchInputFrame 双缓冲、
// FramePresented/PreviewDragFrame 接线。
// ③外观换方法：冻结路线整段撤（46 冻 100px、47 算
// 总高、48 整树冻结），改分区常驻（都在树里、句柄
// 都在、同一时刻一个 Visible）+ 预建句柄 +
// Dock=None 显式 bounds 短暂可见真实尺寸布局 +
// 显示整树 Invalidate + 宽度 200ms 防抖。保留 stack
// 高 vs 内容底边塌陷校验。断言：idle 预建与提前
// 点击同步构建两条路径、句柄已建、单 Visible、
// AutoSize 不关、内容完整、塌陷自愈、防抖定时器。
class Local49Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
 }
 static int CountControls(Control control){
  int count=1;
  foreach(Control child in control.Controls)
   count+=CountControls(child);
  return count;
 }
 static int CountHandles(Control control){
  int count=control.IsHandleCreated?1:0;
  foreach(Control child in control.Controls)
   count+=CountHandles(child);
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
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);

  /* ① 腾空条带纯函数。 */
  var vacated=splitterType.GetMethod("VacatedStrips",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<Rectangle,Rectangle,Rectangle[]> strips=(o,n)=>
   (Rectangle[])vacated.Invoke(null,new object[]{o,n});
  var shrink=strips(new Rectangle(0,400,800,300),
   new Rectangle(0,500,800,200));
  Check(shrink.Length==1
   &&shrink[0]==new Rectangle(0,400,800,100),
   "preview shrink vacates top strip");
  Check(strips(new Rectangle(0,500,800,200),
   new Rectangle(0,400,800,300)).Length==0,
   "preview grow vacates nothing");
  Check(strips(new Rectangle(0,400,800,300),
   new Rectangle(0,400,800,300)).Length==0,
   "same rect vacates nothing");
  var moved=strips(new Rectangle(100,100,200,200),
   new Rectangle(200,200,200,200));
  Check(moved.Length==2
   &&moved.Sum(r=>r.Width*r.Height)==30000,
   "diagonal move vacates two strips area kept");
  Check(strips(Rectangle.Empty,
   new Rectangle(0,0,10,10)).Length==0,
   "empty old rect vacates nothing");

  /* ①② 预览接线：实时根/盾牌宿主/帧末回调，
     无拉伸盾牌，详情分隔 local.44 覆盖层不动。 */
  using(var results=(Control)Activator.CreateInstance(
   a.GetType("LibrarySearch.InlineModelResults",true),
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   var previewSplitter=Field(results,"previewSplitter");
   var detailSplitter=Field(results,"detailSplitter");
   Check(previewSplitter.GetType()
    .GetField("StretchShieldRoot")==null,
    "no stretch shield field");
   var live=(Func<Control>)previewSplitter.GetType()
    .GetField("LiveChildRoot").GetValue(previewSplitter);
   Check(live!=null&&live()==Field(results,"preview"),
    "live root is preview pane");
   var host=(Func<Control>)previewSplitter.GetType()
    .GetField("ShieldHost").GetValue(previewSplitter);
   Check(host!=null&&host()==results,
    "shield host is results, not AD container");
   Check(previewSplitter.GetType().GetField("FramePresented")
    .GetValue(previewSplitter)!=null,
    "frame presented callback wired for search box");
   Check(results.GetType().GetEvent("PreviewDragFrame",
    BindingFlags.Instance|BindingFlags.NonPublic)!=null,
    "preview drag frame event exists");
   Check(detailSplitter.GetType().GetField("LiveChildRoot")
    .GetValue(detailSplitter)==null
    &&detailSplitter.GetType().GetField("OverlayRoot")
     .GetValue(detailSplitter)!=null,
    "detail splitter overlay kept, no live root");
  }

  /* ② 搜索框双缓冲子类。 */
  var frameType=a.GetType("LibrarySearch.SearchInputFrame",true);
  using(var frame=(Control)Activator.CreateInstance(frameType)){
   var doubleBuffered=typeof(Control).GetProperty(
    "DoubleBuffered",
    BindingFlags.Instance|BindingFlags.NonPublic);
   Check((bool)doubleBuffered.GetValue(frame,null),
    "search input frame double buffered");
  }

  /* ③ 外观常驻法。 */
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

  /* ③a idle 预建路径：预建后句柄全建、单 Visible、
     内容完整，点击进入高度不变。 */
  using(var page=makePage()){
   page.Size=new Size(720,800);
   page.PerformLayout();
   var stacks=(TableLayoutPanel[])Field(page,"sectionStacks");
   var sections=(Panel[])Field(page,"sections");
   pageType.GetMethod("PrebuildAppearance",
    BindingFlags.Instance|BindingFlags.NonPublic)
    .Invoke(page,null);
   Check(CountHandles(sections[1])
    ==CountControls(sections[1]),
    "prebuilt appearance all handles created "
    +CountHandles(sections[1])+"/"
    +CountControls(sections[1]));
   Check(!sections[1].Visible&&sections[0].Visible,
    "prebuild resident hidden, library single visible");
   Check(stacks[1].Height>200&&stacks[1].AutoSize
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "prebuilt appearance content complete height="
    +stacks[1].Height+" bottom="
    +ContentBottom(stacks[1]));
   int height=stacks[1].Height;
   show.Invoke(page,new object[]{1});
   Check(sections[1].Visible&&!sections[0].Visible
    &&sections.Count(sec=>sec.Visible)==1,
    "single visible after entering appearance");
   Check(stacks[1].Height==height,
    "appearance height unchanged on prebuilt entry");
   /* 塌陷校验：stack 高被压到 100，离开再进自愈。 */
   stacks[1].Height=100;
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height>=height-2
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "collapsed stack self-heals by natural relayout "
    +stacks[1].Height+"/"+height);
   /* 宽度变化：切入按新宽自然重排，内容完整。 */
   page.Size=new Size(520,800);
   page.PerformLayout();
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height>200
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "appearance complete after width change height="
    +stacks[1].Height);
   var relayout=(Timer)Field(page,"relayoutTimer");
   Check(relayout!=null&&relayout.Interval==200,
    "width relayout debounce 200ms kept");
  }

  /* ③b 提前点击同步构建路径：未预建直接进外观，
     构建+句柄+布局同步完成，内容完整单 Visible；
     四分区逐个进入都完整。 */
  using(var page=makePage()){
   page.Size=new Size(720,800);
   page.PerformLayout();
   var stacks=(TableLayoutPanel[])Field(page,"sectionStacks");
   var sections=(Panel[])Field(page,"sections");
   show.Invoke(page,new object[]{1});
   Check(sections[1].Visible
    &&sections.Count(sec=>sec.Visible)==1
    &&CountHandles(sections[1])
     ==CountControls(sections[1]),
    "early click builds appearance with handles");
   Check(stacks[1].Height>200
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "early click appearance complete height="
    +stacks[1].Height);
   for(int i=0;i<4;i++){
    show.Invoke(page,new object[]{i});
    Check(sections[i].Visible
     &&sections.Count(sec=>sec.Visible)==1
     &&stacks[i].Height>200
     &&ContentBottom(stacks[i])<=stacks[i].Height+2,
     "section "+i+" resident complete height="
     +stacks[i].Height);
   }
  }
  Console.WriteLine("Local49Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

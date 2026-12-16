using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.47 Sato 实测 local.46 全设置页回归：外观深浅
// 只剩顶部「界面主题」两张卡片、库目录只剩顶部
// 「在线获取」一张卡片，下方全部消失，截断点约
// 99-106px（TableLayoutPanel 默认高 100）。根因：
// 冻结把未展开的 stack 高度锁死（不可见构建已
// PerformLayout 标干净，显示/预建 bounds 未变不再
// 重测，stack 停在默认高被 AutoSize=false 冻住，
// 同宽再进跳过重排永不自愈），且预建两分区同为
// Dock=Fill 同时可见互抢 bounds。local.49 换方法：冻结路线整段撤掉，改分区常驻
// +预建句柄+单 Visible 切换，保留 stack 高 vs
// 内容底边塌陷校验断言（失败自然重排）。
class Local47Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
 }
 static int ContentBottom(TableLayoutPanel stack){
  int bottom=0;
  foreach(Control child in stack.Controls)
   if(child.Bottom>bottom)bottom=child.Bottom;
  return bottom+stack.Padding.Bottom;
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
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
  string[] names={"library","appearance","update","help"};

  /* ① 四分区逐个进入：内容完整（stack 高远超默认
     100、末行底边在 stack 内、首选高不超 stack 高），
     同宽再进高度不变。 */
  using(var page=makePage()){
   page.Size=new Size(720,800);
   page.PerformLayout();
   var stacks=(TableLayoutPanel[])Field(page,"sectionStacks");
   var sections=(Panel[])Field(page,"sections");
   for(int i=0;i<4;i++){
    show.Invoke(page,new object[]{i});
    var stack=stacks[i];
    Check(stack!=null&&stack.Height>200,
     names[i]+" stack height beyond collapsed 100 actual "
     +(stack==null?0:stack.Height));
    Check(ContentBottom(stack)<=stack.Height+2,
     names[i]+" last row inside stack bottom="
     +ContentBottom(stack)+" height="+stack.Height);
    int preferred=stack.GetPreferredSize(
     new Size(sections[i].ClientSize.Width,0)).Height;
    Check(preferred<=stack.Height+2,
     names[i]+" preferred height fits stack preferred="
     +preferred+" height="+stack.Height);
    Check(sections[i].Visible&&stack.AutoSize,
     names[i]+" resident visible natural layout");
    int height=stack.Height;
    show.Invoke(page,new object[]{(i+1)%4});
    show.Invoke(page,new object[]{i});
    Check(stack.Height==height,
     names[i]+" re-entry height unchanged "+height);
   }

   /* ② 模拟 local.46 塌陷：冻结后 stack 高被压到
      100，离开再进必须自愈回内容高，不能锁死。 */
   show.Invoke(page,new object[]{1});
   int fullHeight=stacks[1].Height;
   stacks[1].Height=100;
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height>=fullHeight-2,
    "appearance self-heals collapsed height "
    +stacks[1].Height+"/"+fullHeight);
   Check(ContentBottom(stacks[1])<=stacks[1].Height+2,
    "appearance rows inside stack after heal");
  }

  /* ③ 预建不抢当前分区：库目录显示中 idle 预建
     外观，库目录 bounds/stack 高不变，外观预建后
     句柄已建且内容高完整。 */
  using(var page=makePage()){
   page.Size=new Size(720,800);
   page.PerformLayout();
   show.Invoke(page,new object[]{0});
   var stacks=(TableLayoutPanel[])Field(page,"sectionStacks");
   var sections=(Panel[])Field(page,"sections");
   Rectangle libraryBounds=sections[0].Bounds;
   int libraryHeight=stacks[0].Height;
   pageType.GetMethod("PrebuildAppearance",
    BindingFlags.Instance|BindingFlags.NonPublic)
    .Invoke(page,null);
   Check(sections[0].Bounds==libraryBounds
    &&stacks[0].Height==libraryHeight,
    "prebuild keeps current section bounds/height "
    +sections[0].Bounds+" vs "+libraryBounds);
   Check(stacks[1]!=null&&stacks[1].Height>200
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "prebuilt appearance content complete height="
    +(stacks[1]==null?0:stacks[1].Height));
   Check(sections[1].IsHandleCreated
    &&stacks[1].IsHandleCreated,
    "prebuilt appearance handles created before click");
   Check(!sections[1].Visible&&sections[0].Visible,
    "prebuild leaves library visible, appearance hidden");
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height>200
    &&ContentBottom(stacks[1])<=stacks[1].Height+2,
    "appearance complete on first click after prebuild");
   show.Invoke(page,new object[]{0});
   Check(stacks[0].Height>200
    &&ContentBottom(stacks[0])<=stacks[0].Height+2,
    "library complete after appearance round trip height="
    +stacks[0].Height);
  }

  /* ④ 筛选行优先呈现（预览分隔旧呈现闪白边/消失）：
     树 0 layout，1 filterRow，2 筛选下拉（bounds 未变
     待绘=priority），3 topSplit，4 rows，5 detail。
     祖先条带先行，筛选下拉紧随其后、远在 rows/detail
     之前，不再排逆前序最后等系统白边先露。 */
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);
  var parents=new[]{-1,0,1,0,3,3};
  var selected=new[]{true,true,true,true,true,true};
  var priority=new[]{false,false,true,false,false,false};
  var order=(int[])splitterType.GetMethod("PresentOrder",
   BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(int[]),typeof(bool[]),typeof(bool[])},null)
   .Invoke(null,new object[]{parents,selected,priority});
  Check(order[0]==0&&Array.IndexOf(order,2)<Array.IndexOf(order,4)
   &&Array.IndexOf(order,2)<Array.IndexOf(order,5),
   "filter row presents right after ancestor strips: "
   +string.Join(",",order));
  Check(Array.IndexOf(order,5)<Array.IndexOf(order,4),
   "detail still presents before rows (local.44 order kept)");
  var plain=(int[])splitterType.GetMethod("PresentOrder",
   BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(int[]),typeof(bool[])},null)
   .Invoke(null,new object[]{parents,selected});
  Check(plain.Length==6&&plain[0]==0,
   "present order without priority unchanged");

  /* ⑤ 替代料去换行（Sato 定）：替代料不拆续行单行
     截断，参数/库存保持续行换行；单行化压平显式换行。 */
  var wrapType=a.GetType("LibrarySearch.DetailTableWrap",true);
  var shouldWrap=wrapType.GetMethod("ShouldWrap",
   BindingFlags.Static|BindingFlags.NonPublic);
  Check(!(bool)shouldWrap.Invoke(null,new object[]{true}),
   "alternative table does not wrap");
  Check((bool)shouldWrap.Invoke(null,new object[]{false}),
   "spec/stock tables keep wrapping");
  var single=(string)wrapType.GetMethod("SingleLine",
   BindingFlags.Static|BindingFlags.NonPublic)
   .Invoke(null,new object[]{"Through\r\nHole-3P,\n9.5x4.9mm"});
  Check(single=="Through Hole-3P, 9.5x4.9mm",
   "alternative cell flattened to one line: "+single);

  Console.WriteLine("Local47Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

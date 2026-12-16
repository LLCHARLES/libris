using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.42 Sato 实测 local.41：向左拖（列表变窄、详情变宽）
// 没有白色，向右拖（列表变宽、详情变窄）有白色拖尾、详情
// 内容横向涂抹。根因：①缩重绘只看尺寸，详情变窄时固定
// 尺寸控件（80px 标签列、72px Designator 框、页签按钮、
// 分隔条本身）只移位被排除，旧像素靠父容器擦除；②受影响
// 根 topSplit 尺寸恒不变被排除，移位条带无人刷背景；
// ③呈现前序遍历，列表先画、详情后画，解锁后呈现期详情
// 旧像素暴露最久。修法：bounds 变即重绘+父容器一并重绘+
// 根恒重绘，呈现逆前序（详情先、祖先背景收尾填露边）。
// Sato 精确定位主症状：深色主题拖动时筛选行整排框闪白
// （下拉/有库存/排序/清除白底黑字，停手恢复）。修法：
// 锁定根扩到 layout 含筛选行、待绘区控件同帧呈现、
// ThemedComboBox 擦除恒主题色、原生控件跳过双缓冲。
// 本测试验纯函数：bounds 判据、重绘选择、呈现顺序、
// 原生控件双缓冲跳过判据。
class Local42Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Call(Type type,string name,params object[] args){
  var method=type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(method==null)throw new Exception("missing "+type.Name+"."+name);
  return method.Invoke(null,args);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);

  /* ① bounds 判据：只移位（向右拖固定尺寸控件）也要重绘 */
  Check((bool)Call(splitter,"NeedsRepaintBounds",true,
   new Rectangle(100,0,80,22),new Rectangle(140,0,80,22)),
   "moved-only control (drag right, fixed size) repaints");
  Check((bool)Call(splitter,"NeedsRepaintBounds",true,
   new Rectangle(100,0,300,22),new Rectangle(140,0,260,22)),
   "shrunk control (detail narrows) repaints");
  Check((bool)Call(splitter,"NeedsRepaintBounds",true,
   new Rectangle(100,0,260,22),new Rectangle(60,0,300,22)),
   "widened control (drag left) repaints");
  Check(!(bool)Call(splitter,"NeedsRepaintBounds",true,
   new Rectangle(100,0,80,22),new Rectangle(100,0,80,22)),
   "unchanged bounds skip repaint");
  Check((bool)Call(splitter,"NeedsRepaintBounds",false,
   Rectangle.Empty,new Rectangle(0,0,80,22)),
   "new control repaints");

  /* ② 重绘选择（local.44 口径）：尺寸变控件自绘+bounds 变
     控件的父容器擦旧位+根，未变兄弟不选；只移位标签不
     自绘（表面 blit），父容器 basicGrid 擦旧位条带。
     树：0 根 topSplit，1 viewport，2 rows，3 detailPanel，
     4 basicGrid，5 标签（只移位）。向右拖：rows/detailPanel/
     basicGrid/标签 bounds 变，viewport 变，根不变。 */
  var changed=new[]{false,true,true,true,true,true};
  var selfChanged=new[]{false,true,true,true,true,false};
  var parents=new[]{-1,0,1,0,3,4};
  var selected=(bool[])Call(splitter,"RepaintSelection",
   changed,selfChanged,parents);
  Check(selected[0],"root always repaints (gap strip background)");
  Check(!selected[5]&&selected[4],
   "moved-only label skips self repaint, parent erases strip");
  Check(selected[1]&&selected[2]&&selected[3],"changed subtrees repaint");
  var idle=(bool[])Call(splitter,"RepaintSelection",
   new[]{false,false,false},new[]{false,false,false},new[]{-1,0,0});
  Check(idle[0]&&!idle[1]&&!idle[2],"idle frame only root repaints");
  var orphan=(bool[])Call(splitter,"RepaintSelection",
   new[]{false,true},new[]{false,true},new[]{-1,-1});
  Check(orphan[0]&&orphan[1],"parentless changed control still selected");

  /* ③ 呈现顺序（local.44 两段式）：祖先背景条带先行填
     露边，内容逆前序、详情先于列表。 */
  var order=(int[])Call(splitter,"PresentOrder",parents,
   new[]{true,true,true,true,true,true});
  Check(order.Length==6&&order[0]==0,
   "ancestor strip backgrounds present first");
  Check(Array.IndexOf(order,5)<Array.IndexOf(order,2),
   "detail label presents before results rows");
  Check(Array.IndexOf(order,4)<Array.IndexOf(order,5),
   "parent strip background presents before moved child");
  Check(Array.IndexOf(order,3)<Array.IndexOf(order,2),
   "detail panel strip presents before results rows");
  var empty=(int[])Call(splitter,"PresentOrder",
   new int[0],new bool[0]);
  Check(empty.Length==0,"empty present order");

  /* ④ 原生控件跳过双缓冲（筛选行闪白修法），自绘控件保留 */
  var results=a.GetType("LibrarySearch.InlineModelResults",true);
  Check((bool)Call(results,"SkipDoubleBuffering","LibrarySearch.ThemedComboBox"),
   "themed combo skips double buffering");
  Check((bool)Call(results,"SkipDoubleBuffering","System.Windows.Forms.CheckBox"),
   "stock checkbox skips double buffering");
  Check((bool)Call(results,"SkipDoubleBuffering","System.Windows.Forms.TextBox"),
   "textbox skips double buffering");
  Check(!(bool)Call(results,"SkipDoubleBuffering","LibrarySearch.PanelButton"),
   "owner-drawn button keeps double buffering");
  Check(!(bool)Call(results,"SkipDoubleBuffering","System.Windows.Forms.TableLayoutPanel"),
   "container keeps double buffering");
  Check(!(bool)Call(results,"SkipDoubleBuffering",(string)null),
   "null type name does not skip");

  /* ⑤ 设置重设计：四分区常驻、无搜索工具栏、开关读写、
     主题点选即时回调、符号外观即时回调。 */
  UiTheme appliedTheme=null;SymbolAppearance appliedStyle=null;
  var commands=new Dictionary<string,Action>();
  foreach(string key in new[]{"changeRoot","openRoot","reload","repairUnified",
   "adoptUnified","adoptProjectUnified","chooseLocal","scanLocal",
   "checkUpdate","website","help","onlineHelp","notice","feedback",
   "feedbackPage","about"})commands[key]=()=>{};
  var pageType=a.GetType("LibrarySearch.SettingsPage",true);
  using(var page=(Control)Activator.CreateInstance(pageType,
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
   new object[]{"C:\\LibrarySearch","",null,null,null,true,false,commands,
    true,true,new UiTheme(),null,
    (Action<UiTheme>)(theme=>appliedTheme=theme),
    (Action<SymbolAppearance>)(style=>appliedStyle=style)},null)){
   page.Size=new Size(480,700);
   /* local.44 分区懒建：先逐个进入四分区再清点控件。 */
   for(int i=0;i<4;i++)pageType.GetMethod("ShowSection").Invoke(page,new object[]{i});
   var all=new List<Control>();
   Action<Control> walk=null;
   walk=control=>{all.Add(control);
    foreach(Control child in control.Controls)walk(child);};
   walk(page);
   Check(!all.Any(c=>c.Text!=null&&c.Text.Contains("搜索工具栏")),
    "settings has no toolbar group");
   Check(all.Count(c=>c.GetType().Name=="ToggleSwitch")>=8,
    "settings switches present");
   Check((bool)pageType.GetProperty("Automatic").GetValue(page,null)
    &&!(bool)pageType.GetProperty("IncludeBeta").GetValue(page,null)
    &&(bool)pageType.GetProperty("Download3dByDefault").GetValue(page,null)
    &&(bool)pageType.GetProperty("AutoAdoptEdits").GetValue(page,null),
    "settings switch values read back");
   var presetField=pageType.GetField("presetButtons",
    BindingFlags.Instance|BindingFlags.NonPublic);
   var presets=(Array)presetField.GetValue(page);
   var click=typeof(Control).GetMethod("OnClick",
    BindingFlags.Instance|BindingFlags.NonPublic);
   click.Invoke(presets.GetValue(1),new object[]{EventArgs.Empty});
   Check(appliedTheme!=null&&appliedTheme.Preset=="浅灰",
    "theme preset click applies immediately");
   var nameSizeField=pageType.GetField("nameSize",
    BindingFlags.Instance|BindingFlags.NonPublic);
   ((NumericUpDown)nameSizeField.GetValue(page)).Value=9;
   Check(appliedStyle!=null&&appliedStyle.Mode=="Custom"
    &&appliedStyle.PinNameSize==9,
    "appearance edit applies immediately as custom");
  }

  Console.WriteLine("Local42Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.44 Sato 实测两项：
// ①外观页颜色行最右边「选择…」浅色整排空白看不见字
//   （ThemeColorField/ColorField 原生 Button，Text/ForeColor/
//   FlatStyle 都写了、StyleTree 也设 TextPrimary，AD 宿主里
//   仍不可见；同页自绘 PanelButton「恢复默认」清晰可见）。
//   修法：两处 pick 换自绘 PanelButton Kind=Command。
// ②外观页打开/进入很慢。根因：SettingsPage 构造时四分区
//   全建（外观上百控件）+ InstalledFontCollection 枚举全部
//   字体 + 嵌套 AutoSize TableLayout 无 SuspendLayout 每加
//   一行全树重测；符号预览/预设迷你预览绘制只有几十个
//   GDI 操作，不是瓶颈。修法：分区首次进入才建、构建期
//   SuspendLayout、字体枚举延后到下拉首次打开、说明文字
//   Resize 度量加宽度缓存，布局与效果图不变。
// ③向右拖浅色详情整块涂抹（视频帧证据）。42→43 拖动
//   代码未改、非回归；local.42 逆前序把祖先背景条带排
//   最后，解锁后呈现期露边一直是旧像素。修法：祖先
//   条带先行、内容逆前序；只移位控件不自绘缩呈现。
class Local44Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static List<Control> All(Control root){
  var all=new List<Control>();
  Action<Control> walk=null;
  walk=control=>{all.Add(control);
   foreach(Control child in control.Controls)walk(child);};
  walk(root);
  return all;
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;

  /* ① 两类颜色字段的 pick 是自绘 PanelButton */
  foreach(string typeName in new[]{"ThemeColorField","ColorField"}){
   var type=a.GetType("LibrarySearch."+typeName,true);
   using(var field=(Control)Activator.CreateInstance(type,
    BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
    null,null,null)){
    var all=All(field);
    var pick=all.FirstOrDefault(c=>c.GetType().Name=="PanelButton"
     &&c.Text=="选择…");
    Check(pick!=null,typeName+" pick is PanelButton 选择…");
    Check(pick.Enabled,typeName+" pick enabled");
    var kind=pick.GetType().GetProperty("Kind").GetValue(pick,null);
    Check(Convert.ToString(kind)=="Command",
     typeName+" pick Kind=Command");
    Check(!all.Any(c=>c is Button),
     typeName+" has no native Button");
    /* local.45 扁平化：Dock=Fill 改显式 Bounds，
       几何与原列宽+Margin 逐像素一致。 */
    Check(pick.Dock==DockStyle.None
     &&pick.Bounds==new Rectangle(122,2,64,26),
     typeName+" pick explicit bounds (local.45)");
   }
  }

  /* ① 深浅两主题 PanelButton(Command) 文字/底色对比度：
     自绘前景 Ink=TextPrimary、底 Header，纯判据。 */
  foreach(string preset in new[]{"深灰","浅灰"}){
   var palette=ThemePalette.Derive(UiTheme.FromPreset(preset));
   double ratio=ThemePalette.ContrastRatio(
    palette.TextPrimary,palette.Header);
   Check(ratio>4.5,preset+" pick text contrast "+ratio.ToString("0.0"));
  }

  /* ② 分区懒建：构造只建库目录，外观等首次进入才建；
     字体框构造期不枚举全部字体。 */
  var pageType=a.GetType("LibrarySearch.SettingsPage",true);
  var commands=new Dictionary<string,Action>();
  foreach(string key in new[]{"changeRoot","openRoot","reload","repairUnified",
   "adoptUnified","adoptProjectUnified","chooseLocal","scanLocal",
   "checkUpdate","website","help","onlineHelp","notice","feedback",
   "feedbackPage","about"})commands[key]=()=>{};
  using(var page=(Control)Activator.CreateInstance(pageType,
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
   new object[]{"C:\\LibrarySearch","",null,null,null,true,false,commands,
    true,true,new UiTheme(),null,null,null},null)){
   page.Size=new Size(480,700);
   var built=pageType.GetMethod("SectionBuilt",
    BindingFlags.Instance|BindingFlags.NonPublic);
   Check((bool)built.Invoke(page,new object[]{0}),
    "library section built at construction");
   Check(!(bool)built.Invoke(page,new object[]{1})
    &&!(bool)built.Invoke(page,new object[]{2})
    &&!(bool)built.Invoke(page,new object[]{3}),
    "appearance/update/help not built at construction");
   Check(!All(page).Any(c=>c.GetType().Name=="ColorField"
    ||c.GetType().Name=="ThemeColorField"),
    "no color fields before entering appearance");
   var show=pageType.GetMethod("ShowSection");
   show.Invoke(page,new object[]{1});
   Check((bool)built.Invoke(page,new object[]{1}),
    "appearance built on first entry");
   var all=All(page);
   Check(all.Count(c=>c.GetType().Name=="ColorField"
    ||c.GetType().Name=="ThemeColorField")==7,
    "seven color fields after entering appearance");
   Check(all.Count(c=>c.GetType().Name=="ThemePresetSwatch")==2,
    "preset swatches after entering appearance");
   var fontField=pageType.GetField("appearanceFont",
    BindingFlags.Instance|BindingFlags.NonPublic);
   var font=(ComboBox)fontField.GetValue(page);
   Check(font.Items.Count<=2,
    "font list not enumerated before dropdown ("+font.Items.Count+")");
   Check(font.SelectedItem!=null,
    "current font still selected before enumeration");
   int controlCount=all.Count;
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(All(page).Count==controlCount,
    "re-entering appearance does not rebuild");
  }

  /* ③ 拖动呈现：祖先条带先行、详情内容先于列表；
     只移位控件不自绘、父容器擦旧位。 */
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  Func<string,object[],object> call=(name,args)=>{
   var method=splitter.GetMethod(name,
    BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
   if(method==null)throw new Exception("missing DragSplitter."+name);
   return method.Invoke(null,args);
  };
  /* 树：0 layout，1 topSplit，2 viewport，3 rows，
     4 detailPanel，5 table，6 标题（尺寸变），7 标签（只移位） */
  var parents=new[]{-1,0,1,2,1,4,5,5};
  var boundsChanged=new[]{false,false,true,true,true,true,true,true};
  var selfChanged=new[]{false,false,true,true,true,true,true,false};
  var selected=(bool[])call("RepaintSelection",
   new object[]{boundsChanged,selfChanged,parents});
  Check(selected[0]&&selected[1],"root and topSplit strips selected");
  Check(!selected[7]&&selected[5],
   "moved-only label skips self, parent strip selected");
  Check(selected[3]&&selected[6],"rows and detail title repaint");
  var order=(int[])call("PresentOrder",
   new object[]{parents,selected});
  Check(order[0]==0&&Array.IndexOf(order,4)<Array.IndexOf(order,6),
   "ancestor strips present before detail content");
  Check(Array.IndexOf(order,6)<Array.IndexOf(order,3),
   "detail content presents before results rows");
  Check(!order.Contains(7),"moved-only label not presented");

  Console.WriteLine("Local44Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

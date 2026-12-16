using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.45 Sato 实测 local.44 两项未修好：
// ①颜色行「选择…」深浅仍整排空白。代码差异证据：
//   pick 与同页可见 PanelButton（恢复默认/自定义/完成）
//   Kind/Enabled/前景 Ink/底 Header/bounds(截图65×26)
//   全同口径，差异只有多套 UserControl+内层
//   TableLayout 且 Dock=Fill、字体 ambient 继承、
//   文本带省略号走 EllipsisCharacter 裁剪、分区不可见
//   时构建。修法逐项去掉：扁平显式 Bounds、显式
//   YaHei 9F、放得下文本不走省略号裁剪、显示整树失效。
// ②外观首次进入仍慢：44 只挂起 section/stack，三层
//   AutoSize 表逐行重测+显示瞬间真实宽度全树布局/建
//   句柄。修法：整树挂起+最终 bounds 一次布局、字体
//   缓存、打开设置后 idle 预建外观。
class Local45Tests {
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
 static int InkPixels(Bitmap bitmap,Rectangle area,bool darkInk){
  int count=0;
  for(int y=area.Top;y<area.Bottom;y++)
   for(int x=area.Left;x<area.Right;x++){
    Color pixel=bitmap.GetPixel(x,y);
    int luminance=(pixel.R*299+pixel.G*587+pixel.B*114)/1000;
    if(darkInk?luminance<100:luminance>180)count++;
   }
  return count;
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var panelTheme=a.GetType("LibrarySearch.PanelTheme",true);
  var apply=panelTheme.GetMethod("Apply",
   BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);

  /* ① 两类颜色字段扁平化：无内层 TableLayout，pick
     显式 bounds/字体，几何与原列宽逐像素一致。 */
  foreach(string typeName in new[]{"ThemeColorField","ColorField"}){
   var type=a.GetType("LibrarySearch."+typeName,true);
   using(var field=(Control)Activator.CreateInstance(type,
    BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
    null,null,null)){
    var all=All(field);
    Check(!all.Any(c=>c is TableLayoutPanel),
     typeName+" has no inner TableLayoutPanel");
    var pick=all.FirstOrDefault(c=>c.GetType().Name=="PanelButton"
     &&c.Text=="选择…");
    Check(pick!=null,typeName+" pick is PanelButton 选择…");
    Check(pick.Bounds==new Rectangle(122,2,64,26),
     typeName+" pick bounds 122,2,64,26 actual "+pick.Bounds);
    Check(pick.Dock==DockStyle.None,
     typeName+" pick not Dock Fill");
    Check(pick.Font.FontFamily.Name=="Microsoft YaHei UI"
     &&Math.Abs(pick.Font.Size-9F)<0.01F,
     typeName+" pick explicit YaHei 9F actual "+pick.Font);
    Check(pick.Parent==field,
     typeName+" pick direct child of field");
    var input=all.FirstOrDefault(c=>c is TextBox);
    Check(input!=null&&input.Bounds==new Rectangle(34,3,80,24),
     typeName+" hex bounds unchanged");
   }
  }

  /* ① 真实渲染：深浅两主题把颜色字段画到位图，
     pick 内区必须有文字墨迹像素（不是只查属性）。 */
  foreach(string preset in new[]{"浅灰","深灰"}){
   apply.Invoke(null,new object[]{
    ThemePalette.Derive(UiTheme.FromPreset(preset))});
   var type=a.GetType("LibrarySearch.ColorField",true);
   using(var field=(Control)Activator.CreateInstance(type,
    BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
    null,null,null)){
    field.Size=new Size(190,30);
    using(var bitmap=new Bitmap(190,30)){
     field.DrawToBitmap(bitmap,new Rectangle(0,0,190,30));
     int ink=InkPixels(bitmap,new Rectangle(128,4,52,22),
      preset=="浅灰");
     Check(ink>20,preset+" pick text pixels rendered ("+ink+")");
    }
   }
  }
  apply.Invoke(null,new object[]{
   ThemePalette.Derive(UiTheme.FromPreset("深灰"))});

  /* ① 放得下判据：选择… 在 56 宽放得下、4 宽放不下。 */
  var smooth=a.GetType("LibrarySearch.SmoothText",true);
  var fits=smooth.GetMethod("FitsWithoutTrimming",
   BindingFlags.Static|BindingFlags.NonPublic);
  var drawCache=a.GetType("LibrarySearch.DrawCache",true);
  var uiFont=(Font)drawCache.GetMethod("UiFont",
   BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)
   .Invoke(null,null);
  Check((bool)fits.Invoke(null,new object[]{"选择…",uiFont,56}),
   "选择… fits 56px without trimming");
  Check(!(bool)fits.Invoke(null,new object[]{"选择…",uiFont,4}),
   "选择… does not fit 4px");

  /* ② idle 预建：构造只建库目录，PrebuildAppearance
     后外观已建且不重复建；字体缓存同实例。 */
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
   Check(!(bool)built.Invoke(page,new object[]{1}),
    "appearance not built at construction");
   pageType.GetMethod("PrebuildAppearance",
    BindingFlags.Instance|BindingFlags.NonPublic).Invoke(page,null);
   Check((bool)built.Invoke(page,new object[]{1}),
    "appearance prebuilt idle");
   int controlCount=All(page).Count;
   Check(All(page).Count(c=>c.GetType().Name=="ColorField"
    ||c.GetType().Name=="ThemeColorField")==7,
    "seven color fields after prebuild");
   var show=pageType.GetMethod("ShowSection");
   show.Invoke(page,new object[]{1});
   Check(All(page).Count==controlCount,
    "entering prebuilt appearance does not rebuild");
   var picks=All(page).Where(c=>c.GetType().Name=="PanelButton"
    &&c.Text=="选择…").ToList();
   Check(picks.Count==7&&picks.All(p=>p.Bounds.Width==64
    &&p.Bounds.Height==26&&p.Visible),
    "all seven picks 64x26 visible after entry");
  }
  var labelFont=pageType.GetMethod("LabelFont",
   BindingFlags.Static|BindingFlags.NonPublic);
  Check(object.ReferenceEquals(
   labelFont.Invoke(null,new object[]{9.5F,false}),
   labelFont.Invoke(null,new object[]{9.5F,false})),
   "label font cached shared instance");

  Console.WriteLine("Local45Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

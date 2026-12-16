using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.43 Sato 实测 local.42 设置与效果图不一致五项：
// ①符号预览不完整（200 高框固定 170 主体+65 偏移出框）；
// ②行间无分隔线；③选中态不加粗强调；④整页同一
// Surface 白茫茫；⑤颜色行「选择…」看不见、hex 截断、
// 调色板色块排。按效果图 ui-mockup-settings.html 修：
// 预览缩放适配、卡片+发丝分隔线、选中加粗+香槟黄
// 指示/描边、页面 Background/卡片 Card 分层、颜色行
// 色片+定宽 hex+选择…。本测试验纯判据与控件齐全。
class Local43Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Call(Type type,string name,params object[] args){
  var method=type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(method==null)throw new Exception("missing "+type.Name+"."+name);
  return method.Invoke(null,args);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;

  /* ① 预览适配：200 高框主体完整在框内，位号/型号行
     也不出框；窄宽与 330 高同样完整。 */
  var preview=a.GetType("LibrarySearch.AppearancePreview",true);
  foreach(var size in new[]{new Size(320,200),new Size(260,200),
   new Size(480,200),new Size(320,330),new Size(240,160)}){
   var body=(Rectangle)Call(preview,"PreviewBodyRect",size.Width,size.Height);
   float scale=(float)Call(preview,"PreviewScale",size.Width,size.Height);
   Check(body.Top-24*scale>=0&&body.Bottom+28*scale<=size.Height+1
    &&body.Left-43*scale>=0&&body.Right+43*scale<=size.Width+1,
    "preview fits "+size.Width+"x"+size.Height+" body="+body);
  }

  /* ② 行分隔判据：首行无线、非首行有线 */
  var pageType=a.GetType("LibrarySearch.SettingsPage",true);
  Check(!(bool)Call(pageType,"RowNeedsDivider",0),"first card row no divider");
  Check((bool)Call(pageType,"RowNeedsDivider",1),"second card row divider");
  Check((bool)Call(pageType,"RowNeedsDivider",5),"later card row divider");

  /* ③ 选中加粗判据：导航/分段/预设 */
  var nav=a.GetType("LibrarySearch.SettingsNavButton",true);
  Check((bool)Call(nav,"NavBold",true)&&!(bool)Call(nav,"NavBold",false),
   "nav bold only when active");
  var seg=a.GetType("LibrarySearch.SegmentedControl",true);
  Check((bool)Call(seg,"SegmentBold",1,1)&&!(bool)Call(seg,"SegmentBold",0,1),
   "segment bold only when selected");
  var swatch=a.GetType("LibrarySearch.ThemePresetSwatch",true);
  Check((bool)Call(swatch,"SwatchEmphasized",true)
   &&!(bool)Call(swatch,"SwatchEmphasized",false),
   "swatch emphasized only when selected");

  /* ④ 分层色：深浅两主题 Card 与 Background 不同、
     Card 比 Background 亮 */
  foreach(string preset in new[]{"深灰","浅灰"}){
   var palette=ThemePalette.Derive(UiTheme.FromPreset(preset));
   Check(palette.Card!=palette.Background
    &&ThemePalette.RelativeLuminance(palette.Card)
     >ThemePalette.RelativeLuminance(palette.Background),
    preset+" card lighter than page background");
  }

  /* ⑤ 颜色行控件齐全：色片+hex+选择…，无调色板排；
     设置页卡片/分隔线/预设色块齐全，功能语义不变 */
  UiTheme appliedTheme=null;SymbolAppearance appliedStyle=null;
  var commands=new Dictionary<string,Action>();
  foreach(string key in new[]{"changeRoot","openRoot","reload","repairUnified",
   "adoptUnified","adoptProjectUnified","chooseLocal","scanLocal",
   "checkUpdate","website","help","onlineHelp","notice","feedback",
   "feedbackPage","about"})commands[key]=()=>{};
  using(var page=(Control)Activator.CreateInstance(pageType,
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
   new object[]{"C:\\LibrarySearch","",null,null,null,true,false,commands,
    true,true,new UiTheme(),null,
    (Action<UiTheme>)(theme=>appliedTheme=theme),
    (Action<SymbolAppearance>)(style=>appliedStyle=style)},null)){
   page.Size=new Size(480,700);
   /* local.44 分区懒建：先逐个进入四分区再清点控件。 */
   for(int i=0;i<4;i++)
    pageType.GetMethod("ShowSection").Invoke(page,new object[]{i});
   var all=new List<Control>();
   Action<Control> walk=null;
   walk=control=>{all.Add(control);
    foreach(Control child in control.Controls)walk(child);};
   walk(page);
   Check(all.Count(c=>c.GetType().Name=="SettingsCard")>=8,
    "settings group cards present");
   Check(all.Count(c=>c.GetType().Name=="Panel"&&c.Height==1)>=10,
    "card row dividers present");
   Check(all.Count(c=>c.GetType().Name=="ThemePresetSwatch")==2,
    "theme preset swatches with mini preview");
   Check(all.Count(c=>c.GetType().Name=="SettingsNavButton")==4,
    "settings nav buttons present");
   var colorFields=all.Where(c=>c.GetType().Name=="ColorField"
    ||c.GetType().Name=="ThemeColorField").ToList();
   Check(colorFields.Count==7,"seven color fields (2 theme + 5 symbol)");
   foreach(var field in colorFields){
    var texts=new List<Control>();
    Action<Control> collect=null;
    collect=control=>{texts.Add(control);
     foreach(Control child in control.Controls)collect(child);};
    collect(field);
    /* local.44：pick 已换自绘 PanelButton（非原生 Button）。 */
    Check(texts.Any(c=>c.GetType().Name=="PanelButton"&&c.Text=="选择…"),
     field.GetType().Name+" has pick PanelButton");
    Check(!texts.Any(c=>c is Button),
     field.GetType().Name+" has no native Button");
    Check(!texts.Any(c=>c is FlowLayoutPanel),
     field.GetType().Name+" has no palette row");
    var hex=texts.OfType<TextBox>().FirstOrDefault();
    Check(hex!=null&&hex.Width>=70&&hex.MaxLength==7,
     field.GetType().Name+" hex fixed width fits 7 chars");
   }
   Check(!all.Any(c=>c.Text!=null&&c.Text.Contains("搜索工具栏")),
    "settings still has no toolbar group");
   var presetField=pageType.GetField("presetButtons",
    BindingFlags.Instance|BindingFlags.NonPublic);
   var presets=(Array)presetField.GetValue(page);
   var click=typeof(Control).GetMethod("OnClick",
    BindingFlags.Instance|BindingFlags.NonPublic);
   click.Invoke(presets.GetValue(1),new object[]{EventArgs.Empty});
   Check(appliedTheme!=null&&appliedTheme.Preset=="浅灰",
    "theme preset click still applies immediately");
   var nameSizeField=pageType.GetField("nameSize",
    BindingFlags.Instance|BindingFlags.NonPublic);
   ((NumericUpDown)nameSizeField.GetValue(page)).Value=9;
   Check(appliedStyle!=null&&appliedStyle.Mode=="Custom"
    &&appliedStyle.PinNameSize==9,
    "appearance edit still applies immediately as custom");
  }

  Console.WriteLine("Local43Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

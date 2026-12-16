using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;
using LibrarySearch;
using LibrarySearch.Serialization;

// local.34 第二组纯逻辑回归：大抓手仅预览分隔（local.20 口径
// 点径 3/7、间距 7/11、圆径 13/19），其余四条小抓手不变
// （点径 3/4.5、圆径<=7）；页码徽标 28x28 圆 + 两位数胶囊
// max(28,文本宽+10)、文本压成 1/4；帧合并 Apply 未变守卫与
// WebView2 排除识别。拖动残影/实时布局的视觉结果只能实机验，
// 这里只钉几何与守卫口径。不显示窗体，Headless 可跑。
// 第三组：ModifyPlaced 先清旧详情再打开库（未初始化面板注入
// 字段的行为断言）+ 在线搜索历史清洗/置顶/持久化口径；历史
// 菜单弹出与锚点只能实机验。
class Local34Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  var dots=splitter.GetMethod("GripDots",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(bool),typeof(int),typeof(int),typeof(bool),typeof(bool)},null);
  var circle=splitter.GetMethod("GripCircle",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(bool),typeof(int),typeof(int),typeof(bool),typeof(bool)},null);
  Check(dots!=null&&circle!=null,"large-grip overloads exist");

  // 大抓手（预览条 400x20 横分隔）：常态点径 3 间距 7，hot 点径 7 间距 11。
  var largeNormal=(RectangleF[])dots.Invoke(null,new object[]{false,400,20,false,true});
  var largeHot=(RectangleF[])dots.Invoke(null,new object[]{false,400,20,true,true});
  Check(largeNormal[1].Width==3F&&largeNormal[2].X-largeNormal[0].X==14F,"large grip normal 3px spread 7px");
  Check(largeHot[1].Width==7F&&largeHot[2].X-largeHot[0].X==22F,"large grip hot 7px spread 11px");
  // 大抓手圆径 13/19，正圆居中且不超出 20px 条高。
  var largeCircleNormal=(RectangleF)circle.Invoke(null,new object[]{false,400,20,false,true});
  var largeCircleHot=(RectangleF)circle.Invoke(null,new object[]{false,400,20,true,true});
  Check(largeCircleNormal.Width==13F&&largeCircleNormal.Width==largeCircleNormal.Height,"large grip circle normal 13px round");
  Check(largeCircleHot.Width==19F&&largeCircleHot.Width==largeCircleHot.Height,"large grip circle hot 19px round");
  Check(largeCircleHot.Y>=0&&largeCircleHot.Bottom<=20,"large grip circle inside 20px bar");

  // 小抓手（其余四条 8px 分隔）口径不变：点径 3/4.5，圆径<=7。
  var smallNormal=(RectangleF[])dots.Invoke(null,new object[]{true,8,200,false,false});
  var smallHot=(RectangleF[])dots.Invoke(null,new object[]{true,8,200,true,false});
  Check(smallNormal[1].Width==3F&&smallHot[1].Width==4.5F,"small grip dots 3/4.5px unchanged");
  Check(smallHot[2].Y-smallHot[0].Y==22F,"small grip hot spread 11px");
  var smallCircle=(RectangleF)circle.Invoke(null,new object[]{true,8,200,true,false});
  Check(smallCircle.Width<=7F&&smallCircle.Width==smallCircle.Height,"small grip circle <=7px round");

  // LargeGrip 默认关（只有预览分隔显式置 true）。
  using(var control=(System.Windows.Forms.Control)Activator.CreateInstance(splitter)){
   var largeGrip=splitter.GetField("LargeGrip");
   Check(largeGrip!=null&&!(bool)largeGrip.GetValue(control),"LargeGrip defaults false");
   largeGrip.SetValue(control,true);
   Check((bool)largeGrip.GetValue(control),"LargeGrip settable");
  }

  // 页码徽标：28x28 圆右上角；文本宽溢出走胶囊 max(28,宽+10)。
  var image=a.GetType("LibrarySearch.DetailImageBox",true);
  var img=new Rectangle(0,0,300,200);
  var badge=(Rectangle)image.GetMethod("CountBadgeRect",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(Rectangle)},null).Invoke(null,new object[]{img});
  Check(badge.Width==28&&badge.Height==28&&badge.Top==8&&badge.Right==300-8,"count badge 28x28 circle top-right");
  var badgeWide=(Rectangle)image.GetMethod("CountBadgeRect",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(Rectangle),typeof(int)},null).Invoke(null,new object[]{img,40});
  Check(badgeWide.Width==50&&badgeWide.Height==28&&badgeWide.Right==300-8,"count badge capsule max(28,text+10) right-anchored");
  var badgeWidth=image.GetMethod("BadgeWidth",BindingFlags.Static|BindingFlags.NonPublic);
  Check((int)badgeWidth.Invoke(null,new object[]{10})==28,"badge width floor 28");
  Check((int)badgeWidth.Invoke(null,new object[]{30})==40,"badge width text+10");
  var compact=image.GetMethod("CompactCountText",BindingFlags.Static|BindingFlags.NonPublic);
  Check((string)compact.Invoke(null,new object[]{"1 / 4"})=="1/4","count text compact 1/4");
  Check((string)compact.Invoke(null,new object[]{"12 / 34"})=="12/34","count text compact two-digit");
  Check((string)compact.Invoke(null,new object[]{null})=="" ,"count text compact null empty");
  var layoutWidth=image.GetMethod("BadgeLayoutTextWidth",BindingFlags.Static|BindingFlags.NonPublic);
  Check((int)layoutWidth.Invoke(null,new object[]{"1/4",19})==0,"single-digit badge stays 28 circle");
  Check((int)layoutWidth.Invoke(null,new object[]{"12/34",34})==34,"two-digit badge capsule by text width");

  // 帧合并 Apply 未变守卫：同值不 flush，force（终值）必 flush。
  var shouldFlush=splitter.GetMethod("ShouldFlush",BindingFlags.Static|BindingFlags.NonPublic);
  Check(!(bool)shouldFlush.Invoke(null,new object[]{42F,42F,false}),"flush guard skips unchanged");
  Check((bool)shouldFlush.Invoke(null,new object[]{43F,42F,false}),"flush guard passes changed");
  Check((bool)shouldFlush.Invoke(null,new object[]{42F,42F,true}),"flush guard force passes final");
  Check((bool)shouldFlush.Invoke(null,new object[]{42F,float.NaN,false}),"flush guard first frame passes");

  // WebView2 子树排除识别：只认真正的 WebView2 类型名。
  var isWebView=splitter.GetMethod("IsWebViewTypeName",BindingFlags.Static|BindingFlags.NonPublic);
  Check((bool)isWebView.Invoke(null,new object[]{"Microsoft.Web.WebView2.WinForms.WebView2"}),"webview2 type excluded from sync update");
  Check(!(bool)isWebView.Invoke(null,new object[]{"LibrarySearch.WebPreviewPane"}),"web preview container not excluded");
  Check(!(bool)isWebView.Invoke(null,new object[]{null}),"null type name not excluded");

  // 拖动全局标志默认关（滚动条直画/FitColumns 延后靠它）。
  var anyDragging=splitter.GetField("AnyDragging",BindingFlags.Static|BindingFlags.NonPublic);
  Check(anyDragging!=null&&!(bool)anyDragging.GetValue(null),"AnyDragging defaults false");

  // ---- 第三组：搜索历史纯逻辑 ----
  Check(new UserSettings().SearchHistory!=null&&new UserSettings().SearchHistory.Length==0,"search history defaults empty");
  Check(UserSettings.NormalizeSearchHistory(null).Length==0,"normalize null history empty");
  var cleaned=UserSettings.NormalizeSearchHistory(new[]{null,"","  ","  TP4057 ","tp4057","ESP32\u0001S3",new string('x',101),new string('y',100)});
  Check(cleaned.Length==2&&cleaned[0]=="TP4057"&&cleaned[1].Length==100,"normalize trims drops empty/control/over-100 keeps 100");
  var many=new List<string>();for(int i=0;i<25;i++)many.Add("Q"+i);
  var capped=UserSettings.NormalizeSearchHistory(many);
  Check(capped.Length==20&&capped[0]=="Q0"&&capped[19]=="Q19","normalize caps at 20 newest first");
  var added=UserSettings.AddSearchHistory(new[]{"ESP32","tp4057","STM32"}," TP4057 ");
  Check(added.Length==3&&added[0]=="TP4057"&&added[1]=="ESP32"&&added[2]=="STM32","add moves to top keeping newest spelling");
  Check(UserSettings.AddSearchHistory(null,"C7473159")[0]=="C7473159","add to null history");
  var unchanged=UserSettings.AddSearchHistory(new[]{"ESP32"},"  ");
  Check(unchanged.Length==1&&unchanged[0]=="ESP32","add blank query keeps history");
  Check(UserSettings.AddSearchHistory(new[]{"ESP32"},"a\u0002b").Length==1,"add control-char query keeps history");
  var serializer=new JavaScriptSerializer();
  var legacy=serializer.Deserialize<UserSettings>("{\"LibraryRoot\":\"D:\\\\Parts\"}");
  Check(legacy.SearchHistory!=null&&legacy.SearchHistory.Length==0,"old settings without history default empty");
  var round=serializer.Deserialize<UserSettings>(serializer.Serialize(new UserSettings{SearchHistory=new[]{"TP4057","ESP32"}}));
  Check(round.SearchHistory.Length==2&&round.SearchHistory[0]=="TP4057","search history JSON round trip");

  // ---- 第三组：ModifyPlaced 先清旧详情再打开库 ----
  var panelType=a.GetType("LibrarySearch.LibraryPanel",true);
  foreach(string m in new[]{"RecordSearchHistory","ShowSearchHistory","ApplySearchHistory","ClearSearchHistory"})
   Check(panelType.GetMethod(m,BindingFlags.Instance|BindingFlags.NonPublic)!=null,"history method "+m);
  Check(panelType.GetField("historyButton",BindingFlags.Instance|BindingFlags.NonPublic)!=null
   &&panelType.GetField("historyMenu",BindingFlags.Instance|BindingFlags.NonPublic)!=null,"history button/menu fields");
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  Action<object,string,object> set=(o,n,v)=>o.GetType().GetField(n,flags).SetValue(o,v);
  Func<object,string,object> get=(o,n)=>o.GetType().GetField(n,flags).GetValue(o);
  var panel=(LibraryPanel)FormatterServices.GetUninitializedObject(panelType);
  var record=new LibraryRecord{Code="C123",Kind="Symbol",Name="旧符号"};
  var settings=new UserSettings();
  set(panel,"settings",settings);
  set(panel,"results",new[]{record});set(panel,"downloaded",new LibraryRecord[0]);
  set(panel,"online",new LibraryRecord[0]);set(panel,"local",new LibraryRecord[0]);
  set(panel,"placedCode","C123");set(panel,"placedMode",true);set(panel,"placedCountdown",10);
  var placedTimer=new Timer{Interval=1000};placedTimer.Start();set(panel,"placedTimer",placedTimer);
  set(panel,"list",new ResultList());set(panel,"query",new TextBox());
  set(panel,"source",Activator.CreateInstance(a.GetType("LibrarySearch.SourceTabs",true)));
  set(panel,"modelResults",FormatterServices.GetUninitializedObject(a.GetType("LibrarySearch.InlineModelResults",true)));
  set(panel,"pageHost",FormatterServices.GetUninitializedObject(a.GetType("LibrarySearch.PanelPageHost",true)));
  set(panel,"tips",new ToolTip());set(panel,"progress",new ProgressBar());
  set(panel,"placeholder",new Label());set(panel,"status",new Label());
  foreach(string n in new[]{"description","meta","related","location","notice"})set(panel,n,new Label());
  var nameLabel=new Label{Text="旧详情"};set(panel,"name",nameLabel);
  var buttonType=a.GetType("LibrarySearch.PanelButton",true);
  foreach(string n in new[]{"search","more","place","open","model","cancel","modifyFootprint","placedDone"})
   set(panel,n,Activator.CreateInstance(buttonType));
  var modifySymbol=(Control)Activator.CreateInstance(buttonType);modifySymbol.Visible=true;
  set(panel,"modifySymbol",modifySymbol);
  var filterButtons=Array.CreateInstance(buttonType,3);
  for(int i=0;i<3;i++)filterButtons.SetValue(Activator.CreateInstance(buttonType),i);
  set(panel,"filters",filterButtons);
  set(panel,"kindFilterIcon",Activator.CreateInstance(a.GetType("LibrarySearch.FilterIconButton",true)));
  var historyButton=(Control)Activator.CreateInstance(a.GetType("LibrarySearch.SearchHistoryButton",true));
  set(panel,"historyButton",historyButton);
  set(panel,"loaded",true);
  LibraryRecord opened=null;bool placedAtOpen=true,modifyVisibleAtOpen=true;string nameAtOpen=null;
  panel.OpenRequested+=row=>{opened=row;placedAtOpen=(bool)get(panel,"placedMode");
   modifyVisibleAtOpen=modifySymbol.Visible;nameAtOpen=nameLabel.Text;};
  panelType.GetMethod("ModifyPlaced",flags).Invoke(panel,new object[]{"Symbol"});
  Check(ReferenceEquals(opened,record),"modify placed opens captured record");
  Check(!placedAtOpen&&!(bool)get(panel,"placedMode"),"modify placed exits placed mode before open");
  Check(!modifyVisibleAtOpen&&!modifySymbol.Visible,"modify placed hides placed buttons before open");
  Check(nameAtOpen==""&&nameLabel.Text=="","modify placed clears old detail before open");
  Check(!placedTimer.Enabled,"modify placed stops countdown timer");
  Check(historyButton.Enabled,"history button enabled when canSearch");

  // RecordSearchHistory：置顶保存；保存失败只记日志不抛。
  int saves=0;set(panel,"SaveSettingsOverride",new Action<UserSettings>(value=>saves++));
  panelType.GetMethod("RecordSearchHistory",flags).Invoke(panel,new object[]{" TP4057 "});
  Check(settings.SearchHistory.Length==1&&settings.SearchHistory[0]=="TP4057"&&saves==1,"record history trims and saves");
  set(panel,"SaveSettingsOverride",new Action<UserSettings>(value=>{throw new System.IO.IOException("disk");}));
  panelType.GetMethod("RecordSearchHistory",flags).Invoke(panel,new object[]{"ESP32"});
  Check(settings.SearchHistory[0]=="ESP32"&&settings.SearchHistory.Length==2,"record history save failure does not block");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

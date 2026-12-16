using System;
using System.Drawing;
using System.Reflection;
using LibrarySearch;

// local.17 纯逻辑回归：分隔抓手点（无细线、悬停变大）、滚动条悬停/
// 拖动强调色、产品图左右圆钮+右上页数角标、结果列宽自适应
// （品牌/封装默认可见、型号不独占）。不显示窗体，Headless 可跑。
class Local17Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 [STAThread] static int Main(string[] args){try{
  var assembly=typeof(ModelSearchClient).Assembly;

  // 分隔抓手：三点，常态 3px，悬停 4.5px（小抓手 local.32）且间距拉开，居中。
  var splitterType=assembly.GetType("LibrarySearch.DragSplitter",true);
  var grip=splitterType.GetMethod("GripDots",BindingFlags.Static|BindingFlags.NonPublic);
  var normal=(RectangleF[])grip.Invoke(null,new object[]{true,8,200,false});
  var hot=(RectangleF[])grip.Invoke(null,new object[]{true,8,200,true});
  Check(normal.Length==3&&normal[0].Width==3F,"grip dots normal 3px");
  Check(hot[0].Width==4.5F&&hot[2].Y-hot[0].Y>normal[2].Y-normal[0].Y,"grip dots grow and spread on hover (small grip, local.32)");
  Check(Math.Abs(normal[1].X+normal[1].Width/2F-4F)<0.01F,"grip dots centered in hit area");
  var horizontal=(RectangleF[])grip.Invoke(null,new object[]{false,200,8,true});
  Check(horizontal[2].X-horizontal[0].X==22F,"horizontal grip dots spread 11px apart");

  // 滚动条：悬停/拖动强调色，常态派生灰/弱色；几何保持 local.15/16。
  var barType=assembly.GetType("LibrarySearch.ResultScrollBar",true);
  var thumbColor=barType.GetMethod("ThumbColor",BindingFlags.Static|BindingFlags.NonPublic);
  var arrowColor=barType.GetMethod("ArrowColor",BindingFlags.Static|BindingFlags.NonPublic);
  var themeType=assembly.GetType("LibrarySearch.PanelTheme",true);
  var focus=(Color)themeType.GetProperty("Focus").GetValue(null,null);
  Check((Color)thumbColor.Invoke(null,new object[]{true,false})==focus,"scrollbar thumb accent on hover");
  Check((Color)thumbColor.Invoke(null,new object[]{false,true})==focus,"scrollbar thumb accent while dragging");
  Check((Color)thumbColor.Invoke(null,new object[]{false,false})!=focus,"scrollbar thumb neutral at rest");
  Check((Color)arrowColor.Invoke(null,new object[]{true,false})==focus,"scrollbar arrows accent on hover");
  var thumb=barType.GetMethod("ThumbRect",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(Rectangle),typeof(bool),typeof(int),typeof(int),typeof(int),typeof(int),typeof(bool)},null);
  var thumbNormal=(Rectangle)thumb.Invoke(null,new object[]{new Rectangle(0,0,16,200),false,0,90,10,0,false});
  var thumbHover=(Rectangle)thumb.Invoke(null,new object[]{new Rectangle(0,0,16,200),false,0,90,10,0,true});
  Check(thumbNormal.Width==6&&thumbHover.Width==10&&thumbNormal.Top==14,"thumb geometry unchanged (arrows + hover thicken)");

  // 产品图导航：左右圆钮贴边居中，页数角标右上角。
  var imageType=assembly.GetType("LibrarySearch.DetailImageBox",true);
  var img=new Rectangle(0,0,300,200);
  var prev=(Rectangle)imageType.GetMethod("PrevButtonRect",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{img});
  var next=(Rectangle)imageType.GetMethod("NextButtonRect",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{img});
  var badge=(Rectangle)imageType.GetMethod("CountBadgeRect",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{img});
  Check(prev.X==8&&prev.Width==28&&prev.Y==(200-28)/2,"prev circle left-center");
  Check(next.Right==300-8&&next.Y==prev.Y,"next circle right-center");
  Check(badge.Top==8&&badge.Right==300-8,"count badge top-right");

  // 列宽：总和等于可用宽；品牌/封装保底可见；型号不独占增量。
  var resultsType=assembly.GetType("LibrarySearch.InlineModelResults",true);
  var columnWidths=resultsType.GetMethod("ColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  foreach(int width in new[]{420,560,700,1000}){
   var widths=(int[])columnWidths.Invoke(null,new object[]{width});
   int sum=0;foreach(int w in widths)sum+=w;
   Check(sum==width,"column widths sum to available width "+width);
   Check(widths[1]>=64&&widths[2]>=56,"brand/package visible at width "+width);
  }
  var wide=(int[])columnWidths.Invoke(null,new object[]{700});
  Check(wide[0]<300&&wide[1]>=110&&wide[2]>=95,"model column capped, brand/package generous at 700");
  var narrow=(int[])columnWidths.Invoke(null,new object[]{420});
  Check(narrow[1]>=64&&narrow[2]>=56,"brand/package still visible when narrow");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

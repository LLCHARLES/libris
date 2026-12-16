using System;
using System.Drawing;
using System.Net;
using System.Reflection;
using LibrarySearch;
using LibrarySearch.Serialization;

// local.13 纯逻辑回归：石墨定版色值与旧对迁移、主按钮解耦、
// PanelLayout 新字段、页大小 10、连接上限、拖动 delta、
// 图片箭头方向与导航组锚定、滚动条滑块几何。
// 不显示窗体，可在 Headless 回归里跑。
class Local13Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 static bool Near(float a,float b){return Math.Abs(a-b)<0.01F;}
 static string Hex(Color color){return "#"+color.R.ToString("X2")+color.G.ToString("X2")+color.B.ToString("X2");}
 [STAThread] static int Main(string[] args){try{
  // 石墨定版：深灰 #1E1E20 + 淡香槟黄 #E6D29B；浅灰 #F4F4F1 + #B08D4F
  Check(new UiTheme().Background=="#1E1E20"&&new UiTheme().Accent=="#E6D29B","default graphite pair");
  Check(UiTheme.FromPreset("浅灰").Background=="#F4F4F1"&&UiTheme.FromPreset("浅灰").Accent=="#B08D4F","light preset graphite pair");
  // 旧对迁移：深灰旧对（白强调/淡黄）与浅灰旧对；自定义不动
  var migratedDark=UiTheme.Effective(new UiTheme{Background="#1C1C1E",Accent="#F5E0A8",Preset="深灰"});
  Check(migratedDark.Background=="#1E1E20"&&migratedDark.Accent=="#E6D29B","local.12 dark pair migrates");
  var migratedWhite=UiTheme.Effective(new UiTheme{Background="#1C1C1E",Accent="#F2F2F0",Preset="深灰"});
  Check(migratedWhite.Background=="#1E1E20"&&migratedWhite.Accent=="#E6D29B","local.11 dark pair migrates");
  var migratedLight=UiTheme.Effective(new UiTheme{Background="#F5F5F4",Accent="#1C1C1E",Preset="浅灰"});
  Check(migratedLight.Background=="#F4F4F1"&&migratedLight.Accent=="#B08D4F","legacy light pair migrates");
  Check(UiTheme.Effective(new UiTheme{Background="#202024",Accent="#F5E0A8",Preset="自定义"}).Accent=="#F5E0A8","custom pair untouched");
  Check(UiTheme.Effective(new UiTheme{Background="#1C1C1E",Accent="#A8C8F5",Preset="自定义"}).Background=="#1C1C1E","custom accent keeps background");

  // 派生数值（深）：面板/抬升/悬停/边框/行线/文字/选中
  var dark=ThemePalette.Derive(UiTheme.FromPreset("深灰"));
  Check(Hex(dark.Surface)=="#242426","dark surface #242426 got "+Hex(dark.Surface));
  Check(Hex(dark.SurfaceSecondary)=="#2A2A2C","dark raised #2A2A2C got "+Hex(dark.SurfaceSecondary));
  Check(Hex(dark.SurfaceHover)=="#2F2F31","dark hover #2F2F31 got "+Hex(dark.SurfaceHover));
  Check(Hex(dark.Border)=="#333335","dark border #333335 got "+Hex(dark.Border));
  Check(Hex(dark.RowLine)=="#2A2A2C","dark row line #2A2A2C got "+Hex(dark.RowLine));
  Check(Hex(dark.TextPrimary)=="#ECECE8","dark text #ECECE8 got "+Hex(dark.TextPrimary));
  Check(Hex(dark.AccentSelected)=="#2C2C2E","dark selection #2C2C2E got "+Hex(dark.AccentSelected));
  // 主按钮 = 强调色（local.14 翻转）：淡香槟黄底深字，换强调色跟随
  Check(Hex(dark.PrimaryBackground)=="#E6D29B"&&Hex(dark.PrimaryForeground)=="#1E1E20","dark primary champagne on graphite");
  var darkAltAccent=ThemePalette.Derive("#1E1E20","#7FB069");
  Check(Hex(darkAltAccent.PrimaryBackground)=="#7FB069","primary follows accent");
  Check(darkAltAccent.Accent!=dark.Accent,"accent still drives marker colour");
  // 派生数值（浅）
  var light=ThemePalette.Derive(UiTheme.FromPreset("浅灰"));
  Check(Hex(light.Surface)=="#FAFAF8","light surface #FAFAF8 got "+Hex(light.Surface));
  Check(Hex(light.Border)=="#DDDCD6","light border #DDDCD6 got "+Hex(light.Border));
  Check(Hex(light.RowLine)=="#E7E6E0","light row line #E7E6E0 got "+Hex(light.RowLine));
  Check(Hex(light.TextPrimary)=="#262624","light text #262624 got "+Hex(light.TextPrimary));
  Check(Hex(light.PrimaryBackground)=="#B08D4F"&&Hex(light.PrimaryForeground)=="#1E1E20","light primary champagne-deep");
  Check(ThemePalette.ContrastRatio(dark.Accent,dark.Background)>7,"champagne accent contrast on graphite");
  Check(ThemePalette.ContrastRatio(light.Accent,light.Background)>2.5,"light accent contrast usable");

  // PanelLayout 新字段：默认、旧 settings 缺字段、钳制、三块和约束、Copy
  var layout=PanelLayout.Effective(null);
  Check(Near(layout.DetailResourceHeight,18F)&&Near(layout.PreviewSplitWidth,50F),"resource/split defaults 18/50");
  var serializer=new JavaScriptSerializer();
  var old=serializer.Deserialize<PanelLayout>("{\"DetailWidth\":50,\"PreviewHeight\":40,\"PreviewCollapsed\":false,\"DetailHeaderHeight\":42,\"DetailImageWidth\":54}");
  var migrated=PanelLayout.Effective(old);
  Check(Near(migrated.DetailResourceHeight,18F)&&Near(migrated.PreviewSplitWidth,50F),"old settings without new fields fall back");
  var clamped=PanelLayout.Effective(new PanelLayout{DetailResourceHeight=99F,PreviewSplitWidth=1F});
  Check(Near(clamped.DetailResourceHeight,40F)&&Near(clamped.PreviewSplitWidth,25F),"new layout fields clamped");
  var squeezed=PanelLayout.Effective(new PanelLayout{DetailHeaderHeight=70F,DetailResourceHeight=40F});
  Check(squeezed.DetailHeaderHeight+squeezed.DetailResourceHeight<=85.01F,"header+resource leave tab content room");
  string roundTrip=serializer.Serialize(new PanelLayout{DetailResourceHeight=24F,PreviewSplitWidth=62F});
  var back=PanelLayout.Effective(serializer.Deserialize<PanelLayout>(roundTrip));
  Check(Near(back.DetailResourceHeight,24F)&&Near(back.PreviewSplitWidth,62F),"new layout fields survive round trip");

  // 页大小 20/10（local.14 恢复多页）+ 并行预取连接上限
  Check(ModelSearchClient.PageSize==20&&ModelSearchClient.CodePageSize==10,"page size 20 code 10");
  Check(ModelSearchClient.PageSizeFor("STM32")==20&&ModelSearchClient.PageSizeFor("C7420318")==10,"page size by query kind");
  var ensure=typeof(ModelSearchClient).GetMethod("EnsureConnectionLimit",BindingFlags.Static|BindingFlags.NonPublic);
  ensure.Invoke(null,null);
  Check(ServicePointManager.DefaultConnectionLimit>=8,"default connection limit raised to 8");

  // 拖动 delta：抓取偏移保留（起点原始值与起始值之差不跳变）
  var splitterType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.DragSplitter",true);
  var delta=splitterType.GetMethod("DeltaPercent",BindingFlags.Static|BindingFlags.NonPublic);
  Func<float,float,float,float> deltaPercent=(start,startRaw,current)=>
   (float)delta.Invoke(null,new object[]{start,startRaw,current});
  Check(Near(deltaPercent(42F,45F,45F),42F),"delta keeps grab offset at start");
  Check(Near(deltaPercent(42F,45F,55F),52F),"delta follows movement");
  Check(Near(deltaPercent(42F,45F,35F),32F),"delta follows reverse movement");

  // 图片箭头方向：左箭头尖端在左、右箭头尖端在右
  var imageBoxType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.DetailImageBox",true);
  var arrow=imageBoxType.GetMethod("ArrowPoints",BindingFlags.Static|BindingFlags.NonPublic);
  var rect=new Rectangle(0,0,28,28);
  var leftPoints=(Point[])arrow.Invoke(null,new object[]{rect,true});
  var rightPoints=(Point[])arrow.Invoke(null,new object[]{rect,false});
  Check(leftPoints[1].X<leftPoints[0].X&&leftPoints[1].X<14,"left arrow tip points left");
  Check(rightPoints[1].X>rightPoints[0].X&&rightPoints[1].X>14,"right arrow tip points right");

  // 滚动条滑块几何：竖/横同公式，位置与长度比例
  var barType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ResultScrollBar",true);
  var thumb=barType.GetMethod("ThumbRect",BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(Rectangle),typeof(bool),typeof(int),typeof(int),typeof(int),typeof(int)},null);
  Func<Rectangle,bool,int,int,int,int,Rectangle> thumbRect=(area,horizontal,min,max,page,pos)=>
   (Rectangle)thumb.Invoke(null,new object[]{area,horizontal,min,max,page,pos});
  var vTop=thumbRect(new Rectangle(0,0,16,200),false,0,90,10,0);
  var vBottom=thumbRect(new Rectangle(0,0,16,200),false,0,90,10,90);
  Check(vTop.Top==14&&vTop.Height>=24&&vTop.Width==6,"vertical thumb below top arrow");
  Check(vBottom.Bottom==186,"vertical thumb above bottom arrow");
  var hLeft=thumbRect(new Rectangle(0,0,200,16),true,0,90,10,0);
  var hRight=thumbRect(new Rectangle(0,0,200,16),true,0,90,10,90);
  Check(hLeft.Left==14&&hLeft.Height==6,"horizontal thumb right of left arrow");
  Check(hRight.Right==186,"horizontal thumb left of right arrow");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

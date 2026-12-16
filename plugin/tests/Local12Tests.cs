using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using LibrarySearch;
using LibrarySearch.Serialization;

// local.12 纯逻辑回归：淡黄强调与迁移、PanelLayout 新字段、
// 分隔条双钳制、页大小、替代料解析、图片缓存、工具栏勾选。
// 不显示窗体，可在 Headless 回归里跑。
class Local12Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 static bool Near(float a,float b){return Math.Abs(a-b)<0.01F;}
 [STAThread] static int Main(string[] args){try{
  // local.13 石墨定版（原 local.12 淡黄断言已更新）
  Check(new UiTheme().Accent=="#E6D29B","default accent is champagne #E6D29B");
  Check(UiTheme.FromPreset("深灰").Accent=="#E6D29B","dark preset accent champagne");
  Check(UiTheme.FromPreset("浅灰").Accent=="#B08D4F"&&UiTheme.FromPreset("浅灰").Background=="#F4F4F1","light preset graphite");
  // 迁移：旧默认整对 -> 石墨；自定义不动
  Check(UiTheme.Effective(new UiTheme{Background="#1C1C1E",Accent="#F2F2F0",Preset="深灰"}).Accent=="#E6D29B","legacy default pair migrates to champagne");
  Check(UiTheme.Effective(new UiTheme{Background="#202024",Accent="#F2F2F0",Preset="自定义"}).Accent=="#F2F2F0","custom background keeps white accent");
  Check(UiTheme.Effective(new UiTheme{Background="#1C1C1E",Accent="#A8C8F5",Preset="自定义"}).Accent=="#A8C8F5","custom accent untouched");
  // 警告色与香槟黄拉开、选中底中性微明度
  var palette=ThemePalette.Derive(UiTheme.FromPreset("深灰"));
  Check(palette.Warning.R>palette.Warning.G+40,"warning is orange-brown, apart from champagne");
  Check(palette.AccentSelected.R<=palette.AccentSelected.B,"selected background is neutral graphite");
  Check(ThemePalette.ContrastRatio(palette.Accent,Color.FromArgb(30,30,32))>7,"champagne on graphite has strong contrast");

  // PanelLayout 新字段：默认、旧 settings 缺字段、钳制、Copy
  var layout=PanelLayout.Effective(null);
  Check(Near(layout.DetailHeaderHeight,42F)&&Near(layout.DetailImageWidth,54F),"detail layout defaults 42/54");
  var serializer=new JavaScriptSerializer();
  var old=serializer.Deserialize<PanelLayout>("{\"DetailWidth\":50,\"PreviewHeight\":40,\"PreviewCollapsed\":false}");
  var migrated=PanelLayout.Effective(old);
  Check(Near(migrated.DetailWidth,50F)&&Near(migrated.DetailHeaderHeight,42F)&&Near(migrated.DetailImageWidth,54F),"old settings without detail fields fall back to defaults");
  var clamped=PanelLayout.Effective(new PanelLayout{DetailHeaderHeight=99F,DetailImageWidth=1F});
  Check(Near(clamped.DetailHeaderHeight,70F)&&Near(clamped.DetailImageWidth,30F),"detail layout clamped");
  var copy=layout.Copy();copy.DetailHeaderHeight=55F;
  Check(Near(layout.DetailHeaderHeight,42F)&&Near(copy.DetailHeaderHeight,55F),"layout copy is independent");
  string roundTrip=serializer.Serialize(new PanelLayout{DetailHeaderHeight=48F,DetailImageWidth=60F});
  var back=PanelLayout.Effective(serializer.Deserialize<PanelLayout>(roundTrip));
  Check(Near(back.DetailHeaderHeight,48F)&&Near(back.DetailImageWidth,60F),"detail layout survives settings round trip");

  // 分隔条双钳制：百分比范围 + 像素下限
  var splitterType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.DragSplitter",true);
  var clamp=splitterType.GetMethod("ClampPercent",BindingFlags.Static|BindingFlags.NonPublic);
  Func<float,int,int,int,float,float,float> clampPercent=(percent,pool,before,after,min,max)=>
   (float)clamp.Invoke(null,new object[]{percent,pool,before,after,min,max});
  Check(Near(clampPercent(42F,1000,192,220,20F,80F),42F),"clamp keeps in-range percent");
  Check(Near(clampPercent(95F,1000,192,220,20F,80F),80F),"clamp caps at max percent");
  Check(Near(clampPercent(30F,500,192,220,20F,80F),44F),"pixel floor for detail 220px wins over percent");
  Check(Near(clampPercent(70F,500,192,220,20F,80F),61.6F),"pixel floor for list 192px wins over percent");
  Check(Near(clampPercent(50F,300,192,220,20F,80F),50F),"pool too small for both floors falls back to percent range");
  Check(Near(clampPercent(float.NaN,1000,192,220,20F,80F),22F),"NaN percent falls back to minimum then pixel floor");

  // 页大小：local.13 起统一 10
  Check(ModelSearchClient.PageSize==20&&ModelSearchClient.CodePageSize==10,"page sizes 20 / code 10");
  Check(ModelSearchClient.PageSizeFor("STM32")==20&&ModelSearchClient.PageSizeFor("C7420318")==10,"page size by query kind");

  // 替代料解析（wmsc 实测形状，C48997937 首条）
  string altJson="{\"code\":200,\"result\":{\"alternatePartList\":["
   +"{\"productCode\":\"C48997924\",\"productModel\":\"3296X-1-103\",\"brandNameEn\":\"JIERR\",\"encapStandard\":\"Through Hole-3P,9.5x4.9mm\",\"productDescEn\":\"10kΩ ±10% 500mW\",\"catalogName\":\"Potentiometers\"},"
   +"{\"productCode\":\"C48997924\",\"productModel\":\"dup\"},{\"productCode\":\"bad\"}]}}";
  var alternatives=AlternativesClient.Parse(altJson);
  Check(alternatives.Length==1&&alternatives[0].Code=="C48997924"&&alternatives[0].Model=="3296X-1-103"
   &&alternatives[0].Brand=="JIERR"&&alternatives[0].Package.StartsWith("Through Hole"),"alternatives parse wmsc shape and dedupe");
  Check(AlternativesClient.Parse("{\"code\":200,\"result\":{\"alternatePartList\":[]}}").Length==0,"empty alternatives stay empty");
  Check(AlternativesClient.Parse("{\"code\":500}").Length==0,"failed alternatives parse as empty");

  // 工具栏勾选切换
  var toolbar=new ToolbarLayout().ToggleVisibility(ToolbarLayout.Catalog);
  Check(!toolbar.IsVisible(ToolbarLayout.Catalog)&&toolbar.IsVisible(ToolbarLayout.Package),"toolbar toggle hides one category");
  Check(toolbar.ToggleVisibility(ToolbarLayout.Catalog).IsDefault(),"toolbar toggle back restores default");
  Check(ToolbarLayout.AllKeys().Length==8,"toolbar menu has eight categories");

  // 图片缓存：磁盘命中后进内存
  string folder=Path.Combine(Path.GetTempPath(),"LibrarySearchLocal12Tests",Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  try{
   var cacheType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ProductImageCache",true);
   var flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
   cacheType.GetField("DirectoryOverride",flags).SetValue(null,new Func<string>(()=>folder));
   cacheType.GetMethod("ClearMemoryForTests",flags).Invoke(null,null);
   string url="https://example.invalid/part.jpg";
   string diskPath=(string)cacheType.GetMethod("DiskPath",flags).Invoke(null,new object[]{url});
   File.WriteAllBytes(diskPath,new byte[]{1,2,3,4});
   var load=cacheType.GetMethod("Load",flags);
   object[] firstArgs={url,CancellationToken.None,null};
   var first=(byte[])load.Invoke(null,firstArgs);
   Check(first.Length==4&&(string)firstArgs[2]=="disk","image cache disk hit");
   object[] secondArgs={url,CancellationToken.None,null};
   var second=(byte[])load.Invoke(null,secondArgs);
   Check(second.Length==4&&(string)secondArgs[2]=="memory","image cache memory hit after disk");
  }finally{
   try{Directory.Delete(folder,true);}catch(Exception){}
  }

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.54 三项：
// ①C89855 MT9700 预览/获取失败且误报网络：转换器按真实线几何
//   翻正 rotation（Rust 回归在 parser.rs），插件错误分类解析/
//   数据错误不再说网络，真网络仍说网络，预览与获取两处。
// ②符号边框压引脚：预览（网页/GDI/示意）与放置符号边框描边
//   在引脚线上层、填充在下不盖引脚名；颜色口径不变。
// ③预览分割残影：抓屏覆盖扩到全受影响区（主体+分隔+预览，
//   矩形固定只换图）+抓屏前同步绘制完整帧；local.53 只失效
//   路径已撤。local.44 主区覆盖/盾牌/搜索框回调保留。
class Local54Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(target);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  /* ①错误分类 */
  var failure=a.GetType("LibrarySearch.ConverterFailure",true);
  Func<string,string> previewMsg=log=>(string)failure.GetMethod("PreviewMessage",
   BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{log});
  Func<string,string> fetchMsg=log=>(string)failure.GetMethod("FetchMessage",
   BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{log});
  string parseLog="[easyeda2altium] error: EasyEDA shape parse: pin 1 in MT9700 has unsupported or inconsistent line geometry; refusing to guess its length";
  Check(previewMsg(parseLog).Contains("器件数据解析失败")
   &&previewMsg(parseLog).Contains("不是网络问题"),
   "preview parse error not blamed on network");
  Check(fetchMsg(parseLog).Contains("器件数据解析失败")
   &&fetchMsg(parseLog).Contains("不是网络问题"),
   "fetch parse error not blamed on network");
  Check(previewMsg("[easyeda2altium] error: HTTP error: timed out").Contains("检查网络"),
   "preview network error still says network");
  Check(fetchMsg("[easyeda2altium] error: HTTP error: timed out").Contains("检查 C 编号和网络"),
   "fetch network error still says network");
  Check(previewMsg("something else").Contains("导出反馈")
   &&!previewMsg("something else").Contains("检查网络"),
   "preview unknown error does not assert network");
  Check(fetchMsg("EasyEDA API: official CAD unavailable: x").Contains("检查 C 编号和网络"),
   "source unavailable counts as network");
  /* ②示意预览边框压引脚：交叉点像素=BorderColor、引脚线
     本体=PinColor（分色不变）。 */
  var previewType=a.GetType("LibrarySearch.AppearancePreview",true);
  using(var preview=(Control)Activator.CreateInstance(previewType)){
   preview.Size=new Size(320,200);
   var style=SymbolAppearance.Effective(new SymbolAppearance{
    Mode="Custom",BorderColor="#112233",PinColor="#FF0000",
    BodyFill="#FFFFFF",FillBody=true,RoundedCorners=false});
   previewType.GetField("Style").SetValue(preview,style);
   var bodyRect=(Rectangle)previewType.GetMethod("PreviewBodyRect",
    BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)
    .Invoke(null,new object[]{320,200});
   using(var shot=new Bitmap(320,200)){
    preview.DrawToBitmap(shot,new Rectangle(0,0,320,200));
    int pinY=bodyRect.Top+(int)Math.Round(bodyRect.Height*0.22F);
    var cross=shot.GetPixel(bodyRect.Left,pinY);
    Check(cross.R<60&&cross.G>20&&cross.G<80&&cross.B>30,
     "border stroke above pin line at crossing");
    bool pinRed=false;
    for(int x=Math.Max(0,bodyRect.Left-30);x<bodyRect.Left-2&&!pinRed;x++){
     var px=shot.GetPixel(x,pinY);
     if(px.R>200&&px.G<80&&px.B<80)pinRed=true;
    }
    Check(pinRed,"pin line still PinColor away from border");
   }
  }
  /* ③覆盖区接线：预览分隔有 LiveCaptureRect+抓屏宿主+盾牌+
     搜索框回调；详情分隔仍 local.44、无抓屏。 */
  using(var results=(Control)Activator.CreateInstance(
   a.GetType("LibrarySearch.InlineModelResults",true),
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   var previewSplitter=Field(results,"previewSplitter");
   var detailSplitter=Field(results,"detailSplitter");
   Check(Field(previewSplitter,"LiveCaptureHost")!=null
    &&Field(previewSplitter,"LiveCaptureRect")!=null
    &&Field(previewSplitter,"ShieldRoot")!=null
    &&Field(previewSplitter,"FramePresented")!=null,
    "preview full-area capture rect, shield and search callback wired");
   Check(Field(detailSplitter,"LiveCaptureHost")==null
    &&Field(detailSplitter,"LiveCaptureRect")==null
    &&Field(detailSplitter,"OverlayRoot")!=null,
    "detail splitter local.44 overlay kept, no screen capture");
  }
  /* ④OverlapDiffRatio 屏幕交集：b 相对 a 偏移 (8,8)，
     交集同图差异 0；同尺寸错位内容差异 >0。 */
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);
  var diff=splitterType.GetMethod("OverlapDiffRatio",
   BindingFlags.Static|BindingFlags.NonPublic,
   null,new[]{typeof(Bitmap),typeof(Bitmap),typeof(int),typeof(int)},null);
  using(var bmpA=new Bitmap(64,64))
  using(var bmpB=new Bitmap(64,64)){
   using(var g=Graphics.FromImage(bmpA))g.Clear(Color.White);
   using(var g=Graphics.FromImage(bmpB))g.Clear(Color.White);
   Check((double)diff.Invoke(null,new object[]{bmpA,bmpB,8,8})==0,
    "overlap diff intersection identical is zero");
   using(var g=Graphics.FromImage(bmpB))
    g.FillRectangle(Brushes.Black,0,0,64,64);
   Check((double)diff.Invoke(null,new object[]{bmpA,bmpB,8,8})>0.5,
    "overlap diff intersection different is large");
   Check((double)diff.Invoke(null,new object[]{bmpA,bmpB,100,0})==1,
    "overlap diff no intersection is one");
  }
  Console.WriteLine("Local54Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

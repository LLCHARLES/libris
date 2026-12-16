using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.51 覆盖层一次交换（Sato 实测 local.50 缩放版
// 仍闪且更难看，缩放彻底放弃、不作回退）：拖预览
// 分隔每帧 CopyFromScreen 抓真实像素（含 WebView2
// 合成表面），覆盖层 WDA_EXCLUDEFROMCAPTURE 排除
// 捕获防反馈环，按下标记验证抓到的是覆盖层下真实
// 预览，验证不过回退 local.49 实时呈现。旧图底边
// 锚定保底部提示/尺寸签不跳，不拉伸不缩放。
// 断言：标记/底边锚定/陈旧/回退纯函数、采样与
// 重叠差异、接线、缩放入口已删、覆盖层底边贴图。
class Local51Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(target);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);

  var marker=(Func<int,bool>)Delegate.CreateDelegate(
   typeof(Func<int,bool>),splitterType.GetMethod(
   "MarkerVisible",BindingFlags.Static|BindingFlags.NonPublic));
  Check(marker(Color.Magenta.ToArgb()),"magenta marker detected");
  Check(!marker(Color.White.ToArgb())
   &&!marker(Color.Black.ToArgb())
   &&!marker(Color.FromArgb(30,30,32).ToArgb()),
   "normal pixels are not marker");

  var offset=(Func<int,int,int>)Delegate.CreateDelegate(
   typeof(Func<int,int,int>),splitterType.GetMethod(
   "BottomAlignedOffset",BindingFlags.Static|BindingFlags.NonPublic));
  Check(offset(300,260)==40&&offset(260,300)==-40
   &&offset(200,200)==0,"bottom aligned offset anchors hint");

  var stale=(Func<double,int,bool>)Delegate.CreateDelegate(
   typeof(Func<double,int,bool>),splitterType.GetMethod(
   "CaptureStaleExact",BindingFlags.Static|BindingFlags.NonPublic));
  Check(stale(0,20)&&stale(0.0004,-20),
   "exact overlap with height change is stale");
  Check(!stale(0.01,20)&&!stale(0,2),
   "fresh frame or tiny delta is not stale");

  var fallback=(Func<int,int,bool>)Delegate.CreateDelegate(
   typeof(Func<int,int,bool>),splitterType.GetMethod(
   "ScreenCaptureFallback",BindingFlags.Static|BindingFlags.NonPublic));
  Check(fallback(2,0)&&fallback(0,8)
   &&!fallback(1,7)&&!fallback(0,0),
   "fallback thresholds for blank and stale");

  /* 采样非空白与重叠差异（LockBits 路径）。 */
  var nonBlankBitmap=splitterType.GetMethod(
   "CaptureNonBlankBitmap",BindingFlags.Static|BindingFlags.NonPublic);
  using(var varied=new Bitmap(80,60)){
   using(var g=Graphics.FromImage(varied)){
    g.Clear(Color.White);
    g.FillRectangle(Brushes.Black,40,0,40,60);
    g.FillRectangle(Brushes.Red,0,50,80,10);
   }
   Check((bool)nonBlankBitmap.Invoke(null,new object[]{varied}),
    "varied screen capture accepted");
   var overlap=splitterType.GetMethod(
    "OverlapDiffRatio",BindingFlags.Static|BindingFlags.NonPublic);
   Check((double)overlap.Invoke(null,new object[]{varied,varied})==0,
    "identical overlap diff is zero");
   using(var other=new Bitmap(80,40)){
    using(var g=Graphics.FromImage(other))g.Clear(Color.Blue);
    Check((double)overlap.Invoke(null,new object[]{varied,other})>0.5,
     "different overlap diff is large");
   }
  }
  using(var uniform=new Bitmap(80,60)){
   using(var g=Graphics.FromImage(uniform))g.Clear(Color.White);
   Check(!(bool)nonBlankBitmap.Invoke(null,new object[]{uniform}),
    "uniform screen capture rejected as blank");
  }

  /* 接线：预览分隔抓屏宿主在、详情分隔不在
     （local.44 主区覆盖层不动），筛选盾牌与
     搜索框回调保留，缩放字段已删。 */
  using(var results=(Control)Activator.CreateInstance(
   a.GetType("LibrarySearch.InlineModelResults",true),
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   var previewSplitter=Field(results,"previewSplitter");
   var detailSplitter=Field(results,"detailSplitter");
   Check(Field(previewSplitter,"LiveCaptureHost")!=null,
    "preview splitter screen capture host wired");
   Check(Field(detailSplitter,"LiveCaptureHost")==null
    &&Field(detailSplitter,"OverlayRoot")!=null,
    "detail splitter overlay kept, no screen capture");
   Check(Field(previewSplitter,"ShieldRoot")!=null
    &&Field(previewSplitter,"FramePresented")!=null,
    "filter shield and search frame callback kept");
   Check(splitterType.GetField("LiveScaleBegin",
    BindingFlags.Instance|BindingFlags.Public)==null,
    "drag scale path removed from splitter");
  }
  Check(a.GetType("LibrarySearch.PreviewPane",true)
   .GetMethod("BeginDragScale")==null,
   "drag scale removed from preview pane");
  Check(a.GetType("LibrarySearch.WebPreviewPane",true)
   .GetMethod("TryCapturePreview")==null,
   "async capture removed, screen capture only");

  /* 覆盖层底边锚定：旧图原尺寸贴底，底部提示条
     在底边、图身不拉伸到顶部。 */
  var overlayType=a.GetType("LibrarySearch.DragSnapshotOverlay",true);
  using(var overlay=(Control)Activator.CreateInstance(overlayType)){
   var image=new Bitmap(40,20);
   using(var g=Graphics.FromImage(image)){
    g.Clear(Color.White);
    g.FillRectangle(Brushes.Black,0,16,40,4);
   }
   overlayType.GetField("Image").SetValue(overlay,image);
   overlayType.GetField("AlignBottom").SetValue(overlay,true);
   overlay.Size=new Size(200,100);
   using(var shot=new Bitmap(200,100)){
    overlay.DrawToBitmap(shot,new Rectangle(0,0,200,100));
    Check(shot.GetPixel(20,98).R<40,
     "hint strip anchored at overlay bottom");
    Check(shot.GetPixel(20,85).R>200,
     "old image body unscaled above hint");
    var top=shot.GetPixel(20,50);
    Check(top.R<250||top.G<250||top.B<250,
     "area above old image is theme background, not stretched");
   }
   image.Dispose();
  }

  Console.WriteLine("Local51Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

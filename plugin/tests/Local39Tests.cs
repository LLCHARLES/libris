using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.39 Sato 2026-12-16 实机测 local.38：慢拖干净，快拖
// detailSplitter 时详情区整块重影（产品图/文字双份）、停手
// 恢复，搜索结果下方横条拖动中闪烁显隐。Sato 选方案 A
// 降帧成本：①DetailImageBox 拖动期不做 HQ 全图缩放，拉伸
// 旧缓存/原图，松手终帧恢复 HQ；②RepaintSubtree 缩范围，
// 拖动帧只重绘尺寸真变的控件，只移位靠 blit，松手全量；
// ③rows/参数表自绘 Font/Brush/Pen 静态缓存；④拖动帧
// 三段耗时日志（Apply/Repaint/图片缩放，松手落盘+汇总
// p95）；⑤横条拖动期冻结显隐（原生 ShowScrollBar 强制 +
// 覆盖条同步），松手按判据更新一次。实时布局、local.37
// dirty 守卫、local.38 露边补画与分页行合并不变。
class Local39Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Call(Type type,string name,params object[] args){
  var method=type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(method==null)throw new Exception("missing "+type.Name+"."+name);
  return method.Invoke(null,args);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;

  /* ① 产品图判据（local.40 Sato 定去掉拖动降质，恒 HQ） */
  var imageBox=a.GetType("LibrarySearch.DetailImageBox",true);
  Check(!(bool)Call(imageBox,"UseFastImage",true),"dragging: no fast path, HQ kept");
  Check(!(bool)Call(imageBox,"UseFastImage",false),"not dragging: HQ path");
  Check((bool)Call(imageBox,"NeedsHqScale",true,false),
   "dragging with stale cache: HQ rescale every frame");
  Check((bool)Call(imageBox,"NeedsHqScale",false,false),
   "released with stale cache: HQ rescale once");
  Check(!(bool)Call(imageBox,"NeedsHqScale",false,true),
   "released with matching cache: no rescale");

  /* ② 重绘缩范围判据 */
  var splitter=a.GetType("LibrarySearch.DragSplitter",true);
  Check(!(bool)Call(splitter,"NeedsRepaint",true,new Size(100,50),new Size(100,50)),
   "moved only, same size: skip repaint (blit)");
  Check((bool)Call(splitter,"NeedsRepaint",true,new Size(100,50),new Size(120,50)),
   "width changed: repaint");
  Check((bool)Call(splitter,"NeedsRepaint",true,new Size(100,50),new Size(100,60)),
   "height changed: repaint");
  Check((bool)Call(splitter,"NeedsRepaint",false,Size.Empty,new Size(100,50)),
   "new control: repaint");

  /* ③ 自绘资源缓存复用同一实例 */
  var cache=a.GetType("LibrarySearch.DrawCache",true);
  var brush1=Call(cache,"Brush",Color.FromArgb(1,2,3));
  var brush2=Call(cache,"Brush",Color.FromArgb(1,2,3));
  Check(object.ReferenceEquals(brush1,brush2),"brush cache reuses instance");
  var pen1=Call(cache,"Pen",Color.FromArgb(4,5,6));
  var pen2=Call(cache,"Pen",Color.FromArgb(4,5,6));
  Check(object.ReferenceEquals(pen1,pen2),"pen cache reuses instance");
  Check(object.ReferenceEquals(Call(cache,"Mono"),Call(cache,"Mono")),
   "mono font cache reuses instance");
  Check(object.ReferenceEquals(Call(cache,"BadgeMono"),Call(cache,"BadgeMono")),
   "badge font cache reuses instance");

  /* ④ 帧日志 p95 与格式 */
  var log=a.GetType("LibrarySearch.DragFrameLog",true);
  Check((double)Call(log,"Percentile95",new List<double>())==0,
   "p95 empty is 0");
  var many=new List<double>();
  for(int i=1;i<=100;i++)many.Add(i);
  Check((double)Call(log,"Percentile95",many)==95,"p95 of 1..100 is 95");
  Check((double)Call(log,"Percentile95",new List<double>{16.0})==16,
   "p95 single frame");
  string line=(string)Call(log,"FormatFrame",3.24,9.86,0.0);
  Check(line=="dragframe apply=3.2ms repaint=9.9ms image=0.0ms total=13.1ms",
   "frame log line format: "+line);

  /* ⑤ 横条冻结判据 */
  var list=a.GetType("LibrarySearch.ResultList",true);
  Check((bool)Call(list,"HorizontalBarNeeded",500,480),
   "columns wider than client: bar needed");
  Check(!(bool)Call(list,"HorizontalBarNeeded",480,480),
   "columns equal client: no bar");
  Check(!(bool)Call(list,"HorizontalBarNeeded",479,480),
   "columns narrower: no bar");
  Check(list.GetMethod("EndHorizontalBarFreeze",
   BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "EndHorizontalBarFreeze exists (release updates once)");
  var bar=a.GetType("LibrarySearch.ResultScrollBar",true);
  Check(!(bool)Call(bar,"FrozenHorizontalVisible",true,false,true),
   "frozen hidden: stays hidden while native flips on");
  Check((bool)Call(bar,"FrozenHorizontalVisible",true,true,false),
   "frozen visible: stays visible while native flips off");
  Check((bool)Call(bar,"FrozenHorizontalVisible",false,false,true),
   "not frozen: follows native");

  /* 既有管线不回归：dirty 守卫、露边纯函数、帧间隔、分页行 */
  Check(list.GetField("scrollBarsDirty",BindingFlags.Instance|BindingFlags.NonPublic)!=null,
   "local.37 dirty guard kept");
  Check(bar.GetMethod("ExposedRects",BindingFlags.Static|BindingFlags.NonPublic)!=null,
   "local.38 ExposedRects kept");
  var interval=splitter.GetField("FrameIntervalMs",BindingFlags.Static|BindingFlags.NonPublic);
  Check(interval!=null&&(int)interval.GetValue(null)==16,
   "frame interval still 16ms (live layout kept)");
  var results=a.GetType("LibrarySearch.InlineModelResults",true);
  Check((string)Call(results,"PageLabelText",1,234,20)=="第 1 / 12 页 · 共 234 个结果",
   "local.38 merged paging label kept");

  /* ⑥ 文字平滑：flags 映射、度量同源、省略号不越界 */
  var smooth=a.GetType("LibrarySearch.SmoothText",true);
  Check((StringAlignment)Call(smooth,"AlignmentOf",
   TextFormatFlags.Left|TextFormatFlags.EndEllipsis)==StringAlignment.Near,
   "smooth text left alignment");
  Check((StringAlignment)Call(smooth,"AlignmentOf",
   TextFormatFlags.HorizontalCenter)==StringAlignment.Center,
   "smooth text center alignment");
  Check((StringAlignment)Call(smooth,"AlignmentOf",
   TextFormatFlags.Right)==StringAlignment.Far,
   "smooth text right alignment");
  Check((StringAlignment)Call(smooth,"LineAlignmentOf",
   TextFormatFlags.VerticalCenter)==StringAlignment.Center,
   "smooth text vertical center");
  Check((StringTrimming)Call(smooth,"TrimmingOf",
   TextFormatFlags.EndEllipsis)==StringTrimming.EllipsisCharacter,
   "smooth text end ellipsis trimming");
  Check((StringTrimming)Call(smooth,"TrimmingOf",
   TextFormatFlags.SingleLine)==StringTrimming.None,
   "smooth text no trimming without EndEllipsis");
  using(var font=new Font("Microsoft YaHei UI",10.5F,FontStyle.Bold)){
   int shortWidth=(int)Call(smooth,"MeasureWidth","RT9013",font);
   int longWidth=(int)Call(smooth,"MeasureWidth","RT9013-12GB",font);
   Check(shortWidth>0&&longWidth>shortWidth,
    "smooth measure grows with text");
   /* 长型号画进窄矩形：省略号截断，像素不越出矩形右界，
      且矩形内确有文字像素（平滑绘制真落屏）。 */
   using(var bitmap=new Bitmap(220,40))
   using(var graphics=Graphics.FromImage(bitmap)){
    graphics.Clear(Color.White);
    var draw=smooth.GetMethod("Draw",BindingFlags.Static|BindingFlags.Public);
    Check(draw!=null,"SmoothText.Draw exists");
    draw.Invoke(null,new object[]{graphics,"RT9013-12GB-EXTRA-LONG-MODEL-NAME",
     font,new Rectangle(8,5,90,24),Color.Black,
     TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix});
    bool inside=false,outside=false;
    for(int y=0;y<bitmap.Height;y++)
     for(int x=0;x<bitmap.Width;x++){
      if(bitmap.GetPixel(x,y).ToArgb()==Color.White.ToArgb())continue;
      if(x>=8&&x<98&&y>=5&&y<29)inside=true;else outside=true;
     }
    Check(inside,"smooth text paints inside bounds");
    Check(!outside,"ellipsis keeps paint inside bounds");
   }
  }

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

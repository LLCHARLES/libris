using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace LibrarySearch {
 /* local.39 拖动帧耗时日志（方案 A 降帧成本的验证仪表）：
    FlushPending 三段计时（Apply 布局 / RepaintFrame 重绘 /
    产品图 HQ 缩放），拖动帧先攒内存、松手/Esc 一次性写入
    UserLog（逐帧 AppendAllText 的磁盘 IO 本身会吃帧预算）。
    默认开，环境变量 LIBRARYSEARCH_FRAME_LOG=0 关闭；只记
    AnyDragging 的拖动帧，键盘/双击路径不记。Sato 快拖后把
    日志发回，看 dragframe-summary 的 p95 是否 <16ms。 */
 internal static class DragFrameLog {
  internal static readonly bool Enabled=
   Environment.GetEnvironmentVariable("LIBRARYSEARCH_FRAME_LOG")!="0";
  static readonly List<string> Lines=new List<string>();
  static readonly List<double> Totals=new List<double>();
  static double imageScaleMs;
  /* local.56 老师性能方案：分段 p95 汇总（对照 local.54
     实测 p95 101.2ms：apply 中位 22.9/erase+subtree 约
     45-51/swap 21.9）。每帧分段值按 key 攒，松手汇总行
     附 segP95，逐段对照哪段吃掉帧预算。applyFast 标记
     本帧 Apply 是否走预览高度快速路径。 */
  static readonly Dictionary<string,List<double>> Segments=
   new Dictionary<string,List<double>>();
  static bool applyFast;
  internal static void NoteApplyFast(){applyFast=true;}
  internal static bool ApplyFast {get{return applyFast;}}
  internal static void ResetFrame(){imageScaleMs=0;applyFast=false;}
  internal static void RecordSegments(
   Dictionary<string,double> segments){
   if(!Enabled||segments==null)return;
   foreach(var pair in segments){
    List<double> list;
    if(!Segments.TryGetValue(pair.Key,out list)){
     list=new List<double>();Segments[pair.Key]=list;}
    list.Add(pair.Value);
   }
  }
  internal static string SegmentSummary(){
   if(Segments.Count==0)return "";
   var inv=System.Globalization.CultureInfo.InvariantCulture;
   var parts=new List<string>();
   foreach(var key in new[]{"apply","erase","subtree","swap",
    "dwm","copy","validate","present"}){
    List<double> list;
    if(Segments.TryGetValue(key,out list)&&list.Count>0)
     parts.Add(key+"="+Percentile95(list).ToString("0.0",inv));
   }
   return parts.Count==0?"":" segP95 "+string.Join(" ",parts.ToArray())+"ms";
  }
  internal static void AddImageScale(double ms){imageScaleMs+=ms;}
  internal static double ImageScaleMs {get{return imageScaleMs;}}
  /* p95（纯函数，Local39Tests 覆盖）：升序取 ceil(0.95*n)-1 位。 */
  internal static double Percentile95(List<double> values){
   if(values==null||values.Count==0)return 0;
   var sorted=new List<double>(values);sorted.Sort();
   int index=(int)Math.Ceiling(0.95*sorted.Count)-1;
   return sorted[Math.Max(0,Math.Min(sorted.Count-1,index))];
  }
  internal static string FormatFrame(double applyMs,double repaintMs,double imageMs){
   return FormatFrame(applyMs,repaintMs,imageMs,false);
  }
  /* local.40 方案 B 启用帧标注 atomic=1，便于与方案 A 对比 p95。 */
  internal static string FormatFrame(double applyMs,double repaintMs,double imageMs,bool atomic){
   var inv=System.Globalization.CultureInfo.InvariantCulture;
   return "dragframe apply="+applyMs.ToString("0.0",inv)
    +"ms repaint="+repaintMs.ToString("0.0",inv)
    +"ms image="+imageMs.ToString("0.0",inv)
    +"ms total="+(applyMs+repaintMs).ToString("0.0",inv)+"ms"
    +(atomic?" atomic=1":"");
  }
  static bool anyAtomic;
  internal static void RecordFrame(double applyMs,double repaintMs){
   RecordFrame(applyMs,repaintMs,false);
  }
  internal static void RecordFrame(double applyMs,double repaintMs,bool atomic){
   RecordFrame(applyMs,repaintMs,atomic,null);
  }
  /* local.53 分段明细（erase/subtree/flush/swap/present）：
     repaint 段含抓屏交换，旧日志分不清 59ms 花在哪，
     明细串由 FlushPending 拼好附在行尾。 */
  internal static void RecordFrame(double applyMs,double repaintMs,bool atomic,string detail){
   RecordFrame(applyMs,repaintMs,atomic,detail,0);
  }
  /* local.54 extraMs=快照耗时：total/p95 含快照，
     apply/repaint 分段口径不变。 */
  internal static void RecordFrame(double applyMs,double repaintMs,bool atomic,string detail,double extraMs){
   if(!Enabled)return;
   if(atomic)anyAtomic=true;
   var inv=System.Globalization.CultureInfo.InvariantCulture;
   Lines.Add(FormatFrame(applyMs,repaintMs,imageScaleMs,atomic)
    +" totalAll="+(applyMs+repaintMs+extraMs).ToString("0.0",inv)+"ms"
    +(string.IsNullOrEmpty(detail)?"":" "+detail));
   Totals.Add(applyMs+repaintMs+extraMs);
  }
  /* 松手/Esc/丢捕获时一次性落盘 + 汇总行；无拖动帧不写。 */
  internal static void FlushToLog(){
   if(!Enabled||Totals.Count==0){Lines.Clear();Totals.Clear();anyAtomic=false;Segments.Clear();return;}
   var inv=System.Globalization.CultureInfo.InvariantCulture;
   double max=0;foreach(double t in Totals)if(t>max)max=t;
   Lines.Add("dragframe-summary frames="+Totals.Count
    +" p95="+Percentile95(Totals).ToString("0.0",inv)
    +"ms max="+max.ToString("0.0",inv)+"ms"
    +(anyAtomic?" atomic=1":"")+SegmentSummary());
   UserLog.Write(string.Join(Environment.NewLine,Lines.ToArray()));
   Lines.Clear();Totals.Clear();anyAtomic=false;Segments.Clear();
  }
 }
 /* local.40 方案 B 帧级原子呈现（Sato 定默认启用、无开关；
    方案 A 实测帧成本约 55-65ms、p95 68-202ms 压不进
    16ms，B 为主修法）：拖动帧内 LockWindowUpdate 冻结受影响根
    （detailSplitter 为 topSplit）的屏幕呈现，Apply 移位 +
    全树 Invalidate 在锁内完成，解锁后才同步 Update +
    覆盖条 PaintOnOwner 直画。锁定期内子窗口移位不呈现、
    旧像素不 blit 成双份，DWM 只看到解锁后的终态（帧
    超时也只是新旧整帧交替，不再半成品双份）。锁内绝不
    Update/直画：锁定窗口 Update 会验证掉失效区、直画被
    裁剪，故呈现动作全部排队到解锁后按原帧序执行。
    装上即原子呈现；呈现帧率仍受帧成本限（约 15fps 量级），
    目标是只呈现完整帧、重影消失。LockWindowUpdate
    全局只锁一个窗口：深度计数防嵌套重锁，TryLock 失败
    （他人持锁/句柄未建）退回非原子帧，不阻塞拖动。 */
 internal static class AtomicDrag {
  internal static readonly bool Enabled=true; /* Sato 定默认启用 */
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern bool LockWindowUpdate(IntPtr hWndLock);
  /* 可注入锁实现（Local40Tests 用假实现验配对/异常解锁，
     不依赖真实窗口站）；生产恒为 LockWindowUpdate。 */
  internal static Func<IntPtr,bool> LockImpl=LockWindowUpdate;
  static int lockDepth;
  internal static bool IsLocked {get{return lockDepth>0;}}
  /* 是否上锁（纯函数，Local40Tests 覆盖）：开关开 + 拖动中
     + 根句柄已建，三者缺一走 local.39 原帧序。 */
  internal static bool ShouldLock(bool enabled,bool dragging,bool handleCreated){
   return enabled&&dragging&&handleCreated;
  }
  internal static bool TryLock(Control root){
   if(root==null||root.IsDisposed||!root.IsHandleCreated)return false;
   if(lockDepth>0){lockDepth++;return true;} /* 已锁：只计数，不重锁 */
   bool ok;
   try{ok=LockImpl(root.Handle);}catch(Exception){ok=false;}
   if(!ok)return false;
   lockDepth=1;return true;
  }
  internal static void Unlock(){
   if(lockDepth<=0)return; /* 无锁解锁是 no-op，防异常路径重复解锁 */
   lockDepth--;
   if(lockDepth==0){
    try{LockImpl(IntPtr.Zero);}catch(Exception){}
   }
  }
 }
 /* local.39 自绘资源缓存：rows/参数表每格新建 Font/Brush/Pen
    是帧成本大头之一（20 行×5 列+参数表逐格分配+Dispose）。
    Brush/Pen 按颜色缓存（主题切换产生新颜色条目，集合有界，
    不 Dispose）；Font 按基准字体族缓存，族变重建弃旧。
    仅 UI 线程调用，与既有自绘同线程口径。 */
 internal static class DrawCache {
  static readonly Dictionary<Color,SolidBrush> Brushes=new Dictionary<Color,SolidBrush>();
  static readonly Dictionary<Color,Pen> Pens=new Dictionary<Color,Pen>();
  public static SolidBrush Brush(Color color){
   SolidBrush brush;
   if(!Brushes.TryGetValue(color,out brush)){brush=new SolidBrush(color);Brushes[color]=brush;}
   return brush;
  }
  public static Pen Pen(Color color){
   Pen pen;
   if(!Pens.TryGetValue(color,out pen)){pen=new Pen(color);Pens[color]=pen;}
   return pen;
  }
  static Font modelFont,smallFont,monoFont,badgeFont,uiFont;
  /* 面板 ambient 字（LibraryPanel PanelFont 9F 同口径）：
     颜色行 pick 显式用它，不靠穿过 UserControl 继承
     （local.45，见 ColorField 注释）。 */
  public static Font UiFont(){
   if(uiFont==null)uiFont=new Font("Microsoft YaHei UI",9F);
   return uiFont;
  }
  static string modelFamily,smallFamily;
  /* 型号主文字 10.5pt 半粗（族随基准字体）。 */
  public static Font Model(Font baseFont){
   string family=baseFont==null?"":baseFont.FontFamily.Name;
   if(modelFont==null||modelFamily!=family){
    if(modelFont!=null)modelFont.Dispose();
    modelFont=new Font(baseFont.FontFamily,10.5F,FontStyle.Bold);modelFamily=family;
   }
   return modelFont;
  }
  /* 描述/表头弱文字 8.5pt。 */
  public static Font Small(Font baseFont){
   string family=baseFont==null?"":baseFont.FontFamily.Name;
   if(smallFont==null||smallFamily!=family){
    if(smallFont!=null)smallFont.Dispose();
    smallFont=new Font(baseFont.FontFamily,8.5F);smallFamily=family;
   }
   return smallFont;
  }
  /* C 编号/库存值等宽 9pt。 */
  public static Font Mono(){
   if(monoFont==null)monoFont=new Font("Consolas",9F);
   return monoFont;
  }
  /* 产品图页码徽标等宽 8.5pt。 */
  public static Font BadgeMono(){
   if(badgeFont==null)badgeFont=new Font("Consolas",8.5F);
   return badgeFont;
  }
 }
 /* local.39 文字平滑：自绘文字原走 TextRenderer.DrawText
    （GDI ClearType），双缓冲内存位图上 ClearType 被关/退化，
    Sato 实机见详情大字标题与列表型号字锯齿。改 GDI+
    DrawString + AntiAliasGridFit 灰度平滑（位图上可靠），
    字体家族/字号/颜色口径不变。TextFormatFlags 子集映射
    到 StringFormat（对齐/垂直/省略号/单行/前缀），
    GenericTypographic 去内边距与原 rect 偏移口径对齐；
    度量同走 MeasureString，列宽/徽标宽与绘制同源。 */
 internal static class SmoothText {
  static readonly Dictionary<TextFormatFlags,StringFormat> Formats=
   new Dictionary<TextFormatFlags,StringFormat>();
  static Bitmap measureBitmap;
  static Graphics measureGraphics;
  internal static StringAlignment AlignmentOf(TextFormatFlags flags){
   if((flags&TextFormatFlags.Right)!=0)return StringAlignment.Far;
   if((flags&TextFormatFlags.HorizontalCenter)!=0)return StringAlignment.Center;
   return StringAlignment.Near;
  }
  internal static StringAlignment LineAlignmentOf(TextFormatFlags flags){
   if((flags&TextFormatFlags.Bottom)!=0)return StringAlignment.Far;
   if((flags&TextFormatFlags.VerticalCenter)!=0)return StringAlignment.Center;
   return StringAlignment.Near;
  }
  internal static StringTrimming TrimmingOf(TextFormatFlags flags){
   return (flags&TextFormatFlags.EndEllipsis)!=0
    ?StringTrimming.EllipsisCharacter:StringTrimming.None;
  }
  static StringFormat FormatFor(TextFormatFlags flags){
   StringFormat format;
   if(Formats.TryGetValue(flags,out format))return format;
   format=(StringFormat)StringFormat.GenericTypographic.Clone();
   format.Alignment=AlignmentOf(flags);
   format.LineAlignment=LineAlignmentOf(flags);
   format.Trimming=TrimmingOf(flags);
   if((flags&TextFormatFlags.SingleLine)!=0)format.FormatFlags|=StringFormatFlags.NoWrap;
   if((flags&TextFormatFlags.WordBreak)!=0)format.FormatFlags&=~StringFormatFlags.NoWrap;
   format.HotkeyPrefix=(flags&TextFormatFlags.NoPrefix)!=0
    ?System.Drawing.Text.HotkeyPrefix.None:System.Drawing.Text.HotkeyPrefix.Show;
   Formats[flags]=format;
   return format;
  }
  /* local.45：放得下的文本不走 EllipsisCharacter 裁剪。
     GDI+ DrawString 在 GenericTypographic+NoWrap+
     EllipsisCharacter 下对临界宽文本会整段裁掉（只剩
     省略号或空白）；颜色行「选择…」是外观页唯一带
     省略号的 Command 按钮（恢复默认/自定义/完成均无），
     与整排空白吻合。判据：同源度量宽<=bounds 宽则
     Trimming=None 直画，放不下仍走省略号。 */
  internal static bool FitsWithoutTrimming(string text,Font font,int width){
   return MeasureWidth(text,font)<=width;
  }
  public static void Draw(Graphics graphics,string text,Font font,
   Rectangle bounds,Color color,TextFormatFlags flags){
   if(graphics==null||string.IsNullOrEmpty(text)||font==null)return;
   if(bounds.Width<=0||bounds.Height<=0)return;
   graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   StringFormat format=FormatFor(flags);
   if((flags&TextFormatFlags.EndEllipsis)!=0
    &&FitsWithoutTrimming(text,font,bounds.Width))
    format=FormatFor(flags&~TextFormatFlags.EndEllipsis);
   graphics.DrawString(text,font,DrawCache.Brush(color),
    new RectangleF(bounds.X,bounds.Y,bounds.Width,bounds.Height),format);
  }
  /* 与 Draw 同源度量（列宽/徽标宽）：typographic 格式测宽。
     local.45 Draw 放得下判据每帧逐格调用，度量结果按
     文本+字体缓存（上限 512 条清仓），拖动帧不逐格
     MeasureString。 */
  static readonly Dictionary<string,int> WidthCache=
   new Dictionary<string,int>();
  public static int MeasureWidth(string text,Font font){
   if(string.IsNullOrEmpty(text)||font==null)return 0;
   string key=font.FontFamily.Name+"|"+font.Size+"|"
    +(int)font.Style+"|"+text;
   int cached;
   if(WidthCache.TryGetValue(key,out cached))return cached;
   if(measureGraphics==null){
    measureBitmap=new Bitmap(1,1);
    measureGraphics=Graphics.FromImage(measureBitmap);
   }
   measureGraphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   int width=(int)Math.Ceiling(measureGraphics.MeasureString(
    text,font,PointF.Empty,StringFormat.GenericTypographic).Width);
   if(WidthCache.Count>=512)WidthCache.Clear();
   WidthCache[key]=width;
   return width;
  }
 }
 /* 通用分隔条（local.13，按 Workbench 原理）：命中区 8px 凹槽 +
    中央三点抓手（local.17 去细线），五条分隔全 Live 实时布局。
    delta 增量拖动：按下记起点与起始百分比，移动时以
    「当前原始百分比 - 起点原始百分比」增量叠加到起始值，
    保留抓取偏移、不跳变；pointer capture 保证拖出控件仍跟手，
    capture 丢失时提交 pending。双击复位、键盘步进（方向键 1%、
    Shift 5%）、Esc 取消恢复。百分比口径由宿主换算
    （PercentFromScreenPoint），像素下限与百分比上下限双钳制走
    ClampPercent。松手才持久化。
    local.34 拖动帧合并 + 原子上屏（残影与实时布局两者都要）：
    每帧最多 flush 一次最新值（约 60fps，拖动时就在布局，
    不等松手）；flush 后对受影响根递归 Invalidate + 逐控件
    Update 同帧上屏，旧位置像素同帧被擦，不留残影。WebView2
    子树不纳入同步 Update 递归（Chromium 自行合成，强行同步
    只会堵 UI 线程）；不用 WS_EX_COMPOSITED（local.25 实测拖动
    变松手才布局），也不在每个 MouseMove 全树 Update。松手/
    Esc/丢捕获同步 flush 终值。
    local.35 修 Sato 实测三症（竖滚动条+抓手拖影、拖动中底部
    横条冒出、列不重排）：①帧 flush 不再只靠 16ms 定时器——
    WM_TIMER 优先级最低，连续 MouseMove 时消息队列不空、定时
    器被饿死，布局跳帧、移动边界上的高对比标记（滚动条滑块/
    抓手三点）拖出残影；改 MouseMove 里按时间戳节流同步
    flush（距上帧 >=16ms 立即落地），定时器只补最后一帧。
    ②自绘滚动条是覆盖控件、挂在 InlineModelResults 根上，
    不在 RepaintRoot（topSplit）子树内，旧位失效只挂在宿主
    上等 WM_PAINT、拖动期同样被饿死；帧末显式刷新+Update
    全部覆盖条/corner 并强制 PaintOnOwner 直画补非客户区，
    抓手自身最后 Update。③列宽拖动期实时重排（见 FitColumns）。
    local.36 Sato 实测 local.35 后右侧抓手/竖条仍残影。
    根因是帧内顺序：旧序 Apply→RepaintSubtree→覆盖条
    Refresh，列表绘制时旧覆盖条窗口还压在旧位上裁剪绘制，
    移位后露出的旧区只挂低优先级 WM_PAINT，连续 MouseMove
    饿死成拖影；抓手旧区同理。改序 Apply→先 Refresh 覆盖条
    移位（记旧 bounds）→旧区覆盖控件显式 Invalidate+Update
    同步擦除→RepaintSubtree→覆盖条/corner 最后上屏+直画、
    抓手最后 Update。底部横条拉宽出现是既有设计，保留不改。 */
 /* local.44 拖动快照覆盖层：整图交换上屏，鼠标透明
    （HTTRANSPARENT，拖动捕获仍在分隔条上），不抢焦点。 */
 internal sealed class DragSnapshotOverlay : Control {
  public Bitmap Image;
   /* local.51 抓屏覆盖底边锚定：帧内 bounds 先跟
      新矩形、旧图原尺寸贴底（底部提示/尺寸签位置
      不跳，顶部裁剪/主题底垫），随后整块换新抓屏
      图。不拉伸、不用缩放失真。 */
   public bool AlignBottom;
  public DragSnapshotOverlay(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   TabStop=false;Margin=Padding.Empty;
   AccessibleName="拖动预览";
  }
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(PanelTheme.Background);
   if(Image!=null)e.Graphics.DrawImageUnscaled(Image,0,
    AlignBottom?Height-Image.Height:0);
   }
  protected override void WndProc(ref Message message){
   if(message.Msg==0x0084){message.Result=(IntPtr)(-1);return;}
   base.WndProc(ref message);
  }
 }
 /* local.52 抓屏覆盖层改顶层窗（Sato 实测 local.51
    慢拖还好快拖明显闪，日志五次 fallback
    reason=affinity-marker affinity=0 verifyDiff=0.000
    screenFrames=0，覆盖层根本没启用、全程回退
    local.49 实时呈现）。根因：local.51 把覆盖层作
    子控件挂进宿主，SetWindowDisplayAffinity 只接受
    顶层窗（微软文档：hWnd 须 top-level，非顶层调用
    返回 FALSE），亲和没设上、洋红标记被抓到、验证
    必然失败。改无边框顶层 Form：屏幕坐标 bounds、
    WS_EX_NOACTIVATE 不抢焦点/不夺鼠标捕获、
    WS_EX_TRANSPARENT 点击穿透、ShowWithoutActivation，
    owner 挂 AD 根窗保 z 序在其上（见 BeginScreenCapture
    的 GWLP_HWNDPARENT）；旧图原尺寸底边锚定同
    local.51，底部提示/尺寸签不跳。local.44 主区
    子控件覆盖层与筛选行盾牌不动（不抓屏、无亲和
    需求）。 */
 internal sealed class LiveCaptureOverlayForm : Form {
  public Bitmap Image;
  public LiveCaptureOverlayForm(){
   FormBorderStyle=FormBorderStyle.None;
   ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
   AutoScaleMode=AutoScaleMode.None;
   BackColor=PanelTheme.Background;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   TabStop=false;Margin=Padding.Empty;
   AccessibleName="拖动预览";
  }
  protected override bool ShowWithoutActivation{
   get{return true;}}
  protected override CreateParams CreateParams{
   get{
    var parameters=base.CreateParams;
    /* NOACTIVATE|TRANSPARENT：不激活、点击穿透，
       拖动捕获留在分隔条上。 */
    parameters.ExStyle|=0x08000000|0x00000020;
    return parameters;
   }}
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(PanelTheme.Background);
   if(Image==null)return;
   int top=Height-Image.Height;
   /* local.54 扩张填色分舞台：符号格白底/封装格黑底/
      详情主题底并排，单色填必然一处错色。扩张露出的
      条带按旧图边缘像素逐列/逐行复制（顶行向上、右列
      向右），各舞台底色自动延续；内容不缩放。 */
   if(top>0)e.Graphics.DrawImage(Image,
    new Rectangle(0,0,Math.Min(Width,Image.Width),top),
    new Rectangle(0,0,Math.Min(Width,Image.Width),1),
    GraphicsUnit.Pixel);
   if(Width>Image.Width)e.Graphics.DrawImage(Image,
    new Rectangle(Image.Width,Math.Max(0,top),
     Width-Image.Width,Math.Min(Height,Image.Height)),
    new Rectangle(Image.Width-1,0,1,Image.Height),
    GraphicsUnit.Pixel);
   e.Graphics.DrawImageUnscaled(Image,0,top);
  }
  protected override void WndProc(ref Message message){
   if(message.Msg==0x0084){message.Result=(IntPtr)(-1);return;}
   base.WndProc(ref message);
  }
 }
 internal sealed class DragSplitter : Control {
  public bool Vertical=true;
  /* local.34 大抓手：仅底部预览分隔（20px 高）置 true，恢复
     local.20 口径（点径 3/7、间距 7/11、pad 5/6、圆径 13/19）；
     其余四条 8px 分隔保持 local.32 口径（点径 3/4.5、圆径<=7），
     上方两个详情内分隔不变。 */
  public bool LargeGrip;
  public float DefaultPercent=42F;
  public float KeyboardSign=-1F;
  public Func<float> CurrentPercent;
  public Func<Point,float> PercentFromScreenPoint;
  public Action<float> ApplyPercent;
  public Action<float> Committed;
  /* 受影响根（宿主指定）：flush 后只对这一棵子树原子上屏，
     不全树 Update。未指定时退到 Form 下的顶层控件。 */
  public Func<Control> RepaintRoot;
  /* local.44 换呈现方法（Sato 定：压不住就换、不叠补丁）。
     机制判断：local.40 LockWindowUpdate 是 GDI 时代的帘子，
     只抑制绘制；DWM 按每个 HWND 表面合成，Apply 里
     SetWindowPos 移位即被合成，解锁后逐控件 Update 约
     40ms 跨多个 vsync，中间态（旧像素条带/多份重影）
     必然露出来——local.42 选择/顺序只能改中间态长相，
     压不住。42→43 拖动代码未改，深浅两视频同症即此。
     新方法：拖动期快照覆盖层。真实控件照常每帧实时
     布局+绘制（在覆盖层下），每帧画完把受影响区
     DrawToBitmap 成一张图，覆盖层整块交换上屏；拖动
     中屏幕上只有完整帧（帧率仍约 15fps 步进，但不
     涂抹/不闪），松手撤覆盖层露真实控件。取舍：每帧
     多一次整区截图成本；DrawToBitmap 对原生控件走
     WM_PRINT（列表/文本框/自绘均可画，CustomerFlow
     截图同路）；含 WebView2 的根不启用（截图为空白，
     预览分隔仍走旧呈现）。OverlayRoot 指定覆盖区
     （detailSplitter 为 topSplit，不含筛选行/预览）。 */
  public Func<Control> OverlayRoot;
  DragSnapshotOverlay overlay;
  Bitmap overlayBitmap;
  int overlayFrames;double overlayCaptureMs;double overlayVerifyDiff=-1;
  Rectangle overlayRect;
  /* local.48 筛选行盾牌（Sato 视频纠正：拖预览分隔闪的
     是筛选行不是预览区，预览区不动、不加覆盖层）。
     根因证据：筛选行在 layout 第 0 行 Absolute 32px，
     拖预览分隔只改主体/预览 Percent 行，筛选行几何
     全程不变；但 previewSplitter 无 OverlayRoot 走旧
     呈现，每帧 LockWindowUpdate(layout) 把静态筛选行
     一并锁入，Apply 全树 PerformLayout + RepaintSubtree
     (layout) 又把筛选原生下拉卷入失效/呈现，解锁后
     逐控件 Update 约 40ms 跨 vsync，DWM 抓到原生
     ComboBox 白边/白按钮中间态（视频逐帧：单帧单个
     下拉白边、相关性排序白按钮，下一帧恢复）。
     local.47 优先呈现+WM_NCPAINT 接管只改中间态出现
     顺序，压不住 DWM 合成（与 local.44 详情涂抹同
     机制，详情分隔有覆盖层且不加锁所以不闪）。
     修法同 local.44 换呈现：拖动开始 CopyFromScreen
     截当前筛选行（屏幕像素是已呈现的主题终态，不走
     DrawToBitmap/WM_PRINT 原生下拉可能画白按钮的
     路径），静态图覆盖层盖住筛选行整段拖动，真实
     控件在下照常布局/绘制，松手终帧全量重绘后撤
     盾牌。筛选行几何拖动期不变，盾牌 bounds 定死
     不跟帧；几何变了（面板被宿主改尺寸）立即撤盾
     回退旧呈现。旧呈现的锁+排队呈现对主体/预览
     原样保留，detailSplitter 覆盖层路径不受影响。
     local.49 Sato 否决 local.48 预览拉伸盾牌
     （「我要实时变化」）：拉伸初始图已整段撤掉，
     预览改实时 resize + 旧位同步擦除（见
     LiveChildRoot/EraseLiveVacated），筛选行静态
     盾牌保留（几何不变、终态图不影响实时性）。
     盾牌宿主改 InlineModelResults 本身（ShieldHost），
     不再挂 TopmostRoot（AD 宿主容器）：往宿主加
     控件触发整面板布局级联，LibraryPanel.OnLayout
     无条件失效搜索框 inputFrame，擦除先到、边框/
     放大镜重绘被拖动帧饿死（Sato 截图：10k 文本与
     历史按钮在、框线与放大镜消失）。 */
  public Func<Control> ShieldRoot;
  /* 盾牌宿主（local.49）：与被盖区同属一个控件树
     即可，bounds 按屏幕矩形换算；不挂宿主容器。 */
  public Func<Control> ShieldHost;
  /* local.49 预览实时 resize 根（PreviewPane）：
     无 OverlayRoot 的旧呈现里 CollectRepaint 对
     WebView2 子树 return、父容器 WS_CLIPCHILDREN
     盖不住子窗口旧表面，LockWindowUpdate 挡不住
     DWM 几何移位，旧尺寸表面与新尺寸叠加。修法
     不盖图：Apply 前记旧 bounds，几何落地后立刻
     同步擦旧位腾空条带（父容器不透明主题底 +
     腾空区新占用控件同帧 Update），再 RepaintFrame
     画新内容，顺序几何→擦旧位→新内容；WebView2
     格 RedrawWindow(RDW_ALLCHILDREN) 促自身刷新。
     此路径不上 LockWindowUpdate：锁只抑制 GDI
     绘制、挡不住 DWM 合成新几何， deferred 呈现
     反而把腾空条带旧像素留约 40ms。筛选行由静态
     盾牌盖住、搜索框由帧末优先呈现（FramePresented）
     保全程可见。真实 WebView2 每帧随新尺寸 resize
     重排，拖动中即实时变化，不拉伸、不松手才变。 */
  public Func<Control> LiveChildRoot;
  /* 每帧呈现后回调（local.49 搜索框优先呈现）：
     预览分隔帧末由宿主同步重绘搜索框边框/放大镜，
     不等低优先级 WM_PAINT。 */
  public Action FramePresented;
  /* local.49 抓屏判据配套计数：松手日志记实时
     擦除帧数/腾空面积与帧末回调数，Sato 抓屏判
     旧尺寸残留/搜索框消失时对照路径是否真跑、
     区分饿死（回调没跑）与遮挡（回调跑了仍消失）。 */
  int liveFrames;long liveVacatedArea;int presentedFrames;
   /* local.51 覆盖层一次交换（Sato 实测 local.50
      缩放版仍闪且更难看，缩放路径彻底放弃、不作
      回退）：拖预览分隔每帧 CopyFromScreen 抓预览
      区真实像素（含 WebView2 合成表面，DrawToBitmap
      截不到、屏幕像素截得到），覆盖层整块交换
      呈现，真实控件在覆盖层下照常实时 resize+重
      fit。反馈环防护：覆盖层置
      WDA_EXCLUDEFROMCAPTURE，用户看得到、抓屏看不
      到；按下时先抓一帧验非空白，再盖带 4x4 洋红
      标记的图、DwmFlush 后再抓，标记不在第二帧且
      第二帧非空白、与首帧差异小，才证明抓到的确
      是覆盖层下真实预览（含 WebView2 内容）而非
      覆盖层自身。验证不过（亲和不支持/空白/矩形
      出屏）不盖覆盖层，回退 local.49 实时呈现并
      日志说明原因，绝不回退缩放。每帧顺序：Apply
      几何落地→覆盖层 bounds 跟新矩形（旧图底边
      锚定，提示/尺寸签不跳）→旧位擦除+子树呈现
      →CopyFromScreen（local.52 去每帧 DwmFlush）
      抓新矩形→非空白且非陈旧才整块换图。陈旧判
      据：高度变>=4px 而与上一帧重叠区采样几乎全
      同，说明 Chromium 新帧未呈现、抓到的是旧表
      面裁剪（提示会被裁掉），本帧不换图、保留旧
      图底边锚定，下一帧再抓；连续陈旧/空白达阈
      值撤覆盖回退实时呈现。松手终帧再抓一次换图
      后撤覆盖，释放差异记日志。筛选行盾牌/搜索
      框优先呈现/local.44 主区覆盖层/外观常驻预建
      全不动。 */
   public Func<Control> LiveCaptureHost;
   /* local.54 抓屏覆盖区（屏幕矩形）：预览分隔为全受影响区
      （主体+分隔条+预览），拖动期矩形固定、只换图。未接线时
      退到 LiveChildRoot 自身矩形（旧口径）。 */
   public Func<Rectangle> LiveCaptureRect;
   bool screenCaptureActive,screenCaptureDisabled;
   LiveCaptureOverlayForm liveOverlay;
   Bitmap liveBitmap;
   int screenFrames,screenBlank,screenStale,screenFailures;
   int screenConsecutiveBlank,screenConsecutiveStale;
   double screenCaptureMs,screenFlushMs,screenSwapMs,screenVerifyDiff=-1;
   long lastSwapMs;int screenSkipped;
   /* local.56 老师性能方案帧内细粒度计时（ms，每帧
      FlushPending 清零）：erasePlan=Damage Plan 收集+
      失效，paintRect=条/corner 非客户区旧位直画擦除，
      subtreeSelect=子树收集+选择+失效，subtreePaint=
      子树逐控件 Update，barPresent=条/corner/抓手呈现；
      swapDwm=DwmFlush，swapCopy=CopyFromScreen，
      swapValidate=非空白校验，swapPresent=覆盖窗
      bounds 跟随+换图 Invalidate/Update。damageControls/
      damageRects/subtreeSelected 为本帧计划规模，
      swapSkippedFrame=本帧 swap 被 33ms 节流跳过。 */
   double frameErasePlanMs,framePaintRectMs,frameSubtreeSelectMs;
   double frameSubtreePaintMs,frameBarPresentMs;
   double frameSwapDwmMs,frameSwapCopyMs,frameSwapValidateMs;
   double frameSwapPresentMs;
   int frameDamageControls,frameDamageRects,frameSubtreeSelected;
   bool frameSwapSkipped;
   void ResetFrameTimings(){
    frameErasePlanMs=framePaintRectMs=frameSubtreeSelectMs=0;
    frameSubtreePaintMs=frameBarPresentMs=0;
    frameSwapDwmMs=frameSwapCopyMs=frameSwapValidateMs=0;
    frameSwapPresentMs=0;
    frameDamageControls=frameDamageRects=frameSubtreeSelected=0;
    frameSwapSkipped=false;
   }
   /* local.56 Damage Plan（老师方案：Erase+Subtree 合并）：
      旧位擦除不再逐矩形 Invalidate+Update（同一控件随后
      又被 RepaintSubtree 整控件重绘，一帧画两遍），改为
      先把全部损伤矩形按控件合并收集、只失效不绘制，
      再由 RepaintSubtree 一次呈现：计划内控件强制选中，
      子树外的计划控件在同一次呈现动作里先 Update。
      失效矩形口径与旧 EraseOldRect 完全一致（宿主+
      交集后代，跳过覆盖条/corner 与 WebView2），只是
      绘制合并为一遍；帧序（擦除失效→非客户区擦除→
      子树呈现→条/corner 呈现）不变。 */
   sealed class DamagePlan {
    internal readonly Dictionary<Control,List<Rectangle>> Rects=
     new Dictionary<Control,List<Rectangle>>();
    internal readonly List<Control> Order=new List<Control>();
    internal int RectCount;
    internal void Add(Control control,Rectangle rect){
     if(control==null||control.IsDisposed
      ||!control.IsHandleCreated
      ||rect.Width<=0||rect.Height<=0)return;
     List<Rectangle> list;
     if(!Rects.TryGetValue(control,out list)){
      list=new List<Rectangle>();Rects[control]=list;
      Order.Add(control);}
     list.Add(rect);RectCount++;
     control.Invalidate(rect,false);
    }
    internal bool Contains(Control control){
     return control!=null&&Rects.ContainsKey(control);
    }
   }
   DamagePlan pendingDamage;
   bool screenAffinity;
   int screenAffinityError;uint screenAffinityReadback;
   string screenFallbackReason="";
   /* 抓屏非空白判据（纯函数，Local50/51Tests 覆盖）：
      采样像素颜色种类 >=8 且主色占比 <99.5%。
      空白帧（主题底/白/黑单色）种类为 1 被拒；
      真实预览（白符号格+黑封装格+网格）种类多、
      主色远低于阈值。 */
   internal static bool CaptureNonBlank(int[] samples){
    if(samples==null||samples.Length==0)return false;
    var counts=new Dictionary<int,int>();
    int dominant=0;
    foreach(int sample in samples){
     int count;
     counts.TryGetValue(sample,out count);
     counts[sample]=count+1;
     if(count+1>dominant)dominant=count+1;
    }
    return counts.Count>=8
     &&dominant<samples.Length*0.995;
   }
   /* 标记可见判据（纯函数）：洋红标记像素被抓到
      说明排除捕获未生效、抓到的是覆盖层自身。 */
   internal static bool MarkerVisible(int argb){
    int r=(argb>>16)&0xFF,g=(argb>>8)&0xFF,b=argb&0xFF;
    return r>200&&g<80&&b>200;
   }
   /* 底边锚定偏移（纯函数）：旧图贴覆盖层底边，
      底部提示/尺寸签不随 bounds 先行跳动。 */
   internal static int BottomAlignedOffset(
    int overlayHeight,int imageHeight){
    return overlayHeight-imageHeight;
   }
   /* 陈旧抓屏判据（纯函数）：高度已变而重叠区
      几乎全同 = 新帧未呈现的旧表面裁剪，不换图。 */
   internal static bool CaptureStaleExact(
    double overlapDiff,int heightDelta){
    return Math.Abs(heightDelta)>=4&&overlapDiff<=0.0005;
   }
   /* 撤覆盖回退判据（纯函数）：连续空白或连续
      陈旧达阈值，抓屏管线不可用，回退实时呈现。 */
   internal static bool ScreenCaptureFallback(
    int consecutiveBlank,int consecutiveStale){
    return consecutiveBlank>=2||consecutiveStale>=8;
   }
  DragSnapshotOverlay shield;
  Bitmap shieldBitmap;
  Rectangle shieldScreenRect;
  int shieldFrames;
  /* 盾牌可用判据（纯函数，Local48Tests 覆盖）：截屏
     区必须非空且完整落在虚拟屏内，半出屏截到黑边
     宁可不用盾牌回退旧呈现。 */
  internal static bool ShieldUsable(Rectangle screenRect,
   Rectangle virtualScreen){
   return screenRect.Width>0&&screenRect.Height>0
    &&virtualScreen.Contains(screenRect);
  }
  /* 腾空条带（纯函数，Local49Tests 覆盖）：旧矩形
     减新矩形，最多四条（上/下/左/右）；预览只改
     高时为一条横条，完全重合/新含旧时为空。 */
  internal static Rectangle[] VacatedStrips(
   Rectangle oldRect,Rectangle newRect){
   var strips=new List<Rectangle>();
   if(oldRect.Width<=0||oldRect.Height<=0)
    return strips.ToArray();
   var hit=Rectangle.Intersect(oldRect,newRect);
   if(hit.Width<=0||hit.Height<=0){
    strips.Add(oldRect);return strips.ToArray();}
   if(hit.Top>oldRect.Top)strips.Add(new Rectangle(
    oldRect.Left,oldRect.Top,oldRect.Width,
    hit.Top-oldRect.Top));
   if(hit.Bottom<oldRect.Bottom)strips.Add(new Rectangle(
    oldRect.Left,hit.Bottom,oldRect.Width,
    oldRect.Bottom-hit.Bottom));
   if(hit.Left>oldRect.Left)strips.Add(new Rectangle(
    oldRect.Left,hit.Top,hit.Left-oldRect.Left,
    hit.Height));
   if(hit.Right<oldRect.Right)strips.Add(new Rectangle(
    hit.Right,hit.Top,oldRect.Right-hit.Right,
    hit.Height));
   return strips.ToArray();
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern bool RedrawWindow(IntPtr window,
   IntPtr rect,IntPtr region,uint flags);
  const uint RdwInvalidate=0x0001,RdwAllChildren=0x0080,
   RdwUpdateNow=0x0100;
  /* 任一分隔拖动中：ResultScrollBar 据此跳过中间态的
     PaintOnOwner 直画（帧末强制直画与松手补画除外）。 */
  internal static bool AnyDragging;
  bool hover,dragging;
  float startPercent,pendingPercent,startRawPercent,lastAppliedPercent=float.NaN;
  /* 帧节流时钟（local.35）：MouseMove 同步 flush 的时间戳口径，
     不靠 WM_TIMER 推进帧（见类注释）。 */
  internal const int FrameIntervalMs=16;
  static readonly System.Diagnostics.Stopwatch FrameClock=System.Diagnostics.Stopwatch.StartNew();
  long lastFlushMs=-FrameIntervalMs;
  readonly System.Windows.Forms.Timer frameTimer=new System.Windows.Forms.Timer{Interval=16};
  public DragSplitter(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
   /* Dock=Fill 必须在构造里设：TableLayoutPanel 格子里的控件
      默认 Dock=None 且 0 尺寸，分隔条看不见也拖不了（local.14）。 */
   Dock=DockStyle.Fill;Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
   MinimumSize=new Size(8,8);
   TabStop=true;AccessibleRole=AccessibleRole.Separator;Margin=Padding.Empty;
   frameTimer.Tick+=delegate{frameTimer.Stop();if(dragging)UiGuard.Run("drag frame timer",delegate{FlushPending(false);});};
  }
  protected override void Dispose(bool disposing){
   if(disposing){EndOverlay();EndShield();EndScreenCapture();
    frameTimer.Dispose();}
   base.Dispose(disposing);
  }
  void BeginShield(){
   EndShield();
   shieldFrames=0;
   if(ShieldRoot==null)return;
   try{
    var root=ShieldRoot();
    var host=ShieldHost!=null?ShieldHost():TopmostRoot();
    if(root==null||root.IsDisposed||!root.Visible
     ||root.Width<=0||root.Height<=0
     ||host==null||host==root)return;
    var screenRect=root.RectangleToScreen(root.ClientRectangle);
    if(!ShieldUsable(screenRect,SystemInformation.VirtualScreen))
     return;
    var bitmap=new Bitmap(screenRect.Width,screenRect.Height,
     System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    using(var graphics=Graphics.FromImage(bitmap))
     graphics.CopyFromScreen(screenRect.Location,Point.Empty,
      screenRect.Size);
    shieldBitmap=bitmap;
    shieldScreenRect=screenRect;
    shield=new DragSnapshotOverlay{Image=shieldBitmap};
    shield.Bounds=host.RectangleToClient(screenRect);
    host.Controls.Add(shield);
    shield.BringToFront();
    shield.Invalidate();shield.Update();
   }catch(Exception error){
    DrawGuard.LogOnce("DragShield.Begin",error);
    EndShield(); /* 截屏失败回退旧呈现，不阻塞拖动 */
   }
  }
  void EndShield(){
   int frames=shieldFrames;shieldFrames=0;
   if(shield!=null){
    try{
     if(shield.Parent!=null)shield.Parent.Controls.Remove(shield);
     shield.Dispose();
    }catch(Exception){}
    shield=null;
    if(frames>0)UserLog.Write("Drag shield frames="+frames);
   }
   if(shieldBitmap!=null){shieldBitmap.Dispose();shieldBitmap=null;}
   shieldScreenRect=Rectangle.Empty;
  }
  /* 帧内盾牌几何校验：筛选行屏幕矩形变了（宿主改
     面板尺寸/移动）静态图就对不齐，撤盾回退旧呈现；
     不变则只计数，图与 bounds 全程不动。 */
  void CheckShield(){
   if(shield==null||shield.IsDisposed)return;
   try{
    var root=ShieldRoot!=null?ShieldRoot():null;
    if(root==null||root.IsDisposed
     ||root.RectangleToScreen(root.ClientRectangle)
      !=shieldScreenRect){EndShield();return;}
    shieldFrames++;
   }catch(Exception){EndShield();}
  }
  /* percent 为后侧（或宿主定义侧）占弹性池的百分比：
     先钳百分比范围，再按像素下限钳（池子太小放不下双下限时
     只用百分比范围，避免钳出反转区间）。 */
  internal static float ClampPercent(float percent,int poolPx,int minBeforePx,int minAfterPx,float minPercent,float maxPercent){
   if(float.IsNaN(percent)||float.IsInfinity(percent))percent=minPercent;
   percent=Math.Min(maxPercent,Math.Max(minPercent,percent));
   if(poolPx>0&&poolPx>=minBeforePx+minAfterPx){
    float low=100F*minAfterPx/poolPx;
    float high=100F*(poolPx-minBeforePx)/poolPx;
    if(low<=high)percent=Math.Min(high,Math.Max(low,percent));
   }
   return percent;
  }
  /* delta 增量（纯函数）：抓取点不在中心时偏移被起点原始值吸收。 */
  internal static float DeltaPercent(float startPercent,float startRawPercent,float currentRawPercent){
   return startPercent+(currentRawPercent-startRawPercent);
  }
  /* Apply 未变守卫（纯函数，Local34Tests 覆盖）：帧内 pending 与
     上次已应用值相同就不重复 Apply/重绘；终值 flush 传 force。 */
  internal static bool ShouldFlush(float pending,float lastApplied,bool force){
   return force||pending!=lastApplied;
  }
  /* 帧到期（纯函数，Local35Tests 覆盖）：距上帧 flush 满一个
     帧间隔就在当前 MouseMove 同步落地；未满只存 pending 等
     定时器补尾帧。时钟回绕/异常（now<last）按到期处理，
     宁可多 flush 一帧也不饿死拖动。 */
  internal static bool ShouldFlushNow(long nowMs,long lastFlushMs,int intervalMs){
   return nowMs<lastFlushMs||nowMs-lastFlushMs>=intervalMs;
  }
  float Current(){return CurrentPercent!=null?CurrentPercent():DefaultPercent;}
  /* 抓手三点几何（纯函数，Local17/32/34Tests 覆盖）：常态 3px
     弱色间距 7，悬停/拖动间距拉到 11 并转强调色；小抓手 hot
     点径 4.5（8px 分隔内淡色圆环可见，local.32），大抓手 hot
     点径 7（local.20，20px 预览条放得下）。命中区仍是整个分隔条。 */
  internal static RectangleF[] GripDots(bool vertical,int width,int height,bool hot){
   return GripDots(vertical,width,height,hot,false);
  }
  internal static RectangleF[] GripDots(bool vertical,int width,int height,bool hot,bool largeGrip){
   float diameter=hot?(largeGrip?7F:4.5F):3F,spacing=hot?11F:7F;
   var dots=new RectangleF[3];
   /* 方向按分隔：竖分隔竖排、横分隔横排（local.20 澄清）。 */
   for(int i=-1;i<=1;i++)
    dots[i+1]=vertical
     ?new RectangleF(width/2F-diameter/2F,height/2F+i*spacing-diameter/2F,diameter,diameter)
     :new RectangleF(width/2F+i*spacing-diameter/2F,height/2F-diameter/2F,diameter,diameter);
   return dots;
  }
  /* 中间淡色圆（纯函数，Local27/32/34Tests 覆盖）：直径 =
     点径 + pad*2（pad 常态 5 / hot 6），再钳到短边-1 以内画
     正圆居中，四周留内边距不裁边成压扁段。小抓手 8px 分隔内
     圆径<=7；大抓手 20px 预览条内圆径 13/19（local.20）。 */
  internal static RectangleF GripCircle(bool vertical,int width,int height,bool hot){
   return GripCircle(vertical,width,height,hot,false);
  }
  internal static RectangleF GripCircle(bool vertical,int width,int height,bool hot,bool largeGrip){
   var mid=GripDots(vertical,width,height,hot,largeGrip)[1];
   float pad=hot?6F:5F;
   float diameter=Math.Min(mid.Width+pad*2,Math.Min(width,height)-1F);
   if(diameter<0)diameter=0;
   return new RectangleF(width/2F-diameter/2F,height/2F-diameter/2F,diameter,diameter);
  }
  protected override void OnPaint(PaintEventArgs e){
   try{
    e.Graphics.FillRectangle(DrawCache.Brush(BackColor),ClientRectangle);
    bool hot=dragging||hover; /* 焦点不算 hot：拖完分隔条仍持焦，强调必须立即消失（local.18）。 */
    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    /* 中间淡色正圆（GripCircle 钳制），悬停/拖动转淡强调色；
       三点同步变大强调。 */
    var gripDots=GripDots(Vertical,Width,Height,hot,LargeGrip);
    var circle=GripCircle(Vertical,Width,Height,hot,LargeGrip);
    e.Graphics.FillEllipse(DrawCache.Brush(hot?Color.FromArgb(64,PanelTheme.Focus):PanelTheme.Hover),circle);
    var gripBrush=DrawCache.Brush(hot?PanelTheme.Focus:PanelTheme.Muted);
    foreach(var dot in gripDots)e.Graphics.FillEllipse(gripBrush,dot);
    if(Focused&&ShowFocusCues)using(var pen=new Pen(PanelTheme.Focus)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;e.Graphics.DrawRectangle(pen,0,0,Math.Max(0,Width-1),Math.Max(0,Height-1));}
   }catch(Exception error){DrawGuard.LogOnce("DragSplitter.Paint",error);}
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Cursor=Vertical?Cursors.SizeWE:Cursors.SizeNS;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(e.Button!=MouseButtons.Left||!Enabled)return;
   Focus();dragging=true;AnyDragging=true;
   /* local.40 横条冻结在首帧 Apply 前捕获拖前状态：等首个
      WM_SIZE 再捕获时原生已翻转，冻结基线本身就是错的。 */
   BeginDragNotifications();
   liveFrames=0;liveVacatedArea=0;presentedFrames=0;
   BeginShield(); /* local.48 先截筛选行终态再动布局 */
   /* local.51 抓屏覆盖优先，验证不过回退
      local.49 实时呈现（缩放已放弃）。 */
   BeginScreenCapture();
   BeginOverlay();
   startPercent=pendingPercent=lastAppliedPercent=Current();
   startRawPercent=PercentFromScreenPoint!=null?PercentFromScreenPoint(PointToScreen(e.Location)):startPercent;
   /* 首个 MouseMove 立即 flush（不等一帧），hot 抓手同步上屏。 */
   lastFlushMs=FrameClock.ElapsedMilliseconds-FrameIntervalMs;
   Capture=true;Invalidate();Update();
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(!dragging||PercentFromScreenPoint==null)return;
   /* 帧合并 + 时间戳节流（local.35）：只存最新 pending；距上帧
      满 16ms 就在本次 MouseMove 同步 flush 落地（WM_TIMER 在
      连续移动时被饿死、只靠它会跳帧拖影），未满帧只启动
      定时器补最后一帧。MouseMove 再密也至多一帧一布局。 */
   float raw=PercentFromScreenPoint(PointToScreen(e.Location));
   pendingPercent=DeltaPercent(startPercent,startRawPercent,raw);
   if(ShouldFlushNow(FrameClock.ElapsedMilliseconds,lastFlushMs,FrameIntervalMs))
    FlushPending(false);
   else if(!frameTimer.Enabled)frameTimer.Start();
  }
  /* 一帧落地（local.36 顺序）：Apply 布局→先 Refresh 覆盖条
     移位→旧区同步擦除+受影响根原子上屏→覆盖条/corner 最后
     上屏、抓手最后 Update。未变守卫挡掉同值重复帧；force
     用于终值/Esc/键盘/双击。16ms 时间戳节流不变，实时布局
     不丢，不用 WS_EX_COMPOSITED。 */
  void FlushPending(bool force){
   // Drag apply/repaint runs from mouse handlers and the frame timer;
   // contain any throw here so it cannot escape into AD's dialog.
   UiGuard.Run("drag flush",delegate{FlushPendingCore(force);});
  }
  void FlushPendingCore(bool force){
   frameTimer.Stop();
   lastFlushMs=FrameClock.ElapsedMilliseconds;
   if(ApplyPercent==null||!ShouldFlush(pendingPercent,lastAppliedPercent,force))return;
   lastAppliedPercent=pendingPercent;
   /* local.37 快照提前兜底：gripOld+barOld/cornerOld（含旧
      paintRect）在 ApplyPercent 前记。拖动期已禁嵌套刷新、
      条不在 Apply 内移位，快照时机对拖动帧非决定性；非拖动
      双击/键盘路径 AnyDragging=false、条仍可能在 Apply 内
      移位，靠提前快照兜住旧位擦除。local.39 快照同时记
      受影响子树各控件尺寸，帧末只重绘尺寸真变的控件。 */
   /* local.54 计时含快照：watch 在 CaptureFrameSnapshot
      前启动，snap 段单独记，apply 段不含快照。 */
   bool logFrame=AnyDragging&&DragFrameLog.Enabled;
   var watch=logFrame?System.Diagnostics.Stopwatch.StartNew():null;
   ResetFrameTimings();
   if(logFrame)DragFrameLog.ResetFrame();
   var snapshot=CaptureFrameSnapshot();
   double snapMs=logFrame?watch.Elapsed.TotalMilliseconds:0;
   if(logFrame)watch.Restart();
   /* local.39 帧三段计时：Apply / RepaintFrame 分段，
      产品图 HQ 缩放由 DetailImageBox 累计进 DragFrameLog。 */
   /* local.40 方案 B（默认关）：开关开且拖动中，锁受影响根
      包住 Apply+RepaintFrame 的布局/失效部分，呈现动作排队
      到解锁后按原帧序执行（见 AtomicDrag 注释）。锁失败退回
      非原子帧。try/finally 保证异常/Esc/松手终帧都解锁，
      绝不留锁死窗口；排队呈现也在 finally 里解锁后执行，
      单个呈现动作抛错不掩盖原异常、不阻断其余呈现。 */
   /* local.44 外部方案评估落地（去帧内 Update）：覆盖层
      在场时真实控件在覆盖层下逐控件 Update 是纯浪费
      （画完又截图画一遍），且逐块上屏正是涂抹来源。
      覆盖期不上 LockWindowUpdate、不执行排队呈现
      （EraseOldRect/RepaintSubtree/PaintOnOwner 只失效、
      呈现动作丢弃），帧末 DrawToBitmap 截图整块交换；
      松手终帧 RepaintFrame 全量画真实控件后撤覆盖层。
      无覆盖层时（预览分隔/截图失败回退）保持 local.40
      锁+排队呈现。WM_SETREDRAW/RedrawWindow fence 与
      IMessageFilter 拦截不采用：前者恢复后仍逐 HWND
      顺序画、DWM 中间态还在，后者拦不住同步发送的
      WM_PAINT（UpdateWindow/RedrawWindow 直达 WndProc，
      AD 宿主泵下 IMessageFilter 也未必触发）；paint
      fence 只消半成品绘制、消不掉 DWM 已移位子窗口的
      半成品几何，覆盖层路径叠 fence 多余，只给旧呈现
      路径（WebView2 预览分隔/截图回退）保留锁，锁释放
      与 EndOverlay 同走 finally 兜底，异常不冻窗口。 */
   bool overlayActive=AnyDragging&&overlay!=null&&!overlay.IsDisposed;
   /* local.49 实时预览路径不上锁（见 LiveChildRoot
      注释）：几何落地后同步擦旧位+同步呈现，
      WebView2 实时 resize 不被 deferred 拖住。 */
   bool liveResize=LiveChildRoot!=null;
   Control lockRoot=null;
   if(AtomicDrag.Enabled&&AnyDragging&&!overlayActive
    &&!liveResize){
    lockRoot=AffectedRoot();
    if(!AtomicDrag.ShouldLock(true,true,lockRoot!=null&&lockRoot.IsHandleCreated))
     lockRoot=null;
   }
   var deferred=overlayActive||lockRoot!=null?new List<Action>():null;
   bool locked=false;
   double applyMs=0,eraseMs=0,subtreeMs=0,swapMs=0,presentMs=0;
   try{
    locked=lockRoot!=null&&AtomicDrag.TryLock(lockRoot);
    if(!locked&&!overlayActive)deferred=null; /* 锁失败：本帧走 local.39 原帧序 */
    ApplyPercent(pendingPercent);
    /* local.54 预览残影真修（Sato local.53 视频逐帧：4.76-6.82s
       预览尺寸大/小逐帧跳变、预览上方详情文字按钮多份重叠；
       日志覆盖层已启用 capture=1、apply 约 25ms、swap 约 20ms、
       total 约 50ms）。local.51-53 只盖预览矩形：Apply 后真实
       布局先动（详情/列表移位、预览改高），约 45ms 后才抓屏
       换图，中间 DWM 合成出「新详情位置+旧尺寸预览图」叠加，
       且 local.53 只失效不绘制时抓到的本身就是未绘中间态、
       被当新帧换上屏。修法同 local.44 已验证模式扩到抓屏：
       覆盖层盖全受影响区（主体+分隔条+预览，矩形拖动期固定
       只换图），中间态全在覆盖层下；抓屏前同步擦旧位+同步
       绘制子树（恢复 local.49 同步呈现，不再只失效），抓到的
       是完整帧再整块交换。屏幕上只有上一完整帧与下一完整帧，
       无双像、无空带；实时布局照常每帧落地，不缩放。帧成本
       回到同步绘制量级（对照 local.52 repaint 中位 59ms），
       以完整帧步进换不闪。验证不过仍回退 local.49 实时呈现。 */
    applyMs=logFrame?watch.Elapsed.TotalMilliseconds:0;
    if(logFrame)watch.Restart();
    if(liveResize)EraseLiveVacated(snapshot);
    eraseMs=logFrame?watch.Elapsed.TotalMilliseconds:0;
    RepaintFrame(snapshot,AnyDragging,deferred);
   }finally{
    if(locked)AtomicDrag.Unlock();
    if(deferred!=null&&!overlayActive)foreach(var present in deferred){
     try{present();}catch(Exception error){DrawGuard.LogOnce("AtomicDrag.Present",error);}
    }
   }
   /* local.44：真实控件已布局+绘制完毕，截图整块交换
      覆盖层，屏幕上只出现完整帧。 */
   if(logFrame)subtreeMs=watch.Elapsed.TotalMilliseconds-eraseMs;
   RefreshOverlay();
   CheckShield();
   /* local.51 每帧抓屏整块交换（拖动帧与松手/
      Esc 终帧都抓，终帧图与真实表面一致再撤）。 */
   if(screenCaptureActive){
    var swapWatch=logFrame?System.Diagnostics.Stopwatch.StartNew():null;
    SwapScreenCapture(force);
    if(logFrame)swapMs=swapWatch.Elapsed.TotalMilliseconds;
   }
   /* 帧末优先呈现回调（搜索框边框/放大镜同步
      重绘，不等被拖动帧饿死的 WM_PAINT）。 */
   if(FramePresented!=null){
    presentedFrames++;
    var presentWatch=logFrame?System.Diagnostics.Stopwatch.StartNew():null;
    try{FramePresented();}
    catch(Exception error){
     DrawGuard.LogOnce("DragSplitter.FramePresented",error);}
    if(logFrame)presentMs=presentWatch.Elapsed.TotalMilliseconds;
   }
   if(logFrame){
    var inv=System.Globalization.CultureInfo.InvariantCulture;
    /* local.56 细粒度分段（老师方案）：erase 拆
       erasePlan/paintRect，subtree 拆 select/paint，
       swap 拆 dwm/copy/validate/present，附 Damage
       Plan 规模与 applyFast/swapSkip 标记；分段值同时
       进 segP95 汇总，对照 p95 101.2ms 逐段看。 */
    DragFrameLog.RecordSegments(new Dictionary<string,double>{
     {"apply",applyMs},{"erase",eraseMs},
     {"subtree",subtreeMs},{"swap",swapMs},
     {"dwm",frameSwapDwmMs},{"copy",frameSwapCopyMs},
     {"validate",frameSwapValidateMs},
     {"present",frameSwapPresentMs}});
    DragFrameLog.RecordFrame(applyMs,watch.Elapsed.TotalMilliseconds,locked,
     "snap="+snapMs.ToString("0.0",inv)
     +"ms erase="+eraseMs.ToString("0.0",inv)
     +"ms erasePlan="+frameErasePlanMs.ToString("0.0",inv)
     +"ms paintRect="+framePaintRectMs.ToString("0.0",inv)
     +"ms subtree="+subtreeMs.ToString("0.0",inv)
     +"ms subtreeSelect="+frameSubtreeSelectMs.ToString("0.0",inv)
     +"ms subtreePaint="+frameSubtreePaintMs.ToString("0.0",inv)
     +"ms barPresent="+frameBarPresentMs.ToString("0.0",inv)
     +"ms swap="+swapMs.ToString("0.0",inv)
     +"ms dwm="+frameSwapDwmMs.ToString("0.0",inv)
     +"ms copy="+frameSwapCopyMs.ToString("0.0",inv)
     +"ms validate="+frameSwapValidateMs.ToString("0.0",inv)
     +"ms swapPresent="+frameSwapPresentMs.ToString("0.0",inv)
     +"ms present="+presentMs.ToString("0.0",inv)
     +"ms damage="+frameDamageControls+"/"+frameDamageRects
     +" selected="+frameSubtreeSelected
     +(DragFrameLog.ApplyFast?" applyFast=1":"")
     +(frameSwapSkipped?" swapSkip=1":"")
     +(screenCaptureActive?" capture=1":""),snapMs);
   }
  }
  Control OverlayAreaRoot(){
   if(OverlayRoot==null)return null;
   try{
    var root=OverlayRoot();
    return root!=null&&!root.IsDisposed&&root.Visible
     &&root.Width>0&&root.Height>0?root:null;
   }catch(Exception){return null;}
  }
  Bitmap CaptureOverlay(Control root){
   var bitmap=new Bitmap(root.Width,root.Height,
    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   root.DrawToBitmap(bitmap,new Rectangle(0,0,root.Width,root.Height));
   /* 覆盖条/corner 画进快照图（同 PaintBar、host 坐标
      偏移换算到 root 客户区）：条本体压覆盖层下冻结，
      图上条与列表同帧，不双条、不差一帧；露边
      差集同帧填进快照（local.48，见下），
      PaintExposedEdge 直画在覆盖层下被盖、只留
      旧呈现路径。 */
   try{
    var host=TopmostRoot();
    if(host!=null){
     var bars=new List<ResultScrollBar>();
     var corners=new List<ResultScrollCorner>();
     CollectScrollBars(host,bars,corners);
     using(var graphics=Graphics.FromImage(bitmap)){
      foreach(var bar in bars){
       /* local.48 露边差集先填轨道色再画条：差集里
          的原生条像素已被 DrawToBitmap 截进快照，
          不填就是快照里的原生白边（覆盖条隐藏时
          差集为整条，故不可见也处理）。 */
       bar.PaintExposedInto(graphics,root);
       if(!bar.Visible||bar.Parent==null)continue;
       var at=root.PointToClient(bar.Parent.PointToScreen(bar.Bounds.Location));
       var area=new Rectangle(at,bar.Size);
       if(area.IntersectsWith(new Rectangle(0,0,bitmap.Width,bitmap.Height)))
        bar.PaintInto(graphics,area);
      }
      foreach(var corner in corners){
       if(!corner.Visible||corner.Parent==null)continue;
       var at=root.PointToClient(corner.Parent.PointToScreen(corner.Bounds.Location));
       var area=new Rectangle(at,corner.Size);
       if(area.IntersectsWith(new Rectangle(0,0,bitmap.Width,bitmap.Height)))
        corner.PaintInto(graphics,area);
      }
     }
    }
   }catch(Exception error){DrawGuard.LogOnce("DragOverlay.PaintBars",error);}
   return bitmap;
  }
  /* 截图正确性比对（外部审核+local.48 外部核对
     缺口）：去帧内 Update 后 DrawToBitmap 不能依赖
     先画。拖动开始静止状态截两帧比对——第一帧未先
     Update、第二帧全树 Update 后截，采样像素差异
     超阈值说明截图依赖先画/原生控件未结算，本次
     拖动禁用覆盖层回退旧呈现。原每 8px 采样、阈值
     2% 偏粗且只验静止态，覆盖不到拖动中间态；
     local.48 收紧为每 4px 采样、阈值 1%，并在
     拖动第 3 帧加中间态同法验证（见 RefreshOverlay，
     只验一次不拖帧成本）。阈值留 1% 不再收紧：
     光标闪烁/悬停等小面积合法变化不误禁用覆盖层。
     差异记 UserLog，实机可回看。 */
  internal static bool OverlayCaptureAcceptable(double diff){
   return diff<=0.01;
  }
  internal static double BitmapDiffRatio(Bitmap a,Bitmap b){
   if(a==null||b==null||a.Width!=b.Width||a.Height!=b.Height)return 1;
   int sampled=0,different=0;
   for(int y=0;y<a.Height;y+=4)for(int x=0;x<a.Width;x+=4){
    sampled++;
    var pa=a.GetPixel(x,y);var pb=b.GetPixel(x,y);
    if(Math.Abs(pa.R-pb.R)>8||Math.Abs(pa.G-pb.G)>8
     ||Math.Abs(pa.B-pb.B)>8)different++;
   }
   return sampled>0?(double)different/sampled:1;
  }
  void BeginOverlay(){
   EndOverlay();
   overlayFrames=0;overlayCaptureMs=0;overlayVerifyDiff=-1;
   var root=OverlayAreaRoot();
   if(root==null)return;
   try{
    var host=TopmostRoot();
    if(host==null||host==root)return;
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var first=CaptureOverlay(root);
    root.Invalidate(true);root.Update();
    var second=CaptureOverlay(root);
    overlayCaptureMs+=watch.Elapsed.TotalMilliseconds;
    overlayVerifyDiff=BitmapDiffRatio(first,second);
    first.Dispose();
    if(!OverlayCaptureAcceptable(overlayVerifyDiff)){
     second.Dispose();
     UserLog.Write("Drag overlay disabled: capture depends on prior paint, diff="
      +overlayVerifyDiff.ToString("0.000"));
     return; /* 回退旧呈现（锁+排队 Update） */
    }
    overlayCaptureMs=0; /* 验证双截不计入帧均值 */
    overlayBitmap=second;
    overlay=new DragSnapshotOverlay{Image=overlayBitmap};
    /* 覆盖层 bounds 拖动开始定死受影响区、帧内不改
       （外部三问）：每帧跟 root 改 bounds 会让 DWM 在
       Apply 后合成新几何而覆盖层旧 bounds 露半成品；
       截图 rect 与 bounds 同一矩形（root 客户区经屏幕
       换算到 host），不靠 BorderStyle=None 相等。 */
    overlayRect=host.RectangleToClient(
     root.RectangleToScreen(root.ClientRectangle));
    overlay.Bounds=overlayRect;
    host.Controls.Add(overlay);
    overlay.BringToFront();
    /* 覆盖滚动条/corner 压在覆盖层下（不提 z 序防双条），
       条由 CaptureOverlay 画进快照图与列表同帧。 */
    overlay.Invalidate();overlay.Update();
   }catch(Exception error){
    DrawGuard.LogOnce("DragOverlay.Begin",error);
    EndOverlay(); /* 截图失败回退旧呈现，不阻塞拖动 */
   }
  }
  void RefreshOverlay(){
   if(overlay==null||overlay.IsDisposed)return;
   var root=OverlayAreaRoot();
   if(root==null){EndOverlay();return;}
   try{
    var host=overlay.Parent;
    if(host==null){EndOverlay();return;}
    var current=host.RectangleToClient(
     root.RectangleToScreen(root.ClientRectangle));
    if(current!=overlayRect){EndOverlay();return;}
    /* 帧内只换图不改 bounds；先 Update 上屏再 Dispose
       旧图（顺序保留）。 */
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var next=CaptureOverlay(root);
    overlayCaptureMs+=watch.Elapsed.TotalMilliseconds;
    overlayFrames++;
    /* local.48 中间态验证（只第 3 帧一次）：布局已
       变的拖动帧同法双截比对，截图依赖先画则本帧
       换用 Update 后截的图、随后撤覆盖层回退旧
       呈现，不带病拖完整段。 */
    bool midVerifyFailed=false;
    if(overlayFrames==3){
     root.Invalidate(true);root.Update();
     var verify=CaptureOverlay(root);
     double midDiff=BitmapDiffRatio(next,verify);
     UserLog.Write("Drag overlay mid_diff="
      +midDiff.ToString("0.000"));
     if(OverlayCaptureAcceptable(midDiff))verify.Dispose();
     else{next.Dispose();next=verify;midVerifyFailed=true;}
    }
    var previous=overlayBitmap;
    overlayBitmap=next;overlay.Image=next;
    overlay.Invalidate();overlay.Update();
    if(previous!=null)previous.Dispose();
    if(midVerifyFailed){
     UserLog.Write("Drag overlay disabled mid-drag: "
      +"capture depends on prior paint");
     EndOverlay();
    }
   }catch(Exception error){
    DrawGuard.LogOnce("DragOverlay.Refresh",error);
    EndOverlay();
   }
  }
  void EndOverlay(){
   int frames=overlayFrames;overlayFrames=0;
   var lastBitmap=overlayBitmap;
   if(overlay!=null&&frames>0)
    UserLog.Write("Drag overlay frames="+frames
     +" capture_avg_ms="+(overlayCaptureMs/Math.Max(1,frames)).ToString("0.0")
     +" verify_diff="+overlayVerifyDiff.ToString("0.000"));
   /* 松手画面比对（外部三问）：撤覆盖层后真实控件
      Update，再 CopyFromScreen 与最后一帧快照比对，
      差值记日志——验表头 NM_CUSTOMDRAW/PRF_NONCLIENT
      原生条/自绘控件尺寸缓存失效是否进快照。 */
   bool compare=overlay!=null&&frames>0&&lastBitmap!=null;
   if(overlay!=null){
    try{
     if(overlay.Parent!=null)overlay.Parent.Controls.Remove(overlay);
     overlay.Dispose();
    }catch(Exception){}
    overlay=null;
   }
   if(compare){
    try{
     var root=OverlayAreaRoot();
     if(root!=null&&root.Width==lastBitmap.Width&&root.Height==lastBitmap.Height){
      root.Update();
      using(var screen=new Bitmap(root.Width,root.Height))
      using(var graphics=Graphics.FromImage(screen)){
       graphics.CopyFromScreen(root.PointToScreen(Point.Empty),
        Point.Empty,new Size(root.Width,root.Height));
       UserLog.Write("Drag overlay release_diff="
        +BitmapDiffRatio(lastBitmap,screen).ToString("0.000"));
      }
     }
    }catch(Exception error){DrawGuard.LogOnce("DragOverlay.ReleaseCompare",error);}
   }
   if(overlayBitmap!=null){overlayBitmap.Dispose();overlayBitmap=null;}
  }
  /* 一帧旧位快照（local.37）：抓手/覆盖条/corner 的旧父级、
     旧 bounds 与旧 paintRect（非客户区擦除用）。 */
  sealed class FrameSnapshot {
   public Control GripParent;public Rectangle GripOld;
   /* local.49 实时预览根 Apply 前旧位（屏幕矩形+
      父容器），帧内擦腾空条带用。 */
   public Control LiveParent;public Rectangle LiveOldScreen;
   /* local.39：Apply 前受影响子树各控件尺寸，帧末缩重绘范围用。
      local.42：同时记 bounds（父坐标）——只移位未改尺寸的
      控件（详情变窄时 80px 标签列、72px Designator 框、页签
      按钮、分隔条本身）旧像素靠父容器擦除，只看尺寸会漏。 */
   public readonly Dictionary<Control,Size> Sizes=new Dictionary<Control,Size>();
   public readonly Dictionary<Control,Rectangle> BoundsBefore=new Dictionary<Control,Rectangle>();
   public readonly List<ResultScrollBar> Bars=new List<ResultScrollBar>();
   public readonly List<KeyValuePair<Control,Rectangle>> BarOld=new List<KeyValuePair<Control,Rectangle>>();
   public readonly List<Rectangle> BarPaintOld=new List<Rectangle>();
   public readonly List<ResultScrollCorner> Corners=new List<ResultScrollCorner>();
   public readonly List<KeyValuePair<Control,Rectangle>> CornerOld=new List<KeyValuePair<Control,Rectangle>>();
   public readonly List<Rectangle> CornerPaintOld=new List<Rectangle>();
  }
  FrameSnapshot CaptureFrameSnapshot(){
   var snapshot=new FrameSnapshot{GripParent=Parent,GripOld=Visible?Bounds:Rectangle.Empty};
   if(LiveChildRoot!=null){
    try{
     var live=LiveChildRoot();
     if(live!=null&&!live.IsDisposed&&live.Visible
      &&live.Parent!=null&&live.Width>0&&live.Height>0){
      snapshot.LiveParent=live.Parent;
      snapshot.LiveOldScreen=
       live.RectangleToScreen(live.ClientRectangle);
     }
    }catch(Exception){}
   }
   var sized=new List<Control>();
   CollectRepaint(AffectedRoot(),sized);
   foreach(var control in sized){snapshot.Sizes[control]=control.Size;snapshot.BoundsBefore[control]=control.Bounds;}
   CollectScrollBars(TopmostRoot(),snapshot.Bars,snapshot.Corners);
   foreach(var bar in snapshot.Bars){
    snapshot.BarOld.Add(new KeyValuePair<Control,Rectangle>(bar.Parent,bar.Visible?bar.Bounds:Rectangle.Empty));
    snapshot.BarPaintOld.Add(bar.Visible?bar.PaintRect:Rectangle.Empty);
   }
   foreach(var corner in snapshot.Corners){
    snapshot.CornerOld.Add(new KeyValuePair<Control,Rectangle>(corner.Parent,corner.Visible?corner.Bounds:Rectangle.Empty));
    snapshot.CornerPaintOld.Add(corner.Visible?corner.PaintRect:Rectangle.Empty);
   }
   return snapshot;
  }
  /* local.49 实时预览旧位同步擦除：Apply 已把
     WebView2 子窗口移到新几何，旧位腾空条带立刻
     由父容器（layout，不透明主题底、只垫底色不画
     位图）Invalidate+Update 擦掉，条带新占用控件
     （topSplit/previewBar）同帧同步呈现，旧尺寸
     表面不再与新尺寸叠加；随后 RedrawWindow
     RDW_ALLCHILDREN 促 WebView2 格自身刷新新尺寸
     内容（不带 RDW_ERASE，擦除底色走
     DefaultBackgroundColor 主题色不露白）。 */
  void EraseLiveVacated(FrameSnapshot snapshot){
   try{
    var live=LiveChildRoot!=null?LiveChildRoot():null;
    var parent=snapshot.LiveParent;
    if(live==null||live.IsDisposed||parent==null
     ||parent.IsDisposed||!parent.IsHandleCreated)return;
    if(snapshot.LiveOldScreen.Width>0
     &&snapshot.LiveOldScreen.Height>0){
     var newScreen=live.Visible
      ?live.RectangleToScreen(live.ClientRectangle)
      :Rectangle.Empty;
     foreach(var strip in VacatedStrips(
      snapshot.LiveOldScreen,newScreen)){
      liveVacatedArea+=(long)strip.Width*strip.Height;
      /* local.56 Damage Plan：只收集失效，绘制合并到
         本帧 RepaintFrame 子树呈现一遍（抓屏前仍是
         完整帧，帧序不变）。 */
      AddDamage(parent,parent.RectangleToClient(strip));
     }
     liveFrames++;
    }
    /* local.54 同步促 WebView2 格刷新新尺寸再抓屏。 */
    if(live.IsHandleCreated)
     RedrawWindow(live.Handle,IntPtr.Zero,IntPtr.Zero,
      RdwInvalidate|RdwAllChildren|RdwUpdateNow);
   }catch(Exception error){
    DrawGuard.LogOnce("DragSplitter.EraseLiveVacated",error);}
  }
  /* local.51 抓屏一次交换（定因与验证口径见
     LiveCaptureHost 字段注释）：同步 CopyFromScreen，
     不走 CapturePreviewAsync、不缩放、不拉伸。 */
  [System.Runtime.InteropServices.DllImport("user32.dll",
   SetLastError=true)]
  static extern bool SetWindowDisplayAffinity(
   IntPtr window,uint affinity);
  [System.Runtime.InteropServices.DllImport("user32.dll",
   SetLastError=true)]
  static extern bool GetWindowDisplayAffinity(
   IntPtr window,out uint affinity);
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern IntPtr GetAncestor(IntPtr window,uint flags);
  [System.Runtime.InteropServices.DllImport("user32.dll",
   EntryPoint="SetWindowLongPtrW",SetLastError=true)]
  static extern IntPtr SetWindowLongPtr(
   IntPtr window,int index,IntPtr value);
  [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
  static extern int DwmFlush();
  const uint WdaExcludeFromCapture=0x00000011;
  Rectangle LiveScreenRect(){
   try{
    if(LiveCaptureRect!=null){
     var rect=LiveCaptureRect();
     if(rect.Width>0&&rect.Height>0)return rect;
     return Rectangle.Empty;
    }
    var live=LiveChildRoot!=null?LiveChildRoot():null;
    if(live==null||live.IsDisposed||!live.Visible
     ||live.Width<=0||live.Height<=0)
     return Rectangle.Empty;
    return live.RectangleToScreen(live.ClientRectangle);
   }catch(Exception){return Rectangle.Empty;}
  }
  static Bitmap CaptureScreen(Rectangle screenRect){
   var bitmap=new Bitmap(screenRect.Width,screenRect.Height,
    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   using(var graphics=Graphics.FromImage(bitmap))
    graphics.CopyFromScreen(screenRect.Location,
     Point.Empty,screenRect.Size);
   return bitmap;
  }
  /* LockBits 采样（每 16px，local.53 帧成本）：颜色种类与主色占比，
     供非空白判据与日志；GetPixel 逐点太慢不进帧。
     真实预览颜色种类远超 8，步长翻倍判据不变。 */
  static void SampleStats(Bitmap bitmap,out int colors,
   out double dominantRatio){
   colors=0;dominantRatio=1;
   if(bitmap==null||bitmap.Width<=0||bitmap.Height<=0)return;
   var rect=new Rectangle(0,0,bitmap.Width,bitmap.Height);
   var data=bitmap.LockBits(rect,
    System.Drawing.Imaging.ImageLockMode.ReadOnly,
    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   try{
    var counts=new Dictionary<int,int>();
    int sampled=0,dominant=0;
    for(int y=0;y<bitmap.Height;y+=16){
     int row=y*data.Stride;
     for(int x=0;x<bitmap.Width;x+=16){
      int argb=System.Runtime.InteropServices.Marshal
       .ReadInt32(data.Scan0,row+x*4);
      int count;
      counts.TryGetValue(argb,out count);
      counts[argb]=count+1;
      if(count+1>dominant)dominant=count+1;
      sampled++;
     }
    }
    colors=counts.Count;
    dominantRatio=sampled>0?(double)dominant/sampled:1;
   }finally{bitmap.UnlockBits(data);}
  }
  static bool CaptureNonBlankBitmap(Bitmap bitmap){
   int colors;double dominant;
   SampleStats(bitmap,out colors,out dominant);
   return colors>=8&&dominant<0.995;
  }
  /* 重叠区采样差异：陈旧判据与释放比对共用；尺寸/
     位置不同只比屏幕交集（offset=b 相对 a 的屏幕偏移）。 */
  static double OverlapDiffRatio(Bitmap a,Bitmap b){
   return OverlapDiffRatio(a,b,0,0);
  }
  internal static double OverlapDiffRatio(Bitmap a,Bitmap b,
   int offsetX,int offsetY){
   if(a==null||b==null)return 1;
   int ax0=Math.Max(0,offsetX),ay0=Math.Max(0,offsetY);
   int ax1=Math.Min(a.Width,offsetX+b.Width);
   int ay1=Math.Min(a.Height,offsetY+b.Height);
   int width=ax1-ax0,height=ay1-ay0;
   if(width<=0||height<=0)return 1;
   var rectA=new Rectangle(0,0,a.Width,a.Height);
   var rectB=new Rectangle(0,0,b.Width,b.Height);
   var dataA=a.LockBits(rectA,
    System.Drawing.Imaging.ImageLockMode.ReadOnly,
    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   try{
    var dataB=b.LockBits(rectB,
     System.Drawing.Imaging.ImageLockMode.ReadOnly,
     System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    try{
     int sampled=0,different=0;
     int total=((width+7)/8)*((height+7)/8);
     for(int y=0;y<height;y+=8)
      for(int x=0;x<width;x+=8){
       int pa=System.Runtime.InteropServices.Marshal
        .ReadInt32(dataA.Scan0,(ay0+y)*dataA.Stride+(ax0+x)*4);
       int pb=System.Runtime.InteropServices.Marshal
        .ReadInt32(dataB.Scan0,(ay0+y-offsetY)*dataB.Stride
         +(ax0+x-offsetX)*4);
       sampled++;
       if(Math.Abs(((pa>>16)&0xFF)-((pb>>16)&0xFF))>8
        ||Math.Abs(((pa>>8)&0xFF)-((pb>>8)&0xFF))>8
        ||Math.Abs((pa&0xFF)-(pb&0xFF))>8)different++;
       /* local.52 早退：差异已超验证阈值 2%，终值
          只会更大，不必扫完整帧（帧成本）。返回值
          为下界，仍 >0.02、>陈旧阈值，判据不变。 */
       if(different>total*0.02)
        return (double)different/Math.Max(1,total);
      }
     return sampled>0?(double)different/sampled:1;
    }finally{b.UnlockBits(dataB);}
   }finally{a.UnlockBits(dataA);}
  }
  void ScreenCaptureFallback(string reason){
   screenFallbackReason=reason;
   UserLog.Write("Drag screen capture fallback reason="
    +reason+" mode=live49 frames="+screenFrames
    +" skipped="+screenSkipped
    +" blank="+screenBlank+" stale="+screenStale
    +" affinity="+(screenAffinity?1:0)
    +" affinityError="+screenAffinityError
    +" affinityReadback="+screenAffinityReadback
    +" verifyDiff="+screenVerifyDiff.ToString("0.000"));
   EndScreenCapture();
   screenCaptureDisabled=true;
  }
  void BeginScreenCapture(){
   EndScreenCapture();
   screenFrames=0;screenBlank=0;screenStale=0;
   screenFailures=0;screenConsecutiveBlank=0;
   screenConsecutiveStale=0;screenCaptureMs=0;screenSwapMs=0;
   lastSwapMs=0;screenSkipped=0;
   screenFlushMs=0;screenVerifyDiff=-1;
   screenAffinity=false;screenAffinityError=0;
   screenAffinityReadback=0;screenFallbackReason="";
   screenCaptureDisabled=false;
   if(LiveCaptureHost==null)return; /* 未接线分隔不启用 */
   Bitmap first=null,second=null;
   try{
    var host=LiveCaptureHost();
    var screenRect=LiveScreenRect();
    if(host==null||host.IsDisposed
     ||!ShieldUsable(screenRect,
      SystemInformation.VirtualScreen)){
     ScreenCaptureFallback("rect");return;}
    first=CaptureScreen(screenRect);
    if(!CaptureNonBlankBitmap(first)){
     ScreenCaptureFallback("begin-blank");return;}
    /* 标记验证：盖带标记图，排除捕获生效则第二帧
       抓不到标记、且与首帧几乎一致（真实预览）。 */
    using(var graphics=Graphics.FromImage(first))
     graphics.FillRectangle(Brushes.Magenta,0,0,4,4);
    /* local.52 顶层窗（根因见 LiveCaptureOverlayForm
       注释）：bounds 用屏幕坐标，不挂宿主子控件树。 */
    liveOverlay=new LiveCaptureOverlayForm();
    liveBitmap=first;first=null;
    liveOverlay.Image=liveBitmap;
    liveOverlay.Bounds=screenRect;
    liveOverlay.CreateControl();
    /* owner 挂 AD 根窗：z 序恒在 AD 之上、AD 最小化
       时随之隐藏；仍是顶层窗，亲和可设。 */
    try{
     if(host.IsHandleCreated){
      var root=GetAncestor(host.Handle,2); /* GA_ROOT */
      if(root!=IntPtr.Zero&&root!=liveOverlay.Handle)
       SetWindowLongPtr(liveOverlay.Handle,-8,root);
     }
    }catch(Exception){}
    screenAffinity=liveOverlay.IsHandleCreated
     &&SetWindowDisplayAffinity(liveOverlay.Handle,
      WdaExcludeFromCapture);
    if(!screenAffinity)
     screenAffinityError=System.Runtime.InteropServices
      .Marshal.GetLastWin32Error();
    else{
     uint readback;
     if(GetWindowDisplayAffinity(liveOverlay.Handle,
      out readback))screenAffinityReadback=readback;
    }
    if(!screenAffinity
     ||screenAffinityReadback!=WdaExcludeFromCapture){
     /* 亲和没设上/回读不对就别盖标记图闪 Sato，
        直接回退实时呈现，错误码进日志定位。 */
     ScreenCaptureFallback("affinity-set");return;}
    liveOverlay.Show();
    liveOverlay.Invalidate();liveOverlay.Update();
    DwmFlush(); /* 等标记图真合成上屏，验证才有效 */
    second=CaptureScreen(screenRect);
    screenVerifyDiff=OverlapDiffRatio(liveBitmap,second);
    bool marker=second.Width>2&&second.Height>2
     &&MarkerVisible(second.GetPixel(2,2).ToArgb());
    if(marker){
     ScreenCaptureFallback("affinity-marker");return;}
    if(!CaptureNonBlankBitmap(second)){
     ScreenCaptureFallback("verify-blank");return;}
    if(screenVerifyDiff>0.02){
     ScreenCaptureFallback("verify-diff");return;}
    var marked=liveBitmap;
    liveBitmap=second;second=null;
    liveOverlay.Image=liveBitmap;
    liveOverlay.Invalidate();liveOverlay.Update();
    marked.Dispose();
    screenCaptureActive=true;
   }catch(Exception error){
    DrawGuard.LogOnce("DragScreenCapture.Begin",error);
    screenFailures++;
    ScreenCaptureFallback("exception");
   }finally{
    if(first!=null)first.Dispose();
    if(second!=null)second.Dispose();
   }
  }
  void SwapScreenCapture(bool force){
   /* local.54 呈现频率与覆盖范围一起降：覆盖扩到全
      受影响区后，跳过一帧呈现只是多 hold 上一完整帧
      （无 interim 露出），抓屏交换限约 33ms 一次
      （2 个 vsync 量化），布局仍每帧实时落地；终帧/
      Esc/键盘 force 帧必交换，松手图与真实表面一致。
      完整 swap 计时含 flush+抓屏+非空白+换图上屏，
      release 日志 swapAvgMs 与 captureAvgMs 分开。 */
   long now=FrameClock.ElapsedMilliseconds;
   if(!force&&screenFrames>0&&now-lastSwapMs<33){
    screenSkipped++;frameSwapSkipped=true;return;}
   lastSwapMs=now;
   var swapWatch=System.Diagnostics.Stopwatch.StartNew();
   try{SwapScreenCaptureCore();}
   finally{screenSwapMs+=swapWatch.Elapsed.TotalMilliseconds;}
  }
  void SwapScreenCaptureCore(){
   if(!screenCaptureActive||screenCaptureDisabled
    ||liveOverlay==null||liveOverlay.IsDisposed)return;
   Bitmap next=null;
   try{
    var screenRect=LiveScreenRect();
    if(!ShieldUsable(screenRect,
     SystemInformation.VirtualScreen)){
     screenFailures++;
     ScreenCaptureFallback("rect");return;
    }
    /* local.54 覆盖窗始终覆盖当前受影响区 Bounds：正常
       拖动矩形固定只换图；宿主改面板尺寸使矩形变化时，
       覆盖窗跟到新 Bounds，旧图底锚裁剪/扩张背景填
       （OnPaint Clear 主题底+底锚 DrawImageUnscaled），
       同帧抓新图整块交换，不撤覆盖、不露 interim 条带。 */
    var presentWatch=System.Diagnostics.Stopwatch.StartNew();
    if(screenRect!=liveOverlay.Bounds){
     liveOverlay.Bounds=screenRect;
     liveOverlay.Invalidate();liveOverlay.Update();
    }
    frameSwapPresentMs+=presentWatch.Elapsed.TotalMilliseconds;
    /* 同步绘制已在 FlushPending 完成（EraseLiveVacated+
       RepaintFrame 同步 Update），DwmFlush 等 DWM 合成新几何
       后抓屏，抓到的是完整帧；整块换图、bounds 不动。 */
    /* local.56 Swap 四段计时：dwm/copy/validate/present
       分开记，release 汇总与 dragframe segP95 对照
       local.54 swap 中位约 21.9ms 花在哪一段。 */
    var flushWatch=System.Diagnostics.Stopwatch.StartNew();
    DwmFlush();
    frameSwapDwmMs+=flushWatch.Elapsed.TotalMilliseconds;
    screenFlushMs+=flushWatch.Elapsed.TotalMilliseconds;
    var watch=System.Diagnostics.Stopwatch.StartNew();
    next=CaptureScreen(screenRect);
    frameSwapCopyMs+=watch.Elapsed.TotalMilliseconds;
    screenCaptureMs+=watch.Elapsed.TotalMilliseconds;
    var validateWatch=System.Diagnostics.Stopwatch.StartNew();
    bool nonBlank=CaptureNonBlankBitmap(next);
    frameSwapValidateMs+=validateWatch.Elapsed.TotalMilliseconds;
    if(!nonBlank){
     screenBlank++;screenConsecutiveBlank++;
     next.Dispose();next=null;
     if(ScreenCaptureFallback(screenConsecutiveBlank,
      screenConsecutiveStale))
      ScreenCaptureFallback("blank");
     return;
    }
    screenConsecutiveBlank=0;
    screenConsecutiveStale=0;
    presentWatch.Restart();
    var previous=liveBitmap;
    liveBitmap=next;next=null;
    liveOverlay.Image=liveBitmap;
    liveOverlay.Invalidate();liveOverlay.Update();
    if(previous!=null)previous.Dispose();
    frameSwapPresentMs+=presentWatch.Elapsed.TotalMilliseconds;
    screenFrames++;
   }catch(Exception error){
    DrawGuard.LogOnce("DragScreenCapture.Swap",error);
    screenFailures++;
    ScreenCaptureFallback("exception");
   }finally{if(next!=null)next.Dispose();}
  }
  void EndScreenCapture(){
   screenCaptureActive=false;
   if(liveOverlay!=null){
    try{liveOverlay.Close();liveOverlay.Dispose();}
    catch(Exception){}
    liveOverlay=null;
   }
   if(liveBitmap!=null){liveBitmap.Dispose();liveBitmap=null;}
  }
  void FinishLiveDrag(){
   if(!screenCaptureActive){EndScreenCapture();return;}
   /* 松手释放比对：撤覆盖露真实表面，抓屏与末帧
      图比对，差值记日志验终帧一致。 */
   double releaseDiff=-1;
   var lastBounds=liveOverlay!=null?liveOverlay.Bounds:Rectangle.Empty;
   var last=liveBitmap;liveBitmap=null;
   screenCaptureActive=false;
   if(liveOverlay!=null){
    try{liveOverlay.Close();liveOverlay.Dispose();}
    catch(Exception){}
    liveOverlay=null;
   }
   try{
    var live=LiveChildRoot!=null?LiveChildRoot():null;
    if(live!=null&&!live.IsDisposed&&last!=null){
     live.Update();
     var screenRect=LiveScreenRect();
     if(ShieldUsable(screenRect,
       SystemInformation.VirtualScreen))
      using(var screen=CaptureScreen(screenRect))
       releaseDiff=OverlapDiffRatio(last,screen,
        screenRect.X-lastBounds.X,screenRect.Y-lastBounds.Y);
    }
   }catch(Exception error){
    DrawGuard.LogOnce("DragScreenCapture.Release",error);}
   int frames=Math.Max(1,screenFrames);
   UserLog.Write("Drag screen capture release frames="
    +screenFrames+" rect="+(last!=null?last.Width+"x"+last.Height:"0x0")
    +" blank="+screenBlank
    +" stale="+screenStale+" failures="+screenFailures
    +" captureAvgMs="+(screenCaptureMs/frames).ToString("0.0")
    +" swapAvgMs="+(screenSwapMs/frames).ToString("0.0")
    +" flushAvgMs="+(screenFlushMs/frames).ToString("0.0")
    +" affinity="+(screenAffinity?1:0)
    +" affinityReadback="+screenAffinityReadback
    +" verifyDiff="+screenVerifyDiff.ToString("0.000")
    +" releaseDiff="+releaseDiff.ToString("0.000")
    +" fallback=none");
   if(last!=null)last.Dispose();
  }
  /* 帧末上屏（local.36）：覆盖条必须先移位再画列表/详情。
     local.35 旧序先 RepaintSubtree 后 Refresh：绘制时旧覆盖
     条窗口仍在旧位，WinForms 绘制被它裁剪、旧区像素没被
     列表盖住；随后 Refresh 移位只在宿主挂失效区等 WM_PAINT，
     拖动期被 MouseMove 饿死，竖条/抓手拖影（Sato 实测）。
     新序：①记覆盖条/corner/抓手旧 bounds，Refresh 移位/显隐；
     ②旧区被覆盖的兄弟控件显式 Invalidate+Update 同步擦除
     （含覆盖条消失时 RefreshFromOwner 直接 Visible=false 不挂
     失效的路径）；③RepaintSubtree 列表/详情盖住旧区；
     ④覆盖条/corner 最后 Invalidate+Update 并强制 PaintOnOwner
     直画补非客户区，抓手最后 Update。 */
  void RepaintFrame(){RepaintFrame(CaptureFrameSnapshot(),false,null);}
  /* local.37 终版帧序：①快照（FlushPending 在 Apply 前记，
     松手/Esc 后无 Apply 的补帧在此刻记）②ApplyPercent 已在
     FlushPending 内完成（拖动期禁嵌套刷新，条不在此动）
     ③条/corner RefreshFromOwner 移位 ④旧位擦除：客户区
     EraseOldRect + 旧 paintRect 非客户区 EraseOldPaintRect
     （含隐藏路径）⑤RepaintSubtree ⑥条/corner 上屏+帧末
     PaintOnOwner 终态直画 ⑦抓手最后 Update。第④步必须在
     第⑥步之前，否则旧位非客户区重画会盖回终态直画。
     local.40 deferred 非空 = 方案 B 锁定期：③的移位/失效
     照常在锁内做，④⑤的 Update 与直画、⑥⑦全部按原序
     排队，FlushPending 解锁后执行；deferred 为 null 时
     与 local.39 逐行同序同步执行。 */
  /* local.54 同步绘制（抓屏前完整帧）；local.53 只失效路径
     已撤（抓到未绘中间态成双像，见 FlushPending）。 */
  void RepaintFrame(FrameSnapshot snapshot,bool shrinkRepaint,List<Action> deferred){
   var bars=snapshot.Bars;var corners=snapshot.Corners;
   /* Apply 期间新挂上宿主的条/corner 不在快照内（旧位为空、
      无需擦除），并入本帧统一 Refresh+上屏。 */
   var nowBars=new List<ResultScrollBar>();var nowCorners=new List<ResultScrollCorner>();
   CollectScrollBars(TopmostRoot(),nowBars,nowCorners);
   foreach(var bar in nowBars)if(!bars.Contains(bar)){
    bars.Add(bar);
    snapshot.BarOld.Add(new KeyValuePair<Control,Rectangle>(bar.Parent,Rectangle.Empty));
    snapshot.BarPaintOld.Add(Rectangle.Empty);
   }
   foreach(var corner in nowCorners)if(!corners.Contains(corner)){
    corners.Add(corner);
    snapshot.CornerOld.Add(new KeyValuePair<Control,Rectangle>(corner.Parent,Rectangle.Empty));
    snapshot.CornerPaintOld.Add(Rectangle.Empty);
   }
   foreach(var bar in bars)bar.RefreshFromOwner();
   foreach(var corner in corners)corner.RefreshFromOwner();
   /* 帧末统一刷新已落地，清拖动期嵌套路径置的 dirty。 */
   foreach(var bar in bars){var list=bar.Owner as ResultList;if(list!=null)list.ClearScrollBarsDirty();}
   var oldRects=new List<KeyValuePair<Control,Rectangle>>();
   for(int i=0;i<bars.Count;i++)
    if(snapshot.BarOld[i].Value.Width>0&&(bars[i].Parent!=snapshot.BarOld[i].Key||!bars[i].Visible||bars[i].Bounds!=snapshot.BarOld[i].Value))
     oldRects.Add(snapshot.BarOld[i]);
   for(int i=0;i<corners.Count;i++)
    if(snapshot.CornerOld[i].Value.Width>0&&(corners[i].Parent!=snapshot.CornerOld[i].Key||!corners[i].Visible||corners[i].Bounds!=snapshot.CornerOld[i].Value))
     oldRects.Add(snapshot.CornerOld[i]);
   if(snapshot.GripParent!=null&&snapshot.GripOld.Width>0&&(Parent!=snapshot.GripParent||Bounds!=snapshot.GripOld))
    oldRects.Add(new KeyValuePair<Control,Rectangle>(snapshot.GripParent,snapshot.GripOld));
   /* local.56 Damage Plan 合并：旧位矩形（含
      EraseLiveVacated 已并入的腾空条带）只收集失效，
      绘制与子树合并一遍，不再逐矩形 Update。 */
   var eraseWatch=System.Diagnostics.Stopwatch.StartNew();
   foreach(var old in oldRects)AddDamage(old.Key,old.Value);
   frameErasePlanMs+=eraseWatch.Elapsed.TotalMilliseconds;
   if(pendingDamage!=null){
    frameDamageControls=pendingDamage.Order.Count;
    frameDamageRects=pendingDamage.RectCount;
   }
   /* 旧 paintRect 非客户区擦除走 GetWindowDC 直画，锁定期
      必须排队到解锁后（锁定窗口直画被裁剪）；顺序仍在
      RepaintSubtree 呈现之前、PaintOnOwner 终态直画之前。 */
   var paintRectWatch=System.Diagnostics.Stopwatch.StartNew();
   for(int i=0;i<bars.Count;i++){
    var bar=bars[i];var oldPaint=snapshot.BarPaintOld[i];
    if(deferred!=null)deferred.Add(delegate{
     var w=System.Diagnostics.Stopwatch.StartNew();
     bar.EraseOldPaintRect(oldPaint);
     framePaintRectMs+=w.Elapsed.TotalMilliseconds;});
    else bar.EraseOldPaintRect(oldPaint);
   }
   for(int i=0;i<corners.Count;i++){
    var corner=corners[i];var oldPaint=snapshot.CornerPaintOld[i];
    if(deferred!=null)deferred.Add(delegate{
     var w=System.Diagnostics.Stopwatch.StartNew();
     corner.EraseOldPaintRect(oldPaint);
     framePaintRectMs+=w.Elapsed.TotalMilliseconds;});
    else corner.EraseOldPaintRect(oldPaint);
   }
   if(deferred==null)
    framePaintRectMs+=paintRectWatch.Elapsed.TotalMilliseconds;
   RepaintSubtree(AffectedRoot(),shrinkRepaint?snapshot.Sizes:null,
    shrinkRepaint?snapshot.BoundsBefore:null,deferred);
   /* ⑥⑦呈现段：条/corner 上屏、PaintOnOwner 直画、抓手
      Update。锁定期整段排队（解锁后执行），非锁定期原地
      同步执行，帧序与 local.39 一致。 */
   Action present=delegate{
    var w=System.Diagnostics.Stopwatch.StartNew();
    foreach(var bar in bars)if(bar.Visible&&!bar.IsDisposed){bar.Invalidate();if(bar.IsHandleCreated)bar.Update();}
    foreach(var corner in corners)if(corner.Visible&&!corner.IsDisposed){corner.Invalidate();if(corner.IsHandleCreated)corner.Update();}
    foreach(var bar in bars)bar.PaintOnOwner(IntPtr.Zero,true);
    foreach(var corner in corners)corner.PaintOnOwner(IntPtr.Zero,true);
    if(!IsDisposed){Invalidate();if(IsHandleCreated)Update();}
    frameBarPresentMs+=w.Elapsed.TotalMilliseconds;
   };
   if(deferred!=null)deferred.Add(present);else present();
  }
  /* 旧区同步擦除：旧 bounds 所在宿主坐标系里，把覆盖该矩形
     的控件（宿主自身+后代，跳过覆盖条/corner 与 WebView2）
     逐个 Invalidate 交集区再 Update，父先子后。只挂失效等
     WM_PAINT 在拖动期会被饿死，必须同帧 Update 落屏。 */
  /* 把一个旧位矩形并入本帧 Damage Plan：宿主+交集后代
     逐个失效交集区（口径同 EraseOldRect），绘制留给
     RepaintSubtree 合并呈现。 */
  void AddDamage(Control host,Rectangle rect){
   if(host==null||host.IsDisposed||!host.IsHandleCreated
    ||rect.Width<=0||rect.Height<=0)return;
   if(pendingDamage==null)pendingDamage=new DamagePlan();
   pendingDamage.Add(host,rect);
   var screen=host.RectangleToScreen(rect);
   var targets=new List<KeyValuePair<Control,Rectangle>>();
   CollectIntersecting(host,screen,targets);
   foreach(var target in targets)
    pendingDamage.Add(target.Key,target.Value);
  }
  static void EraseOldRect(Control host,Rectangle rect,List<Action> deferred){
   if(host==null||host.IsDisposed||!host.IsHandleCreated||rect.Width<=0||rect.Height<=0)return;
   host.Invalidate(rect,false);
   var screen=host.RectangleToScreen(rect);
   var targets=new List<KeyValuePair<Control,Rectangle>>();
   CollectIntersecting(host,screen,targets);
   foreach(var target in targets)target.Key.Invalidate(target.Value,false);
   /* local.40 锁定期只失效不 Update（锁定窗口 Update 会
      验证掉失效区），Update 排队到解锁后同序执行。 */
   Action update=delegate{
    if(!host.IsDisposed&&host.IsHandleCreated)host.Update();
    foreach(var target in targets)
     if(!target.Key.IsDisposed&&target.Key.IsHandleCreated)target.Key.Update();
   };
   if(deferred!=null)deferred.Add(update);else update();
  }
  static void CollectIntersecting(Control control,Rectangle screen,List<KeyValuePair<Control,Rectangle>> into){
   foreach(Control child in control.Controls){
    if(child==null||child.IsDisposed||!child.Visible||!child.IsHandleCreated)continue;
    if(child is ResultScrollBar||child is ResultScrollCorner)continue;
    if(IsWebViewTypeName(child.GetType().FullName))continue;
    var childScreen=child.RectangleToScreen(child.ClientRectangle);
    var hit=Rectangle.Intersect(childScreen,screen);
    if(hit.Width<=0||hit.Height<=0)continue; /* 子控件被父裁剪，不交集则子树也不交集 */
    into.Add(new KeyValuePair<Control,Rectangle>(child,child.RectangleToClient(hit)));
    CollectIntersecting(child,screen,into);
   }
  }
  Control AffectedRoot(){
   Control root=null;
   if(RepaintRoot!=null){try{root=RepaintRoot();}catch(Exception){root=null;}}
   return root!=null&&!root.IsDisposed?root:TopmostRoot();
  }
  Control TopmostRoot(){
   Control root=this;
   while(root.Parent!=null&&!(root.Parent is Form))root=root.Parent;
   return root;
  }
  /* WebView2 识别（纯函数）：晚绑定无编译期引用，按类型全名认；
     WebPreviewPane/PreviewPane 容器本身不排除，只排除真正的
     Microsoft.Web.WebView2.WinForms.WebView2 子树。 */
  internal static bool IsWebViewTypeName(string fullName){
   return fullName!=null&&fullName.IndexOf("WebView2",StringComparison.Ordinal)>=0;
  }
  /* 受影响根原子上屏：先递归 Invalidate（等价 Invalidate(true)
     但跳过 WebView2 子树），再逐控件 Update 同步绘制，整棵
     子树同一帧落屏，移位控件的旧像素不残留。只在帧 flush 与
     终值时跑，不在每个 MouseMove 跑。
     local.39 缩范围（方案 A）：拖动帧传 Apply 前尺寸快照，
     只重绘尺寸真变的控件（内容排版只随尺寸变）；只移位未
     改宽的控件靠窗口 blit 即可，旧位由尺寸已变的父容器
     重绘背景盖住，覆盖条/抓手旧区仍走 EraseOldRect 同步
     擦除。松手/Esc 终帧传 null 全量重绘，恢复产品图 HQ
     缓存等终态。
     local.42 修向右拖露白不对称（Sato 实测 local.41：向左
     拖干净、向右拖详情白拖尾+内容涂抹）。根因三层，代码
     证据：①缩重绘只看尺寸——详情变窄时固定尺寸控件
     （basicGrid 80px 标签列、72px Designator 框、页签按钮、
     detailSplitter 本身 8px）只移位不改尺寸，被排除重绘，
     旧像素只靠父容器背景擦除；②受影响根 topSplit 尺寸
     恒不变被排除，分隔条移位后详情左缘条带无人刷背景
     （local.41 给它显式主题背景，但不失效就永不画）；
     ③呈现顺序为前序遍历，viewport/rows 先画（自绘 20 行
     最贵），详情子树排在后面，解锁后逐控件 Update 的
     呈现期（约 40ms、跨多个 vsync）详情旧像素一直暴露。
     向左拖详情变宽，旧内容左对齐像上一整帧、不显白；
     向右拖详情变窄，旧内容被裁+白底图片区移位，露白。
     修法：快照记 bounds，bounds 变（移位或改尺寸）即重绘，
     其父容器一并重绘擦旧位条带，根恒重绘刷间隙背景；
     呈现改逆前序（后代先于祖先、详情子树先于列表），
     父容器背景绘制被子窗口裁剪、只填露边，不会盖子控件。 */
  internal static bool NeedsRepaint(bool existed,Size before,Size after){
   return !existed||before!=after;
  }
  /* bounds 判据（纯函数，Local42Tests 覆盖）：移位与改尺寸
     同等对待，只移位控件旧像素同样要擦。 */
  internal static bool NeedsRepaintBounds(bool existed,Rectangle before,Rectangle after){
   return !existed||before!=after;
  }
  /* local.44 呈现顺序修正（Sato local.43 向右拖浅色视频：
     详情整块横向涂抹、多份重影）。42→43 拖动代码未改，
     不是回归，是 local.42 逆前序的缺口：祖先背景条带
     （detailPanel/table/topSplit/layout）排在呈现最后，
     解锁后逐控件 Update 的呈现期（约 40ms、跨多个
     vsync，DWM 照常合成）露边条带一直是旧像素，浅色
     下旧详情左缘内容（白底图/文字）成串涂抹；详情内容
     先画也盖不住条带，因为条带不在详情子窗口内。
     修法两段式：①被选中的祖先容器先按前序画背景填
     露边（被子窗口裁剪，盖不住子控件内容）；②其余
     内容逆前序（详情先于列表，local.42 口径保留）。
     parentIndex/selected 与 controls 同下标。 */
  internal static int[] PresentOrder(int[] parentIndex,bool[] selected){
   return PresentOrder(parentIndex,selected,null);
  }
  /* local.47 筛选行闪白/消失：bounds 未变但被布局失效的
     稳定控件（筛选行原生下拉/勾选/清除/漏斗，预览分隔
     旧呈现路径）原排在逆前序最后，解锁后逐控件呈现约
     40ms 里系统非客户区白边/擦除先露、主题重绘最后才到，
     深色下整排闪白边甚至像消失。priority 控件在祖先
     背景条带之后、其余内容之前优先呈现，拖动覆盖层
     路径（detailSplitter）不走 deferred 呈现、不受影响。 */
  internal static int[] PresentOrder(int[] parentIndex,bool[] selected,
   bool[] priority){
   int count=selected!=null?selected.Length:0;
   var ancestor=new bool[count];
   for(int i=0;i<count;i++){
    if(!selected[i])continue;
    int parent=parentIndex!=null&&i<parentIndex.Length?parentIndex[i]:-1;
    while(parent>=0&&parent<count){
     if(selected[parent])ancestor[parent]=true;
     parent=parentIndex!=null&&parent<parentIndex.Length
      ?parentIndex[parent]:-1;
    }
   }
   var order=new List<int>();
   for(int i=0;i<count;i++)
    if(selected[i]&&ancestor[i])order.Add(i);
   for(int i=0;i<count;i++)
    if(selected[i]&&!ancestor[i]&&priority!=null
     &&i<priority.Length&&priority[i])order.Add(i);
   for(int i=count-1;i>=0;i--)
    if(selected[i]&&!ancestor[i]
     &&!(priority!=null&&i<priority.Length&&priority[i]))order.Add(i);
   return order.ToArray();
  }
  /* local.44 重绘选择修正：只移位未改尺寸的控件不自绘
     （窗口表面随移位 blit，自绘擦不掉旧位、只拖慢呈现，
     条带靠父容器背景擦）；尺寸变/待绘区/新控件才自绘。
     bounds 变（含只移位）仍选中父容器擦旧位，根恒选。 */
  internal static bool[] RepaintSelection(bool[] boundsChanged,
   bool[] selfChanged,int[] parentIndex){
   var selected=new bool[boundsChanged.Length];
   if(selected.Length>0)selected[0]=true;
   for(int i=0;i<boundsChanged.Length;i++){
    bool self=selfChanged!=null&&i<selfChanged.Length&&selfChanged[i];
    if(self)selected[i]=true;
    if(!boundsChanged[i]&&!self)continue;
    int parent=parentIndex!=null&&i<parentIndex.Length?parentIndex[i]:-1;
    if(parent>=0&&parent<selected.Length)selected[parent]=true;
   }
   return selected;
  }
  /* 待绘区检测（local.42）：Apply 期间被布局失效的控件
     （筛选行原生下拉/勾选 bounds 未变也会被 PerformLayout
     失效）必须同帧呈现，否则擦除白底先露、主题重绘被
     拖动帧饿死到停手。GetUpdateRect 只读不消费失效区。 */
  [System.Runtime.InteropServices.StructLayout(
   System.Runtime.InteropServices.LayoutKind.Sequential)]
  struct NativeRect42{public int Left,Top,Right,Bottom;}
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern bool GetUpdateRect(IntPtr window,out NativeRect42 rect,bool erase);
  static bool HasPendingInvalid(Control control){
   if(control==null||control.IsDisposed||!control.IsHandleCreated)return false;
   try{
    NativeRect42 rect;
    return GetUpdateRect(control.Handle,out rect,false)
     &&rect.Right>rect.Left&&rect.Bottom>rect.Top;
   }catch(Exception){return false;}
  }
  void RepaintSubtree(Control root,Dictionary<Control,Size> sizesBefore,
   Dictionary<Control,Rectangle> boundsBefore,List<Action> deferred){
   var selectWatch=System.Diagnostics.Stopwatch.StartNew();
   /* local.56 Damage Plan 本帧消费：计划控件强制选中
      合并绘制，子树外计划控件同一次呈现先 Update。 */
   var damage=pendingDamage;pendingDamage=null;
   if(root==null||root.IsDisposed||!root.Visible){
    if(damage!=null){
     Action orphan=delegate{
      var w=System.Diagnostics.Stopwatch.StartNew();
      foreach(var control in damage.Order)
       if(!control.IsDisposed&&control.IsHandleCreated)
        control.Update();
      frameSubtreePaintMs+=w.Elapsed.TotalMilliseconds;};
     if(deferred!=null)deferred.Add(orphan);else orphan();
    }
    frameSubtreeSelectMs+=selectWatch.Elapsed.TotalMilliseconds;
    return;
   }
   var controls=new List<Control>();
   CollectRepaint(root,controls);
   var parents=new int[controls.Count];
   var selected=new bool[controls.Count];
   var priority=new bool[controls.Count];
   for(int i=0;i<controls.Count;i++){parents[i]=-1;selected[i]=true;}
   if(sizesBefore!=null||boundsBefore!=null){
    var index=new Dictionary<Control,int>();
    for(int i=0;i<controls.Count;i++)index[controls[i]]=i;
    var boundsChanged=new bool[controls.Count];
    var selfChanged=new bool[controls.Count];
    for(int i=0;i<controls.Count;i++){
     var control=controls[i];
     int parent;
     parents[i]=control.Parent!=null&&index.TryGetValue(control.Parent,out parent)?parent:-1;
     Rectangle beforeBounds;
     if(boundsBefore!=null&&boundsBefore.TryGetValue(control,out beforeBounds)){
      boundsChanged[i]=NeedsRepaintBounds(true,beforeBounds,control.Bounds);
      /* local.44：只移位不自绘，尺寸变才自绘（见选择函数）。 */
      selfChanged[i]=beforeBounds.Size!=control.Size;
     }else{
      Size beforeSize=Size.Empty;
      bool existed=sizesBefore!=null
       &&sizesBefore.TryGetValue(control,out beforeSize);
      boundsChanged[i]=!existed||beforeSize!=control.Size;
      selfChanged[i]=boundsChanged[i];
     }
     if(!selfChanged[i]&&HasPendingInvalid(control)){
      selfChanged[i]=true;
      /* bounds 未变的待绘控件优先呈现（筛选行，见上）。 */
      if(!boundsChanged[i])priority[i]=true;
     }
    }
    selected=RepaintSelection(boundsChanged,selfChanged,parents);
   }else{
    var index=new Dictionary<Control,int>();
    for(int i=0;i<controls.Count;i++)index[controls[i]]=i;
    for(int i=0;i<controls.Count;i++){
     int parent;
     parents[i]=controls[i].Parent!=null
      &&index.TryGetValue(controls[i].Parent,out parent)?parent:-1;
    }
   }
   if(damage!=null)for(int i=0;i<controls.Count;i++)
    if(damage.Contains(controls[i]))selected[i]=true;
   frameSubtreeSelected=0;
   for(int i=0;i<controls.Count;i++)if(selected[i])frameSubtreeSelected++;
   for(int i=0;i<controls.Count;i++)
    if(selected[i]&&!controls[i].IsDisposed)controls[i].Invalidate(false);
   frameSubtreeSelectMs+=selectWatch.Elapsed.TotalMilliseconds;
   /* local.40 锁定期 Update 排队到解锁后（失效在锁内积累，
      解锁后逐控件同步绘制终态）；非锁定期同序同步。
      local.44 两段式呈现：祖先背景条带先行填露边，
      内容逆前序（详情先、列表后）。 */
   var presentOrder=PresentOrder(parents,selected,priority);
   var inSubtree=new HashSet<Control>(controls);
   Action update=delegate{
    var w=System.Diagnostics.Stopwatch.StartNew();
    if(damage!=null)foreach(var control in damage.Order)
     if(!inSubtree.Contains(control)
      &&!control.IsDisposed&&control.IsHandleCreated)
      control.Update();
    foreach(int i in presentOrder){
     var control=controls[i];
     if(!control.IsDisposed&&control.IsHandleCreated)control.Update();
    }
    frameSubtreePaintMs+=w.Elapsed.TotalMilliseconds;
   };
   if(deferred!=null)deferred.Add(update);else update();
  }
  static void CollectRepaint(Control control,List<Control> into){
   if(control==null||control.IsDisposed||!control.Visible)return;
   if(IsWebViewTypeName(control.GetType().FullName))return;
   into.Add(control);
   foreach(Control child in control.Controls)CollectRepaint(child,into);
  }
  /* 松手补齐：从顶层根走一遍自绘滚动条/corner 全量刷新 +
     PaintOnOwner 补画非客户区；结果列表列宽终值由宿主
     OnSplitterDragEnded 再 fit 一次（拖动期已实时 fit）。 */
  void BeginDragNotifications(){
   var lists=new List<ResultList>();
   CollectResultLists(TopmostRoot(),lists);
   foreach(var list in lists)list.BeginHorizontalBarFreeze();
  }
  void EndDragNotifications(){
   var top=TopmostRoot();
   /* local.39：拖动期冻结的横条显隐在此解冻并按判据更新
      一次（原生+覆盖条），帧耗时日志一次性落盘。 */
   var lists=new List<ResultList>();
   CollectResultLists(top,lists);
   foreach(var list in lists)list.EndHorizontalBarFreeze();
   DragFrameLog.FlushToLog();
   if(liveFrames>0||presentedFrames>0)
    UserLog.Write("Drag live preview frames="+liveFrames
     +" vacatedPx="+liveVacatedArea
     +" presentedCallbacks="+presentedFrames
     +" screenFrames="+screenFrames
     +" screenBlank="+screenBlank
     +" screenStale="+screenStale);
   var bars=new List<ResultScrollBar>();
   var corners=new List<ResultScrollCorner>();
   CollectScrollBars(top,bars,corners);
   foreach(var bar in bars){bar.RefreshFromOwner();bar.PaintOnOwner(IntPtr.Zero);}
   foreach(var corner in corners){corner.RefreshFromOwner();corner.PaintOnOwner(IntPtr.Zero);}
   var results=top as InlineModelResults;
   if(results!=null)results.OnSplitterDragEnded();
  }
  static void CollectResultLists(Control control,List<ResultList> lists){
   if(control==null||control.IsDisposed)return;
   var list=control as ResultList;
   if(list!=null)lists.Add(list);
   foreach(Control child in control.Controls)CollectResultLists(child,lists);
  }
  static void CollectScrollBars(Control control,List<ResultScrollBar> bars,List<ResultScrollCorner> corners){
   if(control==null||control.IsDisposed)return;
   var bar=control as ResultScrollBar;
   if(bar!=null)bars.Add(bar);
   var corner=control as ResultScrollCorner;
   if(corner!=null)corners.Add(corner);
   foreach(Control child in control.Controls)CollectScrollBars(child,bars,corners);
  }
  void CommitDrag(){
   if(!dragging)return;
   dragging=false;
   /* 外部审核：EndOverlay 必须 finally 兜底，RepaintFrame
      抛错也不能残留覆盖层冻住画面。终帧同步上屏保留：
      FlushPending 终值截图交换后，RepaintFrame 全量画
      真实控件，再撤覆盖层。 */
   try{
    try{FlushPending(true);} /* 同步 flush 终值，不等下一帧 */
    finally{AnyDragging=false;} /* Apply 抛错也不能把全局拖动标志留住 */
    Invalidate();
    if(Committed!=null)Committed(pendingPercent);
    EndDragNotifications();
    RepaintFrame(); /* local.36 顺序：覆盖条先移位、旧区擦除、子树、覆盖条最后 */
   }finally{EndOverlay();EndShield();FinishLiveDrag();}
  }
  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);
   if(e.Button!=MouseButtons.Left)return;
   bool wasDragging=dragging;
   hover=ClientRectangle.Contains(e.Location);
   /* 终值以松手点为准，不用上一帧 Move 的 pending。 */
   if(dragging&&PercentFromScreenPoint!=null)
    pendingPercent=DeltaPercent(startPercent,startRawPercent,PercentFromScreenPoint(PointToScreen(e.Location)));
   CommitDrag();
   if(wasDragging)Capture=false;
   Invalidate();if(IsHandleCreated)Update();
  }
  /* capture 被系统/宿主夺走（Alt-Tab、弹窗）时提交 pending，
     不丢用户已拖到的位置，也不留半截状态。 */
  protected override void OnMouseCaptureChanged(EventArgs e){
   base.OnMouseCaptureChanged(e);
   if(dragging&&!Capture)CommitDrag();
  }
  protected override void OnDoubleClick(EventArgs e){
   base.OnDoubleClick(e);
   if(!Enabled)return;
   pendingPercent=DefaultPercent;
   FlushPending(true);
   if(Committed!=null)Committed(pendingPercent);
  }
  protected override bool IsInputKey(Keys keyData){
   Keys key=keyData&Keys.KeyCode;
   return key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||key==Keys.Escape||base.IsInputKey(keyData);
  }
  protected override void OnKeyDown(KeyEventArgs e){
   if(e.KeyCode==Keys.Escape&&dragging){
    dragging=false;pendingPercent=startPercent;
    try{
     try{FlushPending(true);} /* 同步恢复起点，不等下一帧 */
     finally{AnyDragging=false;}
     Invalidate();
     Capture=false;
     EndDragNotifications();
     RepaintFrame();
    }finally{EndOverlay();EndShield();FinishLiveDrag();}
    e.Handled=true;e.SuppressKeyPress=true;base.OnKeyDown(e);return;
   }
   float direction=0F;
   if(Vertical&&(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right))direction=e.KeyCode==Keys.Right?1F:-1F;
   if(!Vertical&&(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down))direction=e.KeyCode==Keys.Down?1F:-1F;
   if(direction!=0F&&Enabled){
    float step=(e.Shift?5F:1F)*direction*KeyboardSign;
    pendingPercent=Current()+step;
    /* 键盘步进同样走宿主钳制：宿主在 ApplyPercent 里钳制并回写。 */
    FlushPending(true);
    if(Committed!=null)Committed(Current());
    e.Handled=true;e.SuppressKeyPress=true;
   }
   base.OnKeyDown(e);
  }
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 }

 /* 产品图：图片与叠加控件同画布自绘，箭头/计数是真半透明叠加
    （子控件做不到 alpha，会是实色块）。local.13：页数与左右
    箭头成组叠在图片下方中央（锚定图片矩形而非控件矩形，
    图片留边时控件跟随图片），点击图片放大，左右键切图。 */
 internal sealed class DetailImageBox : Control {
  Image image;
  int hoverZone=-1;
  /* local.34 缩放 Bitmap 按尺寸缓存：cover 缩放只在图片或控件
     尺寸变化时算一次，拖动帧内/悬停重绘直接贴缓存，不再每帧
     HighQualityBicubic 全图缩放。单条缓存，尺寸变就换新弃旧。 */
  Bitmap scaledCache;
  Image scaledCacheSource;
  int scaledCacheWidth,scaledCacheHeight;
  public string CountText="";
  public bool ShowNav;
  public string PlaceholderText="无图片";
  public event Action PrevRequested,NextRequested,ZoomRequested;
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public Image Image {
   get{return image;}
   set{
    if(!object.ReferenceEquals(image,value))ClearScaledCache();
    image=value;Cursor=image!=null?Cursors.Hand:Cursors.Default;Invalidate();
   }
  }
  void ClearScaledCache(){
   if(scaledCache!=null)scaledCache.Dispose();
   scaledCache=null;scaledCacheSource=null;scaledCacheWidth=scaledCacheHeight=0;
  }
  protected override void Dispose(bool disposing){
   if(disposing)ClearScaledCache();
   base.Dispose(disposing);
  }
  /* local.40 Sato 定：方案 B 原子呈现后产品图不降质，
     去掉 local.39 拖动期 Bilinear 拉伸旧缓存的快速路径，
     拖动中每帧按当前尺寸 HighQualityBicubic 重算，靠原子
     呈现遮中间态、拖动中图片保持清晰。帧日志 image 段
     重新有耗时属预期。判据纯函数保留供回归锁定新口径。 */
  internal static bool UseFastImage(bool dragging){
   return false;
  }
  internal static bool NeedsHqScale(bool dragging,bool cacheMatchesSize){
   return !cacheMatchesSize;
  }
  /* 当前尺寸的 cover 缩放图（缓存命中直接返回）；尺寸不符
     一律重算 HQ 并计时，拖动期不例外。 */
  Bitmap ScaledImage(){
   if(image==null||image.Width<=0||image.Height<=0||Width<=0||Height<=0)return null;
   bool sameSource=scaledCache!=null&&object.ReferenceEquals(scaledCacheSource,image);
   bool matchesSize=sameSource&&scaledCacheWidth==Width&&scaledCacheHeight==Height;
   if(matchesSize)return scaledCache;
   if(!NeedsHqScale(DragSplitter.AnyDragging,matchesSize))return sameSource?scaledCache:null;
   ClearScaledCache();
   var watch=System.Diagnostics.Stopwatch.StartNew();
   var bitmap=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   using(var graphics=Graphics.FromImage(bitmap)){
    graphics.Clear(PanelTheme.Background);
    graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
    graphics.DrawImage(image,new Rectangle(0,0,Width,Height),
     CoverSourceRect(image.Width,image.Height,Width,Height),GraphicsUnit.Pixel);
   }
   DragFrameLog.AddImageScale(watch.Elapsed.TotalMilliseconds);
   scaledCache=bitmap;scaledCacheSource=image;
   scaledCacheWidth=Width;scaledCacheHeight=Height;
   return scaledCache;
  }
  public DetailImageBox(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.StandardClick,true);
   SetStyle(ControlStyles.StandardDoubleClick,false);
   TabStop=true;AccessibleRole=AccessibleRole.Graphic;Margin=Padding.Empty;
   BackColor=PanelTheme.Background;
  }
  /* 图片铺满控件（cover：等比放大居中裁切，local.14）：产品图
     自带白底，等比居中会在图外留一圈主题色、图内白底成白框；
     铺满后无白边。ImageRect 恒为控件矩形，导航组锚定它。 */
  internal Rectangle ImageRect(){
   return new Rectangle(0,0,Math.Max(0,Width),Math.Max(0,Height));
  }
  /* cover 源矩形（纯函数）：按控件宽高比居中裁切源图。 */
  internal static RectangleF CoverSourceRect(int imageWidth,int imageHeight,int boxWidth,int boxHeight){
   if(imageWidth<=0||imageHeight<=0||boxWidth<=0||boxHeight<=0)return new RectangleF(0,0,Math.Max(0,imageWidth),Math.Max(0,imageHeight));
   float scale=Math.Max((float)boxWidth/imageWidth,(float)boxHeight/imageHeight);
   float w=boxWidth/scale,h=boxHeight/scale;
   return new RectangleF((imageWidth-w)/2F,(imageHeight-h)/2F,w,h);
  }
  /* 图片导航（local.17，参考图样式）：左右淡强调色圆形箭头贴图片
     左右中部内侧 8px，页数角标在右上角。几何为纯函数便于回归。 */
  internal static Rectangle PrevButtonRect(Rectangle img){
   return new Rectangle(img.X+8,img.Y+Math.Max(0,(img.Height-28)/2),28,28);
  }
  internal static Rectangle NextButtonRect(Rectangle img){
   return new Rectangle(Math.Max(img.X,img.Right-36),img.Y+Math.Max(0,(img.Height-28)/2),28,28);
  }
  /* 页码徽标（local.34）：28x28 圆，与左右箭头圆钮同径同色系，
     右上角内侧 8px；两位数溢出时按 max(28,文本宽+10) 拉成
     胶囊保完整，右沿锚定不变。纯函数便于回归。 */
  internal static int BadgeWidth(int textWidth){
   return Math.Max(28,textWidth+10);
  }
  internal static Rectangle CountBadgeRect(Rectangle img){
   return CountBadgeRect(img,0);
  }
  internal static Rectangle CountBadgeRect(Rectangle img,int textWidth){
   int width=BadgeWidth(textWidth);
   return new Rectangle(Math.Max(img.X,img.Right-8-width),img.Y+8,width,28);
  }
  /* 页码文本压成 1/4 形式（纯函数）：旧口径 "1 / 4" 的空格去掉，
     28px 圆内放得下个位数，两位数走胶囊。 */
  internal static string CompactCountText(string text){
   return (text??"").Replace(" ","");
  }
  /* 徽标布局文本宽（纯函数）：个位数 "1/4" 恒 28 圆（实测文本宽
     +10 会把圆撑成 29 胶囊），任一侧两位数（长度>3）才按
     max(28,文本宽+10) 胶囊保完整。 */
  internal static int BadgeLayoutTextWidth(string count,int textWidth){
   return count!=null&&count.Length>3?textWidth:0;
  }
  Rectangle PrevRect {get{return PrevButtonRect(ImageRect());}}
  Rectangle NextRect {get{return NextButtonRect(ImageRect());}}
  int ZoneAt(Point point){
   if(ShowNav&&PrevRect.Contains(point))return 0;
   if(ShowNav&&NextRect.Contains(point))return 1;
   return 2;
  }
  protected override void OnPaint(PaintEventArgs e){
   try{
    var graphics=e.Graphics;
    graphics.Clear(PanelTheme.Background);
    var scaled=ScaledImage();
    if(scaled!=null){
     /* local.40 scaled 恒为当前尺寸 HQ 图，恒等贴满。 */
     if(scaled.Width!=Width||scaled.Height!=Height)
      graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
     graphics.DrawImage(scaled,ImageRect());
    }else if(image!=null&&image.Width>0&&image.Height>0){
     /* ScaledImage 无图时兜底（正常路径恒有 HQ 缓存图）。 */
     graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
     graphics.DrawImage(image,ImageRect(),
      CoverSourceRect(image.Width,image.Height,Width,Height),GraphicsUnit.Pixel);
    }else if(!string.IsNullOrEmpty(PlaceholderText)){
     SmoothText.Draw(graphics,PlaceholderText,Font,ClientRectangle,PanelTheme.Faint,
      TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
    if(!ShowNav)return;
    graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    DrawArrow(graphics,PrevRect,true,hoverZone==0);
    DrawArrow(graphics,NextRect,false,hoverZone==1);
    /* 徽标底/描边与 DrawArrow 非悬停同口径 ARGB(120/170,Focus)，
       数字 OnAccent 8.5pt；圆/胶囊按文本宽选（见 CountBadgeRect）。 */
    string count=CompactCountText(CountText);
    {
     var mono=DrawCache.BadgeMono();
     int textWidth=SmoothText.MeasureWidth(count,mono);
     var badge=CountBadgeRect(ImageRect(),BadgeLayoutTextWidth(count,textWidth));
     Color accent=PanelTheme.Focus;
     if(badge.Width<=28){
      graphics.FillEllipse(DrawCache.Brush(Color.FromArgb(120,accent)),badge);
      graphics.DrawEllipse(DrawCache.Pen(Color.FromArgb(170,accent)),badge.X,badge.Y,badge.Width-1,badge.Height-1);
     }else{
      using(var path=PanelButton.RoundedPath(new RectangleF(badge.X,badge.Y,badge.Width,badge.Height),14F)){
       graphics.FillPath(DrawCache.Brush(Color.FromArgb(120,accent)),path);
       graphics.DrawPath(DrawCache.Pen(Color.FromArgb(170,accent)),path);
      }
     }
     SmoothText.Draw(graphics,count,mono,badge,PanelTheme.OnAccent,
      TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
   }catch(Exception error){DrawGuard.LogOnce("DetailImageBox.Paint",error);}
  }
  /* 箭头折线三点（纯函数）：尖端朝向 left/right，
     local.12 的 dx 符号反了（左箭头画成 >），此处修正。 */
  internal static Point[] ArrowPoints(Rectangle rect,bool left){
   int cx=rect.X+rect.Width/2,cy=rect.Y+rect.Height/2;
   int tip=left?cx-4:cx+4,back=left?cx+3:cx-3;
   return new[]{new Point(back,cy-6),new Point(tip,cy),new Point(back,cy+6)};
  }
  /* 淡强调色圆钮：强调色半透明底 + 强调色描边，箭头用 OnAccent；
     悬停加深底色。产品图多为白底，深浅主题下都可辨。 */
  static void DrawArrow(Graphics graphics,Rectangle rect,bool left,bool hover){
   Color accent=PanelTheme.Focus;
   graphics.FillEllipse(DrawCache.Brush(Color.FromArgb(hover?215:120,accent)),rect);
   graphics.DrawEllipse(DrawCache.Pen(Color.FromArgb(hover?255:170,accent)),rect.X,rect.Y,rect.Width-1,rect.Height-1);
   using(var pen=new Pen(PanelTheme.OnAccent,2F))
    graphics.DrawLines(pen,ArrowPoints(rect,left));
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   int zone=ZoneAt(e.Location);
   if(zone!=hoverZone){hoverZone=zone;Cursor=zone<2||image!=null?Cursors.Hand:Cursors.Default;Invalidate();}
  }
  protected override void OnMouseLeave(EventArgs e){hoverZone=-1;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseClick(MouseEventArgs e){
   base.OnMouseClick(e);
   if(e.Button!=MouseButtons.Left)return;
   Focus();
   int zone=ZoneAt(e.Location);
   if(zone==0){if(PrevRequested!=null)PrevRequested();}
   else if(zone==1){if(NextRequested!=null)NextRequested();}
   else if(image!=null&&ZoomRequested!=null)ZoomRequested();
  }
  protected override bool IsInputKey(Keys keyData){
   Keys key=keyData&Keys.KeyCode;
   return key==Keys.Left||key==Keys.Right||key==Keys.Enter||key==Keys.Space||base.IsInputKey(keyData);
  }
  protected override void OnKeyDown(KeyEventArgs e){
   if(e.KeyCode==Keys.Left&&ShowNav){if(PrevRequested!=null)PrevRequested();e.Handled=true;}
   else if(e.KeyCode==Keys.Right&&ShowNav){if(NextRequested!=null)NextRequested();e.Handled=true;}
   else if((e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)&&image!=null){if(ZoomRequested!=null)ZoomRequested();e.Handled=true;e.SuppressKeyPress=true;}
   base.OnKeyDown(e);
  }
 }
 /* 图头标题/概要（local.27 精确左对齐）：Label 自带文字内边距 +
    首字左轴承随字形变化，固定 Margin 补偿（local.25 的 -4/-2）
    对不齐图片左沿。改自绘：用 GraphicsPath 量首字墨迹左界，
    反向偏移绘制，使墨迹左沿恒等于控件左沿；控件与图片同在
    detailTable 16px 边距内、Margin 均为 0，即与图片实际矩形
    （cover 铺满控件）左沿同一条线，大字小字同口径。 */
 internal sealed class HeaderLabel : Label {
  public HeaderLabel(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
  /* 墨迹左界偏移（纯测量）：AddString 后 GetBounds().X 即首字
     墨迹距绘制原点的距离（含左轴承），绘制时减掉它。 */
  internal static float InkLeft(string text,Font font,float dpiY){
   if(string.IsNullOrEmpty(text)||font==null)return 0F;
   using(var path=new System.Drawing.Drawing2D.GraphicsPath())
   using(var format=StringFormat.GenericTypographic){
    float emSize=font.SizeInPoints*dpiY/72F;
    path.AddString(text,font.FontFamily,(int)font.Style,emSize,PointF.Empty,format);
    return path.GetBounds().X;
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   var graphics=e.Graphics;
   graphics.Clear(BackColor);
   if(string.IsNullOrEmpty(Text))return;
   graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; /* local.39 双缓冲位图上 ClearType 退化锯齿，改灰度平滑 */
   string text=Text;
   using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()){
    format.FormatFlags|=StringFormatFlags.NoWrap;
    format.Trimming=StringTrimming.None;
    /* 超宽手动省略（原 AutoEllipsis 口径保留）。 */
    if(graphics.MeasureString(text,Font,PointF.Empty,format).Width>Width){
     while(text.Length>1&&graphics.MeasureString(text+"\u2026",Font,PointF.Empty,format).Width>Width)
      text=text.Substring(0,text.Length-1);
     text=text+"\u2026";
    }
    float inkLeft=InkLeft(text,Font,graphics.DpiY);
    float textHeight=graphics.MeasureString(text,Font,PointF.Empty,format).Height;
    graphics.DrawString(text,Font,DrawCache.Brush(ForeColor),new PointF(-inkLeft,(Height-textHeight)/2F),format);
   }
  }
 }
 /* local.41 详情三页签表去横条+长值换行（Sato 定：参数/
    库存/替代料横条都没用，长值不要省略号改换行）。原生
    ListView Details 视图逐行等高、无 MeasureItem，逐行
    不等高做不到；可行实现是续行拆分——逻辑行按列宽把
    每格文本拆成多行，拆成多个等高物理行（续行其余列
    留空、行间不画分隔线），选中整组同步。原生滚动/竖条/
    悬停提示/双击全保留，不自绘整表。换行与列宽写纯
    函数（Local41Tests 覆盖），度量注入便于测试。 */
 internal static class DetailTableWrap {
  /* 列宽分配（纯函数）：总宽恒=可用宽（已扣竖条预留），
     原生横条判据「列总宽>客户区宽」恒不成立。参数表
     名称列定宽上限、值列吃满；库存三列首尾定宽上限、
     中间吃满；替代料五列按权重、末列吃余数。 */
  internal static int[] ColumnWidths(int columns,int width,bool alt){
   if(width<0)width=0;
   if(columns==2){
    int first=Math.Min(160,width*40/100);
    return new[]{first,Math.Max(0,width-first)};
   }
   if(columns==3){
    int first=Math.Min(180,width*40/100),third=Math.Min(150,width*26/100);
    return new[]{first,Math.Max(0,width-first-third),third};
   }
   if(columns==5&&alt){
    int[] shares={26,16,16,16,26};var widths=new int[5];int used=0;
    for(int i=0;i<5;i++){widths[i]=i==4?Math.Max(0,width-used):width*shares[i]/100;used+=widths[i];}
    return widths;
   }
   var fallback=new int[Math.Max(0,columns)];
   for(int i=0;i<fallback.Length;i++)
    fallback[i]=i==fallback.Length-1?Math.Max(0,width-width/columns*(columns-1)):width/Math.Max(1,columns);
   return fallback;
  }
  /* local.47 Sato 定：替代料页签去掉自动换行，长值单行
     显示截断/省略号可接受；参数规格/库存与价格保持
     local.41 续行换行不变。 */
  internal static bool ShouldWrap(bool alt){return !alt;}
  internal static string SingleLine(string text){
   if(string.IsNullOrEmpty(text))return "";
   return text.Replace("\r\n"," ").Replace("\n"," ")
    .Replace("\r"," ").Trim();
  }
  static bool BreakAfter(char c){
   return c==' '||c==','||c==';'||c==':'||c=='/'||c=='、'||c=='，'||c=='；'||c=='：'||c=='·';
  }
  /* 文本换行（纯函数，度量注入）：显式换行先拆段，段内
     贪心逐字排，超宽时优先在最近断点（空格/标点后）断，
     无断点硬断（长型号/URL 不截断）。空文本回一行空串，
     保证物理行数>=1。maxWidth<=0 时整段一行（极窄兜底，
     不无限拆）。 */
  internal static List<string> Wrap(string text,int maxWidth,Func<string,int> measure){
   var lines=new List<string>();
   if(string.IsNullOrEmpty(text)){lines.Add("");return lines;}
   foreach(string segment in text.Replace("\r\n","\n").Split('\n')){
    if(segment.Length==0){lines.Add("");continue;}
    if(maxWidth<=0||measure==null){lines.Add(segment);continue;}
    int start=0;
    while(start<segment.Length){
     while(start<segment.Length&&segment[start]==' ')start++;
     if(start>=segment.Length)break;
     int end=start,lastBreak=-1;
     while(end<segment.Length){
      string candidate=segment.Substring(start,end-start+1);
      if(measure(candidate)>maxWidth)break;
      end++;
      if(BreakAfter(segment[end-1]))lastBreak=end;
     }
     if(end>=segment.Length){lines.Add(segment.Substring(start).TrimEnd());break;}
     if(end==start)end=start+1; /* 单字超宽也占一行，不丢字 */
     else if(lastBreak>start&&lastBreak<end)end=lastBreak;
     lines.Add(segment.Substring(start,end-start).TrimEnd());
     start=end;
    }
   }
   if(lines.Count==0)lines.Add("");
   return lines;
  }
 }
 internal sealed class InlineModelResults : UserControl {
  readonly ListView rows=new ResultList();
  readonly Label summary=new Label();
  readonly PanelButton previous=new PanelButton(),next=new PanelButton();
  readonly Label pageLabel=new Label();
  /* local.46 分页行窄宽自适应：paging/viewport 提为字段，
     列宽按实测文字宽重算（见 ApplyPagingLayout）。 */
  readonly TableLayoutPanel viewport=new TableLayoutPanel();
  readonly TableLayoutPanel paging=new TableLayoutPanel();
  bool pagingTwoLine;
  int pagingAppliedWidth=-1,pagingAppliedTextWidth=-1;
  readonly TableLayoutPanel layout=new TableLayoutPanel();
  readonly ImageList rowImages=new ImageList();
  readonly ModelSearchPageCache cache=new ModelSearchPageCache();
  readonly PreviewPane preview=new PreviewPane();
  readonly Panel detailPanel=new Panel();
  readonly DetailImageBox detailImage=new DetailImageBox();
  readonly TableLayoutPanel detailTabRow=new TableLayoutPanel();
  Form zoomForm;DetailImageBox zoomImage;
  readonly PanelButton datasheetLink=new PanelButton(),productLink=new PanelButton();
  /* 详情页（local.17 参考图结构）：顶部大字体器件名 + 小字体
     品牌·封装·器件大类，下方图片左 / 基本信息右（立创编号/品牌/
     型号/封装/描述/Designator 可编辑），基本信息下方特性描述与
     数据手册/立创商城两块平分；中间只剩三个 Tab
     （参数规格 / 库存与价格 / 替代料，无数据不显替代料）。 */
  readonly HeaderLabel headerModel=new HeaderLabel(),headerMeta=new HeaderLabel();
  readonly Label featureText=new Label();
  readonly Label[] basicValues={new Label(),new Label(),new Label(),new Label(),new Label()};
  readonly TextBox designatorBox=new TextBox();
  readonly Label designatorHint=new Label();
  /* 复制轻提示（local.18）：基本信息值点击复制后底部浮现，1.2s 消失。 */
  readonly Label copyToast=new Label{Visible=false,AutoSize=false,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Microsoft YaHei UI",8.5F)};
  readonly System.Windows.Forms.Timer copyToastTimer=new System.Windows.Forms.Timer{Interval=1200};
  bool detailPinned,preservingDetail;
  string placingKind;
  readonly ResultList specTable=new ResultList(),stockTable=new ResultList(),altTable=new ResultList();
  /* local.41 详情表逻辑行模型：Fill* 只写逻辑行，物理行
     由 RebuildDetailTable 按当前列宽换行拆续行生成；
     builtWidth 记上次拆行宽度，拖动期宽度变化够大才重拆
     （帧成本），松手终帧强制重拆到终宽。 */
  sealed class DetailLogicalRow{
   public string[] Cells;public object Tag;public bool Category;public string ToolTip;
  }
  sealed class DetailPhysicalTag{
   public int Logical;public int Line;public int Lines;public object Tag;public bool Category;
  }
  readonly Dictionary<ResultList,List<DetailLogicalRow>> detailRows=
   new Dictionary<ResultList,List<DetailLogicalRow>>();
  readonly Dictionary<ResultList,int> detailBuiltWidth=new Dictionary<ResultList,int>();
  bool syncingDetailSelection;
  readonly Label altNote=new Label();
  internal Func<string,CancellationToken,AlternativePart[]> AlternativesProvider=null;
  CancellationTokenSource alternativesPending;
  AlternativePart[] alternatives=new AlternativePart[0];
  readonly PanelButton[] detailTabs={new PanelButton(),new PanelButton(),new PanelButton()};
  readonly Panel[] detailPages={new Panel(),new Panel(),new Panel()};
  int detailTab;
  ModelCandidate detailItem;
  readonly PanelButton symbolAction=new PanelButton(),footprintAction=new PanelButton(),
   viewSymbolAction=new PanelButton(),viewFootprintAction=new PanelButton();
  readonly ToolTip tips=new ToolTip();
  public event Action<ModelCandidate> DownloadRequested;
  /* local.49 预览拖动帧末通知宿主优先呈现搜索框。 */
  internal event Action PreviewDragFrame;
  /* local.29 点击其他搜索结果时通知宿主关闭放置后详情。 */
  public event Action<ModelCandidate> CandidateClicked;
  /* 查看符号/封装：宿主下载（已下载直接用）后打开对应库视图。 */
  public event Action<ModelCandidate,string> ViewRequested;
  /* 当前 AD 文档种类（"SCH"/"PCB"/""）：宿主探测后写入，
     对应放置按钮走强调色，另一按钮普通。 */
  string documentKind="";
  public void SetDocumentKind(string kind){
   kind=kind??"";
   if(documentKind==kind)return;
   documentKind=kind;UpdateActionButtons();
  }
  /* Designator 编辑：宿主持久化覆盖值（按立创编号），
     选中器件时回填；编辑只改覆盖值与候选字段，
     放置仍用来源库 Designator（见 CHANGELOG 说明）。 */
  internal Func<string,string> DesignatorProvider=null;
  internal Action<string,string> DesignatorChanged=null;
  PreviewData previewData;
  // 面板尺寸：左右主体宽度、底部预览高度、预览是否折叠，都由用户拖出来并记住。
  PanelLayout panelLayout=new PanelLayout();
  readonly DragSplitter detailSplitter=new DragSplitter(),previewSplitter=new DragSplitter();
  readonly DragSplitter detailHeaderSplitter=new DragSplitter(),detailImageSplitter=new DragSplitter();
  readonly Panel previewBar=new Panel();
  readonly PanelButton previewToggle=new PanelButton();
  /* local.34/35 拖动帧合并 + 原子上屏（见 DragSplitter）：
     MouseMove 存 pending，满 16ms 同步 flush 最新值并对受影响
     根+覆盖滚动条 Invalidate+Update 同帧落屏，实时布局与无
     残影两者都要。不用 WS_EX_COMPOSITED（local.25 实测拖动
     变松手才布局）。 */
  TableLayoutPanel detailHeaderTable;
  public event Action<PanelLayout> LayoutChanged;
  public event Action<ToolbarLayout> ToolbarLayoutRequested;
  public event Action CustomToolbarRequested;
  public event Action<string> AlternativeSearchRequested;
  readonly ThemedComboBox catalogFilter=new ThemedComboBox(),packageFilter=new ThemedComboBox(),brandFilter=new ThemedComboBox(),sortFilter=new ThemedComboBox();
  readonly CheckBox stockFilter=new CheckBox();
  readonly PanelButton clearFilters=new PanelButton();
  readonly FilterIconButton filterIcon=new FilterIconButton();
  readonly TableLayoutPanel filterRow=new TableLayoutPanel();
  ToolbarLayout toolbar=new ToolbarLayout();
  // 器件状态：本地部分由宿主层提供，在线可下载性用搜索结果自带的 HasLibrary。
  internal Func<string,PartLocalState> LocalStateProvider=null;
  readonly Dictionary<string,PartStatus> statuses=new Dictionary<string,PartStatus>(StringComparer.OrdinalIgnoreCase);
  int hoverIndex=-1,sortColumn=-1;
  bool sortAscending=true,columnsCustomized,detailShownForColumns;int sizingDepth;int[] neededCache;int neededCacheRows=-1;string neededCacheKey="";
  /* local.34 Apply 未变守卫：布局入参（尺寸/显隐/百分比）与上次
     相同就整段跳过，避免帧 flush 与 Committed 重复全量重排。 */
  bool panelLayoutApplied,appliedShowDetail,appliedWantPreview,appliedShowPreview,appliedPreviewCollapsed;
  int appliedPanelWidth,appliedPanelHeight;
  float appliedDetailWidth,appliedPreviewHeight;
  bool detailLayoutApplied;
  float appliedDetailHeaderHeight,appliedDetailImageWidth;
  Size appliedDetailTableSize,appliedDetailHeaderTableSize;
  ModelSearchOptions activeOptions=new ModelSearchOptions();
  string facetKeyword=null;
  bool updatingFilters;
  string[] detailImages=new string[0];int detailImageIndex;
  CancellationTokenSource imagePending;
  readonly TableLayoutPanel topSplit=new TableLayoutPanel();
  readonly System.Windows.Forms.Timer previewTimer=new System.Windows.Forms.Timer{Interval=120};
  readonly Dictionary<string,PreviewData> previewCache=new Dictionary<string,PreviewData>(StringComparer.OrdinalIgnoreCase);
  readonly List<string> previewCacheOrder=new List<string>();
  string previewConverter;Func<string> previewCacheDirectory;
  CancellationTokenSource previewPending;string previewCode;
  /* 双击/Enter 放置种类由类型筛选决定（底部放置按钮已删，
     放置走详情操作栏四按钮）。 */
  string actionText="放置符号";
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public string ActionText {get{return actionText;}set{actionText=value;}}
  CancellationTokenSource pending;
  /* 在途搜索合并：在途请求按 关键词/页/页大小/筛选 登记，
     预取未完成时点下一页接管等待同一请求，不取消重发。 */
  sealed class SearchFlight {
   public string Key,Query;public int Page,PageSize;public ModelSearchOptions Options;
   public CancellationTokenSource Cts;public System.Threading.Tasks.Task<ModelSearchPage> Task;
   public bool Prefetch;
  }
  readonly Dictionary<string,SearchFlight> flights=new Dictionary<string,SearchFlight>(StringComparer.OrdinalIgnoreCase);
  readonly object flightGate=new object();
  int searchGeneration;
  // Detail state is versioned: every selection/search transition bumps the
  // version and records the code it belongs to, so a late async completion
  // can only write the detail pane while it still matches the selection.
  
  int detailVersion;string detailCode;
  ModelSearchPage current;
  string keyword="";
  bool running;
  public bool Running {get{return running;}}
  public bool HasResults {get{return current!=null;}}
  internal Func<string,int,CancellationToken,ModelSearchPage> SearchProvider=null;
  internal Func<string,int,CancellationToken,int,ModelSearchPage> SizedSearchProvider=ModelSearchClient.Search;
  internal Func<string,int,CancellationToken,int,ModelSearchOptions,ModelSearchPage> OptionsSearchProvider=ModelSearchClient.Search;
  internal Func<string,CancellationToken,PreviewData> PreviewProvider=null;
  // Offline fallback: an exact C-code search that fails or finds nothing
  // online still shows the locally downloaded pair as one candidate row
  // (same detail/preview), instead of a separate two-row list.
  internal Func<string,ModelCandidate> LocalFallbackProvider=null;
  readonly System.Windows.Forms.Timer toggleTimer=new System.Windows.Forms.Timer();
  ListViewItem toggleCandidate;
  public void ConfigurePreview(string converter,Func<string> cacheDirectory){previewConverter=converter;previewCacheDirectory=cacheDirectory;SchedulePreview();}
  public event Action<bool> RunningChanged;
  /* 第二个参数是放置种类（Symbol / Footprint）：详情区两个按钮分别放置，
     底部主按钮按当前类型筛选放置。 */
  public event Action<ModelCandidate,string> FetchRequested;
  /* 不设 WS_EX_COMPOSITED：合成绘制延迟上屏，拖动松手才完成
     布局；实时性靠 DragSplitter 帧合并 flush + 原子上屏。 */
  public InlineModelResults(){
   Dock=DockStyle.None;BackColor=PanelTheme.Background;ForeColor=PanelTheme.Ink;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   /* 行：筛选32 / 主体 / 预览分隔20 / 预览 / 状态24。
     local.17 底部换页行移除：换页移到搜索结果下方，
     放置走详情操作栏。 */
   /* local.41 露白修法（Sato 实测拖动分隔条边缘白色不跟手）：
      layout/topSplit 原为 TableLayoutPanel 默认透明背景，
      分隔条移位后露出的条带在解锁呈现时父容器不画主题色、
      透出 AD 宿主白色，分隔条又帧末最后上屏。两层容器
      显式主题背景，条带同帧先被父容器主题色盖住。 */
   layout.Dock=DockStyle.Fill;layout.BackColor=PanelTheme.Background;layout.ColumnCount=1;layout.RowCount=5;layout.Padding=new Padding(1);layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,20));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,0));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));Controls.Add(layout);
   BuildFilterRow();
   // Workbench layout: search list left, product detail right,
   // schematic/PCB preview below. Narrow panels stack detail under
   // the list instead of squeezing both.
   topSplit.Dock=DockStyle.Fill;topSplit.BackColor=PanelTheme.Background;topSplit.ColumnCount=3;topSplit.RowCount=1;topSplit.Margin=Padding.Empty;topSplit.Padding=Padding.Empty;
   topSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   topSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));
   topSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,0));
   /* local.46 分页行上移根因：topSplit 此前只给了列样式、
      没给行样式，TableLayoutPanel 缺省行是 AutoSize，行高
      = 单元格内容偏好高最大值（viewport 偏好高/详情偏好高
      随宽度换行变化），不是 topSplit 全高。拖窄跨过
      560 详情隐藏、或拖详情分隔使详情变宽换行变少时，
      偏好高变小，viewport 底边（分页行）随之上移、下方
      露空。行样式 Percent(100) 把 viewport/detail 锚定
      topSplit 全高，分页行底边恒 = 主体区底边，只随
      主体/预览比例与面板高度走，不随宽度走。 */
   topSplit.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   layout.Controls.Add(topSplit,0,1);
   /* 区域底色分层：列表区面板色、详情区背景色、预览标题抬升色。 */
   /* 结果区：列表 + 下方换页行（上一页 / 页码 / 下一页）。
      换页只换列表页，不顶掉详情/预览（搜索保留旧结果与选中）。 */
   viewport.Dock=DockStyle.Fill;viewport.ColumnCount=1;viewport.RowCount=2;viewport.BackColor=PanelTheme.Surface;viewport.Margin=Padding.Empty;viewport.Padding=Padding.Empty;
   viewport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   viewport.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   viewport.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
   topSplit.Controls.Add(viewport,0,0);
   BuildDetailSplitter();topSplit.Controls.Add(detailSplitter,1,0);BuildDetailPanel();topSplit.Controls.Add(detailPanel,2,0);rows.Dock=DockStyle.Fill;rows.View=View.Details;rows.FullRowSelect=true;rows.MultiSelect=false;rows.HideSelection=false;rows.BorderStyle=BorderStyle.None;rows.ShowItemToolTips=true;rows.OwnerDraw=true;rows.AccessibleName="在线元件搜索结果";rows.HeaderStyle=ColumnHeaderStyle.Clickable;rows.Columns.Add("型号",150);rows.Columns.Add("品牌",130);rows.Columns.Add("封装",120);rows.Columns.Add("立创编号",96);rows.Columns.Add("器件状态",110);viewport.Controls.Add(rows,0,0);
   /* local.46 分页截断根因：原三列 Percent 30/40/30，
      窄宽 340 时中间列只有约 130px，「第 1 / 798 页 ·
      共 15941 个结果」实测约 170px 必然省略号。改定宽
      按钮列+中间吃剩余（ApplyPagingLayout 按实测文字
      宽算），宽宽时等效 30/40/30 单行居中，窄宽先缩
      按钮、极窄两行显示，信息完整不截断。行样式同样
      补 Percent(100)，按钮/文字填满 36 行高。 */
   paging.Dock=DockStyle.Fill;paging.ColumnCount=3;paging.RowCount=1;paging.Margin=Padding.Empty;paging.Padding=new Padding(8,4,8,4);paging.BackColor=PanelTheme.Surface;
   paging.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));
   paging.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
   paging.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));
   paging.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   previous.Text="上一页";next.Text="下一页";
   foreach(var b in new[]{previous,next}){b.Dock=DockStyle.Fill;b.Kind=PanelButtonKind.Command;b.Margin=new Padding(0,0,4,0);}
   next.Margin=new Padding(4,0,0,0);
   previous.AccessibleName="上一页";next.AccessibleName="下一页";
   pageLabel.Dock=DockStyle.Fill;pageLabel.TextAlign=ContentAlignment.MiddleCenter;pageLabel.AutoEllipsis=false;pageLabel.UseMnemonic=false;
   pageLabel.BackColor=PanelTheme.Surface;pageLabel.ForeColor=PanelTheme.Muted;pageLabel.AccessibleName="当前页码";pageLabel.Text="—";
   paging.Controls.Add(previous,0,0);paging.Controls.Add(pageLabel,1,0);paging.Controls.Add(next,2,0);
   viewport.Controls.Add(paging,0,1);
   paging.Resize+=(s,e)=>ApplyPagingLayout();
   rowImages.ImageSize=new Size(1,44);rows.SmallImageList=rowImages;rows.DrawSubItem+=(s,e)=>{
    try{
    if(e==null||e.Graphics==null||e.Item==null||e.SubItem==null){
     DrawGuard.LogOnce("InlineSearch.RowsDrawSubItem nulls="+DrawGuard.Nulls("args",e,"Graphics",e==null?null:e.Graphics,"Item",e==null?null:e.Item,"SubItem",e==null?null:e.SubItem),new InvalidOperationException("DrawSubItem null argument"));
     return;
    }
    // 选中 / 悬停 / 普通三态用不同底色：选中最明显，悬停更浅，两者必须能一眼区分。
    bool selected=e.Item.Selected,hover=!selected&&e.ItemIndex==hoverIndex;
    Color back=selected?PanelTheme.Selection:hover?PanelTheme.Hover:PanelTheme.Surface;
    e.Graphics.FillRectangle(DrawCache.Brush(back),e.Bounds);
    e.Graphics.DrawLine(DrawCache.Pen(PanelTheme.RowLine),e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
    var item=e.Item.Tag as ModelCandidate;if(item==null)return;
    string first,second=null;Color ink=item.HasLibrary?PanelTheme.Ink:PanelTheme.Muted;
    switch(e.ColumnIndex){
     case 0:first=item.Model;second=item.Description;break;
     case 1:first=item.Manufacturer;break;
     case 2:first=item.Package;break;
     case 3:first=item.Code;break;
     default:first=PartStatusText.Label(StatusOf(item));break;
    }
    var flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
    int inner=Math.Max(0,e.Bounds.Width-12);
    /* 基线对齐：其余列与型号第一行同高，不再垂直居中，扫读视线不上下跳。
       型号主文字、描述弱文字、品牌/封装/C 编号次文字，C 编号等宽。 */
    var rect=new Rectangle(e.Bounds.X+8,e.Bounds.Y+5,inner,Font.Height+2);
    if(!string.IsNullOrEmpty(second)){
     /* 型号是视觉主角：10.5pt 半粗（YaHei Bold），描述弱文字。 */
     SmoothText.Draw(e.Graphics,first,DrawCache.Model(Font),rect,ink,flags);
     rect.Y+=Font.Height+3;
     SmoothText.Draw(e.Graphics,second,DrawCache.Small(Font),rect,PanelTheme.Faint,flags);
    }else if(e.ColumnIndex==3){
     SmoothText.Draw(e.Graphics,first??string.Empty,DrawCache.Mono(),rect,PanelTheme.Muted,flags);
    }else{
     Color color=e.ColumnIndex==4?StatusColor(item):PanelTheme.Muted;
     SmoothText.Draw(e.Graphics,first??string.Empty,Font,rect,color,flags);
    }
    if(selected&&e.ColumnIndex==0)e.Graphics.FillRectangle(DrawCache.Brush(PanelTheme.Focus),e.Bounds.Left,e.Bounds.Top,2,e.Bounds.Height);
    }catch(Exception error){DrawGuard.LogOnce("InlineSearch.RowsDrawSubItem",error);}
   };
   rows.Resize+=(s,e)=>FitColumns();
   /* local.36 横条判据一致：竖条显隐只改客户区宽、不改外尺寸，
      Resize 不一定触发；ClientSizeChanged 补这一路，拖动/松手/
      条目变化后都按同一判据 fit。横条显隐只改客户区高，
      AvailableColumnWidth 不变，重算同宽未变不写，不振荡。 */
   rows.ClientSizeChanged+=(s,e)=>FitColumns();
   rows.ColumnWidthChanged+=(s,e)=>{if(sizingDepth==0)columnsCustomized=true;};
   rows.ColumnClick+=(s,e)=>{if(sortColumn==e.Column)sortAscending=!sortAscending;else{sortColumn=e.Column;sortAscending=true;}RenderRows();};
   rows.MouseMove+=(s,e)=>{var hit=ListHit.ItemAt(rows,e.Location);int index=hit==null?-1:hit.Index;if(index!=hoverIndex){hoverIndex=index;rows.Invalidate();}};
   rows.MouseLeave+=(s,e)=>{if(hoverIndex!=-1){hoverIndex=-1;rows.Invalidate();}};
   BuildPreviewBar();layout.Controls.Add(previewBar,0,2);
   preview.SplitWidthChanged+=delegate(float percent){
    panelLayout.PreviewSplitWidth=percent;RaiseLayoutChanged();
   };
   preview.Dock=DockStyle.Fill;preview.Margin=Padding.Empty;preview.Visible=false;layout.Controls.Add(preview,0,3);
   summary.Dock=DockStyle.Fill;summary.AutoEllipsis=true;summary.ForeColor=PanelTheme.Muted;summary.BackColor=PanelTheme.Background;summary.TextAlign=ContentAlignment.MiddleLeft;layout.Controls.Add(summary,0,4);
   previous.Click+=(s,e)=>{if(current!=null&&ModelSearchClient.HasPreviousPage(current.Page))Search(keyword,current.Page-1);};next.Click+=(s,e)=>{if(current!=null&&ModelSearchClient.HasNextPage(current.Page,current.PageSize,current.Total))Search(keyword,current.Page+1);};rows.DoubleClick+=(s,e)=>{toggleTimer.Stop();toggleCandidate=null;Choose();};rows.MouseDown+=(s,e)=>{toggleTimer.Stop();toggleCandidate=null;if(e.Button!=MouseButtons.Left)return;var hit=ListHit.ItemAt(rows,e.Location);if(hit!=null&&hit.Selected&&rows.SelectedItems.Count==1){toggleCandidate=hit;toggleTimer.Interval=Math.Max(1,SystemInformation.DoubleClickTime);toggleTimer.Start();}};toggleTimer.Tick+=(s,e)=>{toggleTimer.Stop();UiGuard.Run("toggle deselect",delegate{var item=toggleCandidate;toggleCandidate=null;if(item!=null&&item.ListView==rows&&item.Index>=0&&item.Selected)item.Selected=false;});};rows.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){Choose();e.SuppressKeyPress=true;}};rows.SelectedIndexChanged+=(s,e)=>{UpdateActions();UpdatePaneVisibility();if(preservingDetail)return;UpdateDetail();SchedulePreview();};previewTimer.Tick+=(s,e)=>{previewTimer.Stop();UiGuard.Run("preview timer",LoadPreview);};Resize+=(s,e)=>UpdatePaneVisibility();copyToastTimer.Tick+=delegate{copyToastTimer.Stop();copyToast.Visible=false;};
   Controls.Add(copyToast);copyToast.BringToFront();
   EnableDoubleBuffering(this);UpdatePaneVisibility();UpdateActions();
  }

  void BuildFilterRow(){
   filterRow.Dock=DockStyle.Fill;filterRow.RowCount=1;filterRow.Margin=Padding.Empty;filterRow.Padding=new Padding(0,0,0,0);filterRow.BackColor=PanelTheme.Surface;
   foreach(var combo in new[]{catalogFilter,packageFilter,brandFilter,sortFilter}){
    combo.Dock=DockStyle.Fill;combo.DropDownStyle=ComboBoxStyle.DropDownList;combo.FlatStyle=FlatStyle.Flat;combo.Margin=new Padding(0,0,4,0);
    combo.BackColor=PanelTheme.Input;combo.ForeColor=PanelTheme.Ink;
   }
   catalogFilter.AccessibleName="分类筛选";packageFilter.AccessibleName="封装筛选";brandFilter.AccessibleName="品牌筛选";sortFilter.AccessibleName="排序";
   catalogFilter.Items.Add("全部分类");packageFilter.Items.Add("全部封装");brandFilter.Items.Add("全部品牌");
   catalogFilter.SelectedIndex=packageFilter.SelectedIndex=brandFilter.SelectedIndex=0;
   sortFilter.Items.AddRange(new object[]{"相关性排序","库存从高到低（本页）","价格从低到高（本页）","型号排序（本页）"});
   sortFilter.SelectedIndex=0;
   stockFilter.Text="有库存";stockFilter.Dock=DockStyle.Fill;stockFilter.FlatStyle=FlatStyle.Flat;stockFilter.UseVisualStyleBackColor=false;stockFilter.BackColor=PanelTheme.Surface;stockFilter.ForeColor=PanelTheme.Ink;stockFilter.Margin=new Padding(4,0,0,0);
   clearFilters.Text="清除";clearFilters.Dock=DockStyle.Fill;clearFilters.Kind=PanelButtonKind.Command;clearFilters.Margin=new Padding(4,0,0,0);
   filterIcon.Dock=DockStyle.Fill;filterIcon.Margin=new Padding(4,4,0,4);
   filterIcon.AccessibleName="在线筛选与工具栏设置";
   tips.SetToolTip(filterIcon,"选择显示的筛选类别，或自定义工具栏");
   filterIcon.Click+=delegate{ShowToolbarMenu(filterIcon,new Point(0,filterIcon.Height));};
   foreach(Control control in new Control[]{catalogFilter,packageFilter,brandFilter,sortFilter,stockFilter,clearFilters,summary})
    AttachToolbarMenu(control);
   layout.Controls.Add(filterRow,0,0);
   ApplyToolbarLayout();
   EventHandler changed=delegate{ if(!updatingFilters)ApplyFilters(); };
   catalogFilter.SelectedIndexChanged+=changed;packageFilter.SelectedIndexChanged+=changed;
   brandFilter.SelectedIndexChanged+=changed;stockFilter.CheckedChanged+=changed;
   sortFilter.SelectedIndexChanged+=delegate{ if(!updatingFilters){UpdateFilterIcon();RenderRows();} };
   clearFilters.Click+=delegate{ClearFilterSelections();ApplyFilters();};
  }

  /* 按工具栏配置重排筛选行：只放可见类别，顺序跟随配置，「清除」始终留在末尾。
     被隐藏的类别保留当前取值（不丢状态），只是不再占用工具栏位置，也不再参与筛选。 */
  void ApplyToolbarLayout(){
   var groups=new[]{ToolbarLayout.Catalog,ToolbarLayout.Package,ToolbarLayout.Brand,ToolbarLayout.Stock,ToolbarLayout.Sort};
   var visible=toolbar.VisibleKeys(groups);
   var controls=new List<Control>();
   var weights=new List<float>();
   foreach(string key in visible){
    switch(key){
     case ToolbarLayout.Catalog:controls.Add(catalogFilter);weights.Add(22f);break;
     case ToolbarLayout.Package:controls.Add(packageFilter);weights.Add(18f);break;
     case ToolbarLayout.Brand:controls.Add(brandFilter);weights.Add(22f);break;
     case ToolbarLayout.Stock:controls.Add(stockFilter);weights.Add(12f);break;
     case ToolbarLayout.Sort:controls.Add(sortFilter);weights.Add(16f);break;
    }
   }
   controls.Add(clearFilters);weights.Add(10f);
   /* 筛选图标固定 24px 在条目最右端，不随类别显隐消失。 */
   filterRow.SuspendLayout();
   try{
    filterRow.Controls.Clear();filterRow.ColumnStyles.Clear();
    filterRow.ColumnCount=controls.Count+1;
    float totalWeight=weights.Sum();
    for(int index=0;index<controls.Count;index++){
     filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,weights[index]*100f/totalWeight));
     filterRow.Controls.Add(controls[index],index,0);
    }
    filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,32));
    filterRow.Controls.Add(filterIcon,controls.Count,0);
   }finally{filterRow.ResumeLayout(true);}
   UpdateFilterIcon();
  }
  void AttachToolbarMenu(Control control){
   if(control==null)return;
   control.MouseUp+=(sender,args)=>{
    if(args.Button==MouseButtons.Right)ShowToolbarMenu(control,args.Location);
   };
  }
  void ShowToolbarMenu(Control owner,Point location){
   ToolbarMenu.Show(owner,location,toolbar,
    layout=>{if(ToolbarLayoutRequested!=null)ToolbarLayoutRequested(layout);else SetToolbar(layout);},
    delegate{if(CustomToolbarRequested!=null)CustomToolbarRequested();});
  }
  /* 漏斗激活态：任一非默认筛选（分类/封装/品牌/有库存/排序）
     或工具栏类别被隐藏/重排时点亮。 */
  void UpdateFilterIcon(){
   filterIcon.Active=activeOptions.Any||sortFilter.SelectedIndex!=0||!toolbar.IsDefault();
  }

  public void SetToolbar(ToolbarLayout layout){
   if(layout==null)return;
   toolbar=ToolbarLayout.Effective(layout);
   ApplyToolbarLayout();
   // 隐藏类别会退出筛选，重新按当前可见条件取一次结果（在途搜索会被取消）。
   UpdateFilterIcon();
   if(keyword.Length>0)ApplyFilters();else RenderRows();
  }
  sealed class Facet {public string Label;public int Id;public string Value;public override string ToString(){return Label;}}
  void FillFacets(ModelCandidate[] items){
   updatingFilters=true;
   try{
    FillFacet(catalogFilter,"全部分类",items.Where(i=>i.CatalogId>0&&i.Catalog.Length>0)
     .GroupBy(i=>i.CatalogId).Select(g=>new Facet{Id=g.Key,Label=g.First().Catalog+"（"+g.Count()+"）"}));
    FillFacet(packageFilter,"全部封装",items.Where(i=>i.Package.Length>0)
     .GroupBy(i=>i.Package).Select(g=>new Facet{Value=g.Key,Label=g.Key+"（"+g.Count()+"）"}));
    FillFacet(brandFilter,"全部品牌",items.Where(i=>i.BrandId>0&&i.Manufacturer.Length>0)
     .GroupBy(i=>i.BrandId).Select(g=>new Facet{Id=g.Key,Label=g.First().Manufacturer+"（"+g.Count()+"）"}));
   }finally{updatingFilters=false;UpdateFilterIcon();}
  }
  void FillFacet(ComboBox combo,string all,IEnumerable<Facet> facets){
   object selected=combo.SelectedItem;
   combo.Items.Clear();combo.Items.Add(all);
   foreach(var facet in facets.OrderBy(f=>f.Label))combo.Items.Add(facet);
   int index=0;
   if(selected is Facet){
    for(int i=1;i<combo.Items.Count;i++){
     var facet=combo.Items[i] as Facet;
     if(facet!=null&&facet.Id==((Facet)selected).Id&&facet.Value==((Facet)selected).Value){index=i;break;}
    }
   }
   combo.SelectedIndex=index;
  }
  /* 只读取可见类别的筛选值：被隐藏的类别不参与筛选，
     否则隐藏后用户看不到也取消不掉这个条件。
     下拉框本身保留原选中项，重新显示后恢复之前的筛选。 */
  ModelSearchOptions ReadOptions(){
   var options=new ModelSearchOptions{InStockOnly=toolbar.IsVisible(ToolbarLayout.Stock)&&stockFilter.Checked};
   var catalog=catalogFilter.SelectedItem as Facet;if(catalog!=null&&toolbar.IsVisible(ToolbarLayout.Catalog))options.CatalogId=catalog.Id;
   var brand=brandFilter.SelectedItem as Facet;if(brand!=null&&toolbar.IsVisible(ToolbarLayout.Brand))options.BrandId=brand.Id;
   var package=packageFilter.SelectedItem as Facet;if(package!=null&&toolbar.IsVisible(ToolbarLayout.Package))options.Standard=package.Value;
   return options;
  }
  /* local.53 Sato：筛选一次后下次搜索别的词，旧筛选
     还在、静默带过去导致搜不出结果。换新搜索词时清
     分类/封装/品牌/有库存（含被工具栏隐藏的类别，免
     重新显示时复活）；同词翻页/改筛选不算新词、不清；
     排序不影响有没有结果，保留。清除后下拉回「全部」、
     漏斗熄灭，结果回来 FillFacets 按新词重填选项。 */
  internal static bool ShouldClearFilters(string currentKeyword,string newText,bool anyFilter){
   return anyFilter&&!string.IsNullOrEmpty(currentKeyword)
    &&!string.Equals(currentKeyword,newText,StringComparison.OrdinalIgnoreCase);
  }
  void ClearFilterSelections(){
   updatingFilters=true;
   try{
    if(catalogFilter.Items.Count>0)catalogFilter.SelectedIndex=0;
    if(packageFilter.Items.Count>0)packageFilter.SelectedIndex=0;
    if(brandFilter.Items.Count>0)brandFilter.SelectedIndex=0;
    stockFilter.Checked=false;
   }finally{updatingFilters=false;}
   activeOptions=new ModelSearchOptions();
   UpdateFilterIcon();
  }
  void ApplyFilters(){
   activeOptions=ReadOptions();
   UpdateFilterIcon();
   if(keyword.Length>0)Search(keyword,1);
  }
  /* 详情弹性布局：图头 / 页签内容两块按比例分剩余高度，分隔可拖
     （DetailHeaderHeight 持久化）；操作行固定 40。local.15 资源状态表
     整表删除，高度还给页签内容。左右 16 边距。 */
  TableLayoutPanel detailTable;
  void BuildDetailPanel(){
   detailPanel.Dock=DockStyle.Fill;detailPanel.BackColor=PanelTheme.Background;detailPanel.Margin=Padding.Empty;
   detailPanel.AccessibleName="器件详情";detailPanel.Visible=false;
   var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty,Padding=new Padding(16,0,16,0),BackColor=PanelTheme.Background};
   detailTable=table;
   table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   table.RowStyles.Add(new RowStyle(SizeType.Percent,panelLayout.DetailHeaderHeight)); // 图头
   table.RowStyles.Add(new RowStyle(SizeType.Absolute,8));   // 图头↔页签分隔
   table.RowStyles.Add(new RowStyle(SizeType.Absolute,32));  // 页签
   table.RowStyles.Add(new RowStyle(SizeType.Percent,Math.Max(15F,100F-panelLayout.DetailHeaderHeight))); // 页签内容
   table.RowStyles.Add(new RowStyle(SizeType.Absolute,40));  // 器件操作（一行 32）
   detailPanel.Controls.Add(table);
   /* 图头：标题行（大字体器件名）+ 概要行（品牌·封装·器件大类）
      + 主体行（图片左 / 基本信息右）。图↔信息列分隔只作用主体行。 */
   var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty,Padding=new Padding(0,12,0,8),BackColor=PanelTheme.Background};
   header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   header.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
   header.RowStyles.Add(new RowStyle(SizeType.Absolute,20));
   header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   table.Controls.Add(header,0,0);
   BuildDetailHeaderSplitter(table);
   headerModel.Dock=DockStyle.Fill;headerModel.Margin=Padding.Empty /* local.27 自绘墨迹左沿=控件左沿=图片左沿，不再固定补偿 */;headerModel.Padding=Padding.Empty;headerModel.BackColor=PanelTheme.Background;headerModel.ForeColor=PanelTheme.Ink;headerModel.AutoEllipsis=true;
   headerModel.Font=new Font("Microsoft YaHei UI",14F,FontStyle.Bold);
   headerModel.TextAlign=ContentAlignment.MiddleLeft;headerModel.AccessibleName="器件型号";
   header.Controls.Add(headerModel,0,0);
   headerMeta.Dock=DockStyle.Fill;headerMeta.Margin=Padding.Empty;headerMeta.Padding=Padding.Empty;headerMeta.BackColor=PanelTheme.Background;headerMeta.ForeColor=PanelTheme.Muted;headerMeta.AutoEllipsis=true;
   headerMeta.Font=new Font("Microsoft YaHei UI",9F);
   headerMeta.TextAlign=ContentAlignment.MiddleLeft;headerMeta.AccessibleName="器件概要";
   header.Controls.Add(headerMeta,0,1);
   var headerBody=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0,8,0,0),Padding=Padding.Empty,BackColor=PanelTheme.Background};
   detailHeaderTable=headerBody;
   headerBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,panelLayout.DetailImageWidth));
   headerBody.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,8));
   headerBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100F-panelLayout.DetailImageWidth));
   header.Controls.Add(headerBody,0,2);
   detailImage.Dock=DockStyle.Fill;detailImage.BackColor=PanelTheme.Background;
   detailImage.AccessibleName="器件图片（点击放大）";detailImage.Margin=Padding.Empty;
   headerBody.Controls.Add(detailImage,0,0);
   BuildDetailImageSplitter(headerBody);
   /* 左右圆钮 + 右上页数角标真半透明叠在图上（DetailImageBox 自绘）。 */
   detailImage.ZoomRequested+=delegate{OpenImageZoom();};
   detailImage.PrevRequested+=delegate{ShowDetailImage(detailImageIndex-1);};
   detailImage.NextRequested+=delegate{ShowDetailImage(detailImageIndex+1);};
   /* 基本信息列：六行标签/值整齐对齐（标签 64px 弱色 8.5pt、
      值 9pt），行高 22 不留大空白；下方特性描述，再下方
      数据手册/立创商城两块平分列宽。 */
   var infoColumn=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(12,0,0,0),Padding=Padding.Empty,BackColor=PanelTheme.Background};
   infoColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   infoColumn.RowStyles.Add(new RowStyle(SizeType.Absolute,132));
   infoColumn.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   infoColumn.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
   var basicGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=6,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=PanelTheme.Background};
   basicGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80));
   basicGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   string[] basicLabels={"立创编号","品牌","型号","封装","描述","Designator"};
   for(int row=0;row<6;row++){
    basicGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,22));
    var label=new Label{Text=basicLabels[row],Dock=DockStyle.Fill,BackColor=PanelTheme.Background,ForeColor=PanelTheme.Faint,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Microsoft YaHei UI",8.5F),Margin=Padding.Empty};
    basicGrid.Controls.Add(label,0,row);
    if(row<5){
     var value=basicValues[row];
     value.Dock=DockStyle.Fill;value.BackColor=PanelTheme.Background;value.ForeColor=PanelTheme.Ink;
     value.AutoEllipsis=true;value.TextAlign=ContentAlignment.MiddleLeft;value.Margin=new Padding(12,0,0,0); /* 值列整体右移，与标签拉开间距 */
     value.Font=new Font("Microsoft YaHei UI",9F);value.AccessibleName=basicLabels[row];
     value.Cursor=Cursors.Hand;
     var copyValue=value;
     value.Click+=delegate{CopyBasicValue(copyValue.Text);};
     basicGrid.Controls.Add(value,1,row);
    }
   }
   /* Designator 可编辑（像 Workbench）：失焦/Enter 提交覆盖值，
      宿主持久化；清空恢复来源值。 */
   /* 短输入框 + 原 LCSC 值提示（local.18）：框宽 72 淡强调色底，
      右侧弱文字显示来源值，修改后放置真正用修改值。 */
   var designatorRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(12,0,0,0),Padding=Padding.Empty,BackColor=PanelTheme.Background};
   designatorRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,72));
   designatorRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   designatorBox.Dock=DockStyle.Fill;designatorBox.BorderStyle=BorderStyle.None;
   designatorBox.Margin=new Padding(0,2,0,2);designatorBox.BackColor=PanelTheme.LinkBack;designatorBox.ForeColor=PanelTheme.Ink;
   designatorBox.Font=new Font("Microsoft YaHei UI",9F);designatorBox.AccessibleName="Designator（可编辑）";
   designatorBox.TextAlign=HorizontalAlignment.Center;
   designatorHint.Dock=DockStyle.Fill;designatorHint.BackColor=PanelTheme.Background;designatorHint.ForeColor=PanelTheme.Faint;
   designatorHint.Font=new Font("Microsoft YaHei UI",8.5F);designatorHint.TextAlign=ContentAlignment.MiddleLeft;
   designatorHint.Margin=new Padding(8,0,0,0);designatorHint.AutoEllipsis=true;designatorHint.AccessibleName="LCSC 原始 Designator";
   designatorBox.Leave+=delegate{CommitDesignator();};
   designatorBox.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Enter){CommitDesignator();args.SuppressKeyPress=true;}};
   designatorRow.Controls.Add(designatorBox,0,0);designatorRow.Controls.Add(designatorHint,1,0);
   basicGrid.Controls.Add(designatorRow,1,5);
   infoColumn.Controls.Add(basicGrid,0,0);
   /* 电压/特性描述在基本信息下方（来源 Highlight），
      不再与参数规格重复罗列参数串。 */
   featureText.Dock=DockStyle.Fill;featureText.BackColor=PanelTheme.Background;featureText.ForeColor=PanelTheme.Muted;
   featureText.Font=new Font("Microsoft YaHei UI",9F);featureText.AutoEllipsis=true;
   featureText.TextAlign=ContentAlignment.TopLeft;featureText.Margin=new Padding(0,8,0,0);
   featureText.AccessibleName="器件特性描述";
   infoColumn.Controls.Add(featureText,0,1);
   /* 数据手册 / 立创商城：淡色指引图标 + 强调色文字，
      两块平均分布基本信息栏宽。 */
   var linkRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=new Padding(0,4,0,0),BackColor=PanelTheme.Background};
   linkRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   linkRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   datasheetLink.Text="数据手册";productLink.Text="立创商城";
   datasheetLink.AccessibleName="数据手册";productLink.AccessibleName="立创商品页";
   datasheetLink.Kind=PanelButtonKind.Link;datasheetLink.Glyph=PanelButtonGlyph.Datasheet;
   productLink.Kind=PanelButtonKind.Link;productLink.Glyph=PanelButtonGlyph.Shop;
   datasheetLink.Dock=DockStyle.Fill;datasheetLink.Margin=new Padding(0,0,4,0);
   productLink.Dock=DockStyle.Fill;productLink.Margin=new Padding(4,0,0,0);
   datasheetLink.Click+=delegate{OpenExternal(Convert.ToString(datasheetLink.Tag),"数据手册");};
   productLink.Click+=delegate{OpenExternal(Convert.ToString(productLink.Tag),"立创商品页");};
   linkRow.Controls.Add(datasheetLink,0,0);linkRow.Controls.Add(productLink,1,0);
   infoColumn.Controls.Add(linkRow,0,2);
   headerBody.Controls.Add(infoColumn,2,0);
   string[] titles={"参数规格","库存与价格","替代料"};
   for(int index=0;index<detailTabs.Length;index++){
    int choice=index;
    var tab=detailTabs[index];
    tab.Text=titles[index];tab.AccessibleName=titles[index];tab.Kind=PanelButtonKind.Navigation;
    tab.Dock=DockStyle.Fill;tab.Margin=Padding.Empty;tab.BackColor=PanelTheme.Background;
    tab.Font=new Font("Microsoft YaHei UI",9F);
    tab.Click+=delegate{SelectDetailTab(choice);};
   }
   detailTabRow.Dock=DockStyle.Fill;detailTabRow.RowCount=1;detailTabRow.Margin=Padding.Empty;detailTabRow.Padding=Padding.Empty;
   detailTabRow.BackColor=PanelTheme.Background;
   table.Controls.Add(detailTabRow,0,2);
   var pages=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=PanelTheme.Background};
   table.Controls.Add(pages,0,3);
   for(int index=0;index<detailPages.Length;index++){
    var page=detailPages[index];
    page.Dock=DockStyle.Fill;page.Margin=Padding.Empty;page.Padding=new Padding(0,0,0,4);page.BackColor=PanelTheme.Background;
    pages.Controls.Add(page);
   }
   BuildSpecPage(detailPages[0]);BuildStockPage(detailPages[1]);BuildAltPage(detailPages[2]);
   BuildResourceArea(table);
   tips.BackColor=PanelTheme.Header;tips.ForeColor=PanelTheme.Ink;
   UpdateDetailTabs(false);
   SelectDetailTab(detailTab);
  }
  /* 详情内部拖动：图头↔页签（横）、页签内容↔资源表（横）、
     图↔信息列（竖），全 Live 实时重排，百分比+像素下限双钳制，
     Apply 后显式 PerformLayout 同帧 reflow，松手持久化。 */
  void BuildDetailHeaderSplitter(TableLayoutPanel table){
   detailHeaderSplitter.Vertical=false;
   detailHeaderSplitter.DefaultPercent=PanelLayout.DefaultDetailHeaderHeight;
   detailHeaderSplitter.KeyboardSign=1F;
   detailHeaderSplitter.BackColor=PanelTheme.Background;
   detailHeaderSplitter.AccessibleName="调整详情图头与页签内容的高度比例";
   detailHeaderSplitter.CurrentPercent=delegate{return panelLayout.DetailHeaderHeight;};
   detailHeaderSplitter.PercentFromScreenPoint=delegate(Point screen){
    int pool=DetailElasticHeight();if(pool<=0)return panelLayout.DetailHeaderHeight;
    int y=table.PointToClient(screen).Y;
    float percent=(float)y*100F/pool;
    return DragSplitter.ClampPercent(percent,pool,96,96,PanelLayout.MinDetailHeaderHeight,PanelLayout.MaxDetailHeaderHeight);
   };
   detailHeaderSplitter.ApplyPercent=delegate(float percent){
    int pool=DetailElasticHeight();
    float maxHeader=PanelLayout.MaxDetailHeaderHeight;
    panelLayout.DetailHeaderHeight=DragSplitter.ClampPercent(percent,pool,96,96,PanelLayout.MinDetailHeaderHeight,Math.Max(PanelLayout.MinDetailHeaderHeight,maxHeader));
    ApplyDetailLayout();
   };
   detailHeaderSplitter.Committed=delegate{ApplyDetailLayout();RaiseLayoutChanged();};
   detailHeaderSplitter.RepaintRoot=delegate{return table;};
   detailHeaderSplitter.OverlayRoot=delegate{return table;};
   table.Controls.Add(detailHeaderSplitter,0,1);
  }
  int DetailElasticHeight(){
   if(detailTable==null)return 0;
   /* 弹性池 = 总高 - 分隔8 - 页签32 - 操作40（图头+页签内容）。 */
   return Math.Max(0,detailTable.ClientSize.Height-80);
  }
  void BuildDetailImageSplitter(TableLayoutPanel header){
   detailImageSplitter.Vertical=true;
   detailImageSplitter.DefaultPercent=PanelLayout.DefaultDetailImageWidth;
   detailImageSplitter.KeyboardSign=1F;
   detailImageSplitter.BackColor=PanelTheme.Background;
   detailImageSplitter.AccessibleName="调整产品图与信息列的宽度比例";
   detailImageSplitter.CurrentPercent=delegate{return panelLayout.DetailImageWidth;};
   detailImageSplitter.PercentFromScreenPoint=delegate(Point screen){
    int pool=DetailElasticWidth();if(pool<=0)return panelLayout.DetailImageWidth;
    int x=header.PointToClient(screen).X;
    float percent=(float)x*100F/pool;
    return DragSplitter.ClampPercent(percent,pool,140,120,PanelLayout.MinDetailImageWidth,PanelLayout.MaxDetailImageWidth);
   };
   detailImageSplitter.ApplyPercent=delegate(float percent){
    int pool=DetailElasticWidth();
    panelLayout.DetailImageWidth=DragSplitter.ClampPercent(percent,pool,140,120,PanelLayout.MinDetailImageWidth,PanelLayout.MaxDetailImageWidth);
    ApplyDetailLayout();
   };
   detailImageSplitter.Committed=delegate{ApplyDetailLayout();RaiseLayoutChanged();};
   detailImageSplitter.RepaintRoot=delegate{return header;};
   detailImageSplitter.OverlayRoot=delegate{return header;};
   header.Controls.Add(detailImageSplitter,1,0);
  }
  int DetailElasticWidth(){
   if(detailHeaderTable==null)return 0;
   /* 弹性池 = 图头宽 - 分隔8（左右 16 边距在 detailTable 上）。 */
   return Math.Max(0,detailHeaderTable.ClientSize.Width-8);
  }
  void ApplyDetailLayout(){
   if(detailTable==null)return;
   /* Apply 未变守卫（local.34）：百分比与两表尺寸都没变，
      样式已是目标值，跳过重排（绘制由帧上屏统一处理）。 */
   Size headerSize=detailHeaderTable!=null?detailHeaderTable.ClientSize:Size.Empty;
   if(detailLayoutApplied
    &&appliedDetailHeaderHeight==panelLayout.DetailHeaderHeight
    &&appliedDetailImageWidth==panelLayout.DetailImageWidth
    &&appliedDetailTableSize==detailTable.ClientSize
    &&appliedDetailHeaderTableSize==headerSize)return;
   detailLayoutApplied=true;
   appliedDetailHeaderHeight=panelLayout.DetailHeaderHeight;
   appliedDetailImageWidth=panelLayout.DetailImageWidth;
   appliedDetailTableSize=detailTable.ClientSize;
   appliedDetailHeaderTableSize=headerSize;
   /* Suspend 期间改样式，Resume(true) 一次布局；同帧绘制由
      DragSplitter 帧 flush 的受影响根 Update 保证。 */
   detailTable.SuspendLayout();
   try{
    if(detailTable.RowStyles.Count>=5){
     detailTable.RowStyles[0]=new RowStyle(SizeType.Percent,panelLayout.DetailHeaderHeight);
     detailTable.RowStyles[3]=new RowStyle(SizeType.Percent,Math.Max(15F,100F-panelLayout.DetailHeaderHeight));
    }
    if(detailHeaderTable!=null&&detailHeaderTable.ColumnStyles.Count>=3){
     detailHeaderTable.ColumnStyles[0]=new ColumnStyle(SizeType.Percent,panelLayout.DetailImageWidth);
     detailHeaderTable.ColumnStyles[2]=new ColumnStyle(SizeType.Percent,100F-panelLayout.DetailImageWidth);
    }
   }finally{detailTable.ResumeLayout(true);}
   /* local.53 同 ApplyPanelLayout 去重复第二遍布局。 */
  }
  /* 替代料页签有数据才显示：无数据时只排三个页签，不占位。 */
  void UpdateDetailTabs(bool hasAlternatives){
   detailTabs[2].Visible=hasAlternatives;
   /* 页签底色每次排版按当前主题刷新，替代料页签不再留旧主题黑块。 */
   detailTabRow.BackColor=PanelTheme.Background;
   foreach(var tab in detailTabs)tab.BackColor=PanelTheme.Background;
   if(!hasAlternatives&&detailTab==2)detailTab=0;
   var visible=new List<PanelButton>();
   for(int i=0;i<detailTabs.Length;i++)if(i<2||hasAlternatives)visible.Add(detailTabs[i]);
   detailTabRow.SuspendLayout();
   try{
    detailTabRow.Controls.Clear();detailTabRow.ColumnStyles.Clear();
    /* 页签自然宽（文案宽+24）左排，尾列弹性留白。 */
    detailTabRow.ColumnCount=visible.Count+1;
    for(int i=0;i<visible.Count;i++){
     int width=TextRenderer.MeasureText(visible[i].Text,visible[i].Font).Width+24;
     detailTabRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
     detailTabRow.Controls.Add(visible[i],i,0);
    }
    detailTabRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   }finally{detailTabRow.ResumeLayout(true);}
   SelectDetailTab(detailTab);
  }
  /* 点击图片放大：弹窗大图，Esc / 点击关闭，左右键或箭头切图。 */
  void OpenImageZoom(){
   if(detailImage.Image==null)return;
   if(zoomForm!=null&&!zoomForm.IsDisposed){zoomForm.Activate();return;}
   var screen=Screen.FromControl(this).WorkingArea;
   zoomForm=new Form{
    Text="产品图片",BackColor=PanelTheme.Background,ForeColor=PanelTheme.Ink,
    FormBorderStyle=FormBorderStyle.Sizable,StartPosition=FormStartPosition.CenterParent,
    KeyPreview=true,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=true,
    ClientSize=new Size(Math.Min(960,screen.Width*4/5),Math.Min(760,screen.Height*4/5))
   };
   zoomImage=new DetailImageBox{Dock=DockStyle.Fill,BackColor=PanelTheme.Background,AccessibleName="产品图片大图（点击关闭）",PlaceholderText=""};
   zoomForm.Controls.Add(zoomImage);
   zoomImage.ZoomRequested+=delegate{zoomForm.Close();};
   zoomImage.PrevRequested+=delegate{ShowDetailImage(detailImageIndex-1);};
   zoomImage.NextRequested+=delegate{ShowDetailImage(detailImageIndex+1);};
   zoomForm.KeyDown+=(sender,args)=>{
    if(args.KeyCode==Keys.Escape)zoomForm.Close();
    else if(args.KeyCode==Keys.Left)ShowDetailImage(detailImageIndex-1);
    else if(args.KeyCode==Keys.Right)ShowDetailImage(detailImageIndex+1);
   };
   zoomForm.FormClosed+=delegate{
    if(zoomImage!=null&&zoomImage.Image!=null)zoomImage.Image.Dispose();
    zoomForm=null;zoomImage=null;
   };
   RefreshZoomImage();
   var owner=FindForm();
   if(owner!=null)zoomForm.Show(owner);else zoomForm.Show();
  }
  void RefreshZoomImage(){
   if(zoomForm==null||zoomForm.IsDisposed||zoomImage==null)return;
   var old=zoomImage.Image;
   zoomImage.Image=detailImage.Image==null?null:new Bitmap(detailImage.Image);
   if(old!=null)old.Dispose();
   zoomImage.CountText=detailImages.Length>1?(detailImageIndex+1)+"/"+detailImages.Length:"";
   zoomImage.ShowNav=detailImages.Length>1;
   zoomImage.Invalidate();
  }
  /* 详情表自绘：原生 ListView 表头是白底、选中是系统蓝，不跟主题；
     改 OwnerDraw 后表头/行/选中全部走黑白灰，表头弱文字、值列等宽数字。
     local.41 三页签去横条+列宽自适应+长值换行（续行拆分，
     见 DetailTableWrap）：SuppressHorizontalBar 恒压原生横条，
     列宽总和=AvailableColumnWidth（预留竖条），长值拆续行
     完整显示不再省略号。MultiSelect 只为选中整组续行同步，
     逻辑上仍单选。 */
  void SetupTable(ResultList table,string name,string[] columns){
   table.Dock=DockStyle.Fill;table.View=View.Details;table.FullRowSelect=true;table.MultiSelect=true;
   table.BorderStyle=BorderStyle.None;table.Margin=Padding.Empty;table.HideSelection=false;
   table.BackColor=PanelTheme.Background;table.ForeColor=PanelTheme.Ink;table.AccessibleName=name;
   table.CustomHeaderDraw=true;table.RowHeight=28;table.SuppressHorizontalBar=true;
   table.HeaderStyle=ColumnHeaderStyle.None; /* 表头自绘事件被 ResultList 吞掉只剩空白带（local.18）：详情表不设表头，分类行/标签自明，也无可拖列分隔。 */table.OwnerDraw=true;table.ShowItemToolTips=true;
   foreach(string column in columns)table.Columns.Add(column,100);
   table.DrawColumnHeader+=(sender,args)=>{
    try{
    if(args==null||args.Graphics==null||args.Header==null){
     DrawGuard.LogOnce("InlineSearch.TableDrawColumnHeader nulls="+DrawGuard.Nulls("args",args,"Graphics",args==null?null:args.Graphics,"Header",args==null?null:args.Header),new InvalidOperationException("DrawColumnHeader null argument"));
     return;
    }
    args.Graphics.FillRectangle(DrawCache.Brush(PanelTheme.Header),args.Bounds);
    args.Graphics.DrawLine(DrawCache.Pen(PanelTheme.Border),args.Bounds.Left,args.Bounds.Bottom-1,args.Bounds.Right,args.Bounds.Bottom-1);
     SmoothText.Draw(args.Graphics,args.Header.Text??"",DrawCache.Small(Font),
      new Rectangle(args.Bounds.X+8,args.Bounds.Y,Math.Max(0,args.Bounds.Width-12),args.Bounds.Height),
      PanelTheme.Faint,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }catch(Exception error){DrawGuard.LogOnce("InlineSearch.TableDrawColumnHeader",error);}
   };
   table.DrawItem+=(sender,args)=>{};
   table.DrawSubItem+=(sender,args)=>{
    try{
    if(args==null||args.Graphics==null||args.Item==null||args.SubItem==null){
     DrawGuard.LogOnce("InlineSearch.TableDrawSubItem nulls="+DrawGuard.Nulls("args",args,"Graphics",args==null?null:args.Graphics,"Item",args==null?null:args.Item,"SubItem",args==null?null:args.SubItem),new InvalidOperationException("DrawSubItem null argument"));
     return;
    }
    bool selected=args.Item.Selected;
    var physical=args.Item.Tag as DetailPhysicalTag;
    bool category=physical!=null&&physical.Category;
    bool lastLine=physical==null||physical.Line>=physical.Lines-1;
    Color back=selected?PanelTheme.Selection:category?PanelTheme.Hover:PanelTheme.Background;
    args.Graphics.FillRectangle(DrawCache.Brush(back),args.Bounds);
    /* 续行之间不画分隔线，逻辑行末行才画，整组看作一行。 */
    if(lastLine)args.Graphics.DrawLine(DrawCache.Pen(PanelTheme.RowLine),args.Bounds.Left,args.Bounds.Bottom-1,args.Bounds.Right,args.Bounds.Bottom-1);
    if(selected&&args.ColumnIndex==0)args.Graphics.FillRectangle(DrawCache.Brush(PanelTheme.Focus),args.Bounds.Left,args.Bounds.Top,2,args.Bounds.Height);
    string text=args.SubItem==null?"":args.SubItem.Text;
    /* 标签 muted、值 ink；替代料表首列是型号数据而非标签，保持 ink。 */
    Color ink=category?PanelTheme.Ink:args.ColumnIndex==0&&table!=altTable?PanelTheme.Muted:PanelTheme.Ink;
    if(table==stockTable&&args.ColumnIndex==2)ink=PanelTheme.Faint;
    if(table==altTable&&args.ColumnIndex>0)ink=PanelTheme.Muted;
    if(text=="—")ink=PanelTheme.Faint;
    var bounds=new Rectangle(args.Bounds.X+8,args.Bounds.Y,Math.Max(0,args.Bounds.Width-12),args.Bounds.Height);
    /* 物理行已是拆好的单行，不再省略号截断（极窄兜底除外）；
       替代料 local.47 不拆行，长值单行省略号截断。 */
    var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix
     |(table==altTable?TextFormatFlags.EndEllipsis:TextFormatFlags.Default);
    bool mono=args.ColumnIndex==1&&table==stockTable;
    if(mono){SmoothText.Draw(args.Graphics,text,DrawCache.Mono(),bounds,ink,flags);}
    else SmoothText.Draw(args.Graphics,text,Font,bounds,ink,flags);
    }catch(Exception error){DrawGuard.LogOnce("InlineSearch.TableDrawSubItem",error);}
   };
   table.SelectedIndexChanged+=delegate{SyncDetailSelection(table);};
   table.Resize+=delegate{
    FitDetailColumns(table);
    /* local.47 替代料不拆续行，宽度变化只 refit 列宽。 */
    if(table==altTable)return;
    /* 拖动期宽度每帧变：变化够大才重拆续行（帧成本），
       小变化靠列宽 refit+已有拆行，松手终帧强制重拆。 */
    int built;
    if(!detailBuiltWidth.TryGetValue(table,out built))built=-1;
    int width=table.AvailableColumnWidth;
    int threshold=DragSplitter.AnyDragging?32:4;
    if(Math.Abs(width-built)>=threshold)RebuildDetailTable(table);
   };
  }
  /* 列宽 refit：总和恒=AvailableColumnWidth（扣竖条预留-1），
     与去横条判据同口径，拖动中实时跟随。 */
  void FitDetailColumns(ResultList table){
   int[] widths=DetailTableWrap.ColumnWidths(table.Columns.Count,
    table.AvailableColumnWidth,table==altTable);
   for(int i=0;i<widths.Length&&i<table.Columns.Count;i++)
    if(table.Columns[i].Width!=widths[i])table.Columns[i].Width=widths[i];
  }
  void SetDetailRows(ResultList table,List<DetailLogicalRow> rows){
   detailRows[table]=rows;
   RebuildDetailTable(table);
  }
  /* 逻辑行→物理行：每格按列宽-12（左右内边距口径同绘制）
     换行，行数取各格最大值，续行其余格留空。保留选中
     逻辑行与顶部逻辑行，重拆不跳滚动位置。度量走
     SmoothText 同源并按文本缓存，拖动重拆不重复测。 */
  void RebuildDetailTable(ResultList table){
   List<DetailLogicalRow> rows;
   if(!detailRows.TryGetValue(table,out rows))rows=new List<DetailLogicalRow>();
   FitDetailColumns(table);
   int width=table.AvailableColumnWidth;
   detailBuiltWidth[table]=width;
   int selectedLogical=-1,topLogical=-1;
   if(table.SelectedItems.Count>0){
    var tag=table.SelectedItems[0].Tag as DetailPhysicalTag;
    if(tag!=null)selectedLogical=tag.Logical;
   }
   try{
    if(table.IsHandleCreated&&table.TopItem!=null){
     var tag=table.TopItem.Tag as DetailPhysicalTag;
     if(tag!=null)topLogical=tag.Logical;
    }
   }catch(Exception){}
   var measureCache=new Dictionary<string,int>();
   Func<Font,Func<string,int>> measureFor=font=>text=>{
    string key=(font==DrawCache.Mono()?"m:":"f:")+text;
    int value;
    if(!measureCache.TryGetValue(key,out value)){
     value=SmoothText.MeasureWidth(text,font);measureCache[key]=value;
    }
    return value;
   };
   var physical=new List<ListViewItem>();
   var firstPhysical=new Dictionary<int,int>();
   for(int index=0;index<rows.Count;index++){
    var row=rows[index];
    var wrapped=new List<string>[table.Columns.Count];
    int lines=1;
    for(int column=0;column<table.Columns.Count;column++){
     string cell=row.Cells!=null&&column<row.Cells.Length?row.Cells[column]??"":"";
     var font=table==stockTable&&column==1?DrawCache.Mono():Font;
     wrapped[column]=DetailTableWrap.ShouldWrap(table==altTable)
      ?DetailTableWrap.Wrap(cell,
       Math.Max(0,table.Columns[column].Width-12),measureFor(font))
      :new List<string>{DetailTableWrap.SingleLine(cell)};
     if(wrapped[column].Count>lines)lines=wrapped[column].Count;
    }
    firstPhysical[index]=physical.Count;
    for(int line=0;line<lines;line++){
     var cells=new string[table.Columns.Count];
     for(int column=0;column<cells.Length;column++)
      cells[column]=line<wrapped[column].Count?wrapped[column][line]:"";
     var item=new ListViewItem(cells);
     item.Tag=new DetailPhysicalTag{Logical=index,Line=line,Lines=lines,
      Tag=row.Tag,Category=row.Category};
     if(!string.IsNullOrEmpty(row.ToolTip))item.ToolTipText=row.ToolTip;
     physical.Add(item);
    }
   }
   syncingDetailSelection=true;
   table.BeginUpdate();
   try{
    table.Items.Clear();
    foreach(var item in physical)table.Items.Add(item);
    if(selectedLogical>=0){
     foreach(ListViewItem item in table.Items){
      var tag=item.Tag as DetailPhysicalTag;
      if(tag!=null&&tag.Logical==selectedLogical)item.Selected=true;
     }
    }
   }finally{table.EndUpdate();syncingDetailSelection=false;}
   try{
    int topIndex;
    if(topLogical>0&&firstPhysical.TryGetValue(topLogical,out topIndex)
     &&topIndex<table.Items.Count)table.EnsureVisible(topIndex);
   }catch(Exception){}
  }
  /* 选中整组同步：点续行任意物理行，整逻辑行一起选中，
     其余逻辑行取消。syncing 守卫防重入。 */
  void SyncDetailSelection(ResultList table){
   if(syncingDetailSelection||table.SelectedItems.Count==0)return;
   var first=table.SelectedItems[0].Tag as DetailPhysicalTag;
   if(first==null)return;
   syncingDetailSelection=true;
   try{
    foreach(ListViewItem item in table.Items){
     var tag=item.Tag as DetailPhysicalTag;
     bool want=tag!=null&&tag.Logical==first.Logical;
     if(item.Selected!=want)item.Selected=want;
    }
   }finally{syncingDetailSelection=false;}
  }
  void BuildSpecPage(Panel page){
   /* 参数搜索已删（local.17）：参数规格整页只留参数表。 */
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=PanelTheme.Background};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   SetupTable(specTable,"参数规格",new[]{"参数名称","参数值（原始）"});
   layout.Controls.Add(specTable,0,0);
   page.Controls.Add(layout);
  }
  void BuildStockPage(Panel page){
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=PanelTheme.Background};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   SetupTable(stockTable,"库存与价格",new[]{"项目","值","来源"});
   layout.Controls.Add(stockTable,0,0);
   page.Controls.Add(layout);
  }
  void BuildAltPage(Panel page){
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=PanelTheme.Background};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   altNote.Dock=DockStyle.Fill;altNote.BackColor=PanelTheme.Background;altNote.ForeColor=PanelTheme.Faint;
   altNote.TextAlign=ContentAlignment.MiddleLeft;altNote.AutoEllipsis=true;
   altNote.AccessibleName="替代料来源说明";
   altNote.Text="替代料来源立创海外站，兼容性请核对（海外库存与价格未显示）";
   layout.Controls.Add(altNote,0,0);
   SetupTable(altTable,"替代料",new[]{"型号","立创编号","品牌","封装","参数"});
   altTable.DoubleClick+=delegate{ChooseAlternative();};
   altTable.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Enter){ChooseAlternative();args.SuppressKeyPress=true;}};
   layout.Controls.Add(altTable,0,1);
   page.Controls.Add(layout);
  }
  void ChooseAlternative(){
   if(altTable.SelectedItems.Count==0)return;
   /* local.41 物理行 Tag 是续行包装，解包逻辑行 Tag。 */
   var physical=altTable.SelectedItems[0].Tag as DetailPhysicalTag;
   var part=(physical!=null?physical.Tag:altTable.SelectedItems[0].Tag) as AlternativePart;
   if(part==null||string.IsNullOrEmpty(part.Code))return;
   if(AlternativeSearchRequested!=null)AlternativeSearchRequested(part.Code);
   else Search(part.Code,1);
  }
  void FillAlternatives(){
   var rows=new List<DetailLogicalRow>();
   foreach(var part in alternatives){
    rows.Add(new DetailLogicalRow{
     Cells=new[]{part.Model,part.Code,part.Brand,part.Package,
      string.IsNullOrEmpty(part.Description)?part.Catalog:part.Description},
     Tag=part,
     ToolTip=part.Model+"\r\n"+part.Code+" · "+part.Brand+" · "+part.Package+"\r\n"+part.Description});
   }
   SetDetailRows(altTable,rows);
  }
  /* 替代料懒加载：选中器件时后台取（wmsc 海外站），按 C 编号缓存；
     非空才显页签，空/失败隐藏，不打扰主流程。 */
  void LoadAlternatives(ModelCandidate item,int version){
   alternatives=new AlternativePart[0];
   if(alternativesPending!=null)alternativesPending.Cancel();
   if(item==null||!ModelSearchClient.IsCode(item.Code)){UpdateDetailTabs(false);return;}
   string code=item.Code;
   var operation=new CancellationTokenSource();alternativesPending=operation;
   ThreadPool.QueueUserWorkItem(delegate{
    AlternativePart[] found=null;Exception failure=null;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    try{found=AlternativesProvider!=null?AlternativesProvider(code,operation.Token):AlternativesClient.Fetch(code,operation.Token);}
    catch(Exception error){failure=error;}
    UserLog.Write("Alternatives timing code="+code+" count="+(found==null?0:found.Length)+" elapsed_ms="+timer.ElapsedMilliseconds+(failure==null?"":" error="+failure.GetType().Name));
    Action finish=delegate{
     if(alternativesPending==operation)alternativesPending=null;
     operation.Dispose();
     if(IsDisposed||Disposing||version!=detailVersion||!string.Equals(detailCode,code,StringComparison.OrdinalIgnoreCase))return;
     alternatives=found??new AlternativePart[0];
     FillAlternatives();
     UpdateDetailTabs(alternatives.Length>0);
    };
    if(IsDisposed||Disposing||!IsHandleCreated){operation.Dispose();return;}
    try{BeginInvoke(new Action(delegate{UiGuard.Run("async finish",finish);}));}catch(InvalidOperationException){operation.Dispose();}
   });
  }
  void SelectDetailTab(int index){
   if(index<0||index>=detailTabs.Length)return;
   detailTab=index;
   for(int i=0;i<detailTabs.Length;i++){detailTabs[i].Active=i==index;detailPages[i].Visible=i==index;}
  }

  /* 资源与操作栏四按钮（local.17）：放置符号 / 放置封装 /
     查看符号 / 查看封装，等宽平分。当前 AD 文档页对应的放置
     按钮走强调色（原理图页放置符号、PCB 页放置封装），
     另一放置按钮与查看按钮普通。下载器件按钮已删：
     放置/查看都会先下载入库。 */
  void BuildResourceArea(TableLayoutPanel table){
   var buttons=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty,Padding=new Padding(0,4,0,4),BackColor=PanelTheme.Background};
   for(int i=0;i<4;i++)buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
   symbolAction.Text="放置符号";footprintAction.Text="放置封装";
   viewSymbolAction.Text="查看符号";viewFootprintAction.Text="查看封装";
   var actionButtons=new[]{symbolAction,footprintAction,viewSymbolAction,viewFootprintAction};
   for(int index=0;index<actionButtons.Length;index++){
    var button=actionButtons[index];
    button.Dock=DockStyle.Fill;
    button.Margin=new Padding(index==0?0:4,0,index==actionButtons.Length-1?0:4,0);
    button.AccessibleName=button.Text;buttons.Controls.Add(button,index,0);
   }
   table.Controls.Add(buttons,0,4);
   symbolAction.Click+=delegate{var item=detailItem;if(item!=null&&FetchRequested!=null)FetchRequested(item,"Symbol");};
   footprintAction.Click+=delegate{var item=detailItem;if(item!=null&&FetchRequested!=null)FetchRequested(item,"Footprint");};
   viewSymbolAction.Click+=delegate{var item=detailItem;if(item!=null&&ViewRequested!=null)ViewRequested(item,"Symbol");};
   viewFootprintAction.Click+=delegate{var item=detailItem;if(item!=null&&ViewRequested!=null)ViewRequested(item,"Footprint");};
   UpdateActionButtons();
  }
  /* 放置获取中：对应按钮转加载动画，不跳全屏获取页（local.18）。 */
  public void SetPlacing(string kind,bool busy){
   placingKind=busy?kind:null;
   symbolAction.Busy=busy&&kind=="Symbol";
   footprintAction.Busy=busy&&kind=="Footprint";
   viewSymbolAction.Busy=busy&&kind=="ViewSymbol";
   viewFootprintAction.Busy=busy&&kind=="ViewFootprint";
   UpdateActionButtons();
  }
  public bool Placing {get{return placingKind!=null;}}
  void UpdateActionButtons(){
   var item=detailItem;
   bool ready=item!=null&&!running&&item.HasLibrary&&placingKind==null;
   symbolAction.Enabled=ready;footprintAction.Enabled=ready;
   viewSymbolAction.Enabled=ready;viewFootprintAction.Enabled=ready;
   symbolAction.Kind=documentKind=="SCH"?PanelButtonKind.Primary:PanelButtonKind.Command;
   footprintAction.Kind=documentKind=="PCB"?PanelButtonKind.Primary:PanelButtonKind.Command;
   viewSymbolAction.Kind=PanelButtonKind.Command;
   viewFootprintAction.Kind=PanelButtonKind.Command;
   tips.SetToolTip(symbolAction,"下载后放置原理图符号到当前原理图。");
   tips.SetToolTip(footprintAction,"下载后放置 PCB 封装到当前 PCB。");
   tips.SetToolTip(viewSymbolAction,"在 AD 中打开符号库视图。");
   tips.SetToolTip(viewFootprintAction,"在 AD 中打开封装库视图。");
  }
  /* 统一的外链/目录打开：必须走 ShellExecute，否则在 AD 这类宿主进程里
     路径会被当成可执行文件而失败。失败要写进状态行——以前只写日志，
     用户看到的就是「点了没反应」。 */
  void OpenExternal(string target,string label){
   if(string.IsNullOrEmpty(target))return;
   try{
    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target){UseShellExecute=true});
   }catch(Exception error){
    UserLog.Write("Open "+label,error);
    summary.Text="无法打开"+label+"："+error.Message;
   }
  }
  /* 左右主体分隔：实时重排（预览在下方整宽，高度不变，
     WebView2 不被 resize），百分比按弹性池换算（总宽-分隔8），
     详情≥220px、列表≥192px 双钳制。 */
  /* 拖动残影（local.18）：容器全开双缓冲+ResizeRedraw，布局变更
     同帧整树重绘，不留旧位置残影。
     local.42：原生 HWND 控件（ComboBox/CheckBox/TextBox/
     NumericUpDown）跳过——它们不是 UserPaint，双缓冲走
     WM_PRINT/缓冲位图与原生擦除不一致，深色主题拖动重绘时
     筛选行整排先白底呈现、停手才恢复主题色（Sato 实测）。
     自绘控件（PanelButton/Label/容器）照常双缓冲。 */
  internal static bool SkipDoubleBuffering(string typeName){
   if(typeName==null)return false;
   return typeName.IndexOf("ComboBox",StringComparison.Ordinal)>=0
    ||typeName.IndexOf("CheckBox",StringComparison.Ordinal)>=0
    ||typeName.IndexOf("TextBox",StringComparison.Ordinal)>=0
    ||typeName.IndexOf("NumericUpDown",StringComparison.Ordinal)>=0;
  }
  static void EnableDoubleBuffering(Control root){
   if(root==null)return;
   if(SkipDoubleBuffering(root.GetType().FullName)){
    foreach(Control child in root.Controls)EnableDoubleBuffering(child);
    return;
   }
   try{
    var method=typeof(Control).GetMethod("SetStyle",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
    method.Invoke(root,new object[]{ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true});
    var prop=typeof(Control).GetProperty("DoubleBuffered",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
    if(prop!=null)prop.SetValue(root,true,null);
   }catch(Exception){}
   foreach(Control child in root.Controls)EnableDoubleBuffering(child);
  }
  void BuildDetailSplitter(){
   detailSplitter.Vertical=true;
   detailSplitter.DefaultPercent=PanelLayout.DefaultDetailWidth;
   detailSplitter.KeyboardSign=-1F;
   detailSplitter.BackColor=PanelTheme.Background;
   detailSplitter.AccessibleName="调整结果列表与器件详情的宽度比例";
   detailSplitter.CurrentPercent=delegate{return panelLayout.DetailWidth;};
   detailSplitter.PercentFromScreenPoint=delegate(Point screen){
    int pool=Math.Max(0,topSplit.ClientSize.Width-8);if(pool<=0)return panelLayout.DetailWidth;
    int x=topSplit.PointToClient(screen).X;
    float percent=(float)(pool-x)*100F/pool;
    return DragSplitter.ClampPercent(percent,pool,192,220,PanelLayout.MinDetailWidth,PanelLayout.MaxDetailWidth);
   };
   detailSplitter.ApplyPercent=delegate(float percent){
    int pool=Math.Max(0,topSplit.ClientSize.Width-8);
    panelLayout.DetailWidth=DragSplitter.ClampPercent(percent,pool,192,220,PanelLayout.MinDetailWidth,PanelLayout.MaxDetailWidth);
    ApplyPanelLayout();
   };
   detailSplitter.Committed=delegate{ApplyPanelLayout();RaiseLayoutChanged();};
   /* local.42：锁定/重绘根扩到 layout（整面板含筛选行）。
      原根 topSplit 不含上方筛选行，Apply 的 PerformLayout
      失效筛选行原生控件后不在帘子内，擦除白底先呈现、
      主题重绘被帧工作饿死到停手才恢复（Sato 深色实测
      整排筛选框闪白）。扩根后筛选行失效在锁内积累、
      解锁后同帧呈现；预览 WebView2 子树仍被 CollectRepaint
      跳过，不 resize 不重绘。 */
   detailSplitter.RepaintRoot=delegate{return layout;};
   /* local.44 快照覆盖区只盖列表+分隔+详情，不含筛选行/预览。 */
   detailSplitter.OverlayRoot=delegate{return topSplit;};
  }
  /* 底部预览分隔（全 Live）：帧 flush ApplyPanelLayout，
     WebView2 随控件 resize，松手持久化。百分比按弹性池换算（总高扣
     72px 绝对行：筛选32+拖动条20+状态24，及内边距2）。
     预览标题条抬升色与列表/详情分层。右侧开关负责折叠/展开。 */
  int PreviewElasticHeight(){
   /* 弹性池 = 上方主体 + 预览区 = 总高 - 绝对行72
      （筛选32+预览分隔20+状态24，底部换页行已删）- 内边距2。 */
   return Math.Max(0,layout.ClientSize.Height-74);
  }
  void BuildPreviewBar(){
   previewBar.Dock=DockStyle.Fill;previewBar.Margin=Padding.Empty;previewBar.BackColor=PanelTheme.Header;
   previewSplitter.Vertical=false;
   previewSplitter.LargeGrip=true; /* local.34 仅此条大抓手（20px 高） */
   previewSplitter.RepaintRoot=delegate{return layout;};
   /* local.48 筛选行静态盾牌（宿主改本控件，见
      ShieldHost 注释）；local.49 预览实时 resize
      旧位同步擦除，不盖拉伸图。 */
   previewSplitter.ShieldRoot=delegate{return filterRow;};
   previewSplitter.ShieldHost=delegate{return this;};
   previewSplitter.LiveChildRoot=delegate{return preview;};
   /* local.51 抓屏一次交换：覆盖层宿主同盾牌为
      本控件，不挂 AD 容器；验证不过回退实时呈现，
      缩放路径已彻底放弃。 */
   previewSplitter.LiveCaptureHost=delegate{return this;};
   /* local.54 覆盖区=主体+分隔条+预览全受影响区（见
      FlushPending 注释）；筛选行仍静态盾牌、搜索框帧末优先。 */
   previewSplitter.LiveCaptureRect=delegate{
    var rect=topSplit.RectangleToScreen(topSplit.ClientRectangle);
    rect=Rectangle.Union(rect,
     previewBar.RectangleToScreen(previewBar.ClientRectangle));
    rect=Rectangle.Union(rect,
     preview.RectangleToScreen(preview.ClientRectangle));
    return rect;
   };
   previewSplitter.FramePresented=delegate{
    if(PreviewDragFrame!=null)PreviewDragFrame();};
   previewSplitter.DefaultPercent=PanelLayout.DefaultPreviewHeight;
   previewSplitter.KeyboardSign=-1F;
   previewSplitter.BackColor=PanelTheme.Header;
   previewSplitter.AccessibleName="调整底部预览高度";
   previewSplitter.Dock=DockStyle.Fill;
   previewSplitter.CurrentPercent=delegate{return panelLayout.PreviewHeight;};
   previewSplitter.PercentFromScreenPoint=delegate(Point screen){
    int pool=PreviewElasticHeight();if(pool<=0)return panelLayout.PreviewHeight;
    int y=layout.PointToClient(screen).Y;
    /* 弹性池上沿在筛选行（32+内边距1）之下，池下沿 = 上沿+pool；
       预览高 = 池下沿 - 鼠标 y（拖动条本身在池外）。 */
    int poolBottom=33+pool;
    float percent=(float)(poolBottom-y)*100F/pool;
    return DragSplitter.ClampPercent(percent,pool,192,120,PanelLayout.MinPreviewHeight,PanelLayout.MaxPreviewHeight);
   };
   previewSplitter.ApplyPercent=delegate(float percent){
    int pool=PreviewElasticHeight();
    panelLayout.PreviewHeight=DragSplitter.ClampPercent(percent,pool,192,120,PanelLayout.MinPreviewHeight,PanelLayout.MaxPreviewHeight);
    panelLayout.PreviewCollapsed=false;
    ApplyPanelLayout(); /* 预览分隔帧 flush 布局，WebView2 随控件 resize（不纳入同步 Update） */
   };
   previewSplitter.Committed=delegate{ApplyPanelLayout();RaiseLayoutChanged();};
   previewBar.Controls.Add(previewSplitter);
   previewToggle.Text="折叠预览";previewToggle.AccessibleName="折叠或展开底部预览";
   previewToggle.Kind=PanelButtonKind.Tool;previewToggle.Dock=DockStyle.Right;previewToggle.Width=80;previewToggle.Margin=Padding.Empty;
   previewToggle.Click+=delegate{panelLayout.PreviewCollapsed=!panelLayout.PreviewCollapsed;ApplyPanelLayout();RaiseLayoutChanged();};
   previewBar.Controls.Add(previewToggle);
   previewToggle.BringToFront();
  }
  public void SetPanelLayout(PanelLayout layout){
   if(layout==null)return;
   panelLayout=PanelLayout.Effective(layout);
   preview.SetSplitWidth(panelLayout.PreviewSplitWidth);
   ApplyPanelLayout();
  }
  public PanelLayout GetPanelLayout(){return panelLayout.Copy();}
  void RaiseLayoutChanged(){if(LayoutChanged!=null)LayoutChanged(panelLayout.Copy());}
  /* 预览高度快速路径判据（纯函数，Local56Tests 覆盖）：
     已落地过一次、除 PreviewHeight 外面板级入参全同、
     且预览正显示，才可只改 RowStyles。 */
  internal static bool CanPreviewHeightFastPath(bool applied,
   bool widthSame,bool heightSame,bool showDetailSame,
   bool wantPreviewSame,bool showPreviewSame,
   bool collapsedSame,bool detailWidthSame,bool showPreview){
   return applied&&widthSame&&heightSame&&showDetailSame
    &&wantPreviewSame&&showPreviewSame&&collapsedSame
    &&detailWidthSame&&showPreview;
  }
  /* 面板尺寸与折叠状态统一在这里落地：选中行、窗口尺寸、拖动、折叠开关都走这一条路径。 */
  void ApplyPanelLayout(){
   bool sel=HasSelection||(detailPinned&&detailItem!=null),narrow=Width<560;
   bool showDetail=sel&&!narrow;
   bool wantPreview=sel&&Height>=340;
   bool showPreview=wantPreview&&!panelLayout.PreviewCollapsed;
   /* Apply 未变守卫（local.34）：尺寸/显隐/百分比全同就跳过。
      详情内百分比变化走 ApplyDetailLayout 自己的守卫，这里
      只管面板级入参；预览分宽在 SetPanelLayout 单独下发。 */
   if(panelLayoutApplied
    &&appliedPanelWidth==Width&&appliedPanelHeight==Height
    &&appliedShowDetail==showDetail&&appliedWantPreview==wantPreview
    &&appliedShowPreview==showPreview
    &&appliedPreviewCollapsed==panelLayout.PreviewCollapsed
    &&appliedDetailWidth==panelLayout.DetailWidth
    &&appliedPreviewHeight==panelLayout.PreviewHeight){
    ApplyDetailLayout();
    FitColumns(); /* local.36 守卫早退也按同一判据 fit，防客户区已变未跟 */
    return;
   }
   /* local.56 老师性能方案 Apply 快速路径：只有预览
      高度百分比变（面板尺寸/显隐/详情宽/折叠全同且
      预览正显示）时只改 layout.RowStyles[1]/[3] 两行
      百分比，不重设 ColumnStyles/显隐、不跑
      ApplyDetailLayout（详情百分比未变，表尺寸变化由
      TableLayoutPanel 自动布局跟随）、不 FitColumns
      （列宽入参未变；松手 Committed 全量 Apply 的守卫
      早退路径仍 FitColumns 收尾）。实时布局口径不变：
      RowStyle 赋值即触发本帧布局，预览/WebView2 随
      控件 resize。判据纯函数 Local56Tests 覆盖。 */
   if(CanPreviewHeightFastPath(panelLayoutApplied,
    appliedPanelWidth==Width,appliedPanelHeight==Height,
    appliedShowDetail==showDetail,
    appliedWantPreview==wantPreview,
    appliedShowPreview==showPreview,
    appliedPreviewCollapsed==panelLayout.PreviewCollapsed,
    appliedDetailWidth==panelLayout.DetailWidth,
    showPreview)){
    appliedPreviewHeight=panelLayout.PreviewHeight;
    layout.SuspendLayout();
    try{
     layout.RowStyles[1]=new RowStyle(SizeType.Percent,
      100f-panelLayout.PreviewHeight);
     layout.RowStyles[3]=new RowStyle(SizeType.Percent,
      panelLayout.PreviewHeight);
    }finally{layout.ResumeLayout(true);}
    DragFrameLog.NoteApplyFast();
    return;
   }
   panelLayoutApplied=true;
   appliedPanelWidth=Width;appliedPanelHeight=Height;
   appliedShowDetail=showDetail;appliedWantPreview=wantPreview;
   appliedShowPreview=showPreview;
   appliedPreviewCollapsed=panelLayout.PreviewCollapsed;
   appliedDetailWidth=panelLayout.DetailWidth;
   appliedPreviewHeight=panelLayout.PreviewHeight;
   bool becameVisible=false;
   layout.SuspendLayout();
   try{
   float detail=panelLayout.DetailWidth;
   topSplit.ColumnStyles[0]=new ColumnStyle(SizeType.Percent,showDetail?100f-detail:100f);
   topSplit.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,showDetail?8:0);
   topSplit.ColumnStyles[2]=new ColumnStyle(SizeType.Percent,showDetail?detail:0f);
   detailSplitter.Visible=showDetail;detailPanel.Visible=showDetail;
   /* 详情展开/收起切换时列宽自动重排（local.31），手动拖过的
      列宽只在当前展开状态内保留。 */
   if(showDetail!=detailShownForColumns){detailShownForColumns=showDetail;columnsCustomized=false;}
   previewBar.Visible=wantPreview;
   previewToggle.Text=panelLayout.PreviewCollapsed?"展开预览":"折叠预览";
   layout.RowStyles[1]=new RowStyle(SizeType.Percent,showPreview?100f-panelLayout.PreviewHeight:100f);
   layout.RowStyles[2]=new RowStyle(SizeType.Absolute,wantPreview?20:0);
   layout.RowStyles[3]=showPreview?new RowStyle(SizeType.Percent,panelLayout.PreviewHeight):new RowStyle(SizeType.Absolute,0);
   becameVisible=showPreview&&!preview.Visible;
   preview.Visible=showPreview;
   ApplyDetailLayout();
   }finally{layout.ResumeLayout(true);}
   /* local.53 去重复 PerformLayout：ResumeLayout(true)
      已在挂起结束时完成一次布局，紧跟的显式
      PerformLayout 是整树第二遍（apply 段成本）；
      实时布局口径不变，同帧绘制由帧 flush 处理。 */
   FitColumns(); /* local.36 不只靠 rows.Resize 时机：每次面板布局落地
      都按同一判据 fit，拖动帧与松手终值显隐一致。customized 时
      FitColumns 早退、列总宽固定，横条只由总宽>客户区宽决定，
      松手不 refit、不会消失。 */
   if(becameVisible)SchedulePreview();
  }
  static bool HasAny(string text,params string[] keys){foreach(string key in keys)if(text.Contains(key))return true;return false;}
  /* 分类只按参数名称关键词归组，原始名称与值不变；来源没有分类字段，所以留「其他参数」兜底。 */
  static string SpecCategory(string name){
   string key=(name??"").ToLowerInvariant();
   if(HasAny(key,"封装","package","footprint","尺寸","dimension","引脚","pin","间距","pitch","高度","height","厚度","thickness"))return "封装参数";
   if(HasAny(key,"温度","temperature","热","thermal","结温","junction"))return "热特性";
   if(HasAny(key,"极限","绝对最大","absolute","maximum rating","耐压","额定"))return "极限参数";
   if(HasAny(key,"电压","电流","电阻","电容","电感","功率","频率","增益","阻抗","导通","漏电","阈值","带宽","voltage","current","resistance","capacitance","inductance","power","frequency","gain","impedance","supply"))return "电气特性";
   return "其他参数";
  }
  /* 基本信息六行（图片右侧）：立创编号/品牌/型号/封装/描述 +
     Designator 可编辑框。参数串不再重复（参数规格页签已有）。 */
  void CopyBasicValue(string text){
   if(string.IsNullOrWhiteSpace(text)||text=="—")return;
   try{Clipboard.SetText(text);}catch{return;}
   copyToast.Text="已复制 "+(text.Length>28?text.Substring(0,28)+"…":text);
   copyToast.BackColor=PanelTheme.Header;copyToast.ForeColor=PanelTheme.Ink;
   int width=Math.Min(ClientSize.Width-32,Math.Max(120,TextRenderer.MeasureText(copyToast.Text,copyToast.Font).Width+24));
   copyToast.Bounds=new Rectangle(Math.Max(16,(ClientSize.Width-width)/2),Math.Max(0,ClientSize.Height-44),width,26);
   copyToast.Visible=true;copyToast.BringToFront();
   copyToastTimer.Stop();copyToastTimer.Start();
  }
  void FillBasicInfo(ModelCandidate item){
   string[] values={item.Code,item.Manufacturer,item.Model,item.Package,item.Description};
   for(int i=0;i<basicValues.Length;i++){
    basicValues[i].Text=string.IsNullOrEmpty(values[i])?"—":values[i];
    tips.SetToolTip(basicValues[i],string.IsNullOrEmpty(values[i])?"":values[i]+"\r\n点击复制");
   }
   string designator=DesignatorProvider!=null?DesignatorProvider(item.Code):null;
   if(string.IsNullOrEmpty(designator))designator=item.Designator;
   designatorBox.Text=designator??"";
   designatorBox.Enabled=true;
   designatorBox.BackColor=PanelTheme.LinkBack;designatorBox.ForeColor=PanelTheme.Ink;
   UpdateDesignatorHint(item);
   tips.SetToolTip(designatorBox,"可编辑位号，失焦/Enter 保存，放置时用修改值；清空恢复 LCSC 原值 "+(item.Designator??"—"));
  }
  internal static string SanitizeDesignator(string value){
   value=(value??"").Trim();
   if(value.Length>16)value=value.Substring(0,16);
   foreach(char c in value)if(!(char.IsLetterOrDigit(c)||c=='?'||c=='_'||c=='-'||c=='.'))return null;
   return value;
  }
  /* local.20 未修改不显示 (LCSC:原值)，改后才显示。 */
  void UpdateDesignatorHint(ModelCandidate item){
   string current=DesignatorProvider!=null?DesignatorProvider(item.Code):null;
   bool modified=!string.IsNullOrEmpty(current)&&!string.Equals(current,item.Designator??"",StringComparison.Ordinal);
   designatorHint.Text=modified?"(LCSC: "+(string.IsNullOrEmpty(item.Designator)?"—":item.Designator)+")":"";
   designatorHint.Visible=modified;
  }
  void CommitDesignator(){
   var item=detailItem;if(item==null)return;
   string value=SanitizeDesignator(designatorBox.Text);
   if(value==null){designatorBox.Text=DesignatorProvider!=null&&!string.IsNullOrEmpty(DesignatorProvider(item.Code))?DesignatorProvider(item.Code):(item.Designator??"");summary.Text="Designator 只能含字母、数字、?、_、-、.";return;}
   if(string.Equals(value,item.Designator??"",StringComparison.Ordinal))value="";
   if(DesignatorChanged!=null)DesignatorChanged(item.Code,value);
   designatorBox.Text=value.Length>0?value:(item.Designator??"");
   UpdateDesignatorHint(item);
  }
  void FillSpecs(){
   var rows=new List<DetailLogicalRow>();
   var item=detailItem;
   if(item==null||item.Specs==null||item.Specs.Length==0){
    rows.Add(new DetailLogicalRow{Cells=new[]{"—",""}});
    SetDetailRows(specTable,rows);return;
   }
   bool any=false;
   foreach(string category in new[]{"极限参数","电气特性","热特性","封装参数","其他参数"}){
    var bucket=new List<KeyValuePair<string,string>>();
    foreach(var spec in item.Specs){
     if(SpecCategory(spec.Key)==category)bucket.Add(spec);
    }
    if(bucket.Count==0)continue;
    any=true;
    rows.Add(new DetailLogicalRow{Cells=new[]{category,""},Category=true});
    foreach(var spec in bucket)
     rows.Add(new DetailLogicalRow{Cells=new[]{spec.Key,spec.Value}});
   }
   if(!any)rows.Add(new DetailLogicalRow{Cells=new[]{"—",""}});
   SetDetailRows(specTable,rows);
  }
  void FillStock(ModelCandidate item){
   const string shop="立创商城";
   var rows=new List<DetailLogicalRow>();
   Action<string,string,string> add=delegate(string key,string value,string source){
    rows.Add(new DetailLogicalRow{Cells=new[]{key,string.IsNullOrEmpty(value)?"—":value,source}});
   };
   add("在线商城库存",string.IsNullOrEmpty(item.Stock)?null:item.Stock+(string.IsNullOrEmpty(item.StockUnit)?"":" "+item.StockUnit),shop);
   add("本地仓库库存",null,"—");
   add("已下载状态",PartStatusText.Label(StatusOf(item)),"本机");
   add("当前单价",string.IsNullOrEmpty(item.Price)?null:"¥"+item.Price,shop);
   if(item.PriceTiers!=null&&item.PriceTiers.Length>0){
    foreach(var tier in item.PriceTiers)add("阶梯价 ≥"+tier.Key,string.IsNullOrEmpty(tier.Value)?null:"¥"+tier.Value,shop);
   }else add("阶梯价",null,shop);
   if(item.PackageNumber>0)add("包装",item.PackageNumber+" "+(item.PackageUnit??""),shop);
   if(item.SplitRatio>0)add("起订量",item.SplitRatio.ToString(),shop);
   add("价格更新时间",null,"—");
   SetDetailRows(stockTable,rows);
  }
  void ShowDetailImage(int index){
   if(detailImages.Length==0){
    var emptyOld=detailImage.Image;detailImage.Image=null;if(emptyOld!=null)emptyOld.Dispose();
    detailImage.PlaceholderText="无图片";detailImage.ShowNav=false;detailImage.CountText="";
    detailImage.Invalidate();return;
   }
   detailImageIndex=((index%detailImages.Length)+detailImages.Length)%detailImages.Length;
   detailImage.PlaceholderText="";
   detailImage.CountText=(detailImageIndex+1)+"/"+detailImages.Length;
   detailImage.ShowNav=detailImages.Length>1;
   detailImage.Invalidate();
   string url=detailImages[detailImageIndex];int version=detailVersion;
   if(imagePending!=null)imagePending.Cancel();
   var operation=new CancellationTokenSource();imagePending=operation;
   ThreadPool.QueueUserWorkItem(delegate{
    Image image=null;string source="network";int bytes=0;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    try{
     byte[] data=ProductImageCache.Load(url,operation.Token,out source);
     bytes=data.Length;
     using(var memory=new MemoryStream(data))
     using(var loaded=Image.FromStream(memory))image=new Bitmap(loaded);
    }catch(Exception){image=null;}
    UserLog.Write("Image timing cache="+source+" bytes="+bytes+" elapsed_ms="+timer.ElapsedMilliseconds);
    Action finish=delegate{
     if(imagePending==operation)imagePending=null;
     operation.Dispose();
     if(IsDisposed||Disposing||version!=detailVersion){if(image!=null)image.Dispose();return;}
     var old=detailImage.Image;detailImage.Image=image;if(old!=null)old.Dispose();
     detailImage.PlaceholderText=image==null?"图片加载失败":"";
     detailImage.Invalidate();RefreshZoomImage();
    };
    if(IsDisposed||Disposing||!IsHandleCreated){if(image!=null)image.Dispose();operation.Dispose();return;}
    try{BeginInvoke(new Action(delegate{UiGuard.Run("async finish",finish);}));}catch(InvalidOperationException){if(image!=null)image.Dispose();operation.Dispose();}
   });
  }
  public void SetAppearance(SymbolAppearance appearance){preview.SetAppearance(appearance);}
  public void SetTheme(UiTheme theme){preview.SetTheme(theme);}
  /* local.38 分页信息合并进分页行中间（纯函数，Local38Tests
     覆盖）：原独立信息行在详情开/关时位置跳、且与分页行页码
     重复。现分页行一处显示页码+总数，删「每页 N 条」；底部
     summary 只留搜索状态/错误等全局提示，不再写分页信息。 */
  internal static string PageLabelText(int page,int total,int pageSize){
   return total<=0?"—":"第 "+page+" / "+ModelSearchClient.TotalPages(total,pageSize)+" 页 · 共 "+total+" 个结果";
  }
  /* local.46 两行版（极窄）：页码一行、总数一行，信息
     与单行版完全一致，只换分隔符为换行。 */
  internal static string PageLabelTwoLineText(int page,int total,int pageSize){
   return total<=0?"—":"第 "+page+" / "+ModelSearchClient.TotalPages(total,pageSize)+" 页\n共 "+total+" 个结果";
  }
  /* local.46 分页列宽纯函数（Local46Tests 覆盖）：
     入参 innerWidth=paging 客户区宽扣左右 Padding 16，
     labelTextWidth=单行全文实测宽。返回三列单元格宽
     （含按钮 Margin 4+4），和恒=innerWidth。
     宽宽（40% 列放得下全文+8）保持 30/40/30 视觉；
     窄宽先缩按钮列（下限 64，极窄 52）把宽让给文字；
     按钮缩到下限仍放不下单行全文则 twoLine=true，
     调用方换两行文本+行高 36→50（底边锚定不变）。 */
  internal static int[] PagingColumnWidths(int innerWidth,int labelTextWidth,out bool twoLine){
   twoLine=false;
   if(innerWidth<=0)return new[]{0,0,0};
   int need=Math.Max(0,labelTextWidth)+8;
   int wideButton=(int)Math.Round(innerWidth*0.30);
   int wideLabel=innerWidth-2*wideButton;
   if(wideLabel>=need)return new[]{wideButton,wideLabel,wideButton};
   int button=(innerWidth-need)/2;
   if(button>=64)return new[]{button,innerWidth-2*button,button};
   twoLine=true;
   button=Math.Max(52,Math.Min(64,button));
   if(innerWidth-2*button<40)button=Math.Max(40,(innerWidth-40)/2);
   return new[]{button,Math.Max(0,innerWidth-2*button),button};
  }
  /* 按当前 paging 宽与全文实测宽落地列宽/两行/行高。
     宽与文字宽都没变就跳过，拖动帧不重复改样式重排；
     改样式在 Suspend 内一次完成。文字本身由
     UpdateActions 先写单行版，这里按 twoLine 换版。 */
  void ApplyPagingLayout(){
   int width=paging.ClientSize.Width;
   if(width<=0||current==null)return;
   string single=PageLabelText(current.Page,current.Total,current.PageSize);
   int textWidth=TextRenderer.MeasureText(single,pageLabel.Font).Width;
   if(width==pagingAppliedWidth&&textWidth==pagingAppliedTextWidth)return;
   pagingAppliedWidth=width;pagingAppliedTextWidth=textWidth;
   bool twoLine;
   int[] columns=PagingColumnWidths(width-16,textWidth,out twoLine);
   paging.SuspendLayout();
   try{
    paging.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,columns[0]);
    paging.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,columns[1]);
    paging.ColumnStyles[2]=new ColumnStyle(SizeType.Absolute,columns[2]);
    pageLabel.Text=twoLine
     ?PageLabelTwoLineText(current.Page,current.Total,current.PageSize)
     :single;
   }finally{paging.ResumeLayout(true);}
   if(twoLine!=pagingTwoLine){
    pagingTwoLine=twoLine;
    viewport.RowStyles[1]=new RowStyle(SizeType.Absolute,twoLine?50:36);
    viewport.PerformLayout();
   }
  }
  void UpdateActions(){
   previous.Enabled=!running&&current!=null&&ModelSearchClient.HasPreviousPage(current.Page);
   next.Enabled=!running&&current!=null&&ModelSearchClient.HasNextPage(current.Page,current.PageSize,current.Total);
   pageLabel.Text=current==null?"—":PageLabelText(current.Page,current.Total,current.PageSize);
   pageLabel.ForeColor=PanelTheme.Muted;pageLabel.BackColor=PanelTheme.Surface;
   /* local.46：页码/总数变化后按新全文宽重算列宽
      （缓存键含文字宽，未变自动跳过）。 */
   pagingAppliedTextWidth=-1;ApplyPagingLayout();
   rows.Enabled=true;
   /* 正在搜索提示在宿主搜索框最右侧（RunningChanged 驱动），
      不再叠在结果列表上遮挡结果。 */
   UpdateActionButtons();
  }
  void Choose(){
   if(running||rows.SelectedItems.Count!=1||FetchRequested==null)return;
   var item=rows.SelectedItems[0].Tag as ModelCandidate;
   if(item==null||!item.HasLibrary)return;
   FetchRequested(item,actionText=="放置封装"?"Footprint":"Symbol");
  }
  bool HasSelection {get{return rows.SelectedItems.Count==1;}}
  // Workbench behaviour: detail (right) and CAD preview (below) exist
  // only while a part is selected; search results alone fill the panel.
  // Narrow/short panels keep the existing exceptions (no detail column
  // under 560px, no preview row under 340px height).
  void UpdatePaneVisibility(){ApplyPanelLayout();}
  void ClearDetailTables(){
   SetDetailRows(specTable,new List<DetailLogicalRow>());
   SetDetailRows(stockTable,new List<DetailLogicalRow>());
   SetDetailRows(altTable,new List<DetailLogicalRow>());
   foreach(var value in basicValues)value.Text="";
   designatorBox.Text="";designatorBox.Enabled=false;featureText.Text="";
  }
  void ResetDetailImage(){
   if(imagePending!=null)imagePending.Cancel();
   detailImages=new string[0];detailImageIndex=0;
   var old=detailImage.Image;detailImage.Image=null;if(old!=null)old.Dispose();
   detailImage.CountText="";detailImage.ShowNav=false;
   detailImage.PlaceholderText="无图片";detailImage.Invalidate();
   if(zoomForm!=null&&!zoomForm.IsDisposed)zoomForm.Close();
  }
  void ShowDetailEmpty(){
   detailVersion++;detailCode=null;detailItem=null;previewData=null;detailPinned=false;
   headerModel.Text="";headerMeta.Text="";
   datasheetLink.Tag="";datasheetLink.Enabled=false;productLink.Tag="";productLink.Enabled=false;
   if(alternativesPending!=null)alternativesPending.Cancel();
   alternatives=new AlternativePart[0];FillAlternatives();
   ResetDetailImage();ClearDetailTables();UpdateActionButtons();UpdateDetailTabs(false);
  }
  void ShowDetailLoading(){
   detailVersion++;detailCode=null;detailItem=null;previewData=null;detailPinned=false;
   headerModel.Text="";headerMeta.Text="";
   if(alternativesPending!=null)alternativesPending.Cancel();
   alternatives=new AlternativePart[0];FillAlternatives();UpdateDetailTabs(false);
   ResetDetailImage();ClearDetailTables();UpdateActionButtons();
  }
  void UpdateDetail(){
   int version=++detailVersion;
   if(rows.SelectedItems.Count!=1){ShowDetailEmpty();return;}
   var item=rows.SelectedItems[0].Tag as ModelCandidate;
   if(item==null){ShowDetailEmpty();return;}
   // Clear the previous component immediately; candidate fields are local,
   // so the fill below is synchronous, but the version/code guard keeps a
   // re-entrant or future async fill from overwriting a newer selection.
   detailCode=item.Code;
   /* 标题大字体只放器件名；概要行小字体 品牌·封装·器件大类·状态，
      间距字体整齐、不堆空白。完整字段在图片右侧基本信息。 */
   var head=new List<string>();
   if(!string.IsNullOrEmpty(item.Manufacturer))head.Add(item.Manufacturer);
   if(!string.IsNullOrEmpty(item.Package))head.Add(item.Package);
   if(!string.IsNullOrEmpty(item.Catalog))head.Add(item.Catalog);
   /* 标题小字只留品牌·封装·大类，不带可下载等状态（local.18） */
   string datasheet=item.DatasheetUrl??"";
   string productUrl=!string.IsNullOrEmpty(item.ProductId)?"https://item.szlcsc.com/"+item.ProductId+".html":"";
   if(version!=detailVersion||!string.Equals(detailCode,item.Code,StringComparison.OrdinalIgnoreCase))return;
   detailItem=item;previewData=null;detailPinned=true;
   headerModel.Text=item.Model??"";
   tips.SetToolTip(headerModel,headerModel.Text);
   headerMeta.Text=string.Join(" · ",head.ToArray());
   tips.SetToolTip(headerMeta,headerMeta.Text);
   featureText.Text=item.Highlight??"";
   tips.SetToolTip(featureText,item.Highlight??"");
   datasheetLink.Tag=datasheet;datasheetLink.Enabled=datasheet.Length>0;
   productLink.Tag=productUrl;productLink.Enabled=productUrl.Length>0;
   detailImages=item.Images??new string[0];ShowDetailImage(0);
   UpdateDetailTabs(false);
   LoadAlternatives(item,version);
   FillBasicInfo(item);FillSpecs();FillStock(item);UpdateActionButtons();
   if(CandidateClicked!=null)CandidateClicked(item); /* local.32 填充完成后通知，避免宿主布局中途重入 */
  }
  void CancelPreview(){previewTimer.Stop();var operation=previewPending;previewPending=null;previewCode=null;if(operation!=null)operation.Cancel();}
  void SchedulePreview(){
   if(rows.SelectedItems.Count==1){var sel=rows.SelectedItems[0].Tag as ModelCandidate;if(sel!=null&&previewCode==sel.Code&&(previewPending!=null||previewTimer.Enabled))return;} /* local.32 同编号已在加载不取消重开 */
   if(!preview.Visible){if(rows.SelectedItems.Count==1){var sel2=rows.SelectedItems[0].Tag as ModelCandidate;if(sel2!=null)previewCode=sel2.Code;}return;} /* 不可见先记待加载，becameVisible补调度，不杀在途 */
   CancelPreview();
   if(rows.SelectedItems.Count!=1){if(detailPinned&&detailItem!=null)return;preview.Clear("选择元件后显示预览");return;}
   var candidate=(ModelCandidate)rows.SelectedItems[0].Tag;
   if(candidate==null||!candidate.HasLibrary){preview.Clear("该元件暂无符号和封装");return;}
   if(PreviewProvider==null&&string.IsNullOrWhiteSpace(previewConverter)){preview.Clear("选择元件后显示预览");return;}
   previewCode=candidate.Code;preview.SetLoading(candidate.Code);previewTimer.Start();
  }
  void LoadPreview(){
   string code=previewCode;if(code==null)return;
   PreviewData cached;
   lock(previewCache){previewCache.TryGetValue(code,out cached);}
   if(cached!=null){UserLog.Write("Preview timing code="+code+" cache=hit elapsed_ms=0");previewData=cached;preview.SetData(cached);UpdateActionButtons();return;}
   var operation=new CancellationTokenSource();previewPending=operation;
   string converter=previewConverter;Func<string> cacheDirectory=previewCacheDirectory;
   ThreadPool.QueueUserWorkItem(delegate{
    PreviewData data=null;Exception failure=null;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    try{data=PreviewProvider!=null?PreviewProvider(code,operation.Token):PreviewLoader.Load(converter,cacheDirectory!=null?cacheDirectory():null,code,operation.Token);}
    catch(Exception error){failure=error;}
    UserLog.Write("Preview timing code="+code+" cache=miss elapsed_ms="+timer.ElapsedMilliseconds+(failure==null?"":" error="+failure.GetType().Name));
    Action finish=delegate{
     if(previewPending==operation)previewPending=null;
     operation.Dispose();
     if(IsDisposed||Disposing||previewCode!=code)return;
     if(failure!=null){
      if(!(failure is OperationCanceledException)){previewData=null;preview.SetError(failure.Message);UserLog.Write("Inline preview "+code,failure);UpdateActionButtons();}
      return;
     }
     lock(previewCache){
      previewCache[code]=data;previewCacheOrder.Remove(code);previewCacheOrder.Add(code);
      while(previewCacheOrder.Count>32){string oldest=previewCacheOrder[0];previewCacheOrder.RemoveAt(0);previewCache.Remove(oldest);}
     }
     previewData=data;preview.SetData(data);UpdateActionButtons();
    };
    if(IsDisposed||Disposing||!IsHandleCreated){operation.Dispose();return;}
    try{BeginInvoke(new Action(delegate{UiGuard.Run("async finish",finish);}));}catch(InvalidOperationException){operation.Dispose();}
   });
  }
  public void CancelSearch(){
   searchGeneration++;
   CancelFlights(null);
   var operation=pending;pending=null;
   if(operation!=null)operation.Cancel();
   running=false;
   /* 取消保留旧结果与详情（搜索中本就不清旧结果）；无旧结果才回空态。 */
   if(current==null){ShowDetailEmpty();}
   UpdatePaneVisibility();UpdateActions();summary.Text="已取消搜索";
   if(RunningChanged!=null)RunningChanged(false);
  }
  static string FlightKey(string text,int page,int pageSize,ModelSearchOptions options){
   return pageSize+"/"+page+"/"+(options!=null?options.Signature:"")+"/"+text.Trim().ToLowerInvariant();
  }
  /* 取消在途请求：keepKey 非空时保留同关键词+同筛选的请求
     （当前页与并行预取的下一页），其余取消。 */
  void CancelFlights(string keepQuery,ModelSearchOptions keepOptions){
   var doomed=new List<SearchFlight>();
   lock(flightGate){
    foreach(var flight in flights.Values){
     bool keep=keepQuery!=null
      &&string.Equals(flight.Query,keepQuery,StringComparison.OrdinalIgnoreCase)
      &&string.Equals(flight.Options!=null?flight.Options.Signature:"",keepOptions!=null?keepOptions.Signature:"",StringComparison.Ordinal);
     if(!keep)doomed.Add(flight);
    }
    foreach(var flight in doomed)flights.Remove(flight.Key);
   }
   foreach(var flight in doomed)try{flight.Cts.Cancel();}catch(Exception){}
  }
  void CancelFlights(string keepQuery){CancelFlights(keepQuery,null);}
  /* 在途合并：同键请求已在飞（多为预取）直接接管等待，
     不取消重发；没有才新发。成功即入缓存，预取失败静默
     （翻页时正常重试），耗时写日志区分 foreground/prefetch。 */
  SearchFlight StartFlight(string text,int page,int pageSize,ModelSearchOptions options,bool prefetch,out bool coalesced){
   string key=FlightKey(text,page,pageSize,options);
   lock(flightGate){
    SearchFlight existing;
    if(flights.TryGetValue(key,out existing)){coalesced=true;return existing;}
    coalesced=false;
    var flight=new SearchFlight{Key=key,Query=text,Page=page,PageSize=pageSize,Options=options,Prefetch=prefetch,Cts=new CancellationTokenSource()};
    flights[key]=flight;
    flight.Task=System.Threading.Tasks.Task.Factory.StartNew<ModelSearchPage>(delegate{
     var timer=System.Diagnostics.Stopwatch.StartNew();
     try{
      var found=SearchProvider!=null?SearchProvider(text,page,flight.Cts.Token)
       :options.Any?OptionsSearchProvider(text,page,flight.Cts.Token,pageSize,options)
       :SizedSearchProvider(text,page,flight.Cts.Token,pageSize);
      flight.Cts.Token.ThrowIfCancellationRequested();
      if(found!=null)cache.Store(text,page,pageSize,found,options);
      UserLog.Write("Search flight page="+page+" size="+pageSize+" kind="+(prefetch?"prefetch":"foreground")
       +" items="+(found==null||found.Items==null?0:found.Items.Length)
       +" total="+(found==null?0:found.Total)+" elapsed_ms="+timer.ElapsedMilliseconds);
      return found;
     }catch(Exception error){
      UserLog.Write("Search flight page="+page+" size="+pageSize+" kind="+(prefetch?"prefetch":"foreground")
       +" elapsed_ms="+timer.ElapsedMilliseconds+" error="+error.GetType().Name);
      throw;
     }finally{
      lock(flightGate){
       SearchFlight currentFlight;
       if(flights.TryGetValue(key,out currentFlight)&&currentFlight==flight)flights.Remove(key);
      }
     }
    },System.Threading.Tasks.TaskCreationOptions.LongRunning);
    /* 预取无人等待时观察异常，避免未观察任务异常。 */
    flight.Task.ContinueWith(delegate(System.Threading.Tasks.Task<ModelSearchPage> task){
     if(task.IsFaulted){var ignored=task.Exception;}
    },System.Threading.Tasks.TaskScheduler.Default);
    return flight;
   }
  }
  /* 并行预取下一页：首页搜索一开始就与第 2 页并行（不等首页
     回来才预取），翻页时多半已在缓存或在途合并等待。 */
  void PrefetchPage(string text,int page,int pageSize,ModelSearchOptions options){
   if(page<1||page>1000)return;
   if(cache.Get(text,page,pageSize,options)!=null)return;
   bool coalesced;
   StartFlight(text,page,pageSize,options,true,out coalesced);
  }
  void PrefetchNextPage(string text,int page,int pageSize,ModelSearchOptions options,int total){
   if(page<1||page>=1000||(long)page*pageSize>=total)return;
   PrefetchPage(text,page+1,pageSize,options);
  }
  /* 列宽自适应（local.17）：型号不再独占剩余宽度把品牌/封装挤没。
     先给五列保底宽（品牌/封装默认可见），多余宽度按权重分，
     型号权重最高但只分增量。纯函数便于回归；
     用户手动拖过列分隔线后不再覆盖（columnsCustomized）。 */
  internal static int[] ColumnWidths(int width){
   int[] mins={118,88,80,84,80}; /* local.20 型号默认调窄，品牌/封装保底留够 */
   double[] weights={0.30,0.24,0.20,0.08,0.18};
   var result=new int[5];
   if(width<=0)return result;
   int minSum=0;foreach(int m in mins)minSum+=m;
   if(width<=minSum){
    int used=0;
    for(int i=0;i<5;i++){
     result[i]=i==4?Math.Max(0,width-used):(int)Math.Round(width*(double)mins[i]/minSum);
     used+=result[i];
    }
    return result;
   }
   int extra=width-minSum,assigned=0;
   for(int i=0;i<5;i++){
    int add=i==4?extra-assigned:(int)Math.Round(extra*weights[i]);
    result[i]=mins[i]+add;assigned+=add;
   }
   return result;
  }
  /* 展开详情后列宽（local.31）：列表变窄时先按当前页实际内容
     给型号/品牌/封装足宽完整显示，编号/状态列吃剩余被压缩；
     未展开仍走 ColumnWidths 五列占满全宽。纯函数便于回归。 */
  internal static int[] ExpandedColumnWidths(int width,int[] needed){
   var result=new int[5];
   if(width<=0||needed==null||needed.Length<3)return result;
   int sum=Math.Max(0,needed[0])+Math.Max(0,needed[1])+Math.Max(0,needed[2]);
   if(sum>=width){
    /* 前三列内容本身已超列表宽，只能按比例收缩、后两列让位。 */
    int used=0;
    for(int i=0;i<3;i++){
     result[i]=i==2?Math.Max(0,width-used):(int)Math.Round(width*(double)Math.Max(0,needed[i])/Math.Max(1,sum));
     used+=result[i];
    }
    return result;
   }
   for(int i=0;i<3;i++)result[i]=Math.Max(0,needed[i]);
   int rest=width-sum;
   result[3]=Math.Min(110,(int)Math.Round(rest*0.45));
   result[4]=Math.Min(110,rest-result[3]);
   result[0]+=rest-result[3]-result[4]; /* 剩余很多时型号列吸收，保持占满 */
   return result;
  }
  int[] MeasureNeededWidths(){
   string key=rows.Items.Count>0&&rows.Items[0].Tag is ModelCandidate?((ModelCandidate)rows.Items[0].Tag).Code+"|"+rows.Items.Count:"";
   if(neededCache!=null&&neededCacheKey==key)return neededCache; /* local.32 内容未变不逐帧重测 */
   var needed=new int[3];
   {
    var model=DrawCache.Model(Font);
    needed[0]=SmoothText.MeasureWidth(rows.Columns[0].Text,Font);
    needed[1]=SmoothText.MeasureWidth(rows.Columns[1].Text,Font);
    needed[2]=SmoothText.MeasureWidth(rows.Columns[2].Text,Font);
    foreach(ListViewItem row in rows.Items){
     var item=row.Tag as ModelCandidate;if(item==null)continue;
     needed[0]=Math.Max(needed[0],SmoothText.MeasureWidth(item.Model??string.Empty,model));
     needed[1]=Math.Max(needed[1],SmoothText.MeasureWidth(item.Manufacturer??string.Empty,Font));
     needed[2]=Math.Max(needed[2],SmoothText.MeasureWidth(item.Package??string.Empty,Font));
    }
   }
   for(int i=0;i<3;i++)needed[i]+=16; /* 左 8 + 右余量，与自绘内边距同口径 */
   neededCache=needed;neededCacheKey=key;return needed;
  }
  /* 松手终值再 fit 一次（DragSplitter.EndDragNotifications
     调用）：拖动期已实时 fit，这里只兜终帧尺寸并同步上屏。 */
  internal void OnSplitterDragEnded(){
   FitColumns();
   /* local.41 松手终帧：三页签按终宽强制重拆续行，
      拖动期阈值延后的小变化在此补齐。 */
   RebuildDetailTable(specTable);RebuildDetailTable(stockTable);RebuildDetailTable(altTable);
   if(!rows.IsDisposed){rows.Invalidate();if(rows.IsHandleCreated)rows.Update();}
  }
  /* 列宽实时重排（local.35 实时、local.36 判据一致）：拖动期
     不延后，内容测量有 neededCache，每帧纯函数分配+未变不写。
     底部横条判据（查清，设计保留）：原生横条显隐只由
     「列总宽 > 列表客户区宽」决定。未手动拖列
     （columnsCustomized=false）时每次 fit 列总宽恒=
     AvailableColumnWidth=min(客户区宽,外宽-竖条宽)-1
     <=客户区宽-1，恒不出横条，拖动中与松手同口径；
     手动拖过列分隔线后 columnsCustomized=true、FitColumns
     早退列总宽固定，列表拖窄（拉宽详情）到总宽>客户区宽
     横条出现、拖宽消失，松手不 refit 不会消失——拉宽出现
     是这一设计，保留。时有时无来源：fit 只挂 rows.Resize，
     竖条显隐改客户区宽不改外尺寸时漏 fit；且 fit 中途横条
     显隐触发 Resize 重入，旧 bool sizing 被内层 finally 清掉，
     外层剩余列宽写入被 ColumnWidthChanged 误判手动拖列、
     columnsCustomized 假置位，之后横条按固定总宽时有时无。
     现 ClientSizeChanged+ApplyPanelLayout 落地都 fit，
     sizingDepth 重入守卫（重入直接返回，外层算的可用宽不因
     横条显隐改变），误判与漏 fit 都堵住。 */
  void FitColumns(){
   if(columnsCustomized||sizingDepth>0||rows.Columns.Count<5)return;
   int width=((ResultList)rows).AvailableColumnWidth;
   if(width<=0)return;
   sizingDepth++;
   try{
    int[] widths=detailPanel.Visible&&rows.Items.Count>0
     ?ExpandedColumnWidths(width,MeasureNeededWidths())
     :ColumnWidths(width);
    for(int i=0;i<5;i++)if(rows.Columns[i].Width!=widths[i])rows.Columns[i].Width=widths[i]; /* 未变不写，免表头重绘 */
   }finally{sizingDepth--;}
  }
  PartStatus StatusOf(ModelCandidate item){
   PartStatus status;
   if(item!=null&&statuses.TryGetValue(item.Code,out status))return status;
   return PartStatusText.Resolve(LocalStateProvider!=null&&item!=null?LocalStateProvider(item.Code):PartLocalState.None,item!=null&&item.HasLibrary);
  }
  Color StatusColor(ModelCandidate item){
   switch(StatusOf(item)){
    case PartStatus.UpdateOrConflict:return PanelTheme.Warning;
    case PartStatus.NotDownloaded:return PanelTheme.Muted;
   }
   return item!=null&&item.HasLibrary?PanelTheme.Ink:PanelTheme.Muted;
  }
  int StatusRank(ModelCandidate item){return (int)StatusOf(item);}
  /* 本地状态变化后由宿主层调用，重算状态列。 */
  public void RefreshStatuses(){RenderRows();}
  // A pending click-to-deselect candidate must not survive a list
  // rebuild: Items.Clear() unhosts the old row, so the timer would act
  // on a detached item (deselect silently lost; and any future code
  // reading state through the stale row risks an index -1 throw).
  void CancelToggle(){toggleTimer.Stop();toggleCandidate=null;}
  void RenderRows(){
   CancelToggle();
   if(current==null)return;
   bool restorePreserving=preservingDetail;
   if(detailPinned&&detailItem!=null)preservingDetail=true;
   // 状态先算好：绘制与按状态排序都要用，避免每个单元格都去问一次宿主层。
   statuses.Clear();
   foreach(var item in current.Items){
    if(item==null||string.IsNullOrEmpty(item.Code))continue;
    statuses[item.Code]=PartStatusText.Resolve(LocalStateProvider!=null?LocalStateProvider(item.Code):PartLocalState.None,item.HasLibrary);
   }
   string selectedCode=null;
   if(rows.SelectedItems.Count==1){var picked=rows.SelectedItems[0].Tag as ModelCandidate;if(picked!=null)selectedCode=picked.Code;}
   IEnumerable<ModelCandidate> items=current.Items;
   if(sortColumn>=0){
    // 表头点击排序优先于工具栏的排序下拉框。
    Comparison<ModelCandidate> compare;
    switch(sortColumn){
     case 0:compare=(a,b)=>string.Compare(a.Model,b.Model,StringComparison.OrdinalIgnoreCase);break;
     case 1:compare=(a,b)=>string.Compare(a.Manufacturer,b.Manufacturer,StringComparison.OrdinalIgnoreCase);break;
     case 2:compare=(a,b)=>string.Compare(a.Package,b.Package,StringComparison.OrdinalIgnoreCase);break;
     case 3:compare=(a,b)=>string.Compare(a.Code,b.Code,StringComparison.OrdinalIgnoreCase);break;
     default:compare=(a,b)=>StatusRank(a).CompareTo(StatusRank(b));break;
    }
    var sorted=items.ToArray();Array.Sort(sorted,compare);
    if(!sortAscending)Array.Reverse(sorted);
    items=sorted;
   }else switch(toolbar.IsVisible(ToolbarLayout.Sort)?sortFilter.SelectedIndex:0){
    case 1:items=items.OrderByDescending(item=>{long stock;return long.TryParse(item.Stock,out stock)?stock:-1;});break;
    case 2:items=items.OrderBy(item=>{decimal price;return decimal.TryParse(item.Price,out price)?price:decimal.MaxValue;});break;
    case 3:items=items.OrderBy(item=>item.Model,StringComparer.OrdinalIgnoreCase);break;
   }
   hoverIndex=-1;
   rows.BeginUpdate();try{
    rows.Items.Clear();
    ListViewItem restore=null;
    foreach(var item in items){
     var row=new ListViewItem(new[]{item.Model,item.Manufacturer,item.Package,item.Code,PartStatusText.Label(StatusOf(item))});
     row.Tag=item;
     row.ToolTipText=item.Model+"\r\n"+item.Manufacturer+" · "+item.Package+"\r\n"+item.Description+"\r\n状态："+PartStatusText.Label(StatusOf(item))+(item.HasLibrary?"":"\r\n该元件暂无符号和封装");
     if(!item.HasLibrary)row.ForeColor=PanelTheme.Muted;
     rows.Items.Add(row);
     if(selectedCode!=null&&string.Equals(item.Code,selectedCode,StringComparison.OrdinalIgnoreCase))restore=row;
    }
    // 排序或刷新状态不应丢掉当前选中项，否则右侧详情会跟着跳回空态。
    if(restore!=null)restore.Selected=true;
   }finally{rows.EndUpdate();rows.Invalidate();preservingDetail=restorePreserving;}
   FitColumns(); /* 换页/排序后内容变了，展开态按新内容重测列宽 */
  }
  public void Search(string text,int page=1){
   try{text=ModelSearchClient.ValidateQuery(text);}catch(Exception error){summary.Text=error.Message;return;}
   /* 隐藏类别不进 activeOptions 也要清，判据看 UI 选中态。 */
   if(ShouldClearFilters(keyword,text,activeOptions.Any||stockFilter.Checked
    ||catalogFilter.SelectedIndex>0||packageFilter.SelectedIndex>0
    ||brandFilter.SelectedIndex>0))ClearFilterSelections();
   /* 新搜索/筛选：代次号丢弃旧响应；与新关键词/筛选无关的在途
      请求取消，同关键词的预取保留——点下一页时接管等待（在途合并），
      不取消重发。 */
   int generation=++searchGeneration;
   int pageSize=ModelSearchClient.PageSizeFor(text);
   var options=activeOptions;var cached=cache.Get(text,page,pageSize,options);
   CancelFlights(text,options);
   if(pending!=null){pending.Cancel();pending=null;}
   /* 搜索不清旧结果：有旧结果时列表/详情/预览保持，只叠
      「正在搜索」角标；首搜无旧结果才走加载态。 */
   bool keepOld=current!=null;
   /* 换页（同关键词）保留已展开详情/预览（local.18）：新页无此器件
      也不收起；换关键词/筛选首搜才清。 */
   bool keepDetail=keepOld&&detailPinned&&detailItem!=null&&string.Equals(keyword,text,StringComparison.OrdinalIgnoreCase);
   preservingDetail=keepDetail;
   if(!keepOld){CancelToggle();CancelPreview();preview.Clear("选择元件后显示预览");rows.Items.Clear();ShowDetailLoading();}
   running=true;UpdatePaneVisibility();int version=detailVersion;
   summary.Text="正在搜索 "+text+"…";
   pending=new CancellationTokenSource();var operation=pending;
   UpdateActions();if(RunningChanged!=null)RunningChanged(true);
   string requested=text;
   /* 首页与第 2 页并行预取（C 编号精确搜不预取）；
      已知总数不够一页时不浪费请求。 */
   bool parallelPrefetch=!ModelSearchClient.IsCode(requested)
    &&(cached==null||(long)page*pageSize<cached.Total);
   SearchFlight flight=null;bool coalesced=false;
   if(cached==null)flight=StartFlight(requested,page,pageSize,options,false,out coalesced);
   if(parallelPrefetch)PrefetchPage(requested,page+1,pageSize,options);
   ThreadPool.QueueUserWorkItem(delegate{
    ModelSearchPage found=null;Exception failure=null;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    try{
     if(cached!=null)found=cached;
     else{
      try{found=flight.Task.Result;}
      catch(AggregateException aggregate){throw aggregate.InnerException??aggregate;}
     }
     operation.Token.ThrowIfCancellationRequested();
    }catch(Exception error){failure=error;}
    UserLog.Write("Search timing page="+page+" size="+pageSize
     +" source="+(cached!=null?"cache":coalesced?"coalesced-prefetch":"foreground")
     +" items="+(found==null||found.Items==null?0:found.Items.Length)
     +" total="+(found==null?0:found.Total)
     +" waited_ms="+timer.ElapsedMilliseconds
     +(failure==null?"":" error="+failure.GetType().Name));
    Action finish=delegate{
     if(generation!=searchGeneration||pending!=operation){operation.Dispose();return;}
     try{
      if(IsDisposed||Disposing)return;
      bool offlineFallback=false;
      if(page==1&&ModelSearchClient.IsCode(requested)&&LocalFallbackProvider!=null&&!operation.IsCancellationRequested){
       var local=LocalFallbackProvider(requested.Trim().ToUpperInvariant());
       if(local!=null&&(failure!=null||found==null||!found.Items.Any(item=>string.Equals(item.Code,local.Code,StringComparison.OrdinalIgnoreCase)))){
        var merged=new List<ModelCandidate>{local};
        if(found!=null)merged.AddRange(found.Items.Where(item=>!string.Equals(item.Code,local.Code,StringComparison.OrdinalIgnoreCase)));
        found=new ModelSearchPage{Items=merged.Take(pageSize).ToArray(),Total=Math.Max(merged.Count,found!=null?found.Total:0),Page=page,PageSize=pageSize};
        offlineFallback=true;failure=null;
       }
      }
      if(found!=null&&ModelSearchClient.IsCode(requested)){
       string exact=requested.Trim();
       found.Items=found.Items.OrderByDescending(item=>string.Equals(item.Code,exact,StringComparison.OrdinalIgnoreCase)).ToArray();
      }
      if(operation.IsCancellationRequested||failure is OperationCanceledException)summary.Text="已取消搜索";
      else if(failure!=null){summary.Text=failure.Message;UserLog.Write("Inline model search",failure);}
      else{
       keyword=requested;current=found;
       if(!options.Any||!string.Equals(facetKeyword,requested,StringComparison.OrdinalIgnoreCase)){
        FillFacets(found.Items);facetKeyword=requested;
       }
       RenderRows();
       summary.Text=found.Total==0?"没有找到元件":offlineFallback?"在线未找到，已显示本机元件":"";
       PrefetchNextPage(requested,page,pageSize,options,found.Total);
      }
      if(version==detailVersion&&rows.SelectedItems.Count!=1&&!keepDetail)ShowDetailEmpty();preservingDetail=false;UpdatePaneVisibility();
     }finally{if(pending==operation)pending=null;operation.Dispose();running=false;if(!IsDisposed&&!Disposing){UpdateActions();if(RunningChanged!=null)RunningChanged(false);}}
    };
    if(IsDisposed||Disposing||!IsHandleCreated){operation.Dispose();return;}
    try{BeginInvoke(new Action(delegate{UiGuard.Run("async finish",finish);}));}catch(InvalidOperationException){operation.Dispose();}
   });
  }
  protected override void Dispose(bool disposing){if(disposing){CancelSearch();CancelPreview();if(alternativesPending!=null)alternativesPending.Cancel();if(imagePending!=null)imagePending.Cancel();previewTimer.Dispose();toggleTimer.Dispose();copyToastTimer.Dispose();}base.Dispose(disposing);if(disposing)rowImages.Dispose();}
 }
}

using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LibrarySearch {
 internal sealed class AppearancePreview : Control {
  public SymbolAppearance Style=new SymbolAppearance();
  public AppearancePreview(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);AccessibleName="符号外观示意预览";Tag=PanelTheme.KeepColorTag;}
  /* local.43：预览按框缩放适配（效果图 320×200 设计空间）。
     旧画法主体固定 170 高、顶部偏移至少 65，200 高框里
     底部必然出框、符号不完整。设计空间：位号行 24 +
     主体 116 + 型号行 22；local.57 横向芯片区 196 +
     间隔 18 + 二极管区 116 共 330 宽，芯片与二极管
     并排（图形色样本不再叠在芯片肚皮上）；
     按可用宽高取小比例缩放并居中留边距，完整显示。 */
  internal static Rectangle PreviewBodyRect(int width,int height){
   float scale=PreviewScale(width,height);
   int bodyWidth=(int)Math.Round(110*scale);
   int bodyHeight=(int)Math.Round(116*scale);
   int x=(int)Math.Round((width-330*scale)/2+43*scale);
   int y=(int)Math.Round((height-162*scale)/2+24*scale);
   return new Rectangle(x,Math.Max(4,y),bodyWidth,bodyHeight);
  }
  internal static float PreviewScale(int width,int height){
   float scale=Math.Min((width-24)/330F,(height-24)/162F);
   return Math.Max(0.35F,Math.Min(1.25F,scale));
  }
  /* local.57 二极管样本中心（设计坐标 x=272，纵向与
     芯片主体中心齐平）。 */
  internal static PointF PreviewDiodeCenter(int width,int height){
   float scale=PreviewScale(width,height);
   var body=PreviewBodyRect(width,height);
   return new PointF((width-330*scale)/2+272*scale,
    body.Top+body.Height/2F);
  }
  protected override void OnPaint(PaintEventArgs e){
   var style=Style;var graphics=e.Graphics;
   graphics.Clear(ColorTranslator.FromHtml(style.Background));
   graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   float scale=PreviewScale(Width,Height);
   var body=PreviewBodyRect(Width,Height);
   int middle=body.Left+body.Width/2;
   int pinLength=(int)Math.Round(32*scale);
   using(var grid=new Pen(Color.FromArgb(236,236,236))){
    for(int x=0;x<Width;x+=24)graphics.DrawLine(grid,x,0,x,Height);
    for(int y=0;y<Height;y+=24)graphics.DrawLine(grid,0,y,Width,y);
   }
   float fontScale=Math.Max(0.8F,Math.Min(1.2F,scale));
   using(var pen=new Pen(ColorTranslator.FromHtml(style.BorderColor),
    (style.LineWidth==2?2.5F:style.LineWidth==1?1.7F:1F)*fontScale))
   /* local.53 引脚线独立色（旧设置 Effective 已迁移，
      Style 恒为 Effective 结果，PinColor 非空）。 */
   using(var pinPen=new Pen(ColorTranslator.FromHtml(
    string.IsNullOrWhiteSpace(style.PinColor)?style.BorderColor:style.PinColor),
    (style.LineWidth==2?2.5F:style.LineWidth==1?1.7F:1F)*fontScale))
   using(var brush=new SolidBrush(ColorTranslator.FromHtml(style.BodyFill)))
   using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
    int r=style.RoundedCorners?Math.Max(3,(int)Math.Round(Math.Min(12,style.CornerRadius/4)*scale)):0;
    if(r==0)path.AddRectangle(body);
    else{
     path.AddArc(body.Left,body.Top,r*2,r*2,180,90);
     path.AddArc(body.Right-r*2,body.Top,r*2,r*2,270,90);
     path.AddArc(body.Right-r*2,body.Bottom-r*2,r*2,r*2,0,90);
     path.AddArc(body.Left,body.Bottom-r*2,r*2,r*2,90,90);
     path.CloseFigure();
    }
    if(style.FillBody)graphics.FillPath(brush,path);
    /* local.54 边框压引脚：先画引脚线、再画边框描边、文字最后
       （填充在下不盖引脚名，颜色口径不变）。引脚线在下方文字
       循环前单独一遍。 */
    for(int i=0;i<3;i++){
     int y=body.Top+(int)Math.Round(body.Height*(0.22F+0.28F*i));
     graphics.DrawLine(pinPen,body.Left-pinLength,y,body.Left,y);
     graphics.DrawLine(pinPen,body.Right,y,body.Right+pinLength,y);
    }
    graphics.DrawPath(pen,path);
    /* local.57 图形类样本：二极管与芯片并排（Sato 不要
       叠在芯片肚皮上）。引线走引脚色，三角+竖条走图形
       边框/图形填充（默认 AD 蓝），与主体边框/填充分开
       预览，改哪类色看哪类。 */
    using(var graphicPen=new Pen(ColorTranslator.FromHtml(
     string.IsNullOrWhiteSpace(style.GraphicBorderColor)?"#0000FF":style.GraphicBorderColor),
     (style.LineWidth==2?2.5F:style.LineWidth==1?1.7F:1F)*fontScale))
    using(var graphicBrush=new SolidBrush(ColorTranslator.FromHtml(
     string.IsNullOrWhiteSpace(style.GraphicFillColor)?"#0000FF":style.GraphicFillColor))){
     var diode=PreviewDiodeCenter(Width,Height);
     float dx=diode.X,dy=diode.Y;
     graphics.DrawLine(pinPen,dx-52*scale,dy,dx-18*scale,dy);
     graphics.DrawLine(pinPen,dx+6*scale,dy,dx+52*scale,dy);
     var tri=new[]{new PointF(dx-18*scale,dy-20*scale),
      new PointF(dx+6*scale,dy),new PointF(dx-18*scale,dy+20*scale)};
     graphics.FillPolygon(graphicBrush,tri);
     graphics.DrawPolygon(graphicPen,tri);
     graphics.DrawLine(graphicPen,dx+6*scale,dy-20*scale,
      dx+6*scale,dy+20*scale);
    }
    string[] left={"VBUS","D\u2212","GND"},right={"CC1","SHIELD","6"};
    using(var names=new Font(style.FontFamily,style.PinNameSize*fontScale))
    using(var numbers=new Font(style.FontFamily,style.PinNumberSize*fontScale))
    using(var title=new Font(style.FontFamily,style.LabelSize*fontScale,FontStyle.Bold)){
     TextRenderer.DrawText(graphics,"CN?",title,
      new Point(body.Left,Math.Max(2,body.Top-(int)Math.Round(24*scale))),
      ColorTranslator.FromHtml(style.TextColor));
     var diodeCenter=PreviewDiodeCenter(Width,Height);
     TextRenderer.DrawText(graphics,"D?",title,
      new Point((int)Math.Round(diodeCenter.X-52*scale),
       Math.Max(2,body.Top-(int)Math.Round(24*scale))),
      ColorTranslator.FromHtml(style.TextColor));
     TextRenderer.DrawText(graphics,"1",numbers,
      new Point((int)Math.Round(diodeCenter.X-52*scale),
       (int)Math.Round(diodeCenter.Y-18*scale)),
      ColorTranslator.FromHtml(style.PinNumberColor));
     TextRenderer.DrawText(graphics,"2",numbers,
      new Point((int)Math.Round(diodeCenter.X+40*scale),
       (int)Math.Round(diodeCenter.Y-18*scale)),
      ColorTranslator.FromHtml(style.PinNumberColor));
     for(int i=0;i<3;i++){
      int y=body.Top+(int)Math.Round(body.Height*(0.22F+0.28F*i));
      TextRenderer.DrawText(graphics,(i+1).ToString(),numbers,
       new Point(body.Left-(int)Math.Round(22*scale),y-(int)Math.Round(18*scale)),
       ColorTranslator.FromHtml(style.PinNumberColor));
      TextRenderer.DrawText(graphics,(i+4).ToString(),numbers,
       new Point(body.Right+(int)Math.Round(5*scale),y-(int)Math.Round(18*scale)),
       ColorTranslator.FromHtml(style.PinNumberColor));
      int textHeight=(int)Math.Round(26*scale);
      TextRenderer.DrawText(graphics,left[i],names,
       new Rectangle(body.Left+8,y-textHeight/2,body.Width/2-6,textHeight),
       ColorTranslator.FromHtml(style.TextColor),
       TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
      if(i!=2||!style.HideDuplicatePinNames)
       TextRenderer.DrawText(graphics,right[i],names,
        new Rectangle(middle,y-textHeight/2,body.Width/2-8,textHeight),
        ColorTranslator.FromHtml(style.TextColor),
        TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
     }
     if(style.ShowComment){
      TextRenderer.DrawText(graphics,"USB-C / MODEL",names,
       new Rectangle(body.Left-(int)Math.Round(43*scale),
        body.Bottom+(int)Math.Round(6*scale),(int)Math.Round(196*scale),
        (int)Math.Round(22*scale)),
       ColorTranslator.FromHtml(style.TextColor),
       TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
     }
     /* SS34 为二极管样本名，恒显示（不受 ShowComment 管）。 */
     TextRenderer.DrawText(graphics,"SS34",names,
      new Rectangle((int)Math.Round(diodeCenter.X-58*scale),
       body.Bottom+(int)Math.Round(6*scale),(int)Math.Round(116*scale),
       (int)Math.Round(22*scale)),
      ColorTranslator.FromHtml(style.TextColor),
      TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
   }
  }
 }

 /* PanelTheme 已移到 UiTheme.cs：原先的编译期常量改为可运行时切换，
    这样背景色与强调色才能由用户自定义。 */
 internal sealed class PanelMenuColors : ProfessionalColorTable {
  public override Color ToolStripDropDownBackground {get{return PanelTheme.Surface;}}
  public override Color ImageMarginGradientBegin {get{return PanelTheme.Surface;}}
  public override Color ImageMarginGradientMiddle {get{return PanelTheme.Surface;}}
  public override Color ImageMarginGradientEnd {get{return PanelTheme.Surface;}}
  public override Color MenuItemSelected {get{return PanelTheme.Selection;}}
  public override Color MenuItemSelectedGradientBegin {get{return PanelTheme.Selection;}}
  public override Color MenuItemSelectedGradientEnd {get{return PanelTheme.Selection;}}
  public override Color MenuItemBorder {get{return PanelTheme.Focus;}}
  public override Color MenuBorder {get{return PanelTheme.Border;}}
  public override Color SeparatorDark {get{return PanelTheme.Border;}}
  public override Color SeparatorLight {get{return PanelTheme.Surface;}}
 }
 /* 所有 ListView 共用此类（结果列表、详情表、工具栏页）：
    自绘竖条+横条+corner 同画同色（ResultScrollBar），
    表头自绘；详情表等自带表头绘制的设 CustomHeaderDraw 跳过默认。 */
 public sealed class ResultList : ListView {
  readonly ImageList rowImages=new ImageList();
  readonly ResultScrollBar scrollBar;
  readonly ResultScrollBar scrollBarH;
  readonly ResultScrollCorner scrollCorner;
  public bool CustomHeaderDraw;
  /* local.41：详情三页签表去横条（Sato 定参数/库存/替代料
     横条都没用，列宽自适应吃满+长值换行）。置 true 后原生
     横条恒强制隐藏、覆盖横条不出、corner 随之不出，竖条
     保留；搜索结果列表不置，local.40 冻结+单向锁存不变。 */
  public bool SuppressHorizontalBar;
  /* 横条最终显隐（纯函数，Local41Tests 覆盖）：抑制优先于
     列宽判据，抑制表恒不出横条。 */
  internal static bool HorizontalBarVisibleFor(bool suppress,bool needed){
   return !suppress&&needed;
  }
  /* 行高由 SmallImageList 高度决定（详情表 28）；改它不丢图片列表。 */
  public int RowHeight {get{return rowImages.ImageSize.Height;}set{rowImages.ImageSize=new Size(1,Math.Max(16,value));if(SmallImageList==null)SmallImageList=rowImages;}}
  public ResultList(){
   DoubleBuffered=true;OwnerDraw=true;BackColor=PanelTheme.Surface;ForeColor=PanelTheme.Ink;
   rowImages.ImageSize=new Size(1,24);SmallImageList=rowImages;
   scrollBar=new ResultScrollBar(this);
   scrollBarH=new ResultScrollBar(this,true);
   scrollCorner=new ResultScrollCorner(this,scrollBar,scrollBarH);
  }
  /* local.37：分隔拖动期禁嵌套刷新。ApplyPercent 内部重排/
     FitColumns 同步触发本类 WM_SIZE/WM_PAINT/WM_NCPAINT，
     若在此 RefreshFromOwner，覆盖条在帧快照/擦除之外移位
     （含中途隐藏、BringToFront 改 z 序），旧位只挂异步失效
     被 MouseMove 饿死成残影。拖动期只置 dirty，帧末
     DragSplitter.RepaintFrame 统一 Refresh+擦除并清 dirty；
     松手/Esc 后 AnyDragging=false 的 RepaintFrame 照常刷新，
     非拖动双击/键盘路径不受影响。 */
  bool scrollBarsDirty;
  internal bool ScrollBarsDirty {get{return scrollBarsDirty;}}
  internal void ClearScrollBarsDirty(){scrollBarsDirty=false;}
  /* local.39 横条防闪 + local.40 查修（Sato 实测慢拖不闪、
     快拖仍闪）：拖动帧内列表先变窄、FitColumns 后拟合，
     原生横条每帧显隐一次（列总宽跨「>客户区宽」临界），
     帧画不完时中间态被呈现成闪烁。local.39 冻结没完全
     生效三因：①捕获太晚——首个 WM_SIZE 经 base 处理后
     原生已翻转，记下的冻结态本身就是翻转后的错误基线；
     ②强制被反改——ShowScrollBar 同步触发 WM_SIZE，原生
     按列宽自动显隐在同调用栈内把状态改回去，forcing 守卫
     又挡住嵌套维护，帧末停在错误态；③WM_PAINT 路径不
     维护，帧后绘制仍可能读到翻转态。修法：按下分隔条
     （首帧 Apply 前）BeginHorizontalBarFreeze 捕获拖前
     状态；ForceHorizontalVisible 循环复核（改后重读、被
     反改再强制，至多 3 次）；WM_PAINT 也维护且在
     PaintScrollBars 之前。覆盖条同步冻结（RefreshFromOwner
     读此状态，corner 由两覆盖条显隐派生随之稳定）；松手
     EndHorizontalBarFreeze 按判据更新一次。快拖中间态
     暴露由方案 B 原子呈现兜底，冻结逻辑本身不再留翻转窗。 */
  bool hbarFreezeActive,hbarFrozenVisible,forcingHbar;
  internal bool HorizontalFreezeActive {get{return hbarFreezeActive;}}
  internal bool HorizontalFrozenVisible {get{return hbarFrozenVisible;}}
  /* 横条判据（纯函数，Local39Tests 覆盖）：列总宽>客户区宽。 */
  internal static bool HorizontalBarNeeded(int totalColumnWidth,int clientWidth){
   return totalColumnWidth>clientWidth;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct ScrollBarInfoNative {public int Size;public NativeRect Bounds;public int Line,ThumbTop,ThumbBottom,Reserved;[MarshalAs(UnmanagedType.ByValArray,SizeConst=6)]public uint[] States;}
  [DllImport("user32.dll")] static extern bool GetScrollBarInfo(IntPtr window,int kind,ref ScrollBarInfoNative info);
  [DllImport("user32.dll")] static extern bool ShowScrollBar(IntPtr window,int kind,bool show);
  bool NativeHorizontalVisible(){
   if(!IsHandleCreated)return false;
   var info=new ScrollBarInfoNative{Size=Marshal.SizeOf(typeof(ScrollBarInfoNative)),States=new uint[6]};
   return GetScrollBarInfo(Handle,-6,ref info)&&(info.States[0]&0x8000)==0;
  }
  /* 是否还需强制（纯函数，Local40Tests 覆盖）：原生态与
     冻结态不一致且未超复核上限。ShowScrollBar 同步消息里
     原生可能反改，单次强制不够，必须改后重读。 */
  internal static bool NeedsHorizontalForce(bool nativeVisible,bool frozenVisible,int iteration){
   return nativeVisible!=frozenVisible&&iteration<3;
  }
  void ForceHorizontalVisible(bool visible){
   if(forcingHbar||!IsHandleCreated)return;
   forcingHbar=true;
   try{
    for(int i=0;NeedsHorizontalForce(NativeHorizontalVisible(),visible,i);i++)
     ShowScrollBar(Handle,0,visible);
   }finally{forcingHbar=false;}
  }
  /* 按下分隔条时捕获（DragSplitter.OnMouseDown 在首帧
     Apply 前调用）：冻结基线是拖前状态，不是首帧翻转后。 */
  internal void BeginHorizontalBarFreeze(){
   if(SuppressHorizontalBar){ForceHorizontalVisible(false);return;}
   if(hbarFreezeActive)return;
   hbarFrozenVisible=NativeHorizontalVisible();
   hbarFreezeActive=true;
  }
  /* 冻结维护决策（纯函数，Local40Tests 覆盖）。Sato 线索：
     向右拖（列表变宽、横条应消失）不闪，向左拖（列表
     变窄、横条应出现）闪——冻结隐藏与原生反复显示来回
     强制，客户区高随之振荡。修法单向锁存：冻结隐藏而
     判据已成立（列总宽>客户区宽）时采纳显示并锁存为
     冻结显示，拖动余程不再隐藏；判据不成立的原生误显
     才强制隐藏；冻结显示被原生藏掉则强制显示。横条在
     一次拖动中至多出现一次、绝不消失，松手按判据更新。 */
  internal static int HorizontalFreezeAction(bool frozenVisible,bool nativeVisible,bool needed){
   if(frozenVisible)return nativeVisible?0:2; /* 0 保持 2 强制显示 */
   if(needed)return 1; /* 1 锁存为显示 */
   return nativeVisible?3:0; /* 3 强制隐藏 */
  }
  /* 拖动消息路径调用：未捕获时兜底捕获（正常路径按下时
     已捕获），其后按锁存决策维护冻结态。 */
  void MaintainHorizontalFreeze(){
   /* local.41 抑制表：不分拖动与否，原生横条冒头当场压回
      （列宽 refit 的同步 WM_SIZE 内原生可能先翻转）。 */
   if(SuppressHorizontalBar){
    if(!forcingHbar&&NativeHorizontalVisible())ForceHorizontalVisible(false);
    return;
   }
   if(!DragSplitter.AnyDragging||forcingHbar)return;
   if(!hbarFreezeActive){BeginHorizontalBarFreeze();return;}
   int total=0;foreach(ColumnHeader column in Columns)total+=column.Width;
   int action=HorizontalFreezeAction(hbarFrozenVisible,NativeHorizontalVisible(),
    HorizontalBarNeeded(total,ClientSize.Width));
   if(action==1){hbarFrozenVisible=true;ForceHorizontalVisible(true);}
   else if(action==2)ForceHorizontalVisible(true);
   else if(action==3)ForceHorizontalVisible(false);
  }
  /* 松手/Esc/丢捕获（DragSplitter.EndDragNotifications 调用）：
     解冻，原生条按判据更新一次，覆盖条随 RefreshScrollBars。 */
  internal void EndHorizontalBarFreeze(){
   if(SuppressHorizontalBar){
    hbarFreezeActive=false;
    ForceHorizontalVisible(false);
    RefreshScrollBars();
    return;
   }
   if(!hbarFreezeActive)return;
   hbarFreezeActive=false;
   if(IsHandleCreated&&!IsDisposed){
    int total=0;foreach(ColumnHeader column in Columns)total+=column.Width;
    ForceHorizontalVisible(HorizontalBarNeeded(total,ClientSize.Width));
   }
   RefreshScrollBars();
  }
  void RefreshScrollBars(){
   if(DragSplitter.AnyDragging){scrollBarsDirty=true;return;}
   scrollBarsDirty=false;
   if(scrollBar!=null&&!scrollBar.IsDisposed)scrollBar.RefreshFromOwner();
   if(scrollBarH!=null&&!scrollBarH.IsDisposed)scrollBarH.RefreshFromOwner();
   if(scrollCorner!=null&&!scrollCorner.IsDisposed)scrollCorner.RefreshFromOwner();
  }
  void PaintScrollBars(IntPtr dc){
   if(scrollBar!=null)scrollBar.PaintOnOwner(dc);
   if(scrollBarH!=null)scrollBarH.PaintOnOwner(dc);
   if(scrollCorner!=null)scrollCorner.PaintOnOwner(dc);
   PaintRightEdgeStrip(dc);
  }
  /* local.53 Sato 截图：黑背景下搜索结果最后一列（封装）
     右侧一条竖细线、白背景看不到。列总宽=AvailableColumnWidth
     =客户区宽-1，列右缘与原生竖条之间留 1px 条带，加上
     原生竖条左缘的系统分隔线，暗色下成一条亮线（截图量
     测约 1px、亮度约 90，行底约 38、主题 Border 约 51，
     不是自绘边框）。原生绘制后把列右缘到竖条轨道内 3px
     的条带按列表底色（=轨道色）填掉，滑块居中不碰；
     列总宽离客户区右缘远（沟槽宽）时不填，沟槽照旧。 */
  internal static Rectangle RightEdgeStrip(int totalColumnWidth,int clientWidth,int height){
   if(height<=0||totalColumnWidth<0||clientWidth<=0)return Rectangle.Empty;
   if(clientWidth-totalColumnWidth>2)return Rectangle.Empty;
   int right=clientWidth+3;
   if(right<=totalColumnWidth)return Rectangle.Empty;
   return new Rectangle(totalColumnWidth,0,right-totalColumnWidth,height);
  }
  [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr window);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
  void PaintRightEdgeStrip(IntPtr dc){
   if(!IsHandleCreated||IsDisposed)return;
   int total=0;foreach(ColumnHeader column in Columns)total+=column.Width;
   var strip=RightEdgeStrip(total,ClientSize.Width,Height);
   if(strip.Width<=0||strip.Height<=0)return;
   bool release=dc==IntPtr.Zero;
   if(release)dc=GetWindowDC(Handle);
   if(dc==IntPtr.Zero)return;
   try{using(var graphics=Graphics.FromHdc(dc))
    using(var background=new SolidBrush(BackColor))
     graphics.FillRectangle(background,strip);}
   finally{if(release)ReleaseDC(Handle,dc);}
  }
  protected override void OnParentChanged(EventArgs e){base.OnParentChanged(e);RefreshScrollBars();}
  protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);RefreshScrollBars();}
  protected override void WndProc(ref Message message){
   // SelectedIndexChanged/MouseDown/ColumnClick handlers run inside
   // base.WndProc; contain any throw here (log + status bar) so it
   // never reaches AD's message loop as a crash dialog.
   try{WndProcCore(ref message);}
   catch(Exception error){UiGuard.Report("result list wndproc msg=0x"+message.Msg.ToString("X"),error);}
  }
  void WndProcCore(ref Message message){
   base.WndProc(ref message);
   /* local.39/40 横条冻结维护：尺寸/非客户区/表头通知/绘制
      后原生可能已改横条显隐，当场强制回冻结态，且必须在
      RefreshScrollBars/PaintScrollBars 读状态之前。 */
   if(message.Msg==5||message.Msg==0x85||message.Msg==0x4E||message.Msg==0xF)MaintainHorizontalFreeze();
   if(message.Msg==0x004E && message.LParam!=IntPtr.Zero) PaintHeaderGutter(ref message); // WM_NOTIFY
   if(message.Msg==0xF||message.Msg==0x85||message.Msg==5||message.Msg==0x114||message.Msg==0x115||message.Msg==0x20A||message.Msg==0x101||message.Msg==0x102F||message.Msg==0x1014||message.Msg==0x317)RefreshScrollBars();
   if(message.Msg==0xF||message.Msg==0x85||message.Msg==0x317)PaintScrollBars(message.Msg==0x317?message.WParam:IntPtr.Zero);
  }
  [StructLayout(LayoutKind.Sequential)]
  struct Notification {public IntPtr Sender,Id;public int Code;}
  [StructLayout(LayoutKind.Sequential)]
  struct CustomDraw {public Notification Header;public int Stage;public IntPtr Dc;}
  [StructLayout(LayoutKind.Sequential)]
  struct NativeRect {public int Left,Top,Right,Bottom;}
  [DllImport("user32.dll")]
  static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")]
  static extern bool GetClientRect(IntPtr window,out NativeRect rect);

  void PaintHeaderGutter(ref Message message){
   var notice=Marshal.PtrToStructure<Notification>(message.LParam);
   if(notice.Code!=-12 || notice.Sender!=SendMessage(message.HWnd,0x101F,IntPtr.Zero,IntPtr.Zero))return; // NM_CUSTOMDRAW from LVM_GETHEADER
   var draw=Marshal.PtrToStructure<CustomDraw>(message.LParam);
   if(draw.Stage==1){ // CDDS_PREPAINT: keep WinForms item drawing and request the final pass.
    message.Result=new IntPtr(message.Result.ToInt64()|0x10);
   }else if(draw.Stage==2 && draw.Dc!=IntPtr.Zero){
    NativeRect rect;
    if(!GetClientRect(notice.Sender,out rect) || rect.Bottom<=0)return;
    int left=0;
    foreach(ColumnHeader column in Columns)left+=column.Width;
    if(left>=rect.Right)return;
    /* local.16：表头右侧沟槽（列宽预留竖条的那段）与列表背景同色。
       原来填 Header 色，详情表背景是 Background，沟槽在滚动条上方
       露出一块淡色框（Sato 截图）；轨道只留箭头与滑块。 */
    using(var graphics=Graphics.FromHdc(draw.Dc))
    using(var background=new SolidBrush(BackColor))
    using(var border=new Pen(PanelTheme.RowLine)){
     graphics.FillRectangle(background,left,0,rect.Right-left,rect.Bottom);
     graphics.DrawLine(border,left,rect.Bottom-1,rect.Right-1,rect.Bottom-1);
    }
   }
  }
  protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);if(rowImages!=null&&!CustomHeaderDraw)rowImages.ImageSize=new Size(1,Math.Max(24,Font.Height+12));}
  protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e){
   if(CustomHeaderDraw)return; // 宿主自己的 DrawColumnHeader 处理器绘制
   try{
    if(e==null||e.Graphics==null||e.Header==null){
     DrawGuard.LogOnce("ResultList.DrawColumnHeader nulls="+DrawGuard.Nulls("args",e,"Graphics",e==null?null:e.Graphics,"Header",e==null?null:e.Header),new InvalidOperationException("DrawColumnHeader null argument"));
     return;
    }
    using(var brush=new SolidBrush(PanelTheme.Header))e.Graphics.FillRectangle(brush,e.Bounds);
    using(var pen=new Pen(PanelTheme.Border)){e.Graphics.DrawLine(pen,e.Bounds.Right-1,e.Bounds.Top,e.Bounds.Right-1,e.Bounds.Bottom);e.Graphics.DrawLine(pen,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);}
    SmoothText.Draw(e.Graphics,e.Header.Text??"",Font,new Rectangle(e.Bounds.X+8,e.Bounds.Y,Math.Max(0,e.Bounds.Width-12),e.Bounds.Height),PanelTheme.Faint,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   }catch(Exception error){DrawGuard.LogOnce("ResultList.DrawColumnHeader",error);}
  }
  protected override void OnDrawItem(DrawListViewItemEventArgs e){if(View!=View.Details)e.DrawDefault=true;}
  internal int AvailableColumnWidth {get{
   int border=BorderStyle==BorderStyle.Fixed3D?SystemInformation.Border3DSize.Width*2:BorderStyle==BorderStyle.FixedSingle?2:0;
   // Reserve the native vertical bar before items arrive: its late nonclient
   // layout does not reliably raise Resize in a docked AD panel.
   return Math.Max(0,Math.Min(ClientSize.Width,Width-border-SystemInformation.VerticalScrollBarWidth)-1);
  }}
  internal void ResetResultOrigin(){
   if(!IsHandleCreated||Items.Count==0)return;
   EnsureVisible(0);
   // Native virtual lists can retain a negative origin when a scrolled result
   // set shrinks. EnsureVisible does nothing when row zero is already inside
   // that offset viewport; rebuilding only that inconsistent handle clears it.
   if(TopItem==null||TopItem.Index!=0)RecreateHandle();
   Invalidate();
  }
  protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(IsHandleCreated)Invalidate();}
  protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){base.OnDrawSubItem(e); }
  protected override void Dispose(bool disposing){if(disposing){if(scrollBar!=null)scrollBar.Dispose();if(scrollBarH!=null)scrollBarH.Dispose();if(scrollCorner!=null)scrollCorner.Dispose();}base.Dispose(disposing);if(disposing)rowImages.Dispose();}
 }

 internal enum PanelButtonKind { Command, Primary, Filter, Navigation, Tool, Overlay, Link }
 /* 链接块指引图标：数据手册=文档，立创商城=外链箭头。 */
 internal enum PanelButtonGlyph { None, Datasheet, Shop }
 internal sealed class PanelButton : Control {
  PanelButtonKind kind;
  PanelButtonGlyph glyph;
  bool active,hover,pressed,busy;
  int busyAngle;
  readonly System.Windows.Forms.Timer busyTimer=new System.Windows.Forms.Timer{Interval=80};
  /* 获取中（local.18）：按钮原地转加载动画，不跳全屏获取页。 */
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public bool Busy {get{return busy;}set{if(busy==value)return;busy=value;if(busy)busyTimer.Start();else busyTimer.Stop();Invalidate();}}
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public PanelButtonGlyph Glyph {get{return glyph;}set{glyph=value;Invalidate();}}
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public PanelButtonKind Kind {get{return kind;}set{kind=value;Invalidate();}}
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public bool Active {get{return active;}set{active=value;Invalidate();}}
  public PanelButton(){busyTimer.Tick+=delegate{busyAngle=(busyAngle+30)%360;Invalidate();};SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.StandardClick,true);SetStyle(ControlStyles.StandardDoubleClick,false);TabStop=true;AccessibleRole=AccessibleRole.PushButton;Cursor=Cursors.Default;}
  internal static System.Drawing.Drawing2D.GraphicsPath RoundedPath(RectangleF bounds,float radius){
   var path=new System.Drawing.Drawing2D.GraphicsPath();
   float d=Math.Max(0,Math.Min(radius*2,Math.Min(bounds.Width,bounds.Height)));
   if(d<=0){path.AddRectangle(bounds);return path;}
   path.AddArc(bounds.Left,bounds.Top,d,d,180,90);
   path.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
   path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
   path.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);
   path.CloseFigure();return path;
  }
  protected override void OnPaint(PaintEventArgs e){
   bool nav=kind==PanelButtonKind.Navigation;
   /* 主按钮 = 强调色淡香槟黄底深字（深浅一致）；
      Overlay 是产品图上的半透明深灰箭头/计数。 */
   Color background=nav?PanelTheme.Background:PanelTheme.Surface;
   if(kind==PanelButtonKind.Primary)background=!Enabled?PanelTheme.Hover:pressed?PanelTheme.PrimaryPressed:hover?PanelTheme.PrimaryHover:PanelTheme.Primary;
   else if(kind==PanelButtonKind.Overlay)background=Color.FromArgb(hover||pressed?215:165,28,28,30);
   else if(kind==PanelButtonKind.Link)background=!Enabled?PanelTheme.Surface:hover||pressed?PanelTheme.LinkHover:PanelTheme.LinkBack;
   else if(active&&!nav)background=PanelTheme.Selection;
   else if(pressed)background=PanelTheme.Input;
   else if(hover&&Enabled)background=PanelTheme.Hover;
   else if(kind==PanelButtonKind.Command)background=PanelTheme.Header;
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   var rect=new RectangleF(0.5F,0.5F,Math.Max(0,Width-1),Math.Max(0,Height-1));
   using(var path=RoundedPath(rect,4F))
   using(var brush=new SolidBrush(background))e.Graphics.FillPath(brush,path);
   if(Width<12||Height<6)return;
   if(kind==PanelButtonKind.Command||kind==PanelButtonKind.Primary||kind==PanelButtonKind.Overlay||kind==PanelButtonKind.Link){
    using(var path=RoundedPath(rect,4F))
    using(var pen=new Pen(kind==PanelButtonKind.Overlay?Color.FromArgb(90,255,255,255):kind==PanelButtonKind.Primary?background:kind==PanelButtonKind.Link&&(hover||pressed)&&Enabled?PanelTheme.Focus:PanelTheme.Border))e.Graphics.DrawPath(pen,path);
   }
   Color foreground=!Enabled?PanelTheme.Faint:kind==PanelButtonKind.Primary?PanelTheme.OnPrimary:kind==PanelButtonKind.Overlay?Color.FromArgb(242,242,240):kind==PanelButtonKind.Link?PanelTheme.Focus:nav?(active?PanelTheme.Ink:PanelTheme.Muted):active?PanelTheme.Ink:kind==PanelButtonKind.Filter||kind==PanelButtonKind.Tool?PanelTheme.Muted:PanelTheme.Ink;
   /* local.45：文字区少内缩（-4,-1），64×26 的颜色行
      pick 文字区 56×24，「选择…」放得下不触发裁剪。 */
   var bounds=Rectangle.Inflate(ClientRectangle,-4,-1);
   if(busy){
    /* 旋转弧 + 获取中…，按钮保持强调色底。 */
    int d=Math.Min(16,Math.Max(10,Height-14));
    var arc=new Rectangle(Math.Max(6,Width/2-52),Math.Max(0,(Height-d)/2),d,d);
    using(var pen=new Pen(foreground,2F)){pen.StartCap=System.Drawing.Drawing2D.LineCap.Round;pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;e.Graphics.DrawArc(pen,arc,busyAngle,270);}
    bounds.X+=12;bounds.Width=Math.Max(0,bounds.Width-12);
    SmoothText.Draw(e.Graphics,"获取中…",Font,bounds,foreground,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    return;
   }
   if(glyph!=PanelButtonGlyph.None&&Width>56){
    DrawGlyph(e.Graphics,glyph,new Rectangle(12,(Height-16)/2,16,16),foreground);
    bounds.X+=14;bounds.Width=Math.Max(0,bounds.Width-14);
   }
   /* 页签选中粗体 + 强调下划线（只压文字宽），未选中 Muted。 */
   Font drawFont=Font;
   if(nav&&active)drawFont=new Font(Font.FontFamily,Font.Size,FontStyle.Bold);
   try{SmoothText.Draw(e.Graphics,Text,drawFont,bounds,foreground,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);}
   finally{if(drawFont!=Font)drawFont.Dispose();}
   if(active&&nav){
    int textWidth=Math.Min(Width-12,TextRenderer.MeasureText(Text,Font).Width+8);
    using(var brush=new SolidBrush(PanelTheme.Focus))e.Graphics.FillRectangle(brush,Math.Max(0,(Width-textWidth)/2),Math.Max(0,Height-2),textWidth,2);
   }
   if(Focused&&ShowFocusCues){
    using(var path=RoundedPath(new RectangleF(2.5F,2.5F,Math.Max(0,Width-5),Math.Max(0,Height-5)),4F))
    using(var pen=new Pen(PanelTheme.Focus)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;e.Graphics.DrawPath(pen,path);}
   }
  }
  /* 指引图标（1.5px 线性）：文档=矩形+折角+两行字；
     外链=方框+右上箭头。颜色跟随按钮前景（强调色）。 */
  static void DrawGlyph(Graphics graphics,PanelButtonGlyph glyph,Rectangle box,Color ink){
   using(var pen=new Pen(ink,1.5F)){
    pen.StartCap=System.Drawing.Drawing2D.LineCap.Round;pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    if(glyph==PanelButtonGlyph.Datasheet){
     int x=box.X+3,y=box.Y+1,w=box.Width-6,h=box.Height-2;
     graphics.DrawLines(pen,new[]{new Point(x,y),new Point(x+w-4,y),new Point(x+w,y+4),new Point(x+w,y+h),new Point(x,y+h),new Point(x,y)});
     graphics.DrawLines(pen,new[]{new Point(x+w-4,y),new Point(x+w-4,y+4),new Point(x+w,y+4)});
     graphics.DrawLine(pen,x+2,y+8,x+w-2,y+8);
     graphics.DrawLine(pen,x+2,y+11,x+w-4,y+11);
    }else{
     int x=box.X+1,y=box.Y+4,w=box.Width-5,h=box.Height-5;
     graphics.DrawLines(pen,new[]{new Point(x+w,y),new Point(x,y),new Point(x,y+h),new Point(x+w,y+h),new Point(x+w,y+4)});
     graphics.DrawLine(pen,box.X+7,box.Y+9,box.Right-1,box.Y+1);
     graphics.DrawLines(pen,new[]{new Point(box.Right-6,box.Y+1),new Point(box.Right-1,box.Y+1),new Point(box.Right-1,box.Y+6)});
    }
   }
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left&&Enabled){Focus();pressed=true;Invalidate();}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){pressed=false;base.OnLostFocus(e);Invalidate();}
  protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
  protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
  protected override bool IsInputKey(Keys keyData){Keys key=keyData&Keys.KeyCode;return key==Keys.Space||key==Keys.Enter||key==Keys.Left||key==Keys.Right||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){pressed=true;Invalidate();e.Handled=true;if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;pressed=false;OnClick(EventArgs.Empty);}}
   base.OnKeyDown(e);
  }
  protected override void OnKeyUp(KeyEventArgs e){if(e.KeyCode==Keys.Space&&pressed){pressed=false;Invalidate();if(Enabled)OnClick(EventArgs.Empty);e.Handled=true;}base.OnKeyUp(e);}
  protected override void OnClick(EventArgs e){if(Enabled&&!busy)base.OnClick(e);}
  protected override void Dispose(bool disposing){if(disposing)busyTimer.Dispose();base.Dispose(disposing);}
 }
 /* 筛选行/类型行右端的漏斗图标（24px 自绘）：有非默认筛选时
    漏斗走强调色并带圆点，平时弱文字色；点击打开工具栏菜单。 */
 internal sealed class FilterIconButton : Control {
  bool active,hover,pressed;
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public bool Active {get{return active;}set{if(active!=value){active=value;Invalidate();}}}
  public FilterIconButton(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.StandardClick,true);
   SetStyle(ControlStyles.StandardDoubleClick,false);
   TabStop=true;AccessibleRole=AccessibleRole.PushButton;AccessibleName="筛选与工具栏设置";
   Cursor=Cursors.Hand;Margin=Padding.Empty;
  }
  protected override void OnPaint(PaintEventArgs e){
   try{
    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    if(hover||pressed){
     using(var path=PanelButton.RoundedPath(new RectangleF(0.5F,0.5F,Math.Max(0,Width-1),Math.Max(0,Height-1)),4F))
     using(var brush=new SolidBrush(pressed?PanelTheme.Selection:PanelTheme.Hover))e.Graphics.FillPath(brush,path);
    }
    int cx=Width/2,cy=Height/2;
    Color ink=!Enabled?PanelTheme.Faint:active?PanelTheme.Focus:PanelTheme.Muted;
    using(var pen=new Pen(ink,1.6F))
    using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
     path.AddLine(cx-7,cy-6,cx+7,cy-6);
     path.AddLine(cx+7,cy-6,cx+2,cy+1);
     path.AddLine(cx+2,cy+1,cx+2,cy+7);
     path.AddLine(cx+2,cy+7,cx-2,cy+5);
     path.AddLine(cx-2,cy+5,cx-2,cy+1);
     path.AddLine(cx-2,cy+1,cx-7,cy-6);
     if(active)using(var fill=new SolidBrush(Color.FromArgb(70,ink)))e.Graphics.FillPath(fill,path);
     e.Graphics.DrawPath(pen,path);
    }
    if(active)using(var dot=new SolidBrush(PanelTheme.Focus))e.Graphics.FillEllipse(dot,Width-8,3,5,5);
    if(Focused&&ShowFocusCues)using(var pen=new Pen(PanelTheme.Focus)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;e.Graphics.DrawRectangle(pen,1,1,Math.Max(0,Width-3),Math.Max(0,Height-3));}
   }catch(Exception error){DrawGuard.LogOnce("FilterIconButton.Paint",error);}
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left&&Enabled){Focus();pressed=true;Invalidate();}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){pressed=false;base.OnLostFocus(e);Invalidate();}
  protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
  protected override bool IsInputKey(Keys keyData){Keys key=keyData&Keys.KeyCode;return key==Keys.Space||key==Keys.Enter||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){e.Handled=true;e.SuppressKeyPress=true;OnClick(EventArgs.Empty);}
   base.OnKeyDown(e);
  }
  protected override void OnClick(EventArgs e){if(Enabled)base.OnClick(e);}
 }

 /* 搜索框右端历史按钮（24px 自绘时钟）：与「正在搜索…」标签
    互斥占同一右端位置（local.34）；点击或搜索框按 ↓ 弹历史菜单。 */
 internal sealed class SearchHistoryButton : Control {
  bool hover,pressed;
  public SearchHistoryButton(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable|ControlStyles.StandardClick,true);
   SetStyle(ControlStyles.StandardDoubleClick,false);
   TabStop=true;AccessibleRole=AccessibleRole.PushButton;AccessibleName="搜索历史";
   Cursor=Cursors.Hand;Margin=Padding.Empty;BackColor=PanelTheme.Input;
  }
  protected override void OnPaint(PaintEventArgs e){
   try{
    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using(var fill=new SolidBrush(PanelTheme.Input))e.Graphics.FillRectangle(fill,ClientRectangle);
    if(hover||pressed){
     using(var path=PanelButton.RoundedPath(new RectangleF(0.5F,0.5F,Math.Max(0,Width-1),Math.Max(0,Height-1)),4F))
     using(var brush=new SolidBrush(pressed?PanelTheme.Selection:PanelTheme.Hover))e.Graphics.FillPath(brush,path);
    }
    int cx=Width/2,cy=Height/2;
    Color ink=!Enabled?PanelTheme.Faint:PanelTheme.Muted;
    using(var pen=new Pen(ink,1.6F)){
     pen.StartCap=System.Drawing.Drawing2D.LineCap.Round;pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
     e.Graphics.DrawEllipse(pen,cx-7,cy-7,14,14);
     e.Graphics.DrawLine(pen,cx,cy,cx,cy-4);
     e.Graphics.DrawLine(pen,cx,cy,cx+3,cy+2);
    }
    if(Focused&&ShowFocusCues)using(var pen=new Pen(PanelTheme.Focus)){pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;e.Graphics.DrawRectangle(pen,1,1,Math.Max(0,Width-3),Math.Max(0,Height-3));}
   }catch(Exception error){DrawGuard.LogOnce("SearchHistoryButton.Paint",error);}
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left&&Enabled){Focus();pressed=true;Invalidate();}base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){pressed=false;base.OnLostFocus(e);Invalidate();}
  protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
  protected override bool IsInputKey(Keys keyData){Keys key=keyData&Keys.KeyCode;return key==Keys.Space||key==Keys.Enter||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){e.Handled=true;e.SuppressKeyPress=true;OnClick(EventArgs.Empty);}
   base.OnKeyDown(e);
  }
  protected override void OnClick(EventArgs e){if(Enabled)base.OnClick(e);}
 }

 /* 工具栏右键菜单（类型行与在线筛选行共用）：「选择」子菜单
    8 类别勾选切换显示 + 「自定义工具栏…」打开完整排序页。
    生命周期与已验证的 moreMenu 同口径（local.14）：菜单实例按
    owner 持有复用、关闭时绝不 Dispose（只在 owner 销毁时释放），
    每次打开重建条目刷新勾选/主题；Click 只把动作排进 owner 的
    消息队列（QueueMenuAction），等 ToolStrip 点击/关闭收尾完成
    后再重排控件树或打开工具栏页。local.13 的「每次关闭 Timer
    后 Dispose + 动作单点依赖 Closed 链」会让菜单项点不了并抛
    Object reference not set，已废弃。 */
 internal sealed class ToolbarMenu {
  static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control,ToolbarMenu> byOwner=
   new System.Runtime.CompilerServices.ConditionalWeakTable<Control,ToolbarMenu>();
  readonly Control owner;
  readonly ContextMenuStrip menu;
  ToolbarMenu(Control owner){
   this.owner=owner;
   menu=new ContextMenuStrip{
    Renderer=new ToolStripProfessionalRenderer(new PanelMenuColors()){RoundedEdges=false},
    ShowCheckMargin=true,ShowImageMargin=false};
   owner.Disposed+=delegate{
    try{menu.Dispose();}catch(Exception){}
    byOwner.Remove(owner);
   };
  }
  void QueueMenuAction(Action action){
   if(action==null||owner.IsDisposed)return;
   try{
    owner.BeginInvoke(new Action(delegate{
     if(owner.IsDisposed)return;
     try{action();}
     catch(Exception error){UserLog.Write("Toolbar menu action",error);}
    }));
   }catch(InvalidOperationException error){UserLog.Write("Toolbar menu queue",error);}
  }
  void Rebuild(ToolbarLayout layout,Action<ToolbarLayout> changed,Action customize){
   /* 菜单关闭状态下重建条目：旧条目释放不影响框架收尾。 */
   var old=new List<ToolStripItem>();
   foreach(ToolStripItem item in menu.Items)old.Add(item);
   menu.Items.Clear();
   foreach(var item in old)try{item.Dispose();}catch(Exception){}
   menu.BackColor=PanelTheme.Surface;menu.ForeColor=PanelTheme.Ink;menu.Font=owner.Font;
   var select=new ToolStripMenuItem("选择"){ForeColor=PanelTheme.Ink,BackColor=PanelTheme.Surface};
   var current=ToolbarLayout.Effective(layout);
   foreach(string key in ToolbarLayout.AllKeys()){
    string captured=key;
    var item=new ToolStripMenuItem(ToolbarLayout.Label(key)){
     ForeColor=PanelTheme.Ink,BackColor=PanelTheme.Surface,
     Checked=current.IsVisible(key),CheckOnClick=false,ToolTipText=ToolbarLayout.Hint(key)};
    item.Click+=delegate{
     var next=current.ToggleVisibility(captured);
     QueueMenuAction(delegate{if(changed!=null)changed(next);});
    };
    select.DropDownItems.Add(item);
   }
   menu.Items.Add(select);
   menu.Items.Add(new ToolStripSeparator());
   var custom=new ToolStripMenuItem("自定义工具栏…"){ForeColor=PanelTheme.Ink,BackColor=PanelTheme.Surface};
   custom.Click+=delegate{QueueMenuAction(customize);};
   menu.Items.Add(custom);
  }
  public static ContextMenuStrip Show(Control owner,Point location,ToolbarLayout layout,Action<ToolbarLayout> changed,Action customize){
   if(owner==null||owner.IsDisposed)return null;
   ToolbarMenu holder;
   if(!byOwner.TryGetValue(owner,out holder)){
    holder=new ToolbarMenu(owner);
    byOwner.Add(owner,holder);
   }
   try{
    if(holder.menu.Visible)holder.menu.Close();
    holder.Rebuild(layout,changed,customize);
    holder.menu.Show(owner,location);
   }catch(Exception error){
    UserLog.Write("Toolbar menu show",error);
    return null;
   }
   return holder.menu;
  }
 }
 internal sealed class SourceTabs : UserControl {
  readonly PanelButton[] tabs=new PanelButton[3];
  readonly int[] displayOrder={0,2,1};
  readonly string[] titles={"在线库","已下载","本地库"},compactTitles={"在线库","已下载","本地库"};
  bool arranging;
  int selected;
  public event EventHandler SelectedIndexChanged;
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public int SelectedIndex {get{return selected;}set{if(value<0||value>=tabs.Length)throw new ArgumentOutOfRangeException("value");if(selected==value)return;selected=value;UpdateSelection();if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}}
  public int PreferredTabWidth {get{int total=0;for(int i=0;i<tabs.Length;i++)if(tabs[i]!=null)total+=TextRenderer.MeasureText(titles[i],tabs[i].Font).Width+24;return total;}}
  public int PreferredTabHeight {get{return Math.Max(32,tabs.Where(tab=>tab!=null).Select(tab=>tab.Font.Height+12).DefaultIfEmpty(32).Max());}}
  public SourceTabs(){
   AutoScaleMode=AutoScaleMode.None;TabStop=false;BackColor=PanelTheme.Surface;
   for(int index=0;index<tabs.Length;index++){
    int choice=index;var tab=new PanelButton{Text=titles[index],AccessibleName=titles[index],Kind=PanelButtonKind.Navigation,Margin=Padding.Empty,BackColor=PanelTheme.Surface,TabIndex=Array.IndexOf(displayOrder,index)};
    tab.Click+=(sender,args)=>SelectedIndex=choice;
    tab.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Left||args.KeyCode==Keys.Right){SelectedIndex=displayOrder[(Array.IndexOf(displayOrder,choice)+(args.KeyCode==Keys.Right?1:2))%3];tabs[SelectedIndex].Focus();args.Handled=true;}};
    tab.FontChanged+=(sender,args)=>{PerformLayout();if(Parent!=null)Parent.PerformLayout();};tabs[index]=tab;Controls.Add(tab);
   }
   UpdateSelection();
  }
  void UpdateSelection(){for(int i=0;i<tabs.Length;i++)if(tabs[i]!=null)tabs[i].Active=i==selected;}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(arranging||tabs==null||tabs.Any(tab=>tab==null))return;
   arranging=true;try{
    bool compact=PreferredTabWidth>ClientSize.Width;
    for(int i=0;i<tabs.Length;i++)tabs[i].Text=compact?compactTitles[i]:titles[i];
    int ideal=tabs.Sum(tab=>TextRenderer.MeasureText(tab.Text,tab.Font).Width+24),x=0;
    for(int position=0;position<displayOrder.Length;position++){
     int i=displayOrder[position];
     int width=ideal<=ClientSize.Width?TextRenderer.MeasureText(tabs[i].Text,tabs[i].Font).Width+24:ClientSize.Width/3;
     if(position==tabs.Length-1&&ideal>ClientSize.Width)width=ClientSize.Width-x;
     tabs[i].Bounds=new Rectangle(x,0,Math.Max(0,width),Math.Max(0,ClientSize.Height));x+=width;
    }
   }finally{arranging=false;}
  }
 }
 internal sealed class EmptyResultState : Control {
  public EmptyResultState(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);BackColor=PanelTheme.Input;TabStop=false;}
  protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(PanelTheme.Input);
   string[] lines=Text.Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries);
   string heading=lines.Length>0?lines[0]:"";
   string description=string.Join("\r\n",lines.Skip(1).ToArray());
   int line=Font.Height,icon=Math.Max(22,line+7),top=Math.Max(16,(Height-(icon+line*4+20))/2);
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var pen=new Pen(PanelTheme.Faint,1.5F)){int x=(Width-icon)/2;e.Graphics.DrawEllipse(pen,x,top,icon-7,icon-7);e.Graphics.DrawLine(pen,x+icon-9,top+icon-9,x+icon,top+icon);}
   var bounds=new Rectangle(18,top+icon+15,Math.Max(0,Width-36),line*2+4);
   using(var title=new Font(Font.FontFamily,10F,FontStyle.Regular))SmoothText.Draw(e.Graphics,heading,title,bounds,PanelTheme.Ink,TextFormatFlags.Top|TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
   bounds.Y+=line+10;bounds.Height=line*3+8;
   SmoothText.Draw(e.Graphics,description,Font,bounds,PanelTheme.Faint,TextFormatFlags.Top|TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
  }
 }

 /* local.49 搜索框框体：边框/放大镜在 Paint 自绘，
    原普通 Panel 无双缓冲且挂 rootHost、不在拖动
    RepaintRoot=layout 内，OnLayout 失效后擦除先到、
    重绘被预览拖动帧饿死，框线与放大镜整段消失
    （文本/历史按钮是子窗口故还在）。改双缓冲子类
    （擦除+绘制同缓冲上屏）+预览拖动帧末优先呈现
    （PreviewDragFrame 同步 Invalidate+Update）+
    OnLayout 只在 bounds 真变时失效，三层保拖动
    全程框线放大镜可见。 */
 internal sealed class SearchInputFrame : Panel {
  public SearchInputFrame(){
   SetStyle(ControlStyles.UserPaint
    |ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer
    |ControlStyles.ResizeRedraw,true);
   DoubleBuffered=true;
  }
 }

 public sealed class LibraryPanel : UserControl {
  const string OnlineSearchHint="制造商、型号或立创料号";
  const string OnlineSearchEmpty="搜索元件\r\n例如：TI、TP4057、C7473159";
  // 主题色改为运行时读取（原先是 static readonly，主题一改就全失效）。
  Color Ink {get{return PanelTheme.Ink;}}
  Color Muted {get{return PanelTheme.Muted;}}
  Color Accent {get{return PanelTheme.Selection;}}
  Color Surface {get{return PanelTheme.Surface;}}
  readonly string distribution;
  UserSettings settings;
  LibraryStore store;
  readonly TextBox query=new TextBox();
  readonly SourceTabs source=new SourceTabs();
  readonly ResultList list=new ResultList();
  readonly InlineModelResults modelResults=new InlineModelResults();
  readonly PanelPageHost pageHost=new PanelPageHost();
  readonly Panel rootHost=new Panel();
  bool candidateMode,usageNoticeShown;
  internal Func<string,CancellationToken,FetchResult> FetchOverride=null;
  readonly EmptyResultState empty=new EmptyResultState();
  readonly Label placeholder=new Label(),resultCount=new Label(),name=new Label(),description=new Label(),meta=new Label(),related=new Label(),location=new Label(),notice=new Label(),status=new Label(),pathHint=new Label();
  /* 正在搜索提示：搜索框最右侧，不遮挡结果（local.17）。 */
  readonly Label searching=new Label();
  /* local.34 搜索历史：右端 24px 按钮与 searching 互斥；菜单实例
     复用不 Dispose（同 moreMenu 口径，只在面板销毁时释放）。 */
  readonly SearchHistoryButton historyButton=new SearchHistoryButton();
  ContextMenuStrip historyMenu;
  readonly System.Windows.Forms.Timer documentTimer=new System.Windows.Forms.Timer{Interval=700};
  readonly PanelButton search=new PanelButton(),cancel=new PanelButton(),place=new PanelButton(),open=new PanelButton(),model=new PanelButton(),more=new PanelButton();
  /* local.29 放置后详情：修改符号/修改封装/放置完成；local.30 改 10 秒无操作自动关闭。 */
  internal const int PlacedCountdownSeconds=10;
  readonly PanelButton modifySymbol=new PanelButton(),modifyFootprint=new PanelButton(),placedDone=new PanelButton();
  readonly System.Windows.Forms.Timer placedTimer=new System.Windows.Forms.Timer{Interval=1000};
  bool placedMode;int placedCountdown;string placedCode="";
  readonly PanelButton[] filters={new PanelButton(),new PanelButton(),new PanelButton()};
  readonly FilterIconButton kindFilterIcon=new FilterIconButton();
  // 类型筛选按钮与工具栏类别的对应关系：下标即 filter 取值（0 全部 / 1 原理图 / 2 PCB 封装）。
  static readonly string[] KindKeys={ToolbarLayout.KindAll,ToolbarLayout.KindSymbol,ToolbarLayout.KindFootprint};
  ToolbarLayout toolbar=new ToolbarLayout();
  readonly SearchInputFrame inputFrame=new SearchInputFrame();
  readonly Panel resultsFrame=new Panel(),detail=new Panel(),actions=new Panel();
  Rectangle lastInputFrameBounds=Rectangle.Empty;
  readonly ProgressBar progress=new ProgressBar();
  readonly ToolTip tips=new ToolTip();
  readonly System.Windows.Forms.Timer debounce=new System.Windows.Forms.Timer();
  readonly System.Windows.Forms.Timer updateTimer=new System.Windows.Forms.Timer();
  /* local.42 设置内嵌主题/符号外观即时保存防抖：视觉即时
     应用，写盘合并 500ms，避免拖色/连改写盘风暴。 */
  readonly System.Windows.Forms.Timer themeSaveTimer=
   new System.Windows.Forms.Timer{Interval=500};
  readonly System.Windows.Forms.Timer appearanceSaveTimer=
   new System.Windows.Forms.Timer{Interval=500};
  UiTheme pendingThemeSave;
  SymbolAppearance pendingAppearanceSave;
  SettingsPage currentSettingsPage;
  readonly LinkLabel updateBanner=new LinkLabel();
  readonly UpdateState updateState=UpdateState.Load();
  CancellationTokenSource updateCancellation;
  WebsiteRelease availableUpdate;
  bool updateChecking;
  ContextMenuStrip moreMenu;
  ToolStripMenuItem refreshCommand,locateCommand,modelCommand,deleteCommand,selectAllCommand;
  readonly List<Font> ownedFonts=new List<Font>();
  readonly ImageList resultRowImages=new ImageList();
  Font resultSecondaryFont;
  LibraryRecord[] downloaded=new LibraryRecord[0],local=new LibraryRecord[0],online=new LibraryRecord[0],results=new LibraryRecord[0];
  LocalLibraryCatalog localCatalog;
  CancellationTokenSource cancellation,descriptionCancellation,filterCancellation,localScanCancellation;
  internal Func<string[],CancellationToken,Action<string>,string,bool,LocalIndexBuild> LocalScanOverride=null;
  string descriptionKey="";
  int descriptionVersion;
  bool loaded,busy,nativeBusy,started,uiReady,layingOut,selectionWarning;
  int filter,searchVersion;
  DateTime lastLocalScan=DateTime.MinValue;
  bool localScanWarning,selectionChanging,localScanning;
  readonly string[] sourceQueries={"","",""};
  int activeSource;
  bool restoringSource,onlineResultView;
  public event Action<LibraryRecord> PlaceRequested;
  internal Func<string,bool,CancellationToken,FetchResult> FetchOptionsOverride;
  internal Action<UserSettings> SaveSettingsOverride;
  readonly HostLibraryRefresh hostLibraryRefresh=new HostLibraryRefresh();
  internal Func<LibraryRecord,string,ProjectFiles> PreparePlacementOverride;
  internal Action RefreshLibrariesOverride;
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public Func<string,string> PlacementContext {get;set;}
  public event Action<LibraryRecord> OpenRequested;
  Font PanelFont(float size,FontStyle style){var value=new Font("Microsoft YaHei UI",size,style);ownedFonts.Add(value);return value;}
  /* local.27 不设 WS_EX_COMPOSITED（local.25 引入）：整树离屏合成
     延迟上屏，拖动变松手才完成布局；实时靠同步 Apply+Update。 */
  public LibraryPanel(string distributionRoot,UserSettings initialSettings=null){
   // SDK-bound adapters inline the release that originally built them.
   if(!string.IsNullOrWhiteSpace(distributionRoot)){
    var parent=Directory.GetParent(Path.GetFullPath(distributionRoot));
    if(parent!=null&&parent.Name.Equals("Libris",StringComparison.OrdinalIgnoreCase)){
     string current=Path.Combine(parent.FullName,ReleaseInfo.RuntimeFolder);
     if(!File.Exists(Path.Combine(current,"Release.psd1"))||!File.Exists(Path.Combine(current,"online","bin","easyeda2altium.exe")))throw new IOException("运行文件不完整，请重新运行安装程序。");
     distributionRoot=current;
    }
   }
   distribution=distributionRoot;UiGuard.StatusHandler=text=>{if(!IsDisposed&&!Disposing)SetStatus(text,true);};WebPreviewPane.UiDirectoryHint=Path.Combine(distribution,"ui");WebPreviewPane.AssemblyDirectoryHint=Path.Combine(distribution,"online","bin","webview2");UnifiedLibrary.Configure(Path.Combine(distribution,"online","bin","easyeda2altium.exe"));settings=initialSettings??UserSettings.Load();UnifiedLibrary.AutoAdoptEnabled=settings.AutoAdoptEdits;store=new LibraryStore(settings.LibraryRoot);modelResults.ConfigurePreview(Path.Combine(distribution,"online","bin","easyeda2altium.exe"),()=>Path.Combine(store.Root,"SourceCache"));modelResults.LocalFallbackProvider=LocalCandidate;modelResults.LocalStateProvider=LocalStateOf;modelResults.SetAppearance(settings.Appearance);modelResults.SetTheme(settings.Theme);
   // 主题必须在建控件之前生效：构造期写入的 BackColor/ForeColor 不会随后续切换自动更新。
   settings.Theme=UiTheme.Effective(settings.Theme);settings.Toolbar=ToolbarLayout.Effective(settings.Toolbar);settings.Layout=PanelLayout.Effective(settings.Layout);
   /* 字段初始化器里的控件（modelResults 等）是在主题生效前建的，颜色已按旧调色板写死；
      记下旧调色板，建完界面后 StyleTree 一次映射 + 修原生控件白底。 */
   var themeBefore=PanelTheme.Current;PanelTheme.Apply(ThemePalette.Derive(settings.Theme));
   AutoScaleMode=AutoScaleMode.None;Font=PanelFont(9F,FontStyle.Regular);ForeColor=Ink;BackColor=Surface;Dock=DockStyle.Fill;MinimumSize=Size.Empty;
   rootHost.BackColor=Surface;Controls.Add(rootHost);Controls.Add(pageHost);
   source.AccessibleName="元件来源";
   source.SelectedIndexChanged+=(sender,args)=>ChangeSource();
   ConfigureButton(more,"设置",PanelButtonKind.Tool);more.Click+=(sender,args)=>ShowMore();tips.SetToolTip(more,"符号外观、库目录、帮助与反馈");

   inputFrame.BackColor=PanelTheme.Input;
   inputFrame.Paint+=(sender,args)=>{
    args.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using(var path=PanelButton.RoundedPath(new RectangleF(0.5F,0.5F,Math.Max(0,inputFrame.Width-1),Math.Max(0,inputFrame.Height-1)),4F)){
     using(var brush=new SolidBrush(PanelTheme.Input))args.Graphics.FillPath(brush,path);
     using(var pen=new Pen(query.Focused?PanelTheme.Focus:PanelTheme.Border))args.Graphics.DrawPath(pen,path);
    }
    int diameter=Math.Max(9,Math.Min(13,query.Font.Height-2)),top=(inputFrame.Height-diameter)/2-1;
    using(var pen=new Pen(Muted)){args.Graphics.DrawEllipse(pen,9,top,diameter-3,diameter-3);args.Graphics.DrawLine(pen,9+diameter-4,top+diameter-4,9+diameter,top+diameter);}
   };
   query.BorderStyle=BorderStyle.None;query.BackColor=PanelTheme.Input;query.ForeColor=Ink;query.AccessibleName="元件搜索";
   query.Enter+=(sender,args)=>{UpdateInputHint();inputFrame.Invalidate();};query.Leave+=(sender,args)=>{UpdateInputHint();inputFrame.Invalidate();};
   query.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Enter){SearchRequested(false);args.SuppressKeyPress=true;}else if(args.KeyCode==Keys.Down){ShowSearchHistory();args.Handled=true;args.SuppressKeyPress=true;}};
   query.TextChanged+=(sender,args)=>{CancelFiltering();UpdateInputHint();if(restoringSource||busy||nativeBusy)return;SetCandidateMode(false);if(source.SelectedIndex==0){if(online.Length>0&&!query.Text.Trim().Equals(online[0].Code,StringComparison.OrdinalIgnoreCase)){online=new LibraryRecord[0];SetResults(online);empty.Text=OnlineSearchEmpty;}}else{debounce.Stop();debounce.Start();}};
   placeholder.BackColor=PanelTheme.Input;placeholder.ForeColor=Muted;placeholder.TextAlign=ContentAlignment.MiddleLeft;placeholder.AutoEllipsis=true;placeholder.Cursor=Cursors.IBeam;placeholder.Click+=(sender,args)=>query.Focus();
   searching.Text="正在搜索…";searching.BackColor=PanelTheme.Input;searching.ForeColor=PanelTheme.Focus;
   searching.TextAlign=ContentAlignment.MiddleRight;searching.AutoEllipsis=true;searching.Visible=false;
   searching.AccessibleName="正在搜索";
   historyButton.Click+=(sender,args)=>ShowSearchHistory();tips.SetToolTip(historyButton,"搜索历史（↓）");
   inputFrame.Controls.Add(query);inputFrame.Controls.Add(placeholder);inputFrame.Controls.Add(searching);inputFrame.Controls.Add(historyButton);
   ConfigureButton(search,"搜索",PanelButtonKind.Primary);search.Click+=(sender,args)=>SearchRequested(false);

   string[] kinds={"全部","原理图","PCB 封装"};
   for(int index=0;index<filters.Length;index++){int selected=index;ConfigureButton(filters[index],kinds[index],PanelButtonKind.Filter);filters[index].AccessibleName="筛选"+kinds[index];filters[index].Click+=(sender,args)=>{filter=selected;StyleFilters();FilterResults();};rootHost.Controls.Add(filters[index]);AttachToolbarMenu(filters[index]);}
   resultCount.ForeColor=Muted;resultCount.TextAlign=ContentAlignment.MiddleRight;resultCount.AutoEllipsis=true;
   kindFilterIcon.AccessibleName="类型筛选与工具栏设置";tips.SetToolTip(kindFilterIcon,"选择显示的筛选类别，或自定义工具栏");
   kindFilterIcon.Click+=(sender,args)=>ShowToolbarMenu(kindFilterIcon,new Point(0,kindFilterIcon.Height));
   rootHost.Controls.Add(kindFilterIcon);AttachToolbarMenu(resultCount);

   resultsFrame.BackColor=PanelTheme.Input;
   resultsFrame.Paint+=(sender,args)=>{using(var pen=new Pen(PanelTheme.Border))args.Graphics.DrawRectangle(pen,0,0,Math.Max(0,resultsFrame.Width-1),Math.Max(0,resultsFrame.Height-1));};
   list.View=View.Details;list.FullRowSelect=true;list.HideSelection=false;list.MultiSelect=true;list.VirtualMode=true;list.BorderStyle=BorderStyle.None;list.HeaderStyle=ColumnHeaderStyle.Nonclickable;list.AccessibleName="元件搜索结果";list.ShowItemToolTips=true;list.OwnerDraw=true;
   resultSecondaryFont=PanelFont(8.5F,FontStyle.Regular);resultRowImages.ImageSize=new Size(1,44);resultRowImages.Images.Add(new Bitmap(1,44));list.SmallImageList=resultRowImages;
   list.FontChanged+=(sender,args)=>{resultRowImages.ImageSize=new Size(1,44);};
   list.DrawItem+=(sender,args)=>{};list.DrawSubItem+=DrawResultCell;
   list.Columns.Add("名称",180);list.Columns.Add("类型",54);list.Columns.Add("编号",90);
   list.RetrieveVirtualItem+=(sender,args)=>{if(args.ItemIndex<0||args.ItemIndex>=results.Length){args.Item=new ListViewItem("");return;}var record=results[args.ItemIndex];args.Item=new ListViewItem(new[]{record.DisplayName,record.Kind=="Symbol"?"符号":"封装",record.Code});args.Item.ToolTipText=record.DisplayName+"\r\n"+record.ShortDescription+"\r\n"+record.Code+" · "+record.KindLabel+" · "+(record.PackageName??record.RelatedName);};
   list.Resize+=(sender,args)=>ResizeColumns();list.SelectedIndexChanged+=(sender,args)=>{if(selectionChanging)return;if(placedMode)ExitPlacedMode();ShowSelection();UpdateActions();var selected=SelectedRecord;if(!busy&&selected!=null&&selected.Package!=null)StartDescriptionFetch(selected,new LibraryStore(selected.LibraryRoot));else CancelDescriptionFetch();};
   list.MouseDoubleClick+=(sender,args)=>{if(!busy&&!nativeBusy&&ListHit.ItemAt(list,args.Location)!=null)RequestPlace();};
   list.MouseUp+=(sender,args)=>{if(args.Button!=MouseButtons.Right||busy||nativeBusy)return;var hit=ListHit.ItemAt(list,args.Location);if(hit==null)return;if(!hit.Selected){list.SelectedIndices.Clear();hit.Selected=true;}ShowComponentMenu(args.Location);};
   list.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Apps||(args.Shift&&args.KeyCode==Keys.F10)){ShowComponentMenu(new Point(12,28));args.SuppressKeyPress=true;}};
   list.KeyDown+=(sender,args)=>{if(args.Control&&args.KeyCode==Keys.A){SelectAllResults();args.SuppressKeyPress=true;}else if(args.KeyCode==Keys.Delete){DeleteSelectedCache();args.SuppressKeyPress=true;}else if(args.KeyCode==Keys.Enter){RequestPlace();args.SuppressKeyPress=true;}};
   empty.Text=OnlineSearchEmpty;
   resultsFrame.Controls.Add(list);resultsFrame.Controls.Add(empty);
   modelResults.Visible=false;resultsFrame.Controls.Add(modelResults);
   modelResults.RunningChanged+=running=>{if(IsDisposed||Disposing)return;searching.Visible=running&&source.SelectedIndex==0;if(source.SelectedIndex==0)SetStatus(running?"正在搜索…":"选择元件后放置",false);UpdateActions();PerformLayout();};
   modelResults.CandidateClicked+=candidate=>{if(placedMode){ExitPlacedMode();ClearPlacedSelection();UpdateActions();if(uiReady)PerformLayout();}};
   /* local.49 预览分隔每帧呈现后同步重绘搜索框
      边框/放大镜，不等被拖动帧饿死的 WM_PAINT。 */
   modelResults.PreviewDragFrame+=delegate{
    if(IsDisposed||!inputFrame.IsHandleCreated)return;
    inputFrame.Invalidate();inputFrame.Update();
   };
   modelResults.FetchRequested+=(candidate,kind)=>{if(placedMode){ExitPlacedMode();UpdateActions();}modelResults.SetPlacing(kind,true);if(!AcquireComponent(false,false,null,true,candidate.Code,kind))modelResults.SetPlacing(kind,false);};
   // 器件操作：「放置符号 / 放置封装」下载后放置对应种类。
   modelResults.DownloadRequested+=candidate=>{AcquireComponent(false,false,null,false,candidate.Code);};
   /* 查看符号/封装：已下载直接打开对应库视图，未下载先下载再打开
      （复用查看库逻辑 RequestOpenLibrary）。 */
   modelResults.ViewRequested+=(candidate,kind)=>{
    if(IsDisposed||Disposing||busy||nativeBusy)return;
    var record=downloaded.FirstOrDefault(row=>row.Kind==kind&&string.Equals(row.Code,candidate.Code,StringComparison.OrdinalIgnoreCase));
    if(record!=null){RequestOpenLibrary(record);return;}
    modelResults.SetPlacing("View"+kind,true);
    if(!AcquireComponent(false,false,null,false,candidate.Code,kind,kind))modelResults.SetPlacing("View"+kind,false);
   };
   /* Designator 编辑覆盖值持久化到 settings（按立创编号）。 */
   modelResults.DesignatorProvider=code=>{
    string value;
    return settings.Designators!=null&&settings.Designators.TryGetValue(code,out value)?value:null;
   };
   UnifiedLibrary.DesignatorOverrides=settings.Designators;
   modelResults.DesignatorChanged=(code,value)=>{
    if(settings.Designators==null)settings.Designators=new Dictionary<string,string>();
    if(string.IsNullOrEmpty(value))settings.Designators.Remove(code);else settings.Designators[code]=value;
    UnifiedLibrary.DesignatorOverrides=settings.Designators;
    try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
    catch(Exception error){UserLog.Write("Save designator",error);}
   };
   /* 当前 AD 文档种类探测：PlacementContext 按种类校验当前文档，
      成功即该页为当前页；对应放置按钮强调色。文档未入工程/
      未保存时探测失败，两按钮普通（放置本身也会先报错）。 */
   documentTimer.Tick+=(sender,args)=>{
    if(IsDisposed||Disposing||!Visible||!rootHost.Visible||!candidateMode||busy||nativeBusy||PlacementContext==null)return;
    string kind="";
    try{PlacementContext("Symbol");kind="SCH";}
    catch(Exception){try{PlacementContext("Footprint");kind="PCB";}catch(Exception){kind="";}}
    modelResults.SetDocumentKind(kind);
   };
   documentTimer.Start();
   modelResults.SetPanelLayout(settings.Layout);
   modelResults.LayoutChanged+=layout=>{
    if(IsDisposed||Disposing)return;
    settings.Layout=PanelLayout.Effective(layout);
    try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
    catch(Exception error){UserLog.Write("Save panel layout",error);}
   };
   modelResults.ToolbarLayoutRequested+=layout=>{if(!IsDisposed&&!Disposing)ApplyToolbar(layout,true);};
   modelResults.CustomToolbarRequested+=delegate{if(!IsDisposed&&!Disposing)ChooseToolbar(false);};
   modelResults.AlternativeSearchRequested+=code=>{
    if(IsDisposed||Disposing||string.IsNullOrEmpty(code))return;
    if(source.SelectedIndex!=0)source.SelectedIndex=0;
    SetCandidateMode(true);
    restoringSource=true;try{query.Text=code;}finally{restoringSource=false;}
    UpdateInputHint();
    modelResults.Search(code,1);
   };

   detail.BackColor=Surface;detail.Visible=false;
   detail.Paint+=(sender,args)=>{using(var pen=new Pen(PanelTheme.Border))args.Graphics.DrawLine(pen,0,0,detail.Width,0);};
   name.Font=PanelFont(10.5F,FontStyle.Bold);
   foreach(var label in new[]{name,description,meta,related,location,notice}){label.AutoEllipsis=true;label.TextAlign=ContentAlignment.MiddleLeft;label.Margin=Padding.Empty;detail.Controls.Add(label);}
   description.AutoEllipsis=false;description.TextAlign=ContentAlignment.TopLeft; /* local.29 描述换行显示不截断 */
   description.ForeColor=Muted;meta.ForeColor=Muted;location.ForeColor=PanelTheme.Faint;notice.ForeColor=PanelTheme.Warning;
   ConfigureButton(place,"放置符号",PanelButtonKind.Primary);place.Click+=(sender,args)=>{if(SelectedRecords.Length>1)DeleteSelectedCache();else RequestPlace();};
   ConfigureButton(open,"查看库",PanelButtonKind.Command);open.Click+=(sender,args)=>RequestOpenLibrary(SelectedRecord);
   ConfigureButton(model,"获取 3D",PanelButtonKind.Command);model.Click+=(sender,args)=>FetchModelForSelected();tips.SetToolTip(model,"按需下载并嵌入 STEP；完成后查看封装的 3D 显示。已有工程请更新库。");actions.Controls.Add(model);actions.Controls.Add(open);actions.Controls.Add(place);
   ConfigureButton(modifySymbol,"修改符号",PanelButtonKind.Command);modifySymbol.Click+=(sender,args)=>ModifyPlaced("Symbol");
   ConfigureButton(modifyFootprint,"修改封装",PanelButtonKind.Command);modifyFootprint.Click+=(sender,args)=>ModifyPlaced("Footprint");
   ConfigureButton(placedDone,"放置完成",PanelButtonKind.Primary);placedDone.Click+=(sender,args)=>ClosePlacedDetail();
   tips.SetToolTip(modifySymbol,"打开符号库修改，保存后下次放置自动采纳。");tips.SetToolTip(modifyFootprint,"打开封装库修改，保存后下次放置自动采纳。");tips.SetToolTip(placedDone,"立即关闭放置后详情；无操作 10 秒自动关闭。");
   actions.Controls.Add(modifySymbol);actions.Controls.Add(modifyFootprint);actions.Controls.Add(placedDone);
   placedTimer.Tick+=(sender,args)=>{if(!placedMode){placedTimer.Stop();return;}placedCountdown--;if(placedCountdown<=0)ClosePlacedDetail();else UpdatePlacedDoneText();};
   foreach(var control in new Control[]{detail,actions}){control.MouseEnter+=(sender,args)=>ResetPlacedCountdown();control.MouseMove+=(sender,args)=>ResetPlacedCountdown();}
   actions.Visible=false;

   status.ForeColor=Muted;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;
   pathHint.ForeColor=Muted;pathHint.AutoEllipsis=true;pathHint.TextAlign=ContentAlignment.MiddleLeft;pathHint.Font=PanelFont(8.5F,FontStyle.Regular);pathHint.ForeColor=PanelTheme.Faint;
   progress.Style=ProgressBarStyle.Marquee;progress.Visible=false;progress.BackColor=PanelTheme.Input;progress.ForeColor=PanelTheme.Focus;tips.BackColor=PanelTheme.Header;tips.ForeColor=Ink;
   ConfigureButton(cancel,"取消",PanelButtonKind.Tool);cancel.Visible=false;
   cancel.Click+=(sender,args)=>{if(source.SelectedIndex==2&&localCatalog!=null&&filterCancellation!=null){CancelFiltering();UpdateActions();SetStatus("已取消搜索，已有本地库保留。",false);return;}if(candidateMode)modelResults.CancelSearch();else if(cancellation!=null)cancellation.Cancel();else if(localScanCancellation!=null)localScanCancellation.Cancel();cancel.Enabled=false;SetStatus("正在取消…",false);};
   rootHost.Controls.AddRange(new Control[]{source,more,inputFrame,search,resultCount,kindFilterIcon,resultsFrame,detail,actions,status,pathHint,progress,cancel});
   pageHost.PageClosed+=RestoreRootControls;
   updateBanner.AutoEllipsis=true;updateBanner.LinkColor=Ink;updateBanner.ActiveLinkColor=Ink;updateBanner.VisitedLinkColor=Muted;updateBanner.DisabledLinkColor=PanelTheme.Faint;updateBanner.Visible=false;updateBanner.LinkClicked+=(sender,args)=>ShowAvailableUpdate();rootHost.Controls.Add(updateBanner);
   updateTimer.Interval=4000;updateTimer.Tick+=(sender,args)=>{updateTimer.Interval=60*60*1000;CheckWebsiteUpdate(false);};
   foreach(var control in new Control[]{query,source,list,search,more,cancel,place,open,name,meta,related,location,notice,status,pathHint})control.FontChanged+=(sender,args)=>{if(uiReady&&!layingOut)PerformLayout();};
   tips.SetToolTip(place,"放置所选元件；也可双击结果或按 Enter。");tips.SetToolTip(open,"在 AD 中打开元件库。");
   debounce.Interval=100;debounce.Tick+=(sender,args)=>{debounce.Stop();FilterResults();};
   themeSaveTimer.Tick+=(sender,args)=>{themeSaveTimer.Stop();
    if(pendingThemeSave!=null)ApplyTheme(pendingThemeSave,true);};
   appearanceSaveTimer.Tick+=(sender,args)=>{appearanceSaveTimer.Stop();
    if(pendingAppearanceSave!=null)SaveAppearance(pendingAppearanceSave);};
   PanelTheme.StyleTree(this,themeBefore);uiReady=true;ApplyToolbar(settings.Toolbar,false);SetStatus("正在读取元件库…",false);SetResults(new LibraryRecord[0]);UpdateStorageHint();UpdateInputHint();UpdateActions();PerformLayout();
  }
  static void ConfigureButton(PanelButton button,string text,PanelButtonKind kind){button.Text=text;button.AccessibleName=text;button.Kind=kind;button.Margin=Padding.Empty;}
  void ChangeSource(){
   debounce.Stop();CancelFiltering();sourceQueries[activeSource]=query.Text;
   if(activeSource==0){onlineResultView=candidateMode;if(modelResults.Running)modelResults.CancelSearch();}
   activeSource=source.SelectedIndex;SetCandidateMode(false);
   restoringSource=true;try{query.Text=sourceQueries[activeSource];}finally{restoringSource=false;}
   UpdateInputHint();UpdateStorageHint();
   if(activeSource==0&&onlineResultView&&modelResults.HasResults){SetCandidateMode(true);SetStatus("选择元件后放置",false);}
   else{var records=activeSource==0?online:activeSource==1?downloaded:local;SetResults(records.Where(record=>filter==0||record.Kind==(filter==1?"Symbol":"Footprint")).Take(500).ToArray());FilterResults();}
   UpdateActions();
   if(activeSource==2&&loaded&&!busy&&!localScanning&&LocalRoots.Length>0&&(DateTime.UtcNow-lastLocalScan).TotalMinutes>5)StartLocalScan(LocalRoots);
  }
  int CaptionWidth(Control control,int padding){return TextRenderer.MeasureText(control.Text,control.Font).Width+padding;}
  void UpdateInputHint(){bool onlineSource=source.SelectedIndex==0,needsFolder=source.SelectedIndex==2&&LocalRoots.Length==0&&local.Length==0;string hint=onlineSource?OnlineSearchHint:needsFolder?"选择本地库目录":"名称、型号或立创料号";if(placeholder.Text!=hint){placeholder.Text=hint;tips.SetToolTip(query,needsFolder?hint:"输入"+hint+"，按 Enter 搜索。");}placeholder.Visible=query.TextLength==0&&!query.Focused;placeholder.BringToFront();}
  void StyleFilters(){for(int i=0;i<filters.Length;i++)filters[i].Active=i==filter;}
 /* 按工具栏配置返回可见的类型筛选按钮，顺序跟随配置。 */
 PanelButton[] VisibleKindButtons(){
  var visible=toolbar.VisibleKeys(KindKeys);
  var buttons=new List<PanelButton>();
  foreach(string key in visible){int index=Array.IndexOf(KindKeys,key);if(index>=0&&index<filters.Length)buttons.Add(filters[index]);}
  return buttons.ToArray();
 }
  protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);if(uiReady&&!layingOut)PerformLayout();}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);if(rootHost!=null)rootHost.Bounds=ClientRectangle;if(pageHost!=null){pageHost.Bounds=ClientRectangle;if(pageHost.HasPage){pageHost.BringToFront();return;}}if(!uiReady||layingOut||IsDisposed)return;layingOut=true;
   try{
    int unit=Math.Max(Font.Height,query.Font.Height),gap=8,pad=12;
    int width=Math.Max(0,ClientSize.Width-pad*2),x=pad,y=pad;
    int controlHeight=Math.Max(32,unit+16);
    int moreWidth=Math.Max(52,CaptionWidth(more,18));
    int navHeight=Math.Max(source.PreferredTabHeight,controlHeight);
    source.Bounds=new Rectangle(x,y,Math.Max(0,Math.Min(source.PreferredTabWidth,width-moreWidth-gap)),navHeight);
    more.Bounds=new Rectangle(x+Math.Max(0,width-moreWidth),y,Math.Min(width,moreWidth),navHeight);y+=navHeight+gap;
    if(updateBanner.Visible){updateBanner.Bounds=new Rectangle(x,y,width,Math.Max(24,Font.Height+8));y+=updateBanner.Height+gap;}
    int searchWidth=Math.Max(64,CaptionWidth(search,26));
    inputFrame.Bounds=new Rectangle(x,y,Math.Max(0,width-searchWidth-gap),controlHeight);search.Bounds=new Rectangle(x+Math.Max(0,width-searchWidth),y,Math.Min(width,searchWidth),controlHeight);
    int inputLeft=Math.Max(28,query.Font.Height+14);
    int searchingWidth=searching.Visible?TextRenderer.MeasureText(searching.Text,searching.Font).Width+16:0;
    /* local.34 右端互斥：搜索中显示「正在搜索…」，否则 24px 历史按钮。 */
    historyButton.Visible=!searching.Visible;
    int trailingWidth=searching.Visible?searchingWidth:28;
    query.Bounds=new Rectangle(inputLeft,Math.Max(0,(controlHeight-query.PreferredHeight)/2),Math.Max(0,inputFrame.Width-inputLeft-gap-trailingWidth),query.PreferredHeight);
    placeholder.Bounds=new Rectangle(query.Left,1,query.Width,Math.Max(0,controlHeight-2));query.ForeColor=Ink;query.BackColor=PanelTheme.Input;
    searching.Bounds=new Rectangle(Math.Max(0,inputFrame.Width-searchingWidth-8),2,searchingWidth,Math.Max(0,controlHeight-4)); /* local.20 内缩不盖右边框，粗细一致 */
    searching.ForeColor=PanelTheme.Focus;searching.BackColor=PanelTheme.Input;
    historyButton.Bounds=new Rectangle(Math.Max(0,inputFrame.Width-28),2,24,Math.Max(0,controlHeight-4));
    if(searching.Visible)searching.BringToFront();else historyButton.BringToFront();
    y+=controlHeight+gap;
    int filterHeight=Math.Max(32,filters.Max(button=>button.Font.Height)+12),filterX=x;
    var kindButtons=VisibleKindButtons();
    int ideal=kindButtons.Sum(button=>CaptionWidth(button,20)),countWidth=TextRenderer.MeasureText(resultCount.Text,resultCount.Font).Width+8;
    int allowed=Math.Max(0,width-Math.Min(countWidth,Math.Max(48,width/4))-gap-24-gap);
    /* local.47：类型筛选按钮显隐只在变化时切换。原写法每次
       OnLayout 先全隐藏再显示可见按钮，拖动帧里布局一跑
       按钮就被藏掉、重绘 WM_PAINT 又被拖动帧饿死，筛选行
       （全部/原理图/PCB 封装/漏斗）有时整排消失、停手才回。 */
    foreach(var button in filters)
     if(button.Visible&&Array.IndexOf(kindButtons,button)<0)button.Visible=false;
    foreach(var button in kindButtons){if(!button.Visible)button.Visible=true;int w=ideal>allowed&&kindButtons.Length>0?allowed/kindButtons.Length:CaptionWidth(button,20);button.Bounds=new Rectangle(filterX,y,Math.Max(0,w),filterHeight);filterX+=w;}
    kindFilterIcon.Bounds=new Rectangle(filterX+gap,y+Math.Max(0,(filterHeight-24)/2),24,24);
    kindFilterIcon.Active=filter!=0||!toolbar.IsDefault();
    resultCount.Bounds=new Rectangle(filterX+gap+24+gap,y,Math.Max(0,x+width-filterX-gap-24-gap),filterHeight);y+=filterHeight+gap;

    bool selected=SelectedRecords.Length>0;detail.Visible=selected;actions.Visible=selected;
    int footerHeight=status.Font.Height+pathHint.Font.Height+gap*2+4;
    int actionHeight=selected?controlHeight+gap:0;
    int noticeHeight=selectionWarning?Math.Min(notice.Font.Height*4+8,TextRenderer.MeasureText(notice.Text,notice.Font,new Size(Math.Max(40,width-4),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+4):0;
    int descriptionHeight=selected?Math.Min(description.Font.Height*3,Math.Max(description.Font.Height,TextRenderer.MeasureText(description.Text,description.Font,new Size(Math.Max(40,width-4),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height)):0; /* local.32 描述换行上限3行，长描述不压垮结果/预览区 */
    int detailWanted=selected?name.Font.Height+descriptionHeight+meta.Font.Height+related.Font.Height+location.Font.Height+gap*6+(selectionWarning?noticeHeight+gap:0):0;
    int remaining=Math.Max(0,ClientSize.Height-pad-y-footerHeight-actionHeight);
    int detailHeight=selected?Math.Min(detailWanted,Math.Max(0,remaining-Math.Max(unit*4+gap*2,candidateMode?360:0))):0; /* local.32 候选模式结果区保底360，预览门槛340不被宿主详情吃掉 */
    int resultHeight=Math.Max(0,remaining-detailHeight-gap);
    resultsFrame.Bounds=new Rectangle(x,y,width,resultHeight);list.Bounds=new Rectangle(1,1,Math.Max(0,width-2),Math.Max(0,resultHeight-2));modelResults.Bounds=list.Bounds;
    int headerHeight=list.Font.Height+10;
    empty.Bounds=new Rectangle(1,headerHeight,Math.Max(0,width-2),Math.Max(0,resultHeight-headerHeight-1));empty.Visible=!candidateMode&&results.Length==0;if(candidateMode)modelResults.BringToFront();else empty.BringToFront();
    y+=resultHeight+gap;
    if(selected){
     detail.Bounds=new Rectangle(x,y,width,detailHeight);int rowY=gap;
     foreach(var label in new[]{name,notice,description,meta,related,location}){
      int h=label==notice?noticeHeight+gap:label==description?descriptionHeight+gap:label.Font.Height+gap;bool show=(label!=notice||selectionWarning)&&rowY+h<=detailHeight;
      label.Visible=show;if(show){label.Bounds=new Rectangle(2,rowY,Math.Max(0,width-4),h);rowY+=h;}
     }
     y+=detailHeight;actions.Bounds=new Rectangle(x,y,width,controlHeight);
     if(placedMode){
      int doneWidth=Math.Max(112,CaptionWidth(placedDone,30));
      int modifyWidth=Math.Max(0,(width-doneWidth-gap*2)/2);
      modifySymbol.Bounds=new Rectangle(0,0,modifyWidth,controlHeight);
      modifyFootprint.Bounds=new Rectangle(modifyWidth+gap,0,modifyWidth,controlHeight);
      placedDone.Bounds=new Rectangle(Math.Max(0,width-doneWidth),0,doneWidth,controlHeight);
     }else{
      int placeWidth=Math.Max(112,CaptionWidth(place,30)),openWidth=open.Visible?Math.Max(76,CaptionWidth(open,22)):0;
      int modelWidth=model.Visible?Math.Max(76,CaptionWidth(model,18)):0;placeWidth=Math.Min(placeWidth,Math.Max(0,width-openWidth-gap-modelWidth-(model.Visible?gap:0)));
      place.Bounds=new Rectangle(Math.Max(0,width-placeWidth),0,placeWidth,controlHeight);
      open.Bounds=new Rectangle(Math.Max(0,width-placeWidth-gap-openWidth),0,Math.Min(openWidth,width),controlHeight);model.Bounds=new Rectangle(Math.Max(0,open.Left-gap-modelWidth),0,modelWidth,controlHeight);
     }
     y+=actionHeight;
    }
    progress.Bounds=new Rectangle(x,y,width,3);y+=5;
    int cancelWidth=cancel.Visible?Math.Max(48,CaptionWidth(cancel,16)):0;
    status.Bounds=new Rectangle(x,y,Math.Max(0,width-cancelWidth),status.Font.Height+gap);
    cancel.Bounds=new Rectangle(x+Math.Max(0,width-cancelWidth),y,cancelWidth,status.Height);y+=status.Height;
    pathHint.Bounds=new Rectangle(x,y,width,pathHint.Font.Height+gap);
    ResizeColumns();
    /* local.49 只在 bounds 真变时失效搜索框：原无条件
       Invalidate 使任何布局级联都擦掉边框/放大镜等
       重绘，拖动期重绘被饿死整段消失。焦点/主题
       变化另有显式 Invalidate。 */
    if(inputFrame.Bounds!=lastInputFrameBounds){
     lastInputFrameBounds=inputFrame.Bounds;
     inputFrame.Invalidate();
    }
   }finally{layingOut=false;}
  }
  void DrawResultCell(object sender,DrawListViewSubItemEventArgs args){
   try{
   if(args==null||args.Graphics==null||args.Item==null||args.SubItem==null){
    DrawGuard.LogOnce("LibraryPanel.DrawResultCell nulls="+DrawGuard.Nulls("args",args,"Graphics",args==null?null:args.Graphics,"Item",args==null?null:args.Item,"SubItem",args==null?null:args.SubItem),new InvalidOperationException("DrawSubItem null argument"));
    return;
   }
   if(args.ItemIndex<0||args.ItemIndex>=results.Length)return;var record=results[args.ItemIndex];if(record==null)return;bool selected=list.SelectedIndices.Contains(args.ItemIndex);Color background=selected?PanelTheme.Selection:PanelTheme.Surface;args.Graphics.FillRectangle(DrawCache.Brush(background),args.Bounds);
   args.Graphics.DrawLine(DrawCache.Pen(PanelTheme.RowLine),args.Bounds.Left,args.Bounds.Bottom-1,args.Bounds.Right,args.Bounds.Bottom-1);
   int padding=8,top=args.Bounds.Top+4;var cell=new Rectangle(args.Bounds.Left+padding,top,Math.Max(0,args.Bounds.Width-padding*2),list.Font.Height+3);TextFormatFlags flags=TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;
   if(args.ColumnIndex==0){{var model=DrawCache.Model(list.Font);SmoothText.Draw(args.Graphics,record.DisplayName,model,cell,Ink,flags);cell.Y+=list.Font.Height+3;cell.Height=resultSecondaryFont.Height+3;SmoothText.Draw(args.Graphics,record.ShortDescription,resultSecondaryFont,cell,selected?Muted:PanelTheme.Faint,flags);}}
   else if(args.ColumnIndex==2){{var mono=DrawCache.Mono();SmoothText.Draw(args.Graphics,record.Code,mono,cell,selected?Ink:Muted,flags);cell.Y+=list.Font.Height+3;cell.Height=resultSecondaryFont.Height+3;SmoothText.Draw(args.Graphics,string.IsNullOrWhiteSpace(record.PackageName)?record.RelatedName:record.PackageName,resultSecondaryFont,cell,selected?Muted:PanelTheme.Faint,flags);}}
   else SmoothText.Draw(args.Graphics,record.Kind=="Symbol"?"符号":"封装",resultSecondaryFont,cell,selected?Ink:Muted,flags);
   if(args.ColumnIndex==0&&selected)args.Graphics.FillRectangle(DrawCache.Brush(PanelTheme.Focus),args.Bounds.Left,args.Bounds.Top,2,args.Bounds.Height);
   }catch(Exception error){DrawGuard.LogOnce("LibraryPanel.DrawResultCell",error);}
  }
  void ResizeColumns(){if(list.Columns.Count<3)return;list.Columns[2].Text=source.SelectedIndex==2?"来源库":"编号";int width=list.AvailableColumnWidth;int kind=Math.Min(TextRenderer.MeasureText("封装",list.Font).Width+18,width/4);int code=Math.Min(TextRenderer.MeasureText("C51933293",list.Font).Width+26,width/3);list.Columns[1].Width=kind;list.Columns[2].Width=code;list.Columns[0].Width=Math.Max(0,width-kind-code);}
  public LibraryRecord[] SelectedRecords {get{if(!list.IsHandleCreated)return new LibraryRecord[0];return list.SelectedIndices.Cast<int>().Where(index=>index>=0&&index<results.Length).Select(index=>results[index]).ToArray();}}
  public LibraryRecord SelectedRecord {get{if(!list.IsHandleCreated||list.SelectedIndices.Count!=1)return null;int index=list.SelectedIndices[0];return index>=0&&index<results.Length?results[index]:null;}}
  public string LibraryRoot {get{return store.Root;}}
  protected override void OnHandleCreated(EventArgs args){base.OnHandleCreated(args);if(started)return;started=true;ReloadLibraries();updateTimer.Start();Post(ShowFirstUseNotice);}
  protected override void OnVisibleChanged(EventArgs args){base.OnVisibleChanged(args);if(uiReady&&Visible&&IsHandleCreated)Post(ShowFirstUseNotice);}
  void ShowFirstUseNotice(){if(!Visible||usageNoticeShown||IsDisposed||Disposing)return;usageNoticeShown=true;if(settings.UsageNoticeVersion>=1)return;ShowUsageNotice(true);}
  void HideRootControls(){rootHost.Visible=false;}
  void RestoreRootControls(){if(pageHost.HasPage){HideRootControls();return;}rootHost.Visible=true;rootHost.BringToFront();ShowSelection();UpdateActions();PerformLayout();}
  void ShowPanelPage(string title,Control page,Action closed=null,bool allowBack=true){PanelTheme.StyleTree(page);pageHost.ShowPage(title,page,closed,allowBack);PanelTheme.StyleTree(pageHost);HideRootControls();}
  void ShowUsageNotice(bool firstUse){
   var page=new NoticePage("使用前请核对元件\r\n\r\n请根据器件数据手册核对引脚与焊盘编号、尺寸、极性，并检查原理图与 PCB 的连接。\r\n\r\n符号、封装和 3D 模型来自嘉立创 EDA / EasyEDA。在线数据转换可能存在差异，请确认后用于设计。\r\n\r\n确认后不再自动提示，可在设置的帮助页面重新查看。");
   page.Accepted+=()=>Post(delegate{if(firstUse){settings.UsageNoticeVersion=1;try{settings.Save();}catch(Exception error){settings.UsageNoticeVersion=0;UserLog.Write("Save usage acknowledgement",error);SetStatus("使用须知确认状态未保存，下次使用会再次提示。",true);}}pageHost.ClosePage();});
   ShowPanelPage("元件使用须知",page,firstUse?(Action)null:ShowMore,!firstUse);
  }
  public void ShowUserMessage(string heading,string message){
   var page=new NoticePage(message,"返回");
   page.Accepted+=()=>Post(()=>pageHost.ClosePage());
   ShowPanelPage(heading,page);
  }
  void SetCandidateMode(bool value){candidateMode=value;modelResults.Visible=value;list.Visible=!value;empty.Visible=!value&&results.Length==0;if(value){SetResults(new LibraryRecord[0]);modelResults.BringToFront();resultCount.Text="搜索结果";}if(uiReady)PerformLayout();}
  protected override void Dispose(bool disposing){if(disposing){CancelFiltering();if(localScanCancellation!=null)localScanCancellation.Cancel();if(cancellation!=null)cancellation.Cancel();if(descriptionCancellation!=null)descriptionCancellation.Cancel();if(updateCancellation!=null)updateCancellation.Cancel();updateTimer.Dispose();documentTimer.Dispose();placedTimer.Dispose();if(moreMenu!=null)moreMenu.Dispose();if(historyMenu!=null)historyMenu.Dispose();debounce.Dispose();tips.Dispose();resultRowImages.Dispose();}base.Dispose(disposing);if(disposing)foreach(var font in ownedFonts)font.Dispose();}
  void Post(Action action){if(IsDisposed||Disposing||!IsHandleCreated)return;try{BeginInvoke(new Action(delegate{if(!IsDisposed&&!Disposing)UiGuard.Run("panel post",action);}));}catch(InvalidOperationException){}}
  // Rewrite guard: if a Libris total (global or project) is open in AD
  // with unsaved changes, abort instead of rewriting it on disk. AD would
  // later save its older in-memory copy over the rebuilt total and the
  // just-added component would vanish (only-in-baseline), which used to
  // block every later Fetch. Saved documents are closed as before.
  bool BlockedByUnsavedLibrary(string action,string context=null,string project=null){
   string[] unsaved;
   try{unsaved=hostLibraryRefresh.CloseLibraryDocuments(context,project??CurrentProjectPath(),Path.Combine(store.Root,"Unified"));}
   catch(Exception error){UserLog.Write("Unsaved library check before "+action,error);return false;}
   if(unsaved==null||unsaved.Length==0)return false;
   string names=string.Join("、",unsaved.Select(path=>Path.GetFileName(path)).Distinct().ToArray());
   UserLog.Write("Blocked "+action+": unsaved library documents "+string.Join(";",unsaved));
   SetStatus(action+"已暂停：请先保存或关闭 "+names,true);
   ShowUserMessage(action+"已暂停",names+" 在 AD 中打开且有未保存修改。\r\n\r\n请先保存或关闭这些 Libris.SchLib / Libris.PcbLib 库文件，再重试。否则 AD 保存旧版会覆盖插件刚重建的总库，器件会消失。");
   return true;
  }
  void ReloadLibraries(){
   var current=store;string indexPath=settings.LocalIndex;busy=true;UpdateActions();
   bool unsavedTotal=false;
   try{unsavedTotal=hostLibraryRefresh.CloseLibraryDocuments(null,CurrentProjectPath(),Path.Combine(store.Root,"Unified"),false).Length>0;}
   catch(Exception error){UserLog.Write("Unsaved library check before reload",error);}
   ThreadPool.QueueUserWorkItem(delegate{
    var rows=new LibraryRecord[0];var indexed=new LocalIndexBuild{Records=new LibraryRecord[0]};string warning="";
    try{rows=current.LoadDownloaded();}catch(Exception error){UserLog.Write("Load downloaded",error);warning="无法读取元件目录，请检查目录权限。";}
    if(unsavedTotal){UserLog.Write("Load unified download library skipped: unsaved Libris total open");warning="Libris.SchLib/PcbLib 有未保存修改，总库未更新；保存或关闭后重新打开面板。";}
    else try{UnifiedLibrary.Ensure(current,CancellationToken.None,null);}catch(Exception error){UserLog.Write("Load unified download library",error);warning="下载总库未更新，请到设置中执行“采纳总库修改”或“修复已下载总库”，或导出反馈。";}
    try{indexed=AutomaticLocalIndex.Open(indexPath,Path.Combine(distribution,"online","bin","easyeda2altium.exe"));}catch(Exception error){UserLog.Write("Load local index",error);warning="本地库信息无法读取，请在设置中重新扫描。";}
    Post(delegate{downloaded=rows;local=indexed.Records;localCatalog=indexed.Catalog;modelResults.RefreshStatuses();loaded=true;busy=false;FilterResults();if(warning.Length>0)SetStatus(warning,true);UpdateActions();});
   });
  }
  void UpdateStorageHint(){pathHint.Text=source.SelectedIndex==2?(LocalRoots.Length==0?"本地库：未设置目录":"本地库  "+string.Join("; ",LocalRoots)):"保存位置  "+store.Root;tips.SetToolTip(pathHint,(source.SelectedIndex==2?string.Join("\r\n",LocalRoots):store.Root)+"\r\n在线元件放置时，配套库会同时保存到工程 Libraries\\Libris 下。");}
  public void SetStatus(string text,bool error){status.Text=text;status.ForeColor=error?PanelTheme.Error:Muted;tips.SetToolTip(status,text);}
  public void SetNativeBusy(bool value,string message){nativeBusy=value;SetStatus(message,false);if(!value&&message!=null&&message.StartsWith("放置结束"))EnterPlacedMode();UpdateActions();}
  void EnterPlacedMode(){
   var record=SelectedRecord;if(record==null)return;
   placedMode=true;placedCode=record.Code;placedCountdown=PlacedCountdownSeconds;UpdatePlacedDoneText();placedTimer.Stop();placedTimer.Start();
  }
  void UpdatePlacedDoneText(){placedDone.Text="放置完成（"+Math.Max(0,placedCountdown)+"）";placedDone.AccessibleName=placedDone.Text;}
  void ResetPlacedCountdown(){if(!placedMode||placedCountdown==PlacedCountdownSeconds)return;placedCountdown=PlacedCountdownSeconds;UpdatePlacedDoneText();placedTimer.Stop();placedTimer.Start();}
  void ExitPlacedMode(){placedMode=false;placedTimer.Stop();}
  void ClearPlacedSelection(){selectionChanging=true;try{if(list.IsHandleCreated)list.SelectedIndices.Clear();}finally{selectionChanging=false;}ShowSelection();}
  void ClosePlacedDetail(){if(!placedMode)return;ExitPlacedMode();ClearPlacedSelection();UpdateActions();if(uiReady)PerformLayout();}
  void ModifyPlaced(string kind){
   var record=results.Concat(downloaded).Concat(online).FirstOrDefault(row=>row.Kind==kind&&string.Equals(row.Code,placedCode,StringComparison.OrdinalIgnoreCase));
   /* local.34 与 ClosePlacedDetail 一致：先退放置模式、清旧选中
      详情并重排，再打开库修改，避免旧详情残留（record 已先取到，
      清选中不影响）。 */
   ExitPlacedMode();ClearPlacedSelection();UpdateActions();if(uiReady)PerformLayout();
   if(record!=null)RequestOpenLibrary(record);else SetStatus("未找到可修改的"+(kind=="Symbol"?"符号":"封装")+"库。",true);
  }
  void UpdateActions(){
   bool searching=source.SelectedIndex==0&&modelResults.Running;bool idle=loaded&&!busy&&!nativeBusy&&!searching;bool canSearch=loaded&&!busy&&!nativeBusy;query.Enabled=canSearch&&!(source.SelectedIndex==2&&LocalRoots.Length==0&&local.Length==0);source.Enabled=canSearch;search.Enabled=canSearch;historyButton.Enabled=canSearch;foreach(var button in filters)button.Enabled=canSearch;kindFilterIcon.Enabled=canSearch;list.Enabled=true;more.Enabled=idle;modelResults.ActionText=filter==2?"放置封装":"放置符号";
   var selected=SelectedRecords;bool batch=selected.Length>1&&selected.All(row=>row.Package!=null);var record=SelectedRecord;bool valid=record!=null&&string.IsNullOrEmpty(record.ValidationError);place.Enabled=idle&&(valid||batch);open.Visible=record!=null;open.Enabled=idle&&valid;model.Visible=record!=null&&record.Package!=null;model.Enabled=idle&&model.Visible&&record.Package.Model3dStatus!="unavailable";model.Text=record!=null&&record.Package!=null&&record.Package.Model3dStatus=="embedded"&&valid?"查看封装":"获取 3D";
   bool catalogSearching=source.SelectedIndex==2&&localCatalog!=null&&filterCancellation!=null;
   /* 搜索按钮文案固定「搜索」：本地库未选目录时点击仍是选目录，靠占位提示与 tooltip 说明，不换按钮含义。 */
   tips.SetToolTip(search,source.SelectedIndex==2&&LocalRoots.Length==0&&local.Length==0?"选择本地库目录":"搜索");progress.Visible=busy||nativeBusy||searching||catalogSearching||(localScanning&&source.SelectedIndex==2);cancel.Visible=(busy&&cancellation!=null)||searching||catalogSearching||(localScanning&&source.SelectedIndex==2);cancel.Enabled=cancel.Visible;
   modifySymbol.Visible=modifyFootprint.Visible=placedDone.Visible=placedMode;
   if(placedMode){place.Visible=open.Visible=model.Visible=false;modifySymbol.Enabled=modifyFootprint.Enabled=placedDone.Enabled=idle;}
   else{place.Visible=true;}
   place.Text=nativeBusy?"画布放置中…":batch?"删除所选元件（"+selected.Select(row=>row.Code).Distinct().Count()+"）":record==null?"放置":record.Kind=="Symbol"?"放置符号":"放置封装";search.AccessibleName=search.Text;place.AccessibleName=place.Text;UpdateInputHint();if(pageHost.Visible)HideRootControls();if(uiReady)PerformLayout();
  }
  void ShowSelection(){
   var record=SelectedRecord;selectionWarning=false;var selection=SelectedRecords;if(selection.Length>1){name.Text="已选 "+selection.Length+" 条记录 · "+selection.Select(row=>row.Code).Distinct().Count()+" 个编号";description.Text="Ctrl / Shift 多选；Ctrl+A 全选当前结果。";meta.Text=selection.All(row=>row.Package!=null)?"可批量删除所选编号的符号和封装缓存。":"选择一个元件后可查看或放置。";related.Text="";location.Text="";notice.Text="";foreach(var label in new[]{name,description,meta,related,location,notice})tips.SetToolTip(label,"");if(uiReady)PerformLayout();return;}
   if(record==null){name.Text="";description.Text="";meta.Text="";related.Text="";location.Text="";notice.Text="";foreach(var label in new[]{name,description,meta,related,location,notice})tips.SetToolTip(label,"");if(uiReady)PerformLayout();return;}
   name.Text=record.DisplayName;description.Text=record.ShortDescription;tips.SetToolTip(description,record.ShortDescription+(record.Package!=null&&!string.IsNullOrWhiteSpace(record.Package.DescriptionSource)?"\r\n来源："+record.Package.DescriptionSource:""));meta.Text=record.Code+"   ·   "+record.KindLabel+"   ·   "+(record.Package==null?"本地库":"已保存"+(record.Package.Model3dStatus=="embedded"?" · 含 3D":"")+(record.Package.Appearance==null?"":" · "+record.Package.Appearance.Label));related.Text=(record.Kind=="Symbol"?"封装  ":"符号  ")+record.DisplayRelatedName;location.Text=record.SourcePath??record.FilePath;
   tips.SetToolTip(name,record.DisplayName);tips.SetToolTip(meta,meta.Text);tips.SetToolTip(location,(record.SourcePath??record.FilePath)+(record.SourcePath!=null&&record.SourcePath!=record.FilePath?"\r\n缓存库："+record.FilePath:""));tips.SetToolTip(related,related.Text);
   string warning=record.ValidationError??"";
   if(record.Package!=null&&!LibraryStore.CanReuseAcquisition(record.Package))warning+=" 请重新获取此元件，以使用最新的封装转换规则。";
   if(record.Package!=null&&!string.IsNullOrWhiteSpace(record.Package.Warning))warning+=" "+record.Package.Warning;
   if(record.Package!=null&&record.Package.PinGeometryVersion!="svg-line-1")warning+=" 旧版库可能存在引脚过长，请右键元件重新下载。";notice.Text=warning.Trim();selectionWarning=notice.Text.Length>0;tips.SetToolTip(notice,notice.Text);if(uiReady)PerformLayout();
  }
  void SetResults(LibraryRecord[] rows){CancelDescriptionFetch();selectionChanging=true;list.BeginUpdate();try{if(list.IsHandleCreated)list.SelectedIndices.Clear();list.VirtualListSize=0;results=rows;list.VirtualListSize=rows.Length;}finally{list.EndUpdate();selectionChanging=false;}if(list.IsHandleCreated){list.ResetResultOrigin();list.Invalidate();}list.Visible=!candidateMode;empty.Visible=!candidateMode&&rows.Length==0;resultCount.Text=rows.Length+" 项";ShowSelection();UpdateActions();}
  void FilterResults(){
   if(candidateMode&&source.SelectedIndex==0){modelResults.ActionText=filter==2?"放置封装":"放置符号";modelResults.BringToFront();return;}
   if(!loaded||busy||nativeBusy)return;debounce.Stop();CancelFiltering();int version=searchVersion;string text=query.Text.Trim();int selectedSource=source.SelectedIndex;int kind=filter;var rows=selectedSource==0?online:selectedSource==1?downloaded:local;
   var operation=new CancellationTokenSource();var token=operation.Token;filterCancellation=operation;
   var catalog=selectedSource==2?localCatalog:null;UpdateActions();
   ThreadPool.QueueUserWorkItem(delegate{
    try{var matches=catalog==null?LibraryRecordSearch.Find(rows,text,kind,selectedSource==0,token):text.Length==0&&kind==0?new LibrarySearchMatch{Records=rows.Take(500).ToArray(),Total=catalog.Count}:catalog.Search(text,kind,token);var visible=matches.Records;
    Post(delegate{if(version!=searchVersion||busy||nativeBusy)return;SetResults(visible);resultCount.Text=matches.Total>500?"前 500 / "+matches.Total:matches.Total+" 项";
     if(visible.Length==0){empty.Text=selectedSource==0?OnlineSearchEmpty:selectedSource==1?(downloaded.Length==0?"还没有下载的元件\r\n在“在线库”中下载后，可在此离线查找":"没有匹配的元件\r\n请调整关键词或切换分类"):(local.Length==0?(LocalRoots.Length==0?"选择本地库文件夹\r\n自动扫描符号、封装和集成库，包含子目录":"未找到可用元件\r\n支持 SchLib、PcbLib、IntLib，可在“设置”重新选择目录"):"没有匹配结果，请调整关键词或分类");}
     if(selectedSource==2&&localScanWarning)SetStatus("找到 "+matches.Total+" 个元件；部分库未读取，可从“设置”导出反馈查看详情。",true);else SetStatus(selectedSource==0?(online.Length==0?"就绪":"已保存符号和封装；放置前请核对外形与引脚。"):"找到 "+matches.Total+" 条记录；选择后可查看或放置。",false);
    });
    }catch(OperationCanceledException){}catch(Exception error){UserLog.Write("Filter library records",error);Post(delegate{if(version==searchVersion)SetStatus(error.Message,true);});}finally{Post(delegate{if(filterCancellation==operation)filterCancellation=null;operation.Dispose();UpdateActions();});}
   });
  }
  void CancelFiltering(){Interlocked.Increment(ref searchVersion);if(filterCancellation!=null){filterCancellation.Cancel();filterCancellation=null;if(uiReady&&!IsDisposed&&!Disposing)UpdateActions();}}
  void SearchRequested(bool refresh,bool include3d=false,SymbolAppearance selectedAppearance=null){
   if(!loaded||busy||nativeBusy)return;if(source.SelectedIndex!=0){if(source.SelectedIndex==2&&LocalRoots.Length==0&&local.Length==0)ChooseLocalLibraryFolder();else FilterResults();return;}
   if(refresh||include3d||selectedAppearance!=null){AcquireComponent(refresh,include3d,selectedAppearance);return;}
   // Exact C codes go through the same online candidate search as model
   // names (one row, detail + preview on selection), even when already
   // downloaded; InlineModelResults merges the local pair as an offline
   // fallback row when online search fails or finds nothing.
   string validated;
   try{validated=ModelSearchClient.ValidateQuery(query.Text);}catch(Exception error){SetStatus(error.Message,true);query.Focus();return;}
   /* local.34 只记在线源显式提交且校验通过的搜索；保存失败只记
      日志，不阻断本次搜索。替代料/获取等程序化搜索不走这里。 */
   RecordSearchHistory(validated);
   SetCandidateMode(true);modelResults.Search(validated);
  }
  void RecordSearchHistory(string validated){
   settings.SearchHistory=UserSettings.AddSearchHistory(settings.SearchHistory,validated);
   try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
   catch(Exception error){UserLog.Write("Save search history",error);}
  }
  /* 历史菜单：复用 ContextMenuStrip（关闭不 Dispose，同 moreMenu），
     每次打开重建条目刷主题/历史；锚 inputFrame 左下、宽与搜索框
     对齐；最近在前，底部清除。条目点击经 QueueMenuAction 等菜单
     收尾后再切源/填词/搜索。 */
  void ShowSearchHistory(){
   if(IsDisposed||Disposing||!loaded||busy||nativeBusy)return;
   if(historyMenu==null||historyMenu.IsDisposed)
    historyMenu=new ContextMenuStrip{Renderer=new ToolStripProfessionalRenderer(new PanelMenuColors()){RoundedEdges=false},ShowImageMargin=false,ShowCheckMargin=false};
   if(historyMenu.Visible)historyMenu.Close();
   var old=new List<ToolStripItem>();
   foreach(ToolStripItem item in historyMenu.Items)old.Add(item);
   historyMenu.Items.Clear();
   foreach(var item in old)try{item.Dispose();}catch(Exception){}
   historyMenu.BackColor=Surface;historyMenu.ForeColor=Ink;historyMenu.Font=Font;
   var entries=UserSettings.NormalizeSearchHistory(settings.SearchHistory);
   if(entries.Length==0){
    historyMenu.Items.Add(new ToolStripMenuItem("暂无搜索历史"){ForeColor=Muted,BackColor=Surface,Enabled=false});
   }else{
    foreach(string entry in entries){
     string captured=entry;
     var item=new ToolStripMenuItem(captured.Replace("&","&&")){ForeColor=Ink,BackColor=Surface,ToolTipText=captured};
     item.Click+=(sender,args)=>QueueMenuAction(delegate{ApplySearchHistory(captured);});
     historyMenu.Items.Add(item);
    }
   }
   historyMenu.Items.Add(new ToolStripSeparator());
   var clear=new ToolStripMenuItem("清除搜索历史"){ForeColor=Ink,BackColor=Surface,Enabled=entries.Length>0};
   clear.Click+=(sender,args)=>QueueMenuAction(ClearSearchHistory);
   historyMenu.Items.Add(clear);
   historyMenu.MinimumSize=new Size(Math.Max(0,inputFrame.Width),0);
   historyMenu.Show(inputFrame,new Point(0,inputFrame.Height));
  }
  void ApplySearchHistory(string entry){
   if(source.SelectedIndex!=0)source.SelectedIndex=0;
   restoringSource=true;try{query.Text=entry;}finally{restoringSource=false;}
   UpdateInputHint();query.Focus();query.SelectAll();
   SearchRequested(false);
  }
  void ClearSearchHistory(){
   settings.SearchHistory=new string[0];
   try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
   catch(Exception error){UserLog.Write("Clear search history",error);}
   query.Focus();
  }
  ModelCandidate LocalCandidate(string code){
   var pair=downloaded.FirstOrDefault(record=>record.Package!=null&&string.Equals(record.Code,code,StringComparison.OrdinalIgnoreCase));
   if(pair==null)return null;
   var package=pair.Package;
   return new ModelCandidate{Code=code,Model=!string.IsNullOrEmpty(package.ManufacturerPart)?package.ManufacturerPart:package.SymbolName,Package=package.PackageName,Description=package.Description,Highlight="本机已下载",HasLibrary=true};
  }
  bool AcquireComponent(bool refresh,bool include3d=false,SymbolAppearance selectedAppearance=null,bool placeAfter=false,string selectedCode=null,string placementKindOverride=null,string viewKindOverride=null){
   if(placedMode){ExitPlacedMode();UpdateActions();} /* local.32 所有获取/放置/查看入口统一退出放置模式，倒计时不清选中 */
   if(!loaded||busy||nativeBusy)return false;
   string code;string placementKind=placementKindOverride=="Footprint"||placementKindOverride=="Symbol"?placementKindOverride:filter==2?"Footprint":"Symbol";string expectedContext=null;
   if(placeAfter&&PlacementContext!=null){try{expectedContext=PlacementContext(placementKind);}catch(Exception error){ShowUserMessage("放置元件",error.Message);return false;}}
   try{code=LibraryStore.Normalize(selectedCode??query.Text);}catch(Exception error){SetStatus(error.Message,true);query.Focus();return false;}
   if(BlockedByUnsavedLibrary("获取元件"))return false;
   CancelDescriptionFetch();CancelFiltering();busy=true;online=new LibraryRecord[0];if(!candidateMode)SetResults(new LibraryRecord[0]);empty.Text="正在获取 "+code+"\r\n正在生成符号和封装"; /* 在线放置保留候选详情页，按钮转动画，不跳全屏获取页（local.18）。 */cancellation=new CancellationTokenSource();var operation=cancellation;var currentStore=store;var currentStyle=SymbolAppearance.Effective(selectedAppearance??settings.Appearance);bool request3d=include3d||settings.Download3dByDefault;var previousDownloads=downloaded;UpdateActions();SetStatus("正在检查本机元件…",false);
   ThreadPool.QueueUserWorkItem(delegate{
    try{
     var fetched=FetchOptionsOverride!=null?FetchOptionsOverride(code,request3d,operation.Token):FetchOverride==null?currentStore.Fetch(code,Path.Combine(distribution,"online","bin","easyeda2altium.exe"),refresh,operation.Token,message=>Post(delegate{if(cancellation==operation)SetStatus(message,false);}),currentStyle,request3d):FetchOverride(code,operation.Token);var saved=previousDownloads.Where(record=>record.Code!=code).Concat(fetched.Records).OrderBy(record=>record.Code).ThenBy(record=>record.Kind).ToArray();
     Post(delegate{bool shouldPlace=placeAfter&&!operation.IsCancellationRequested;online=fetched.Records;downloaded=saved;modelResults.RefreshStatuses();busy=false;cancellation=null;operation.Dispose();modelResults.SetPlacing(null,false);SetResults(online.Where(record=>filter==0||record.Kind==(filter==1?"Symbol":"Footprint")).ToArray());int index=Array.FindIndex(results,row=>row.Kind==placementKind);if(index<0&&results.Length>0)index=0;if(index>=0)list.SelectedIndices.Add(index);SetStatus(include3d?(fetched.Records[0].Package.Model3dStatus=="embedded"?"3D 模型已保存，可打开封装查看。":"该元件暂无可用 3D 模型，符号与封装仍可使用。"):"元件已就绪。",false);UpdateActions();StartDescriptionFetch(fetched.Records[0],currentStore,refresh);if(viewKindOverride!=null&&!operation.IsCancellationRequested){var viewRecord=fetched.Records.FirstOrDefault(row=>row.Kind==viewKindOverride);if(viewRecord!=null)RequestOpenLibrary(viewRecord);}if(shouldPlace){try{if(PlacementContext!=null&&!string.Equals(expectedContext,PlacementContext(placementKind),StringComparison.Ordinal)){ShowUserMessage("请重新选择放置位置","当前文档或工程已改变。元件已下载，请激活目标文档后重新放置。");return;}RequestPlace();}catch(Exception error){ShowUserMessage("放置元件",error.Message);}}});
    }catch(OperationCanceledException){Post(delegate{busy=false;cancellation=null;operation.Dispose();modelResults.SetPlacing(null,false);empty.Text="已取消获取\r\n输入新的编号即可重试";SetStatus("已取消。已有库文件保持可用。",false);UpdateActions();});}
    catch(Exception error){UserLog.Write("Fetch "+code,error);Post(delegate{busy=false;cancellation=null;operation.Dispose();modelResults.SetPlacing(null,false);empty.Text="暂时无法获取元件\r\n请核对立创料号和网络连接，或从“设置”导出反馈";SetStatus(error.Message,true);UpdateActions();});}
   });
   return true;
  }
  void CancelDescriptionFetch(){descriptionVersion++;if(descriptionCancellation!=null)descriptionCancellation.Cancel();descriptionCancellation=null;descriptionKey="";}
  void StartDescriptionFetch(LibraryRecord record,LibraryStore target,bool refresh=false){
   refresh=refresh||(record.Package!=null&&record.Package.DescriptionRefreshRequired);
   // Selection moved to a component that needs no fetch: the previous
   // component's pending description must not land on the detail pane.
   if(record.Package==null||(!refresh&&record.Package.DescriptionVersion=="product-cn-1")){CancelDescriptionFetch();return;}
   string key=record.LibraryRoot+"|"+record.Code+"|"+record.Package.RelativeFolder+(refresh?"|refresh":"");if(descriptionCancellation!=null&&!descriptionCancellation.IsCancellationRequested&&descriptionKey==key)return;
   CancelDescriptionFetch();
   var operation=new CancellationTokenSource();descriptionCancellation=operation;descriptionKey=key;int version=++descriptionVersion;string code=record.Code;
   ThreadPool.QueueUserWorkItem(delegate{
    try{var updated=target.EnrichDescription(record,Path.Combine(distribution,"online","bin","easyeda2altium.exe"),operation.Token,refresh);Post(delegate{
      if(descriptionCancellation!=operation||version!=descriptionVersion||updated==null)return;
      foreach(var row in online.Concat(downloaded).Concat(results).Distinct())if(row.Code==updated.Code&&row.Package!=null&&row.Package.RelativeFolder==updated.RelativeFolder){row.Description=updated.Description;row.Package=updated;}
      list.Invalidate();
      var selected=SelectedRecord;if(selected!=null&&string.Equals(selected.Code,code,StringComparison.OrdinalIgnoreCase))ShowSelection();
     });}
    catch(OperationCanceledException){}catch(Exception error){UserLog.Write("Description enrichment",error);}
    finally{Post(delegate{if(descriptionCancellation==operation){descriptionCancellation=null;descriptionKey="";}operation.Dispose();});}
   });
  }
  void RequestPlace(){
   if(placedMode){ExitPlacedMode();UpdateActions();}
   if(busy||nativeBusy)return;var record=SelectedRecord;if(record==null||PlaceRequested==null)return;
   if(!string.IsNullOrWhiteSpace(record.ValidationError)){ShowUserMessage("请重新获取此元件",record.ValidationError);return;}
   bool preparedHost=PreparePlacementOverride!=null||RefreshLibrariesOverride!=null||(UnifiedLibrary.Enabled&&HostLibraryRefresh.Available);
   if(record.Package==null||PlacementContext==null||!preparedHost){PlaceRequested(record);return;}
   string context,project;
   try{context=PlacementContext(record.Kind);project=HostLibraryRefresh.ProjectPath(context,record.Kind);}catch(Exception error){ShowUserMessage("放置元件",error.Message);return;}
   // Close the LibrarySearch library documents first (UI thread) so AD
   // does not pop Reload/Save dialogs and jump to the library views when
   // placement rewrites those files on disk. Only LibrarySearch library
   // documents are closed; schematic/PCB documents are untouched.
   if(BlockedByUnsavedLibrary("放置元件",context,project))return;
   busy=true;UpdateActions();SetStatus("正在准备工程总库…",false);var prepare=PreparePlacementOverride;
   ThreadPool.QueueUserWorkItem(delegate{
    ProjectFiles files=null;Exception failure=null;try{files=prepare==null?LibraryStore.CopyToProject(record,project):prepare(record,project);}catch(Exception error){failure=error;}
    Post(delegate{
     try{
      if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
      if(!string.Equals(context,PlacementContext(record.Kind),StringComparison.Ordinal)||SelectedRecord!=record){SetStatus("当前文档、工程或元件已改变，请重新放置。",true);return;}
      SetStatus("正在刷新 AD 元件库…",false);hostLibraryRefresh.Refresh(files,RefreshLibrariesOverride,context);
      // RefreshInstalledLibraries can reopen/show the library documents;
      // close them again so the next placement does not jump to them.
      try{hostLibraryRefresh.CloseLibraryDocuments(context,project,Path.Combine(store.Root,"Unified"));}
      catch(Exception error){UserLog.Write("Close library documents after refresh",error);}
      // Recheck after the native refresh, which may pump AD's message loop.
      if(!string.Equals(context,PlacementContext(record.Kind),StringComparison.Ordinal)||SelectedRecord!=record){SetStatus("当前文档、工程或元件已改变，请重新放置。",true);return;}
      busy=false;UpdateActions();PlaceRequested(files.PlacementName!=null?record.ForProjectPart(files.PlacementName):files.ActualName!=null?record.ForActualName(files.ActualName):record);
      if(files.AutoAdoptedCodes!=null&&files.AutoAdoptedCodes.Length>0)SetStatus("已自动采纳 "+string.Join("、",files.AutoAdoptedCodes)+" 的修改，修正版已生效。",false);
     }catch(Exception error){UserLog.Write("Prepare and refresh project libraries",error);SetStatus("未能放置："+error.Message,true);}
     finally{busy=false;UpdateActions();}
    });
   });
  }
  string[] LocalRoots {get{return settings.LocalLibraryRoots??new string[0];}}
  void ChooseLocalLibraryFolder(){
   using(var dialog=new FolderBrowserDialog{Description="选择本地元件库总目录。自动扫描子目录中的 SchLib、PcbLib 和 IntLib，不需要制作索引。",SelectedPath=LocalRoots.FirstOrDefault()??store.Root,ShowNewFolderButton=false}){
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    string root=new LibraryStore(dialog.SelectedPath).Root;
    StartLocalScan(new[]{root},true);
    source.SelectedIndex=2;
   }
  }
  void StartLocalScan(string[] roots,bool force=false){
   if(!loaded||busy||nativeBusy)return;
   if(localScanning){SetStatus("本地库正在后台更新，已有元件可以继续搜索。",false);return;}
   if(roots==null||roots.Length==0){ChooseLocalLibraryFolder();return;}
   localScanning=true;localScanCancellation=new CancellationTokenSource();var operation=localScanCancellation;string[] selectedRoots=roots.ToArray();string previousIndex=settings.LocalIndex;var timer=System.Diagnostics.Stopwatch.StartNew();
   UserLog.Write("Local scan start: roots="+string.Join("; ",selectedRoots)+" force="+force);
   if(local.Length==0)empty.Text="正在扫描本地元件库\r\n自动读取库内元件名，可随时取消";
   UpdateActions();SetStatus(local.Length>0?"正在后台更新本地库，已有元件可以继续搜索。":"正在查找本地库文件…",false);
   ThreadPool.QueueUserWorkItem(delegate{
    try{
     Action<string> report=message=>Post(delegate{if(localScanCancellation==operation&&source.SelectedIndex==2&&!busy&&local.Length==0)SetStatus(message,false);});
     var built=LocalScanOverride==null?AutomaticLocalIndex.Build(selectedRoots,Path.Combine(distribution,"online","bin","easyeda2altium.exe"),operation.Token,report,previousIndex,force):LocalScanOverride(selectedRoots,operation.Token,report,previousIndex,force);
     Post(delegate{
      if(localScanCancellation!=operation){operation.Dispose();return;}
      bool saved=false;
      try{
       operation.Token.ThrowIfCancellationRequested();
       var replacement=new UserSettings{Theme=settings.Theme,Toolbar=settings.Toolbar,Layout=settings.Layout,UsageNoticeVersion=settings.UsageNoticeVersion,LibraryRoot=settings.LibraryRoot,LocalIndex=built.IndexPath,LocalLibraryRoots=selectedRoots,Appearance=settings.Appearance,Download3dByDefault=settings.Download3dByDefault,AutoAdoptEdits=settings.AutoAdoptEdits,Designators=settings.Designators,SearchHistory=settings.SearchHistory};
       replacement.Save();settings=replacement;local=built.Records;localCatalog=built.Catalog;modelResults.RefreshStatuses();lastLocalScan=DateTime.UtcNow;localScanWarning=(built.Data.Warnings??new string[0]).Length>0;saved=true;
       UserLog.Write("Local index published: files="+built.Data.ScannedFiles+" records="+(localCatalog==null?local.Length:localCatalog.Count)+" preview="+local.Length+" cache_hits="+built.Data.CacheHits+" elapsed_ms="+timer.ElapsedMilliseconds);
      }catch(OperationCanceledException){SetStatus("已取消扫描，原索引保留。",false);}
      catch(Exception error){UserLog.Write("Publish local index",error);SetStatus("索引未保存："+error.Message,true);}
      finally{localScanning=false;localScanCancellation=null;operation.Dispose();UpdateActions();UpdateStorageHint();}
      if(saved&&source.SelectedIndex==2&&!busy&&!nativeBusy)FilterResults();
     });
    }catch(OperationCanceledException){Post(delegate{if(localScanCancellation!=operation){operation.Dispose();return;}localScanning=false;localScanCancellation=null;operation.Dispose();if(local.Length==0)empty.Text="已取消扫描\r\n选择目录后可重新建立索引";if(source.SelectedIndex==2&&!busy)SetStatus("已取消后台更新，已有元件仍可搜索。",false);UpdateActions();});}
    catch(Exception error){UserLog.Write("Scan local libraries",error);Post(delegate{if(localScanCancellation!=operation){operation.Dispose();return;}localScanning=false;localScanCancellation=null;operation.Dispose();if(local.Length==0)empty.Text="本地库扫描未完成\r\n请检查目录权限，或从“设置”导出反馈";if(source.SelectedIndex==2&&!busy)SetStatus(error.Message,true);UpdateActions();});}
   });
  }

  void ShowMore(){
   if(IsDisposed||Disposing||busy||nativeBusy)return;
   var commands=new Dictionary<string,Action>{
    {"changeRoot",ChangeRoot},{"openRoot",()=>OpenFolder(store.Root)},{"reload",ReloadLibraries},{"repairUnified",RepairDownloadedLibrary},{"adoptUnified",AdoptEditedLibrary},{"adoptProjectUnified",AdoptProjectEditedLibrary},
    {"chooseLocal",ChooseLocalLibraryFolder},{"scanLocal",()=>StartLocalScan(LocalRoots,true)},
    {"checkUpdate",()=>CheckWebsiteUpdate(true)},{"website",()=>OpenWebsite("download.html")},{"help",OpenHelp},{"onlineHelp",()=>OpenWebsite("guide.html")},
    {"notice",()=>ShowUsageNotice(false)},{"feedback",ExportFeedback},{"logs",()=>OpenFolder(UserLog.Folder)},
    {"feedbackPage",OpenFeedbackIssues},{"about",ShowAbout}
   };
   /* local.42：主题/符号外观内嵌设置外观页，改动即时应用
      +防抖写盘；搜索工具栏从设置删除（筛选图标入口保留）。 */
   var page=new SettingsPage(store.Root,string.Join("\r\n",LocalRoots),SymbolAppearance.Effective(settings.Appearance).Label,settings.Theme.Preset,ToolbarLayout.Effective(settings.Toolbar).Describe(),updateState.Automatic,updateState.IncludeBeta,commands,settings.Download3dByDefault,settings.AutoAdoptEdits,
    UiTheme.Effective(settings.Theme),settings.Appearance,
    theme=>Post(delegate{
     if(IsDisposed||Disposing)return;
     ApplyTheme(theme,false);
     pendingThemeSave=theme;themeSaveTimer.Stop();themeSaveTimer.Start();
    }),
    style=>Post(delegate{
     if(IsDisposed||Disposing)return;
     modelResults.SetAppearance(style);
     pendingAppearanceSave=style;
     appearanceSaveTimer.Stop();appearanceSaveTimer.Start();
    }));
   currentSettingsPage=page;
   page.CloseRequested+=()=>Post(()=>pageHost.ClosePage());
   page.ActionRequested+=action=>Post(delegate{try{pageHost.ClosePage();}catch(Exception error){UserLog.Write("Settings close before action",error);}QueueMenuAction(action);});
   ShowPanelPage("设置",page,delegate{
    /* 离开设置 flush 防抖保存，不丢最后一次改动。 */
    themeSaveTimer.Stop();appearanceSaveTimer.Stop();
    if(pendingThemeSave!=null){ApplyTheme(pendingThemeSave,true);pendingThemeSave=null;}
    if(pendingAppearanceSave!=null){SaveAppearance(pendingAppearanceSave);pendingAppearanceSave=null;}
    currentSettingsPage=null;
    SaveSettingsPreferences(page);
   });
  }
  void SaveSettingsPreferences(SettingsPage page){
   if(settings.Download3dByDefault!=page.Download3dByDefault){
    bool previous=settings.Download3dByDefault;settings.Download3dByDefault=page.Download3dByDefault;
    try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
    catch(Exception error){settings.Download3dByDefault=previous;UserLog.Write("Save default 3D preference",error);SetStatus("3D 获取设置未保存，请重试。",true);}
   }
   if(settings.AutoAdoptEdits!=page.AutoAdoptEdits){
    bool previousAuto=settings.AutoAdoptEdits;settings.AutoAdoptEdits=page.AutoAdoptEdits;UnifiedLibrary.AutoAdoptEnabled=page.AutoAdoptEdits;
    try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
    catch(Exception error){settings.AutoAdoptEdits=previousAuto;UnifiedLibrary.AutoAdoptEnabled=previousAuto;UserLog.Write("Save auto-adopt preference",error);SetStatus("自动采纳设置未保存，请重试。",true);}
   }
   bool changed=updateState.Automatic!=page.Automatic||updateState.IncludeBeta!=page.IncludeBeta;
   updateState.Automatic=page.Automatic;updateState.IncludeBeta=page.IncludeBeta;
   if(availableUpdate!=null&&!UpdateClient.IsNewer(availableUpdate,ReleaseInfo.Version,updateState.IncludeBeta)){availableUpdate=null;updateBanner.Visible=false;PerformLayout();}
   if(changed)SaveUpdateState();
  }
  void ShowComponentMenu(Point point){
   if(busy||nativeBusy||SelectedRecords.Length==0)return;
   if(moreMenu==null||moreMenu.IsDisposed){
    moreMenu=new ContextMenuStrip{Renderer=new ToolStripProfessionalRenderer(new PanelMenuColors()){RoundedEdges=false},BackColor=Surface,ForeColor=Ink,Font=Font,ShowImageMargin=false};
    refreshCommand=AddMenuAction("重新获取当前元件",RefetchCurrentComponent);
    modelCommand=AddMenuAction("获取 / 查看 3D",FetchModelForSelected);
    locateCommand=AddMenuAction("定位库文件",()=>{var record=SelectedRecord;if(record!=null)OpenFolder(Path.GetDirectoryName(record.FilePath));});
    moreMenu.Items.Add(new ToolStripSeparator());
    selectAllCommand=AddMenuAction("全选当前结果（Ctrl+A）",SelectAllResults);
    deleteCommand=AddMenuAction("删除所选下载缓存…",DeleteSelectedCache);
   }
   var selected=SelectedRecord;
   refreshCommand.Enabled=selected!=null&&selected.Package!=null;modelCommand.Enabled=refreshCommand.Enabled;locateCommand.Enabled=selected!=null;
   selectAllCommand.Enabled=results.Length>0;deleteCommand.Enabled=SelectedRecords.All(row=>row.Package!=null);
   moreMenu.Show(list,point);
  }
  ToolStripMenuItem AddMenuAction(string text,Action action){
   var item=new ToolStripMenuItem(text){ForeColor=Ink,BackColor=Surface};item.Click+=(sender,args)=>QueueMenuAction(action);moreMenu.Items.Add(item);return item;
  }
  void SaveUpdateState(){try{updateState.Save();}catch(Exception error){UserLog.Write("Save update preferences",error);SetStatus("更新偏好保存失败："+error.Message,true);}}
  void OpenWebsite(string path){try{UpdateClient.OpenPage(path);}catch(Exception error){SetStatus("无法打开官网："+error.Message,true);}}
  // Libris 反馈走自己的 GitHub Issues，不再跳上游官网反馈页。
  void OpenFeedbackIssues(){try{Process.Start(new ProcessStartInfo("https://github.com/LLCHARLES/libris/issues"){UseShellExecute=true});}catch(Exception error){SetStatus("无法打开反馈页面："+error.Message,true);}}
  void ShowAvailableUpdate(){if(availableUpdate==null||busy||nativeBusy)return;var page=new UpdatePage(availableUpdate);page.CloseRequested+=()=>Post(()=>pageHost.ClosePage());ShowPanelPage("版本更新",page,ShowMore);}
  void CheckWebsiteUpdate(bool manual){
   // Libris is a private build with its own version line (v0.1...). The upstream
   // LibrarySearch website feed must not be treated as an update source: its
   // 1.1.9 would compare as newer than 0.1.0 and reinstall the upstream build.
   // Updates ship through the private repository releases instead.
   if(manual)ShowUserMessage("版本更新","Libris为私有构建，更新通过私有仓库 Release 发布，不走上游官网更新通道。\r\n\r\n当前版本 v"+ReleaseInfo.DisplayVersion);
   return;
   if(updateChecking){if(manual)SetStatus("正在检查更新…",false);return;}
   if(!manual&&!updateState.Due(DateTime.UtcNow))return;
   updateChecking=true;updateState.LastAttemptUtc=DateTime.UtcNow.ToString("o");SaveUpdateState();var pending=new CancellationTokenSource();updateCancellation=pending;bool beta=updateState.IncludeBeta;
   ThreadPool.QueueUserWorkItem(delegate{
    WebsiteRelease release=null;Exception failure=null;
    try{release=UpdateClient.Check(ReleaseInfo.AdMajor,pending.Token,beta);}catch(OperationCanceledException){}catch(Exception error){failure=error;UserLog.Write("Check website update",error);}
    Post(delegate{
     updateChecking=false;if(updateCancellation==pending)updateCancellation=null;pending.Dispose();
     if(failure!=null){if(manual)ShowUserMessage("版本更新","暂时无法检查更新，请稍后重试或访问官网下载页。");return;}
     if(release==null)return;
     if(UpdateClient.IsNewer(release,ReleaseInfo.Version,beta)){
      availableUpdate=release;
      if(manual||(updateState.Automatic&&updateState.NotifiedVersion!=release.Version)){updateBanner.Text="发现新版本 "+release.Version+" · 查看更新与下载";updateBanner.Visible=true;updateState.NotifiedVersion=release.Version;SaveUpdateState();PerformLayout();if(manual)ShowAvailableUpdate();}
     }else{availableUpdate=null;updateBanner.Visible=false;PerformLayout();if(manual)ShowUserMessage("版本更新","当前已是最新可用版本。\r\n\r\n"+ReleaseInfo.Version);}
    });
   });
  }
  void RequestOpenLibrary(LibraryRecord record){
   if(busy||nativeBusy||record==null||OpenRequested==null)return;
   if(record.Package==null||!UnifiedLibrary.Enabled){OpenRequested(record);return;}
   if(BlockedByUnsavedLibrary("查看库"))return;
   busy=true;UpdateActions();SetStatus("正在检查已下载总库…",false);
   ThreadPool.QueueUserWorkItem(delegate{
    LibraryRecord total=null;Exception failure=null;try{total=UnifiedLibrary.ViewRecord(record);}catch(Exception error){failure=error;UserLog.Write("Open unified library",error);}
    Post(delegate{busy=false;UpdateActions();if(failure!=null){SetStatus("总库暂时无法打开："+failure.Message,true);return;}if(OpenRequested!=null)OpenRequested(total);});
   });
  }
  void FetchModelForSelected(){
   if(busy||nativeBusy)return;var record=SelectedRecord;if(record==null||record.Package==null)return;if(string.IsNullOrWhiteSpace(record.ValidationError)&&record.Package.Model3dStatus=="embedded"&&LibraryStore.CanReuseAcquisition(record.Package)){RequestOpenLibrary(new LibraryStore(record.LibraryRoot).Records(record.Package,true).First(row=>row.Kind=="Footprint"));return;}string code=record.Code;var style=record.Package.Appearance;
   if(source.SelectedIndex!=0){source.SelectedIndex=0;query.Text=record.DisplayName;}SetCandidateMode(false);AcquireComponent(false,true,style,false,code);
  }
  void RepairDownloadedLibrary(){
   if(busy||nativeBusy)return;
   var notice=new NoticePage("将先完整备份当前总库，再根据已下载元件重建。\r\n\r\n如果你在总库中手工修改过元件，修改后的文件将保存在 Unified\\Backups 中，可从备份取回。\r\n\r\n请先关闭 AD 中打开的 Libris.SchLib 和 Libris.PcbLib。","备份并重建");
   notice.Accepted+=()=>Post(delegate{
    if(BlockedByUnsavedLibrary("修复总库"))return;pageHost.ClosePage();
    busy=true;UpdateActions();SetStatus("正在备份并重建总库…",false);
    var current=store;ThreadPool.QueueUserWorkItem(delegate{
     string backup=null;Exception failure=null;try{backup=UnifiedLibrary.RepairDownloaded(current,CancellationToken.None,null);}catch(Exception error){failure=error;UserLog.Write("Repair downloaded library",error);}
     Post(delegate{busy=false;UpdateActions();if(failure!=null){ShowUserMessage("总库重建未完成",failure.Message);return;}ReloadLibraries();ShowUserMessage("总库已重建","原总库已备份到：\r\n"+backup+"\r\n\r\n请重新放置元件；已有 PCB 元件需要在 AD 中更新封装。");});
    });
   });ShowPanelPage("修复已下载总库",notice);
  }
  void AdoptEditedLibrary(){
   if(busy||nativeBusy)return;
   busy=true;UpdateActions();SetStatus("正在检测总库修改…",false);
   var current=store;ThreadPool.QueueUserWorkItem(delegate{
    UnifiedLibrary.LibraryChange[] changes=null;Exception failure=null;
    try{changes=UnifiedLibrary.DetectGlobalEdits(current,CancellationToken.None);}catch(Exception error){failure=error;UserLog.Write("Detect global edits",error);}
    Post(delegate{
     busy=false;UpdateActions();
     if(failure!=null){ShowUserMessage("修改检测未完成",failure.Message);return;}
     var modified=changes.Where(c=>c.Status=="modified").ToArray();
     var missing=changes.Where(c=>c.Status=="only-in-baseline").ToArray();
     if(modified.Length==0&&missing.Length>0){
      string missingList=string.Join("、",missing.Select(c=>c.Code??c.SymbolName).ToArray());
      var repairNotice=new NoticePage("总库里缺少 "+missing.Length+" 个已下载器件："+missingList+"。\r\n\r\n这通常是 AD 保存旧版总库覆盖了插件刚重建的文件。采纳后会先备份当前总库，再重建并把缺失器件补回。\r\n\r\n请先关闭 AD 中打开的 Libris.SchLib 和 Libris.PcbLib。","备份并补回");
      repairNotice.Accepted+=()=>Post(delegate{
       if(BlockedByUnsavedLibrary("采纳总库修改"))return;pageHost.ClosePage();
       busy=true;UpdateActions();SetStatus("正在备份并补回缺失器件…",false);
       ThreadPool.QueueUserWorkItem(delegate{
        Exception error2=null;try{UnifiedLibrary.AdoptGlobalEdits(current,CancellationToken.None,null);}catch(Exception error){error2=error;UserLog.Write("Adopt global edits (missing only)",error);}
        Post(delegate{busy=false;UpdateActions();if(error2!=null){ShowUserMessage("补回未完成",error2.Message);return;}ReloadLibraries();ShowUserMessage("缺失器件已补回","总库已备份并重建，"+missingList+" 已补回。请重新放置元件确认。");});
       });
      });ShowPanelPage("补回缺失器件",repairNotice);return;
     }
     if(modified.Length==0){ShowUserMessage("没有检测到修改","总库与已下载元件一致，没有需要采纳的修改。\r\n\r\n如果你改的是工程总库，请先在工程里打开它确认修改已保存。");return;}
     string list=string.Join("\r\n",modified.Select(c=>(c.Code??c.SymbolName)+"："+(c.SymbolChanged&&c.FootprintChanged?"符号和封装":c.SymbolChanged?"符号":"封装")+"已修改").ToArray());
     var notice=new NoticePage("检测到 "+modified.Length+" 个器件被修改：\r\n\r\n"+list+"\r\n\r\n采纳后，这些器件的修正版会存入 Overrides，之后更新总库时优先使用；原总库会先备份再重建。\r\n\r\n请先关闭 AD 中打开的 Libris.SchLib 和 Libris.PcbLib。","采纳这些修改");
     notice.Accepted+=()=>Post(delegate{
      if(BlockedByUnsavedLibrary("采纳总库修改"))return;pageHost.ClosePage();
      busy=true;UpdateActions();SetStatus("正在采纳修改并重建总库…",false);
      ThreadPool.QueueUserWorkItem(delegate{
       string[] adopted=null;Exception error2=null;
       try{adopted=UnifiedLibrary.AdoptGlobalEdits(current,CancellationToken.None,null);}catch(Exception error){error2=error;UserLog.Write("Adopt global edits",error);}
       Post(delegate{busy=false;UpdateActions();if(error2!=null){ShowUserMessage("采纳未完成",error2.Message);return;}ReloadLibraries();ShowUserMessage("修改已采纳","已采纳 "+adopted.Length+" 个器件："+string.Join("、",adopted)+"\r\n\r\n总库已重建，修正版会在后续更新中继续使用。请重新放置元件确认。");});
      });
     });ShowPanelPage("采纳总库修改",notice);
    });
   });
  }

  string CurrentProjectPath(){
   if(PlacementContext==null)return null;
   foreach(string kind in new[]{"Symbol","Footprint"}){
    try{return HostLibraryRefresh.ProjectPath(PlacementContext(kind),kind);}catch{}
   }
   return null;
  }
  void AdoptProjectEditedLibrary(){
   if(busy||nativeBusy)return;
   string project=CurrentProjectPath();
   if(project==null){ShowUserMessage("无法确认当前工程","请先在 AD 中激活目标工程的原理图或 PCB，再采纳工程总库修改。");return;}
   busy=true;UpdateActions();SetStatus("正在检测工程总库修改…",false);
   var current=store;ThreadPool.QueueUserWorkItem(delegate{
    UnifiedLibrary.LibraryChange[] changes=null;Exception failure=null;
    try{changes=UnifiedLibrary.DetectProjectEdits(current,project,CancellationToken.None,null);}catch(Exception error){failure=error;UserLog.Write("Detect project edits",error);}
    Post(delegate{
     busy=false;UpdateActions();
     if(failure!=null){ShowUserMessage("修改检测未完成",failure.Message);return;}
     var modified=changes.Where(c=>c.Status=="modified").ToArray();
     if(modified.Length==0){ShowUserMessage("没有检测到修改","工程总库与已下载总库一致，没有需要采纳的修改。\r\n\r\n请确认修改已在 AD 中保存，并已关闭打开的工程总库文件。");return;}
     string list=string.Join("\r\n",modified.Select(c=>(c.Code??c.SymbolName)+"："+(c.SymbolChanged&&c.FootprintChanged?"符号和封装":c.SymbolChanged?"符号":"封装")+"已修改").ToArray());
     var notice=new NoticePage("在当前工程总库检测到 "+modified.Length+" 个器件被修改：\r\n\r\n"+list+"\r\n\r\n采纳后，修正版存入全局 Overrides，之后从 Libris 放置该器件（任何工程）都使用修正版；被改过的工程总库会先备份到 Backups，再原地重建，本工程已放置的元件保留。\r\n\r\n请先关闭 AD 中打开的工程总库 Libris.SchLib 和 Libris.PcbLib。","采纳这些修改");
     notice.Accepted+=()=>Post(delegate{
      if(BlockedByUnsavedLibrary("采纳工程总库修改",null,project))return;pageHost.ClosePage();
      busy=true;UpdateActions();SetStatus("正在采纳工程总库修改…",false);
      ThreadPool.QueueUserWorkItem(delegate{
       string[] adopted=null;Exception error2=null;
       try{adopted=UnifiedLibrary.AdoptProjectEdits(current,project,CancellationToken.None,null);}catch(Exception error){error2=error;UserLog.Write("Adopt project edits",error);}
       Post(delegate{busy=false;UpdateActions();if(error2!=null){ShowUserMessage("采纳未完成",error2.Message);return;}ReloadLibraries();ShowUserMessage("修改已采纳","已采纳 "+adopted.Length+" 个器件："+string.Join("、",adopted)+"\r\n\r\n之后从 Libris 搜索放置该器件，用的就是修正版。");});
      });
     });ShowPanelPage("采纳工程总库修改",notice);
    });
   });
  }

  void SelectAllResults(){
   if(busy||nativeBusy)return;CancelDescriptionFetch();selectionChanging=true;list.BeginUpdate();try{for(int index=0;index<results.Length;index++)list.SelectedIndices.Add(index);}finally{list.EndUpdate();selectionChanging=false;}ShowSelection();UpdateActions();
  }
  void DeleteSelectedCache(){
   if(busy||nativeBusy)return;var records=SelectedRecords;if(records.Length==0||records.Any(row=>row.Package==null))return;
   string root=records[0].LibraryRoot;if(records.Any(row=>!string.Equals(root,row.LibraryRoot,StringComparison.OrdinalIgnoreCase)))throw new IOException("请选择同一缓存目录中的元件。");
   var codes=records.Select(row=>row.Code).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(code=>code).ToArray();
   string summary=string.Join("、",codes.Take(8))+(codes.Length>8?"…":"");
   var confirmation=new NoticePage("删除所选 "+codes.Length+" 个元件的本机下载记录？\r\n\r\n"+summary+"\r\n\r\n将同时删除这些元件已下载的符号、封装和历史版本。工程内的库和本地库不会删除。","确认删除");
   confirmation.Accepted+=()=>Post(delegate{pageHost.ClosePage();DeleteConfirmed(records);});ShowPanelPage("删除已下载元件",confirmation);
  }
  void DeleteConfirmed(LibraryRecord[] records){
   if(busy||nativeBusy)return;string root=records[0].LibraryRoot;var codes=records.Select(row=>row.Code).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(code=>code).ToArray();
   if(BlockedByUnsavedLibrary("删除缓存"))return;
   CancelDescriptionFetch();busy=true;cancellation=new CancellationTokenSource();var operation=cancellation;UpdateActions();SetStatus("正在删除所选下载缓存…",false);
   ThreadPool.QueueUserWorkItem(delegate{
    try{var removed=new LibraryStore(root).DeleteDownloadedBatch(codes,operation.Token,message=>Post(delegate{if(cancellation==operation)SetStatus(message,false);}));Post(delegate{
     var deleted=new HashSet<string>(removed.DeletedCodes,StringComparer.OrdinalIgnoreCase);downloaded=downloaded.Where(row=>!deleted.Contains(row.Code)).ToArray();modelResults.RefreshStatuses();online=online.Where(row=>!deleted.Contains(row.Code)).ToArray();busy=false;cancellation=null;operation.Dispose();
     var rows=source.SelectedIndex==0?online:source.SelectedIndex==1?downloaded:local;SetResults(rows.Where(row=>filter==0||row.Kind==(filter==1?"Symbol":"Footprint")).Where(row=>source.SelectedIndex==0||query.TextLength==0||(row.DisplayName??row.Name??"").IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0||row.Code.IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0||(row.DisplayRelatedName??row.RelatedName??"").IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0||(row.Description??"").IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0||(row.PackageName??"").IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0).Take(500).ToArray());
     string message=(removed.Cancelled?"已停止；":"")+"已删除 "+deleted.Count+" 个编号、"+removed.Versions+" 个版本"+(removed.FailedCodes.Length>0?"；"+removed.FailedCodes.Length+" 个编号未删除":"")+(removed.ResidualPaths.Length>0?"；部分暂存文件仍被占用":"")+"。";SetStatus(message,removed.FailedCodes.Length>0||removed.ResidualPaths.Length>0);UpdateActions();
     if(!string.IsNullOrEmpty(removed.UnifiedError))SetStatus(message+" 总库更新未完成，请关闭打开的总库后重试。",true);
     if(removed.Errors.Length>0||removed.ResidualPaths.Length>0||!string.IsNullOrEmpty(removed.UnifiedError))ShowUserMessage("缓存处理结果","部分文件正在使用或总库未完成更新，请关闭相关库文件后重试。可从设置导出诊断信息。");
    });}
    catch(Exception error){UserLog.Write("Delete downloaded cache",error);Post(delegate{busy=false;cancellation=null;operation.Dispose();SetStatus("未完成："+error.Message,true);UpdateActions();});}
   });
  }

  void RefetchCurrentComponent(){
   if(busy||nativeBusy)return;var record=SelectedRecord;string code=record!=null&&record.Package!=null?record.Code:source.SelectedIndex==0&&ModelSearchClient.IsCode(query.Text)?query.Text:"";
   if(string.IsNullOrWhiteSpace(code))return;if(source.SelectedIndex!=0){source.SelectedIndex=0;query.Text=record.DisplayName;}SetCandidateMode(false);AcquireComponent(true,false,null,false,code);
  }
  void QueueMenuAction(Action action){
   // Let ToolStrip finish its click/close processing before opening a modal
   // dialog or changing panel state. The menu itself lives with this panel.
   Post(delegate{if(busy||nativeBusy)return;try{action();}catch(Exception error){UserLog.Write("More menu action",error);SetStatus("操作未完成："+error.Message,true);}});
  }
  void ShowAbout(){
   var page=new NoticePage("Libris\r\n版本 v"+ReleaseInfo.DisplayVersion+"\r\n当前环境："+ReleaseInfo.HostTarget+" / Windows x64\r\n\r\n搜索元件、放置符号与封装，并随工程保存配套库。\r\n\r\n数据来源：嘉立创 EDA / EasyEDA\r\n\r\nLibris 源于开源项目 LibrarySearch（a1659746547）。数据保存在 Documents\\Libris 与工程 Libraries\\Libris。","返回设置");
   page.Accepted+=()=>Post(()=>pageHost.ClosePage());ShowPanelPage("关于 Libris",page,ShowMore);
  }
  void ChangeRoot(){
   using(var dialog=new FolderBrowserDialog{Description="选择元件保存目录。已有下载不会自动搬移；原工程中的库文件不受影响。",SelectedPath=store.Root,ShowNewFolderButton=true}){
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    try{string newRoot=Path.GetFullPath(dialog.SelectedPath);Directory.CreateDirectory(newRoot);string probe=Path.Combine(newRoot,".libris-"+Guid.NewGuid().ToString("N"));using(File.Create(probe)){}File.Delete(probe);var replacement=new UserSettings{Theme=settings.Theme,Toolbar=settings.Toolbar,Layout=settings.Layout,UsageNoticeVersion=settings.UsageNoticeVersion,LibraryRoot=newRoot,LocalIndex=settings.LocalIndex,LocalLibraryRoots=LocalRoots,Appearance=settings.Appearance,Download3dByDefault=settings.Download3dByDefault,AutoAdoptEdits=settings.AutoAdoptEdits,Designators=settings.Designators,SearchHistory=settings.SearchHistory};replacement.Save();settings=replacement;store=new LibraryStore(newRoot);online=new LibraryRecord[0];UpdateStorageHint();ReloadLibraries();}
    catch(Exception error){UserLog.Write("Change library root",error);SetStatus("无法保存目录设置："+error.Message,true);}
   }
  }
  /* 器件状态（writing-block.md 第三节）：本地状态在这里算，在线可下载性由搜索结果自带。
    索引按数组引用缓存——downloaded/local 每次都是重新赋的新数组，
    所以不需要在每个赋值点手动失效，引用变了就自动重建。 */
 LibraryRecord[] stateDownloaded,stateLocal;
 HashSet<string> stateDownloadedCodes,stateLocalCodes,stateConflictCodes;
 Dictionary<string,PartResourceLocal[]> stateResources=new Dictionary<string,PartResourceLocal[]>(StringComparer.OrdinalIgnoreCase);
 void EnsureLocalStateIndex(){
  if(ReferenceEquals(stateDownloaded,downloaded)&&ReferenceEquals(stateLocal,local))return;
  stateDownloaded=downloaded;stateLocal=local;
  var cached=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var conflict=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in downloaded){
   if(row==null||string.IsNullOrEmpty(row.Code))continue;
   cached.Add(row.Code);
   // 校验失败的记录需要重新获取，对应「存在更新或冲突」。
   if(!string.IsNullOrWhiteSpace(row.ValidationError))conflict.Add(row.Code);
  }
  var indexed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in local)if(row!=null&&!string.IsNullOrEmpty(row.Code))indexed.Add(row.Code);
  stateDownloadedCodes=cached;stateLocalCodes=indexed;stateConflictCodes=conflict;
  // 资源状态索引：0 符号 / 1 封装 / 2 3D 模型 / 3 数据手册。
  var resources=new Dictionary<string,PartResourceLocal[]>(StringComparer.OrdinalIgnoreCase);
  Action<LibraryRecord,bool> accumulate=delegate(LibraryRecord row,bool fromCache){
   if(row==null||string.IsNullOrEmpty(row.Code))return;
   PartResourceLocal[] slots;
   if(!resources.TryGetValue(row.Code,out slots)){
    slots=new PartResourceLocal[4];
    for(int index=0;index<slots.Length;index++)slots[index]=new PartResourceLocal{State=PartResourceLocalState.None,Error=false};
    resources[row.Code]=slots;
   }
   var slot=slots[row.Kind=="Footprint"?1:0];
   // 下载缓存优先于本地库：缓存里有就是「已下载」。
   if(slot.State!=PartResourceLocalState.Cached)slot.State=fromCache?PartResourceLocalState.Cached:PartResourceLocalState.InLibrary;
   if(!string.IsNullOrWhiteSpace(row.ValidationError))slot.Error=true;
   var package=row.Package;
   if(package!=null&&package.Model3dStatus=="embedded"&&slots[2].State!=PartResourceLocalState.Cached)
    slots[2].State=fromCache?PartResourceLocalState.Cached:PartResourceLocalState.InLibrary;
   if(string.IsNullOrEmpty(slot.Folder)&&!string.IsNullOrEmpty(row.FilePath)){
    try{slot.Folder=Path.GetDirectoryName(row.FilePath);}catch(Exception){slot.Folder=null;}
   }
  };
  foreach(var row in downloaded)accumulate(row,true);
  foreach(var row in local)accumulate(row,false);
  stateResources=resources;
 }
 PartResourceLocal LocalResourceOf(string code,string key){
  EnsureLocalStateIndex();
  PartResourceLocal[] slots;
  if(string.IsNullOrEmpty(code)||!stateResources.TryGetValue(code,out slots))
   return new PartResourceLocal{State=PartResourceLocalState.None,Error=false};
  return slots[key==PartResource.Footprint?1:key==PartResource.Model3d?2:key==PartResource.Datasheet?3:0];
 }
 PartLocalState LocalStateOf(string code){
  if(string.IsNullOrEmpty(code))return PartLocalState.None;
  EnsureLocalStateIndex();
  if(stateConflictCodes.Contains(code))return PartLocalState.UpdateOrConflict;
  if(stateLocalCodes.Contains(code))return PartLocalState.InLocalLibrary;
  if(stateDownloadedCodes.Contains(code))return PartLocalState.Downloaded;
  return PartLocalState.None;
 }
 /* 切换主题：先记下旧调色板，把已写入控件的旧色映射成新色，
     再让 OwnerDraw 控件（结果列表、按钮、分隔条）按新色重画，
     最后把背景色与强调色推给 WebView2 预览层，由它自己派生同一套语义色。 */
 void ApplyTheme(UiTheme theme,bool save){
  if(theme==null)return;
  var before=PanelTheme.Current;
  var palette=ThemePalette.Derive(theme);
  PanelTheme.Apply(palette);
  PanelTheme.Retexture(this,before);
  // rootHost 是 Panel、pageHost 是 PanelPageHost，两者没有公共基类之外的转换关系，
  // 隐式数组推断不出最佳类型（CS0826），必须显式写 Control[]。
  foreach(Control host in new Control[]{rootHost,pageHost})if(host!=null){host.Invalidate(true);}
  Invalidate(true);
  modelResults.SetTheme(theme);
  // 只有保存时才写进 settings；即时预览不写，否则「未保存直接返回」就还原不回已保存主题。
  if(save){
   settings.Theme=theme;
   try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
   catch(Exception error){UserLog.Write("Save theme",error);SetStatus("主题未能保存，请重试。",true);return;}
   SetStatus("界面主题已保存。",false);
  }
  PerformLayout();
 }
 void ChooseTheme(){
  /* local.42：主题内嵌设置外观页，旧入口直达该分区。 */
  ShowMore();
  if(currentSettingsPage!=null)currentSettingsPage.ShowSection(1);
 }
 /* 工具栏布局：类型筛选条与在线搜索筛选行共用一份配置，
    即时预览时两处同步重排；保存时才写进 settings。 */
 void ApplyToolbar(ToolbarLayout layout,bool save){
  if(layout==null)return;
  toolbar=ToolbarLayout.Effective(layout);
  // 当前选中的类型筛选若被隐藏，退回「全部」，否则结果会停在一个用户看不见的条件上。
  if(filter>=0&&filter<KindKeys.Length&&!toolbar.IsVisible(KindKeys[filter])){filter=0;FilterResults();}
  StyleFilters();
  modelResults.SetToolbar(toolbar);
  if(save){
   settings.Toolbar=toolbar;
   try{if(SaveSettingsOverride!=null)SaveSettingsOverride(settings);else settings.Save();}
   catch(Exception error){UserLog.Write("Save toolbar layout",error);SetStatus("工具栏布局未能保存，请重试。",true);return;}
   SetStatus("工具栏布局已保存。",false);
  }
  PerformLayout();
 }
 void AttachToolbarMenu(Control control){
  if(control==null)return;
  control.MouseUp+=(sender,args)=>{
   if(args.Button==MouseButtons.Right)ShowToolbarMenu(control,args.Location);
  };
 }
 void ShowToolbarMenu(Control owner,Point location){
  if(IsDisposed||Disposing||busy||nativeBusy)return;
  ToolbarMenu.Show(owner,location,toolbar,
   layout=>ApplyToolbar(layout,true),
   delegate{ChooseToolbar(false);});
 }
 /* returnToSettings=true：从设置页进入，返回设置；false：从筛选图标/
    右键菜单进入，保存或返回都直接回主界面。 */
 void ChooseToolbar(){ChooseToolbar(true);}
 void ChooseToolbar(bool returnToSettings){
  if(IsDisposed||Disposing)return;
  var saved=ToolbarLayout.Effective(settings.Toolbar);
  bool committed=false;
  var page=new ToolbarPage(saved);
  page.Changed+=layout=>Post(delegate{if(IsDisposed||Disposing)return;ApplyToolbar(layout,false);});
  page.Saved+=layout=>Post(delegate{
   try{ApplyToolbar(layout,true);committed=true;pageHost.ClosePage();}
   catch(Exception error){UserLog.Write("Save toolbar layout",error);SetStatus("工具栏布局未能保存，请重试。",true);}
  });
  ShowPanelPage("搜索工具栏",page,delegate{
   if(!committed)ApplyToolbar(saved,false);
   if(returnToSettings)ShowMore();
  });
 }
  void ChooseAppearance(){
   /* local.42：符号外观内嵌设置外观页，旧入口直达该分区。 */
   ShowMore();
   if(currentSettingsPage!=null)currentSettingsPage.ShowSection(1);
  }
  void SaveAppearance(SymbolAppearance style){
   try{
    var replacement=new UserSettings{Theme=settings.Theme,Toolbar=settings.Toolbar,Layout=settings.Layout,UsageNoticeVersion=settings.UsageNoticeVersion,LibraryRoot=settings.LibraryRoot,LocalIndex=settings.LocalIndex,LocalLibraryRoots=LocalRoots,Appearance=style,Download3dByDefault=settings.Download3dByDefault,AutoAdoptEdits=settings.AutoAdoptEdits,Designators=settings.Designators,SearchHistory=settings.SearchHistory};
    if(SaveSettingsOverride!=null)SaveSettingsOverride(replacement);else replacement.Save();
    settings=replacement;
    online=new LibraryRecord[0];if(source.SelectedIndex==0&&!candidateMode)SetResults(online);
    modelResults.SetAppearance(style);
   }catch(Exception error){UserLog.Write("Save appearance",error);SetStatus("外观未能保存，请重试。",true);}
  }
  void ExportFeedback(){using(var dialog=new SaveFileDialog{Title="保存诊断信息",Filter="ZIP 文件 (*.zip)|*.zip",FileName="Libris-feedback-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;try{Diagnostics.Export(dialog.FileName,store.Root);SetStatus("诊断信息已保存，请核对后提交反馈。",false);}catch(Exception error){SetStatus("保存失败，请选择其他位置后重试。",true);UserLog.Write("Export feedback",error);}}}
  void OpenHelp(){try{Process.Start(new ProcessStartInfo(Path.Combine(distribution,"docs","使用指南.html")){UseShellExecute=true});}catch(Exception error){SetStatus("无法打开说明："+error.Message,true);}}
  void OpenFolder(string path){try{Directory.CreateDirectory(path);Process.Start("explorer.exe","\""+Path.GetFullPath(path)+"\"");}catch(Exception error){SetStatus("无法打开目录："+error.Message,true);}}
 }
}

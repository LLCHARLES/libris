using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LibrarySearch {
 // Draw only the scrollbar surface; ListView keeps its native rows, selection,
 // keyboard handling and scroll position. No process-wide AD theme changes.
 // 保留自绘（不删走原生）：UiTheme 已给 ListView 设 DarkMode_Explorer，
 // 但 AD 内原生非客户区仍会刷白条（PaintOnOwner 与 ResultScrollBarTests
 // 即为此而存在），删掉自绘大概率白条回归。
 // local.13 泛化：同一自绘样式覆盖所有 ListView 的竖条、横条与右下
 // corner。local.15 按 Sato 要求恢复原来详情页滚动条的样子：两端带
 // 上下/左右箭头，滑块常态 6px、悬停/拖动变粗到 10px，全界面统一。
 // local.14：宿主跳过布局面板（挂格子会被挪位成双条）。
 // local.34 分隔拖动配合：BringToFront 只在 Parent 变化时做，
 // 失效只旧/新矩形且非递归（不整树 Invalidate(true)）。
 // local.35：覆盖条挂在根上、不在分隔 RepaintRoot 子树内，
 // 只挂失效等 WM_PAINT 会在拖动期被 MouseMove 饿死成拖影；
 // DragSplitter 帧末显式 Refresh+Update 全部覆盖条，并以
 // force 强制 PaintOnOwner 直画补非客户区。中间态（Apply
 // 进行中 WM_SIZE/WM_PAINT 路径）仍跳过直画，防第二份像素。
 // local.38：Sato 实测 local.37 竖条仍轻微滞后、停手补齐；
 // 拖动期 PaintOnOwner 不再整段跳过，WM_NCPAINT 当场只补
 // 露边差集 N−C 轨道色（PaintExposedEdge），帧末 force 全画
 // 保留，实时布局与 local.37 dirty 守卫不变。
 internal sealed class ResultScrollBar : Control {
  [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int Left,Top,Right,Bottom;}
  [StructLayout(LayoutKind.Sequential)] struct BarInfo {public int Size;public NativeRect Bounds;public int Line,ThumbTop,ThumbBottom,Reserved;[MarshalAs(UnmanagedType.ByValArray,SizeConst=6)]public uint[] States;}
  [StructLayout(LayoutKind.Sequential)] struct ScrollInfo {public int Size;public uint Mask;public int Min,Max;public uint Page;public int Position,Track;}
  [DllImport("user32.dll")] static extern bool GetScrollBarInfo(IntPtr window,int kind,ref BarInfo info);
  [DllImport("user32.dll")] static extern bool GetScrollInfo(IntPtr window,int kind,ref ScrollInfo info);
  [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
  [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr window);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
  readonly ListView owner;
  readonly bool horizontal;
  /* 绘制矩形（相对 owner）：宿主与 owner 不同层时 PaintOnOwner 用它，
     不能再用 Left-owner.Left 推算。 */
  Rectangle paintRect;
  internal Rectangle PaintRect {get{return paintRect;}}
  /* local.38：上一帧已定原生条矩形（owner 窗口坐标）与是否存在。
     帧末补发的 WM_NCPAINT 用它算露边，不再调 GetScrollBarInfo；
     resize 同步进来的 WM_NCPAINT（dirty）只读重读当前 N。
     只在 RefreshFromOwner 写，补画路径只读、无副作用。 */
  Rectangle nativeRectWindow;
  bool nativeKnown;
  internal ListView Owner {get{return owner;}}
  /* local.37 旧位非客户区同步擦除：旧 paintRect 落在 owner
     原生滚动条 NC 条上，Control.Invalidate 只碰客户区擦不到，
     旧直画/原生像素会留残影（含条隐藏路径）。帧内条移位后、
     条最后上屏+终态 PaintOnOwner 之前，用窗口 DC 按轨道色
     填旧矩形同步落屏；旧矩形若已落回客户区，随后
     RepaintSubtree 会重画行内容盖住。几何未变且仍可见时
     旧位即新位、由覆盖条盖住，不擦。 */
  internal void EraseOldPaintRect(Rectangle oldRect){
   if(oldRect.Width<=0||oldRect.Height<=0)return;
   if(Visible&&oldRect==paintRect)return;
   if(owner==null||owner.IsDisposed||!owner.IsHandleCreated||!owner.Visible)return;
   IntPtr dc=GetWindowDC(owner.Handle);if(dc==IntPtr.Zero)return;
   try{using(var graphics=Graphics.FromHdc(dc))
    using(var background=new SolidBrush(TrackColor))
     graphics.FillRectangle(background,oldRect);}
   finally{ReleaseDC(owner.Handle,dc);}
  }
  /* 滚动条宿主：跳过 TableLayoutPanel/FlowLayoutPanel——挂进布局
     格子会被布局引擎挪位，与原生条错开成两条（local.14 双条根因）；
     挂到最近的普通容器上按屏幕坐标定位，精确盖住原生条。 */
  internal static Control ScrollHost(Control owner){
   var host=owner==null?null:owner.Parent;
   while(host!=null&&(host is TableLayoutPanel||host is FlowLayoutPanel))host=host.Parent;
   return host;
  }
  int minimum,maximum,page,position,grabOffset;
  bool dragging,hover,syncing;
  /* 滑块几何（纯函数，Local13Tests 覆盖）：沿轴长按 page/总量比例，
     位置按 position 在 [minimum,maximum] 的占比，横竖同公式。 */
  internal const int ArrowSize=14;
  internal static Rectangle ThumbRect(Rectangle area,bool horizontal,int minimum,int maximum,int page,int position){
   return ThumbRect(area,horizontal,minimum,maximum,page,position,false);
  }
  /* expanded=悬停/拖动：滑块变粗（6→10px）。两端各留 ArrowSize 箭头区，
     滑块只在箭头之间的轨道内移动。 */
  internal static Rectangle ThumbRect(Rectangle area,bool horizontal,int minimum,int maximum,int page,int position,bool expanded){
   int axis=horizontal?area.Width:area.Height;
   int cross=horizontal?area.Height:area.Width;
   int track=Math.Max(0,axis-ArrowSize*2);
   if(track<=0||cross<=0)return Rectangle.Empty;
   int length=Math.Min(track,Math.Max(24,(int)((long)track*page/Math.Max(1,maximum-minimum+page))));
   int start=ArrowSize+(int)((long)Math.Max(0,track-length)*(position-minimum)/Math.Max(1,maximum-minimum));
   int thickness=Math.Min(expanded?10:6,Math.Max(2,cross-4));
   int offset=Math.Max(0,(cross-thickness)/2);
   return horizontal
    ?new Rectangle(area.X+start,area.Y+offset,length,thickness)
    :new Rectangle(area.X+offset,area.Y+start,thickness,length);
  }
  /* 箭头命中区（纯函数）：-1 起端箭头、+1 末端箭头、0 轨道/滑块。 */
  internal static int ArrowHit(Rectangle area,bool horizontal,Point point){
   int axis=horizontal?area.Width:area.Height;
   int along=horizontal?point.X-area.X:point.Y-area.Y;
   if(along<ArrowSize)return -1;
   if(along>=axis-ArrowSize)return 1;
   return 0;
  }
  Rectangle Thumb {get{return ThumbRect(ClientRectangle,horizontal,minimum,maximum,page,position,hover||dragging);}}
  public ResultScrollBar(ListView list):this(list,false){}
  public ResultScrollBar(ListView list,bool horizontal){
   owner=list;this.horizontal=horizontal;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
   BackColor=PanelTheme.Surface;Visible=false;TabStop=false;
   AccessibleRole=AccessibleRole.ScrollBar;
   AccessibleName=horizontal?"列表横向滚动条":"列表滚动条";
  }
  /* 横条冻结有效显隐（纯函数，Local39Tests 覆盖）：冻结期
     以按下时状态为准，不跟随帧内原生显隐翻转。 */
  internal static bool FrozenHorizontalVisible(bool freezeActive,bool frozenVisible,bool nativeVisible){
   return freezeActive?frozenVisible:nativeVisible;
  }
  public void RefreshFromOwner(){
   if(syncing||IsDisposed)return;syncing=true;
   try{
    if(owner.IsDisposed||owner.Disposing||owner.Parent==null||!owner.IsHandleCreated||!owner.Visible||SystemInformation.HighContrast){Visible=false;return;}
    /* local.39 横条冻结（原生侧在 ResultList 强制保持）：
       冻结隐藏时覆盖条直接藏、不读原生；冻结显示而原生
       暂缺（强制尚未落地）时按 owner 底边合成几何、保留
       上帧滑块指标，避免覆盖条跟着闪。 */
    var freezeList=owner as ResultList;
    /* local.41 详情三页签表去横条：覆盖横条恒不出（corner
       由两覆盖条显隐派生，随之不出），竖条不受影响。 */
    if(horizontal&&freezeList!=null&&freezeList.SuppressHorizontalBar){
     nativeKnown=false;Visible=false;return;
    }
    bool frozen=horizontal&&freezeList!=null&&freezeList.HorizontalFreezeActive;
    if(frozen&&!FrozenHorizontalVisible(true,freezeList.HorizontalFrozenVisible,false)){
     nativeKnown=false;Visible=false;return;
    }
    var bar=new BarInfo{Size=Marshal.SizeOf(typeof(BarInfo)),States=new uint[6]};var scroll=new ScrollInfo{Size=Marshal.SizeOf(typeof(ScrollInfo)),Mask=7};
    /* OBJID_VSCROLL=-5 / OBJID_HSCROLL=-6；SB_VERT=1 / SB_HORZ=0。 */
    int objectId=horizontal?-6:-5,kind=horizontal?0:1;
    bool nativeOk=GetScrollBarInfo(owner.Handle,objectId,ref bar)&&(bar.States[0]&0x8000)==0
     &&GetScrollInfo(owner.Handle,kind,ref scroll)&&scroll.Page!=0
     &&scroll.Max-scroll.Min+1>(int)scroll.Page;
    Rectangle screen;
    if(nativeOk){
     int oldPosition=position;minimum=scroll.Min;maximum=Math.Max(minimum,scroll.Max-(int)scroll.Page+1);page=(int)scroll.Page;position=Math.Max(minimum,Math.Min(maximum,scroll.Position));
     screen=Rectangle.FromLTRB(bar.Bounds.Left,bar.Bounds.Top,bar.Bounds.Right,bar.Bounds.Bottom);
     nativeRectWindow=ToOwnerWindow(screen);nativeKnown=true;
     RefreshGeometry(screen,oldPosition);
    }else if(frozen&&freezeList.HorizontalFrozenVisible){
     int strip=SystemInformation.HorizontalScrollBarHeight;
     var ownerScreen=owner.RectangleToScreen(new Rectangle(0,0,owner.Width,owner.Height));
     screen=new Rectangle(ownerScreen.X,ownerScreen.Bottom-strip,ownerScreen.Width,strip);
     nativeRectWindow=ToOwnerWindow(screen);nativeKnown=true;
     RefreshGeometry(screen,position);
    }else{nativeKnown=false;Visible=false;return;}
   }finally{syncing=false;}
  }
  /* 几何落地（原 RefreshFromOwner 后半）：宿主定位、失效旧/新
     矩形、BringToFront 口径不变，调用方已备好 screen 矩形。 */
  void RefreshGeometry(Rectangle screen,int oldPosition){
    var host=ScrollHost(owner);
    if(host==null){Visible=false;return;}
    var newBounds=Rectangle.Intersect(host.ClientRectangle,host.RectangleToClient(screen));
    var newPaintRect=new Rectangle(owner.PointToClient(screen.Location),screen.Size);
    /* local.34：Parent 变化单独记（BringToFront 只认它）；几何/
       位置未变直接返回不重绘。旧 Parent/旧矩形留着失效旧区。 */
    bool parentChanged=Parent!=host;
    bool geometryChanged=parentChanged||Bounds!=newBounds||paintRect!=newPaintRect;
    if(!geometryChanged&&oldPosition==position&&Visible==(newBounds.Width>0&&newBounds.Height>0))return;
    var oldBounds=Bounds;
    var oldPaintRect=paintRect;
    var oldParent=Parent;
    bool wasVisible=Visible;
    if(parentChanged)Parent=host;
    Bounds=newBounds;
    /* local.16：控件自身底色同步轨道色，主题切换/重排间隙不露旧色框。 */
    BackColor=TrackColor;
    paintRect=newPaintRect;
    Visible=Width>0&&Height>0;
    if(geometryChanged){
     /* 失效只旧/新矩形、非递归：旧区在旧宿主、新区在新宿主，
        owner 只失效旧/新 paintRect。同帧擦除由 DragSplitter
        帧 flush 的受影响根 Update 保证，这里不在 WM_PAINT
        路径里同步 Update（local.32 教训：堵 UI 线程）。 */
     if(oldParent!=null&&!oldParent.IsDisposed&&oldBounds.Width>0&&oldBounds.Height>0)
      oldParent.Invalidate(oldBounds,false);
     if(newBounds.Width>0&&newBounds.Height>0)host.Invalidate(newBounds,false);
     if(!owner.IsDisposed){
      if(oldPaintRect.Width>0&&oldPaintRect.Height>0)owner.Invalidate(oldPaintRect,false);
      if(newPaintRect.Width>0&&newPaintRect.Height>0)owner.Invalidate(newPaintRect,false);
     }
    }
    /* BringToFront 仅 Parent 变化（及不可见->可见这一刻：Parent
       在不可见时已挂上、当时没提 z 序，不补会被布局面板盖住）：
       每帧 BringToFront 会改 z 序触发整片重绘，是残影来源之一。 */
    if(Visible&&(parentChanged||!wasVisible))BringToFront();
    if(Visible)Invalidate();
  }
  internal void ScrollTo(int target){
   target=Math.Max(minimum,Math.Min(maximum,target));if(!owner.IsHandleCreated||owner.Items.Count==0)return;
   if(horizontal){
    /* LVM_SCROLL 的 wParam 为横向像素；GetScrollInfo 横向位置即像素。 */
    SendMessage(owner.Handle,0x1014,new IntPtr(target-position),IntPtr.Zero);
   }else{
    int rowHeight=Math.Max(1,owner.GetItemRect(0).Height);
    SendMessage(owner.Handle,0x1014,IntPtr.Zero,new IntPtr((target-position)*rowHeight)); // LVM_SCROLL uses pixels, supports 32-bit rows.
   }
   RefreshFromOwner();
  }
  /* 轨道色=列表自身底色（区域分层后各列表底色不同），
     滑块主题派生灰，拖动时强调色标记。 */
  Color TrackColor {get{return owner!=null&&!owner.IsDisposed?owner.BackColor:PanelTheme.Surface;}}
  /* 滑块/箭头颜色（local.17）：悬停与拖动都变强调色，
     常态滑块主题派生灰、箭头弱色。纯函数便于回归。 */
  internal static Color ThumbColor(bool hover,bool dragging){
   return hover||dragging?PanelTheme.Focus:PanelTheme.ScrollThumb;
  }
  internal static Color ArrowColor(bool hover,bool dragging){
   return hover||dragging?PanelTheme.Focus:PanelTheme.Muted;
  }
  /* 唯一绘制函数：控件自身与 PaintOnOwner（原生非客户区补画）共用，
     两条路径画出来完全一致。 */
  /* local.44：拖动快照覆盖层把条画进位图（同 PaintBar，
     坐标由调用方换算到快照矩形），条本体压覆盖层下，
     不双条、不差一帧。 */
  internal void PaintInto(Graphics graphics,Rectangle area){PaintBar(graphics,area);}
  void PaintBar(Graphics graphics,Rectangle area){
   using(var background=new SolidBrush(TrackColor))graphics.FillRectangle(background,area);
   var thumb=ThumbRect(area,horizontal,minimum,maximum,page,position,hover||dragging);
   if(thumb.Width<=0||thumb.Height<=0)return;
   graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   /* 两端箭头：常态弱文字色，悬停/拖动强调色，与滑块同色系。 */
   Color arrowColor=ArrowColor(hover,dragging);
   using(var brush=new SolidBrush(arrowColor)){
    int cx=area.X+area.Width/2,cy=area.Y+area.Height/2;
    if(horizontal){
     graphics.FillPolygon(brush,new[]{new Point(area.X+4,cy),new Point(area.X+10,cy-4),new Point(area.X+10,cy+4)});
     graphics.FillPolygon(brush,new[]{new Point(area.Right-4,cy),new Point(area.Right-10,cy-4),new Point(area.Right-10,cy+4)});
    }else{
     graphics.FillPolygon(brush,new[]{new Point(cx,area.Y+4),new Point(cx-4,area.Y+10),new Point(cx+4,area.Y+10)});
     graphics.FillPolygon(brush,new[]{new Point(cx,area.Bottom-4),new Point(cx-4,area.Bottom-10),new Point(cx+4,area.Bottom-10)});
    }
   }
   Color color=ThumbColor(hover,dragging);
   float radius=Math.Min(thumb.Width,thumb.Height)/2F;
   using(var path=PanelButton.RoundedPath(new RectangleF(thumb.X,thumb.Y,thumb.Width,thumb.Height),radius))
   using(var brush=new SolidBrush(color))graphics.FillPath(brush,path);
  }
  /* local.38 露边差集（纯函数，Local38Tests 覆盖）：N 原生条
     矩形减 C 覆盖条实际盖住的矩形，再按 owner 窗口矩形裁。
     正常覆盖时为空；覆盖被裁/隐藏（C 空或变窄）时等于露出的
     那截；N 本身不存在（空）时为空。坐标系由调用方统一。 */
  internal static Rectangle[] ExposedRects(Rectangle native,Rectangle cover,Rectangle clip){
   native=Rectangle.Intersect(native,clip);
   if(native.Width<=0||native.Height<=0)return new Rectangle[0];
   cover=Rectangle.Intersect(cover,native);
   if(cover.Width<=0||cover.Height<=0)return new[]{native};
   var parts=new System.Collections.Generic.List<Rectangle>();
   if(cover.X>native.X)parts.Add(new Rectangle(native.X,native.Y,cover.X-native.X,native.Height));
   if(cover.Right<native.Right)parts.Add(new Rectangle(cover.Right,native.Y,native.Right-cover.Right,native.Height));
   if(cover.Y>native.Y)parts.Add(new Rectangle(cover.X,native.Y,cover.Width,cover.Y-native.Y));
   if(cover.Bottom<native.Bottom)parts.Add(new Rectangle(cover.X,cover.Bottom,cover.Width,native.Bottom-cover.Bottom));
   return parts.ToArray();
  }
  /* 屏幕矩形换算到 owner 窗口坐标（GetWindowDC 原点）：显式用
     GetWindowRect 窗口原点，不靠无边框时客户/窗口原点重合。 */
  Rectangle ToOwnerWindow(Rectangle screen){
   NativeRect window;
   if(owner==null||!owner.IsHandleCreated||!GetWindowRect(owner.Handle,out window))return Rectangle.Empty;
   return new Rectangle(screen.X-window.Left,screen.Y-window.Top,screen.Width,screen.Height);
  }
  Rectangle OwnerWindowRect(){
   NativeRect window;
   if(owner==null||!owner.IsHandleCreated||!GetWindowRect(owner.Handle,out window))return Rectangle.Empty;
   return new Rectangle(0,0,window.Right-window.Left,window.Bottom-window.Top);
  }
  /* 只读重读当前原生条矩形（owner 窗口坐标）：判据与
     RefreshFromOwner 一致（信息失败/状态不可见/范围不需要条
     都算原生条不存在）。无副作用：不写 paintRect/缓存、不动
     Bounds/Visible、不 BringToFront、不 Invalidate。 */
  bool TryReadNativeRect(out Rectangle native){
   native=Rectangle.Empty;
   var bar=new BarInfo{Size=Marshal.SizeOf(typeof(BarInfo)),States=new uint[6]};
   var scroll=new ScrollInfo{Size=Marshal.SizeOf(typeof(ScrollInfo)),Mask=7};
   int objectId=horizontal?-6:-5,kind=horizontal?0:1;
   if(!GetScrollBarInfo(owner.Handle,objectId,ref bar)||(bar.States[0]&0x8000)!=0
    ||!GetScrollInfo(owner.Handle,kind,ref scroll)||scroll.Page==0
    ||scroll.Max-scroll.Min+1<=(int)scroll.Page)return false;
   native=ToOwnerWindow(Rectangle.FromLTRB(bar.Bounds.Left,bar.Bounds.Top,bar.Bounds.Right,bar.Bounds.Bottom));
   return native.Width>0&&native.Height>0;
  }
  /* 覆盖条此刻真实盖住的矩形（owner 窗口坐标）：真实 Bounds
     经屏幕换算并与宿主客户区求交（被宿主裁掉的部分不算盖住），
     不用重算的预期 newBounds。不可见/零宽/无宿主时为空。 */
  Rectangle CoverRectWindow(){
   if(!Visible||Parent==null||Parent.IsDisposed||!Parent.IsHandleCreated||Width<=0||Height<=0)return Rectangle.Empty;
   var screen=Rectangle.Intersect(Parent.RectangleToScreen(Bounds),Parent.RectangleToScreen(Parent.ClientRectangle));
   if(screen.Width<=0||screen.Height<=0)return Rectangle.Empty;
   return ToOwnerWindow(screen);
  }
  /* local.38 拖动期露边补画：local.37 后 Sato 实机仍见竖条
     轻微滞后、停手补齐。根因是帧后 WM_NCPAINT 把原生条刷回
     时 PaintOnOwner 拖动期整段跳过，露边要等帧末 force 才补。
     改为当场只填露边差集 N−C 的轨道色（不画滑块/箭头）：
     resize 同步进来（dirty）只读重读当前 N，帧末补发用上一帧
     已定几何；帧末 force 全画保留，实时布局与 dirty 守卫不变。
     原生条在而覆盖条隐藏/被裁零宽时差集为整条，必须补。 */
  bool ExposedPaintSuppressed(){
   if(owner==null||owner.IsDisposed||!owner.IsHandleCreated||!owner.Visible||SystemInformation.HighContrast)return true;
   var list=owner as ResultList;
   /* local.41 抑制横条的详情表不补画横条露边：原生条被
      翻转出来是中间态，MaintainHorizontalFreeze 压回，
      在此补画只会把白条画实。 */
   if(horizontal&&list!=null&&list.SuppressHorizontalBar)return true;
   /* local.40 横条冻结隐藏时不补画轨道条：原生条此刻若被
      翻转出来是中间态，MaintainHorizontalFreeze 会强制回去，
      在此按翻转态补画只会把闪烁画实。冻结显示时照常补边。 */
   if(horizontal&&list!=null&&list.HorizontalFreezeActive&&!list.HorizontalFrozenVisible)return true;
   return false;
  }
  /* local.48 露边差集画进拖动快照（外部核对缺口）：
     CaptureOverlay 原只画 bar.Bounds，露边差集
     N−C 里的原生条像素被 DrawToBitmap 原样截进
     快照成原生白边，PaintExposedEdge 直画又被
     覆盖层盖住补不上。差集按 TrackColor 填进
     快照图（owner 窗口坐标经屏幕换算到快照根
     客户区），覆盖条隐藏时差集为整条同样填。
     抑制口径与 PaintExposedEdge 一致。 */
  internal void PaintExposedInto(Graphics graphics,Control snapshotRoot){
   if(graphics==null||snapshotRoot==null||ExposedPaintSuppressed())return;
   Rectangle native;
   if(!TryReadNativeRect(out native))return;
   var exposed=ExposedRects(native,CoverRectWindow(),OwnerWindowRect());
   if(exposed.Length==0)return;
   NativeRect window;
   if(!GetWindowRect(owner.Handle,out window))return;
   using(var background=new SolidBrush(TrackColor))
    foreach(var part in exposed){
     var screen=new Rectangle(window.Left+part.X,
      window.Top+part.Y,part.Width,part.Height);
     var at=snapshotRoot.PointToClient(screen.Location);
     graphics.FillRectangle(background,
      new Rectangle(at,screen.Size));
    }
  }
  internal void PaintExposedEdge(){
   if(ExposedPaintSuppressed())return;
   var list=owner as ResultList;
   Rectangle native;
   if(list!=null&&list.ScrollBarsDirty){if(!TryReadNativeRect(out native))return;}
   else{if(!nativeKnown)return;native=nativeRectWindow;}
   var exposed=ExposedRects(native,CoverRectWindow(),OwnerWindowRect());
   if(exposed.Length==0)return;
   IntPtr dc=GetWindowDC(owner.Handle);if(dc==IntPtr.Zero)return;
   try{using(var graphics=Graphics.FromHdc(dc))
    using(var background=new SolidBrush(TrackColor))
     foreach(var part in exposed)graphics.FillRectangle(background,part);}
   finally{ReleaseDC(owner.Handle,dc);}
  }
  internal void PaintOnOwner(IntPtr printDc){PaintOnOwner(printDc,false);}
  internal void PaintOnOwner(IntPtr printDc,bool force){
   /* 拖动中间态不再整段跳过（local.38）：只补露边差集，
      全画仍等帧末 force/松手。WM_PRINT 照常全画。 */
   if(printDc==IntPtr.Zero&&!force&&DragSplitter.AnyDragging){PaintExposedEdge();return;}
   if(!Visible||owner.IsDisposed||Parent==null)return;
   bool release=printDc==IntPtr.Zero;IntPtr dc=release?GetWindowDC(owner.Handle):printDc;if(dc==IntPtr.Zero)return;
   try{using(var graphics=Graphics.FromHdc(dc))PaintBar(graphics,paintRect);}
   finally{if(release)ReleaseDC(owner.Handle,dc);}
  }
  protected override void OnPaintBackground(PaintEventArgs e){
   using(var background=new SolidBrush(TrackColor))e.Graphics.FillRectangle(background,ClientRectangle);
  }
  protected override void OnPaint(PaintEventArgs e){PaintBar(e.Graphics,ClientRectangle);}
  protected override void WndProc(ref Message message){
   /* 拖动期间 WM_PAINT 只走基类绘制自身，不做
      RefreshFromOwner 同步（移位由 owner 的 WM_SIZE 路径
      RefreshFromOwner 跟随，帧末 DragSplitter 统一上屏），
      避免 paint 路径改几何/ z 序造成残影与重入。 */
   base.WndProc(ref message);
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;owner.Focus();var thumb=Thumb;
   int arrow=ArrowHit(ClientRectangle,horizontal,e.Location);
   if(arrow!=0)ScrollTo(position+arrow*(horizontal?40:1));
   else if(thumb.Contains(e.Location)){dragging=true;grabOffset=horizontal?e.X-thumb.Left:e.Y-thumb.Top;Capture=true;Invalidate();}
   else{
    int point=horizontal?e.X:e.Y,thumbStart=horizontal?thumb.Left:thumb.Top;
    ScrollTo(position+(point<thumbStart?-page:page));
   }
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(!dragging)return;
   int axis=horizontal?Width:Height,thumbLength=horizontal?Thumb.Width:Thumb.Height;
   int point=horizontal?e.X:e.Y;
   int span=Math.Max(1,axis-ArrowSize*2-thumbLength);
   ScrollTo(minimum+(int)((long)Math.Max(0,Math.Min(span,point-grabOffset-ArrowSize))*(maximum-minimum)/span));
  }
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;Invalidate();}
  protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){dragging=false;Invalidate();}}
  protected override void OnMouseWheel(MouseEventArgs e){
   base.OnMouseWheel(e);
   if(horizontal){ScrollTo(position-(e.Delta/120)*40);return;}
   int lines=SystemInformation.MouseWheelScrollLines;ScrollTo(position-(e.Delta/120)*(lines<0?page:lines));
  }
 }

 /* 右下 corner：竖条与横条同时出现时原生会在交汇处留一块系统色，
    用同轨道色盖住，与两条滚动条同画同色。 */
 internal sealed class ResultScrollCorner : Control {
  readonly ListView owner;
  readonly ResultScrollBar vertical,horizontal;
  public ResultScrollCorner(ListView list,ResultScrollBar verticalBar,ResultScrollBar horizontalBar){
   owner=list;vertical=verticalBar;horizontal=horizontalBar;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
   Visible=false;TabStop=false;
  }
  Rectangle paintRect;
  internal Rectangle PaintRect {get{return paintRect;}}
  internal ListView Owner {get{return owner;}}
  internal void PaintInto(Graphics graphics,Rectangle area){
   using(var background=new SolidBrush(
    owner!=null&&!owner.IsDisposed?owner.BackColor:PanelTheme.Surface))
    graphics.FillRectangle(background,area);
  }
  /* local.37 与滚动条同口径：旧 corner 非客户区同步擦除，
     帧内移位后、上屏前填 owner 底色（含隐藏路径）。 */
  internal void EraseOldPaintRect(Rectangle oldRect){
   if(oldRect.Width<=0||oldRect.Height<=0)return;
   if(Visible&&oldRect==paintRect)return;
   if(owner==null||owner.IsDisposed||!owner.IsHandleCreated||!owner.Visible)return;
   IntPtr dc=GetWindowDC(owner.Handle);if(dc==IntPtr.Zero)return;
   try{using(var graphics=Graphics.FromHdc(dc))
    using(var background=new SolidBrush(owner.BackColor))
     graphics.FillRectangle(background,oldRect);}
   finally{ReleaseDC(owner.Handle,dc);}
  }
  public void RefreshFromOwner(){
   if(IsDisposed||owner.IsDisposed||!vertical.Visible||!horizontal.Visible||vertical.Parent==null){Visible=false;return;}
   var newBounds=new Rectangle(vertical.Left,horizontal.Top,vertical.Width,horizontal.Height);
   if(Parent==vertical.Parent&&Bounds==newBounds&&Visible)return;
   var oldBounds=Bounds;var oldParent=Parent;
   bool wasVisible=Visible;
   bool parentChanged=Parent!=vertical.Parent;
   if(parentChanged)Parent=vertical.Parent;
   Bounds=newBounds;
   /* local.34 与滚动条同口径：失效只旧/新矩形非递归，
      BringToFront 仅 Parent 变化。 */
   if(oldParent!=null&&oldBounds.Width>0)oldParent.Invalidate(oldBounds,false);
   if(Parent!=null&&newBounds.Width>0)Parent.Invalidate(newBounds,false);
   BackColor=owner!=null&&!owner.IsDisposed?owner.BackColor:PanelTheme.Surface;
   paintRect=new Rectangle(vertical.PaintRect.Left,horizontal.PaintRect.Top,vertical.PaintRect.Width,horizontal.PaintRect.Height);
   Visible=Width>0&&Height>0;
   if(Visible&&(parentChanged||!wasVisible))BringToFront();
   if(Visible)Invalidate();
  }
  void PaintCorner(Graphics graphics,Rectangle area){
   Color track=owner!=null&&!owner.IsDisposed?owner.BackColor:PanelTheme.Surface;
   using(var background=new SolidBrush(track))graphics.FillRectangle(background,area);
  }
  internal void PaintOnOwner(IntPtr printDc){PaintOnOwner(printDc,false);}
  internal void PaintOnOwner(IntPtr printDc,bool force){
   if(printDc==IntPtr.Zero&&!force&&DragSplitter.AnyDragging)return; /* 中间态跳过，帧末 force 补画 */
   if(!Visible||owner.IsDisposed||Parent==null)return;
   IntPtr dc=printDc;
   bool release=false;
   if(dc==IntPtr.Zero){dc=GetWindowDC(owner.Handle);release=true;}
   if(dc==IntPtr.Zero)return;
   try{using(var graphics=Graphics.FromHdc(dc))PaintCorner(graphics,paintRect);}
   finally{if(release)ReleaseDC(owner.Handle,dc);}
  }
  [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr window);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
  protected override void OnPaintBackground(PaintEventArgs e){PaintCorner(e.Graphics,ClientRectangle);}
  protected override void OnPaint(PaintEventArgs e){PaintCorner(e.Graphics,ClientRectangle);}
 }
}

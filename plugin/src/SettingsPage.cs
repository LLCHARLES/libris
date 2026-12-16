using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LibrarySearch {
 /* 设置界面（local.42 重设计，local.43 按效果图
    ui-mockup-settings.html 严格对照修正）：左侧竖排导航
    （库目录/外观/更新/帮助），右侧内容滚动；页面
    Background 底、分组卡片 Card 层色+发丝边框+圆角，
    卡片内每行发丝分隔线（最后一行不加）；选中态统一
    加粗+香槟黄指示条/描边。搜索工具栏分组已删
    （自定义保留搜索面板筛选图标入口）；符号外观内嵌
    展开、改动即时保存；界面主题色块直选（迷你预览+
    勾选+hex）+背景/强调 hex 自定义保留。
    local.44：分区首次进入才建+构建期 SuspendLayout+
    字体枚举延后到下拉打开，修打开/进外观页慢，布局不变。
    local.45：44 后首次进外观仍慢——44 只 Suspend 了
    section/stack，卡片/行/文本三层 AutoSize TableLayout
    每加一行仍逐层重测，且构建时分区不可见、宽度未定，
    显示瞬间才在真实宽度全树布局+建约180个句柄+首绘
    （截图整页文字空白即此中间态）。修法：构建期整树
    SuspendLayout（容器创建即挂起、建完自底向上恢复+
    按最终 bounds 一次 PerformLayout）、标签/等宽字体
    缓存（原每标签新建 Font）、设置打开后 idle 300ms
    预建外观分区（点击进入只剩显示+绘制）、显示时
    整树 Invalidate 防不可见构建的失效时序留空白。 */

 /* 开关：自绘轨道+圆钮，香槟黄强调开态（效果图 .switch）；
    Checked 语义与 CheckBox 一致，宿主读写不变。 */
 internal sealed class ToggleSwitch : Control {
  bool isChecked,hover;
  public event EventHandler CheckedChanged;
  [System.ComponentModel.DesignerSerializationVisibility(
   System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public bool Checked {
   get{return isChecked;}
   set{if(isChecked==value)return;isChecked=value;Invalidate();
    if(CheckedChanged!=null)CheckedChanged(this,EventArgs.Empty);}
  }
  public ToggleSwitch(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw
    |ControlStyles.Selectable|ControlStyles.StandardClick,true);
   Size=new Size(44,24);TabStop=true;Cursor=Cursors.Hand;
   AccessibleRole=AccessibleRole.CheckButton;
  }
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   Color track=!Enabled?PanelTheme.Hover
    :isChecked?PanelTheme.Primary:hover?PanelTheme.Selection:PanelTheme.Border;
   var rect=new RectangleF(1,3,Width-2,Height-6);
   using(var path=PanelButton.RoundedPath(rect,(Height-6)/2F))
   using(var brush=new SolidBrush(track))e.Graphics.FillPath(brush,path);
   int d=Height-10;
   int x=isChecked?Width-d-4:4;
   using(var brush=new SolidBrush(Color.White))
    e.Graphics.FillEllipse(brush,x,5,d,d);
   if(Focused&&ShowFocusCues)
    using(var pen=new Pen(PanelTheme.Focus){DashStyle=System.Drawing.Drawing2D.DashStyle.Dot})
     e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
  }
  protected override void OnClick(EventArgs e){
   if(Enabled)Checked=!isChecked;
   base.OnClick(e);
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override bool IsInputKey(Keys keyData){
   return (keyData&Keys.KeyCode)==Keys.Space||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){
    Checked=!isChecked;e.Handled=true;e.SuppressKeyPress=true;}
   base.OnKeyDown(e);
  }
 }

 /* 分段控件（效果图 .seg-ctl）：外框发丝边、段间分隔线，
    选中 accent-soft 底+加粗+Ink，未选中 Muted。 */
 internal sealed class SegmentedControl : Control {
  readonly string[] items;
  int selectedIndex;
  public event EventHandler SelectedIndexChanged;
  [System.ComponentModel.DesignerSerializationVisibility(
   System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public int SelectedIndex {
   get{return selectedIndex;}
   set{int next=Math.Max(0,Math.Min(items.Length-1,value));
    if(selectedIndex==next)return;selectedIndex=next;Invalidate();
    if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}
  }
  /* 选中段是否加粗（纯判据，Local43Tests 覆盖）。 */
  internal static bool SegmentBold(int index,int selected){return index==selected;}
  public SegmentedControl(params string[] options){
   items=options??new string[0];
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw
    |ControlStyles.Selectable|ControlStyles.StandardClick,true);
   Height=28;TabStop=true;Cursor=Cursors.Hand;
   AccessibleRole=AccessibleRole.RadioButton;
  }
  protected override void OnPaint(PaintEventArgs e){
   if(items.Length==0)return;
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   var outer=new RectangleF(0.5F,0.5F,Width-1,Height-1);
   using(var path=PanelButton.RoundedPath(outer,4F))
   using(var brush=new SolidBrush(PanelTheme.Card))
    e.Graphics.FillPath(brush,path);
   int w=Width/items.Length;
   for(int i=0;i<items.Length;i++){
    var rect=new Rectangle(i*w,0,i==items.Length-1?Width-i*w:w,Height);
    bool active=SegmentBold(i,selectedIndex);
    if(active){
     var inner=new RectangleF(rect.X+1,1,rect.Width-2,Height-2);
     using(var path=PanelButton.RoundedPath(inner,3F))
     using(var brush=new SolidBrush(PanelTheme.Selection))
      e.Graphics.FillPath(brush,path);
    }
    if(i>0)using(var pen=new Pen(PanelTheme.RowLine))
     e.Graphics.DrawLine(pen,rect.X,1,rect.X,Height-2);
    Font font=active?new Font(Font.FontFamily,Font.Size,FontStyle.Bold):Font;
    try{
     SmoothText.Draw(e.Graphics,items[i],font,rect,
      active?PanelTheme.Ink:PanelTheme.Muted,
      TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter
      |TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }finally{if(font!=Font)font.Dispose();}
   }
   using(var path=PanelButton.RoundedPath(outer,4F))
   using(var pen=new Pen(Focused&&ShowFocusCues?PanelTheme.Focus:PanelTheme.Border))
    e.Graphics.DrawPath(pen,path);
  }
  protected override void OnMouseDown(MouseEventArgs e){
   if(Enabled&&items.Length>0&&e.Button==MouseButtons.Left){
    Focus();
    SelectedIndex=Math.Max(0,Math.Min(items.Length-1,e.X*items.Length/Math.Max(1,Width)));
   }
   base.OnMouseDown(e);
  }
  protected override bool IsInputKey(Keys keyData){
   Keys key=keyData&Keys.KeyCode;
   return key==Keys.Left||key==Keys.Right||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&e.KeyCode==Keys.Left){SelectedIndex=selectedIndex-1;e.Handled=true;}
   else if(Enabled&&e.KeyCode==Keys.Right){SelectedIndex=selectedIndex+1;e.Handled=true;}
   base.OnKeyDown(e);
  }
 }

 /* 左侧导航项（效果图 .nav button）：选中 surface2 底+
    加粗+左侧 2px 香槟黄指示条，未选中 Muted。 */
 internal sealed class SettingsNavButton : Control {
  bool active,hover;
  [System.ComponentModel.DesignerSerializationVisibility(
   System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public bool Active {get{return active;}set{if(active!=value){active=value;Invalidate();}}}
  /* 选中导航是否加粗（纯判据，Local43Tests 覆盖）。 */
  internal static bool NavBold(bool isActive){return isActive;}
  public SettingsNavButton(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw
    |ControlStyles.Selectable|ControlStyles.StandardClick,true);
   TabStop=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.PushButton;
  }
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   if(active||hover){
    var rect=new RectangleF(0.5F,0.5F,Width-1,Height-1);
    using(var path=PanelButton.RoundedPath(rect,4F))
    using(var brush=new SolidBrush(active?PanelTheme.Selection:PanelTheme.Hover))
     e.Graphics.FillPath(brush,path);
   }
   if(active)using(var brush=new SolidBrush(PanelTheme.Focus))
    e.Graphics.FillRectangle(brush,0,7,2,Math.Max(0,Height-14));
   Font font=NavBold(active)
    ?new Font(Font.FontFamily,Font.Size,FontStyle.Bold):Font;
   try{
    SmoothText.Draw(e.Graphics,Text,font,
     new Rectangle(12,0,Math.Max(0,Width-16),Height),
     active||hover?PanelTheme.Ink:PanelTheme.Muted,
     TextFormatFlags.Left|TextFormatFlags.VerticalCenter
     |TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   }finally{if(font!=Font)font.Dispose();}
   if(Focused&&ShowFocusCues)
    using(var pen=new Pen(PanelTheme.Focus){DashStyle=System.Drawing.Drawing2D.DashStyle.Dot})
     e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button==MouseButtons.Left&&Enabled)Focus();
   base.OnMouseDown(e);
  }
  protected override bool IsInputKey(Keys keyData){
   Keys key=keyData&Keys.KeyCode;
   return key==Keys.Space||key==Keys.Enter||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){
    e.Handled=true;if(e.KeyCode==Keys.Enter)e.SuppressKeyPress=true;
    OnClick(EventArgs.Empty);
   }
   base.OnKeyDown(e);
  }
 }

 /* 主题预设色块（效果图 .swatch）：迷你界面预览+名称+
    选中勾+hex 行；选中香槟黄描边（双线）+名称加粗。 */
 internal sealed class ThemePresetSwatch : Control {
  readonly string preset;
  /* local.44：预设主题/派生色构造时算一次缓存，Paint 不再
     每次 FromPreset+Derive（迷你预览绘制本身只有几个矩形）。 */
  readonly UiTheme presetTheme;
  readonly ThemePalette presetPalette;
  static readonly Font HexFont=new Font("Consolas",8F);
  bool active,hover;
  [System.ComponentModel.DesignerSerializationVisibility(
   System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public bool Active {get{return active;}set{if(active!=value){active=value;Invalidate();}}}
  public string Preset {get{return preset;}}
  /* 选中预设是否加粗+勾（纯判据，Local43Tests 覆盖）。 */
  internal static bool SwatchEmphasized(bool isActive){return isActive;}
  public ThemePresetSwatch(string presetName){
   preset=presetName;
   presetTheme=UiTheme.FromPreset(presetName);
   presetPalette=ThemePalette.Derive(presetTheme);
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw
    |ControlStyles.Selectable|ControlStyles.StandardClick,true);
   TabStop=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.RadioButton;
   AccessibleName="主题预设 "+presetName;
  }
  protected override void OnPaint(PaintEventArgs e){
   var theme=presetTheme;
   var palette=presetPalette;
   var g=e.Graphics;
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   var outer=new RectangleF(0.5F,0.5F,Width-1,Height-1);
   using(var path=PanelButton.RoundedPath(outer,5F))
   using(var brush=new SolidBrush(PanelTheme.Card))g.FillPath(brush,path);
   var preview=new RectangleF(8,8,Math.Max(10,Width-16),44);
   using(var path=PanelButton.RoundedPath(preview,3F)){
    using(var brush=new SolidBrush(palette.Background))g.FillPath(brush,path);
    g.SetClip(path);
    using(var brush=new SolidBrush(palette.Card))
     g.FillRectangle(brush,preview.X,preview.Y,preview.Width,13);
    using(var brush=new SolidBrush(palette.Accent))
     g.FillRectangle(brush,preview.Right-30,preview.Y+4,22,6);
    using(var brush=new SolidBrush(palette.Border))
     g.FillRectangle(brush,preview.X+8,preview.Y+21,preview.Width*0.62F,5);
    using(var brush=new SolidBrush(palette.RowLine))
     g.FillRectangle(brush,preview.X+8,preview.Y+31,preview.Width*0.44F,5);
    g.ResetClip();
   }
   bool emphasized=SwatchEmphasized(active);
   Font labelFont=emphasized
    ?new Font(Font.FontFamily,Font.Size,FontStyle.Bold):Font;
   try{
    SmoothText.Draw(g,preset,labelFont,
     new Rectangle(8,56,Math.Max(10,Width-36),18),PanelTheme.Ink,
     TextFormatFlags.Left|TextFormatFlags.VerticalCenter
     |TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
   }finally{if(labelFont!=Font)labelFont.Dispose();}
   if(emphasized)
    SmoothText.Draw(g,"✓",Font,new Rectangle(Width-26,56,18,18),
     PanelTheme.Focus,
     TextFormatFlags.Right|TextFormatFlags.VerticalCenter
     |TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
   SmoothText.Draw(g,theme.Background+" · "+theme.Accent,HexFont,
     new Rectangle(8,74,Math.Max(10,Width-16),16),PanelTheme.Faint,
     TextFormatFlags.Left|TextFormatFlags.VerticalCenter
     |TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   using(var path=PanelButton.RoundedPath(outer,5F))
   using(var pen=new Pen(active?PanelTheme.Focus
    :hover?PanelTheme.Faint:PanelTheme.Border,active?1.5F:1F))
    g.DrawPath(pen,path);
   if(active){
    var inner=new RectangleF(2.5F,2.5F,Width-5,Height-5);
    using(var path=PanelButton.RoundedPath(inner,4F))
    using(var pen=new Pen(PanelTheme.Focus))g.DrawPath(pen,path);
   }
   if(Focused&&ShowFocusCues)
    using(var pen=new Pen(PanelTheme.Focus){DashStyle=System.Drawing.Drawing2D.DashStyle.Dot})
     g.DrawRectangle(pen,0,0,Width-1,Height-1);
  }
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button==MouseButtons.Left&&Enabled)Focus();
   base.OnMouseDown(e);
  }
  protected override bool IsInputKey(Keys keyData){
   Keys key=keyData&Keys.KeyCode;
   return key==Keys.Space||key==Keys.Enter||base.IsInputKey(keyData);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(Enabled&&(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter)){
    e.Handled=true;if(e.KeyCode==Keys.Enter)e.SuppressKeyPress=true;
    OnClick(EventArgs.Empty);
   }
   base.OnKeyDown(e);
  }
 }

 /* 分组卡片（效果图 .group）：Card 层色+发丝边框+圆角；
    弱化组（.group.weak）透明底+虚线边框。 */
 internal sealed class SettingsCard : Panel {
  public bool Weak;
  public SettingsCard(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint
    |ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   BackColor=PanelTheme.Card;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var brush=new SolidBrush(PanelTheme.Background))
    g.FillRectangle(brush,ClientRectangle);
   var rect=new RectangleF(0.5F,0.5F,Width-1,Height-1);
   using(var path=PanelButton.RoundedPath(rect,5F)){
    if(!Weak)using(var brush=new SolidBrush(PanelTheme.Card))
     g.FillPath(brush,path);
    using(var pen=new Pen(PanelTheme.RowLine)){
     if(Weak)pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
     g.DrawPath(pen,path);
    }
   }
  }
 }

 internal sealed class SettingsPage : UserControl {
  readonly Panel[] sections=new Panel[4];
  readonly SettingsNavButton[] navigation=new SettingsNavButton[4];
  readonly ToggleSwitch automatic=new ToggleSwitch(),beta=new ToggleSwitch(),
   download3d=new ToggleSwitch(),autoAdopt=new ToggleSwitch();
  readonly Dictionary<string,Action> actions;
  readonly string root,local;
  readonly Action<UiTheme> themeChanged;
  readonly Action<SymbolAppearance> appearanceChanged;
  readonly ThemePresetSwatch[] presetButtons=new ThemePresetSwatch[2];
  readonly ThemeColorField themeBackground=new ThemeColorField();
  readonly ThemeColorField themeAccent=new ThemeColorField();
  readonly Label themeError=new Label();
  bool themeLoading;
  readonly AppearancePreview appearancePreview=new AppearancePreview();
  readonly SegmentedControl appearancePreset=new SegmentedControl("现代浅色","经典 AD","自定义");
  readonly SegmentedControl appearanceBackground=new SegmentedControl("白色","浅灰");
  readonly SegmentedControl appearanceWidth=new SegmentedControl("细","中","粗");
  readonly ThemedComboBox appearanceFont=new ThemedComboBox();
  readonly NumericUpDown nameSize=new NumericUpDown(),numberSize=new NumericUpDown(),
   labelSize=new NumericUpDown(),radius=new NumericUpDown();
  readonly ToggleSwitch fillBody=new ToggleSwitch(),rounded=new ToggleSwitch(),
   deduplicate=new ToggleSwitch(),showComment=new ToggleSwitch();
  readonly Dictionary<string,ColorField> appearanceColors=
   new Dictionary<string,ColorField>();
  readonly Label appearanceError=new Label();
  bool appearanceLoading;
  /* local.44 打开慢修法：四分区不再构造时全建。默认只建
     库目录，其余首次进入 ShowSection 才建（外观最重：
     7 个颜色字段+预览+字体框等上百控件）。主题/外观初值
     存下供延后构建；开关字段本身常驻，离开设置读值不变。 */
  readonly bool[] sectionBuilt=new bool[4];
  Panel contentHost;
  /* local.45 idle 预建外观分区（见文件头注释）。 */
  readonly Timer prebuildTimer=new Timer{Interval=300};
  /* local.49 外观换方法（Sato 质问第二次改坏）：
     布局冻结路线整段放弃——46 冻 stack 把默认高
     100px 锁死只剩第一卡片，47 算总高/塌陷自愈
     仍在冻结上叠补丁，48 整树冻结后外观又只剩
     界面主题深灰卡片一角、toggle 仍 773-825ms。
     老师定位 toggle 慢是等句柄：BuildSection 从不
     显式建句柄、预建没落地，首次显示才建约 180
     个句柄（日志 build/layout=0、frozen=1 全耗
     toggle）。新方法：分区常驻 + 预建句柄——都在
     控件树里、句柄都在、同一时刻只有一个
     Visible；预建 Dock=None+显式 bounds 短暂可见
     在真实尺寸自然布局后隐藏，切换只翻 Visible+
     Enabled、整树 Invalidate 防旧色。AutoSize
     全程不关、行列样式不改、stack 高度由自然
     布局决定，没有任何冻结高度能裁内容；保留
     stack 高 vs 内容底边塌陷校验断言（校验失败
     自然重排，不冻结）。宽度变化 200ms 防抖
     自然重排。内容完整优先，速度靠 idle 预建把
     构建+句柄+首布局付在点击之前；shown 日志
     toggle/layout/stack 供实机核对（预建命中应
     toggle≈0、layout≈0、stack 为内容全高）。 */
  readonly TableLayoutPanel[] sectionStacks=new TableLayoutPanel[4];
  /* 各分区上次自然布局的宽度；同宽切换不重排，
     宽度变了切入时自然重排（不冻结、不裁内容）。 */
  readonly int[] sectionLayoutWidth=new int[4];
  readonly bool[] sectionShownOnce=new bool[4];
  int currentSection;
  /* 宽度变化防抖自然重排（local.46 起保留；
     local.49 接管宽度时机：拖宽窄只记几何、
     section bounds 不跟随，松手 200ms 后一次
     自然重排，AutoSize 不逐帧 1.3s 重测）。 */
  readonly Timer relayoutTimer=new Timer{Interval=200};
  /* local.49 toggle 定位打点：预建 frozen=1 后仍
     700ms+ 说明不能只靠预建句柄断言治好，须拆段
     定位 700ms 等什么。shown 日志拆 toggleVisible/
     toggleFront/toggleResume 三段 + invalidate，
     首绘由 section Paint 事件打 firstPaint，
     并记 GDI/USER 句柄数：句柄已预建而
     toggleVisible 仍大=等 ShowWindow 级联/布局
     失效，toggle 小而 firstPaint 大=等首绘，
     句柄数异常涨=句柄泄漏/重复创建。 */
  readonly System.Diagnostics.Stopwatch[] firstPaintWatch=
   new System.Diagnostics.Stopwatch[4];
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern int GetGuiResources(IntPtr process,int flags);
  [System.Runtime.InteropServices.DllImport("kernel32.dll")]
  static extern IntPtr GetCurrentProcess();
  static string GuiCounts(){
   try{
    return "gdi="+GetGuiResources(GetCurrentProcess(),0)
     +" user="+GetGuiResources(GetCurrentProcess(),1);
   }catch(Exception){return "gdi=? user=?";}
  }
  UiTheme initialTheme;
  SymbolAppearance initialAppearance;
  bool fontsLoaded;
  public Action SelectedAction {get;private set;}
  public event Action CloseRequested;
  public event Action<Action> ActionRequested;
  public bool Automatic {get{return automatic.Checked;}}
  public bool IncludeBeta {get{return beta.Checked;}}
  public bool Download3dByDefault {get{return download3d.Checked;}}
  public bool AutoAdoptEdits {get{return autoAdopt.Checked;}}
  public SettingsPage(string libraryRoot,string localRoots,string appearanceLabel,
   string themeLabel,string toolbarLabel,bool autoUpdate,bool includeBeta,
   Dictionary<string,Action> commands,bool default3d=true,bool autoAdoptEdits=true,
   UiTheme theme=null,SymbolAppearance appearance=null,
   Action<UiTheme> onThemeChanged=null,
   Action<SymbolAppearance> onAppearanceChanged=null){
   root=libraryRoot;local=localRoots;actions=commands;
   themeChanged=onThemeChanged;appearanceChanged=onAppearanceChanged;
   AutoScaleMode=AutoScaleMode.None;
   BackColor=PanelTheme.Background;ForeColor=PanelTheme.Ink;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,
    BackColor=PanelTheme.Background,Padding=Padding.Empty};
   shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));
   shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   shell.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
   Controls.Add(shell);
   var navHost=new Panel{Dock=DockStyle.Fill,BackColor=PanelTheme.Background};
   navHost.Paint+=(s,e)=>{
    using(var pen=new Pen(PanelTheme.RowLine))
     e.Graphics.DrawLine(pen,navHost.Width-1,0,navHost.Width-1,navHost.Height);
   };
   var nav=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,
    BackColor=PanelTheme.Background,Padding=new Padding(8,10,8,8)};
   nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   string[] names={"库目录","外观","更新","帮助"};
   for(int i=0;i<names.Length;i++){
    int index=i;
    nav.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
    var button=new SettingsNavButton{Text=names[i],Dock=DockStyle.Fill,
     Margin=new Padding(0,0,0,2),AccessibleName=names[i]+"设置"};
    button.Click+=(s,e)=>ShowSection(index);
    navigation[i]=button;nav.Controls.Add(button,0,i);
   }
   nav.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   nav.RowStyles.Add(new RowStyle(SizeType.Absolute,20));
   var navVersion=new Label{Text="v"+ReleaseInfo.DisplayVersion,Dock=DockStyle.Fill,
    BackColor=PanelTheme.Background,ForeColor=PanelTheme.Faint,
    Font=MonoFont,Padding=new Padding(10,2,0,0),
    Margin=Padding.Empty};
   nav.Controls.Add(navVersion,0,5);
   navHost.Controls.Add(nav);
   shell.Controls.Add(navHost,0,0);
   contentHost=new Panel{Dock=DockStyle.Fill,BackColor=PanelTheme.Background};
   shell.Controls.Add(contentHost,1,0);
   for(int i=0;i<sections.Length;i++){
    /* local.49 常驻：Dock=None 显式 bounds，都在
       树里、句柄预建，同一时刻只有一个 Visible。 */
    sections[i]=new Panel{Dock=DockStyle.None,AutoScroll=true,
     BackColor=PanelTheme.Background,Visible=false,
     Enabled=false};
    sectionLayoutWidth[i]=-1;
    int paintIndex=i;
    sections[i].Paint+=(s,e)=>{
     var watch=firstPaintWatch[paintIndex];
     if(watch==null)return;
     firstPaintWatch[paintIndex]=null;
     UserLog.Write("Settings section "+paintIndex
      +" firstPaint in "+watch.ElapsedMilliseconds
      +"ms after shown "+GuiCounts());
    };
    contentHost.Controls.Add(sections[i]);
   }
   /* 内容区宽度变化：当前分区 200ms 防抖后自然
      重排（拖宽窄不逐帧全树度量）；首次定尺寸
      （bounds 空/未布局）立即排，不留空白。隐藏
      分区 bounds 不动、切入时按新宽排。 */
   contentHost.Resize+=(s,e)=>{
    if(IsDisposed||contentHost.Width<=0
     ||contentHost.Height<=0)return;
    if(currentSection<0||currentSection>=sections.Length
     ||!sectionBuilt[currentSection])return;
    var section=sections[currentSection];
    if(section.Width<=0
     ||sectionLayoutWidth[currentSection]<0){
     long handleMs,layoutMs;
     PrepareSection(currentSection,true,
      out handleMs,out layoutMs);
     section.Visible=true;section.Enabled=true;
     section.BringToFront();
    }else if(section.Bounds!=contentHost.ClientRectangle){
     /* 拖动中只记几何不改 section bounds，AutoSize
        子树不被逐帧触发重排；停 200ms 后 tick
        一次定 bounds+自然布局。 */
     relayoutTimer.Stop();relayoutTimer.Start();
    }
   };
   relayoutTimer.Tick+=(s,e)=>{
    relayoutTimer.Stop();
    if(IsDisposed||currentSection<0
     ||currentSection>=sections.Length
     ||!sectionBuilt[currentSection]
     ||contentHost.Width<=0)return;
    var timer=System.Diagnostics.Stopwatch.StartNew();
    long handleMs,layoutMs;
    PrepareSection(currentSection,true,
     out handleMs,out layoutMs);
    sections[currentSection].Visible=true;
    sections[currentSection].Enabled=true;
    sections[currentSection].BringToFront();
    sections[currentSection].Invalidate(true);
    UserLog.Write("Settings section "+currentSection
     +" relayout after resize in "
     +timer.ElapsedMilliseconds+"ms width="
     +sections[currentSection].Width+" stack="
     +(sectionStacks[currentSection]!=null
      ?sectionStacks[currentSection].Height:0));
   };
   var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,
    BackColor=PanelTheme.Background,Padding=new Padding(16,6,16,6)};
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));
   shell.SetColumnSpan(footer,2);
   footer.Paint+=(s,e)=>{
    using(var pen=new Pen(PanelTheme.RowLine))
     e.Graphics.DrawLine(pen,0,0,footer.Width,0);
   };
   footer.Controls.Add(new Label{Text="Libris \u00b7 \u62fe\u5143 v"+ReleaseInfo.DisplayVersion,
    Dock=DockStyle.Fill,BackColor=PanelTheme.Background,ForeColor=PanelTheme.Faint,
    Font=new Font("Consolas",8.5F),
    TextAlign=ContentAlignment.MiddleLeft},0,0);
   var close=new PanelButton{Text="完成",Dock=DockStyle.Fill,Kind=PanelButtonKind.Primary};
   close.Click+=(s,e)=>{if(CloseRequested!=null)CloseRequested();};
   footer.Controls.Add(close,1,0);
   shell.Controls.Add(footer,0,1);
   automatic.Checked=autoUpdate;beta.Checked=includeBeta;
   download3d.Checked=default3d;autoAdopt.Checked=autoAdoptEdits;
   automatic.AccessibleName="每天自动检查更新";
   beta.AccessibleName="接收预览版更新";
   download3d.AccessibleName="获取元件时同时获取 3D 模型";
   autoAdopt.AccessibleName="自动采纳总库修改";
   initialTheme=UiTheme.Effective(theme);
   initialAppearance=SymbolAppearance.Effective(appearance);
   prebuildTimer.Tick+=(s,e)=>{prebuildTimer.Stop();PrebuildNext();};
   BuildSection(0);
   PanelTheme.StyleTree(this);
   ShowSection(0);
  }
  static TableLayoutPanel Stack(Panel section){
   var stack=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,
    BackColor=PanelTheme.Background,Padding=new Padding(18,16,18,20)};
   stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   /* local.45 整树挂起：容器创建即 SuspendLayout，
      BuildSection 建完自底向上统一恢复。 */
   stack.SuspendLayout();
   section.Controls.Add(stack);
   return stack;
  }
  static void ResumeRecursive(Control control){
   foreach(Control child in control.Controls)ResumeRecursive(child);
   control.ResumeLayout(false);
  }
  static void SuspendRecursive(Control control){
   control.SuspendLayout();
   foreach(Control child in control.Controls)SuspendRecursive(child);
  }
  static void AddRow(TableLayoutPanel stack,Control control){
   stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   stack.Controls.Add(control,0,stack.RowCount++);
  }
  /* local.45 字体缓存：外观分区约50个标签原各新建
     Font（只有 9.5/8.5×粗/细四种），GDI 字体对象逐个
     建是构建成本之一；缓存共享不 Dispose。 */
  static readonly Dictionary<string,Font> LabelFonts=
   new Dictionary<string,Font>();
  static Font LabelFont(float size,bool bold){
   string key=size+"|"+bold;
   Font font;
   if(!LabelFonts.TryGetValue(key,out font)){
    font=new Font("Microsoft YaHei UI",size,
     bold?FontStyle.Bold:FontStyle.Regular);
    LabelFonts[key]=font;
   }
   return font;
  }
  static readonly Font MonoFont=new Font("Consolas",8.5F);
  static Label TextLabel(string text,Color color,bool bold=false,float size=9.5F){
   return new Label{Text=text,AutoSize=true,Dock=DockStyle.Top,
    BackColor=PanelTheme.Card,ForeColor=color,
    Font=LabelFont(size,bold),
    Margin=Padding.Empty};
  }
  void GroupTitle(TableLayoutPanel stack,string text,bool first=false){
   var label=TextLabel(text,PanelTheme.Faint,true,8.5F);
   label.BackColor=PanelTheme.Background;
   label.Margin=new Padding(0,first?0:20,0,6);
   AddRow(stack,label);
  }
  TableLayoutPanel Card(TableLayoutPanel stack,bool weak=false){
   var card=new SettingsCard{Dock=DockStyle.Top,AutoSize=true,Weak=weak,
    Padding=new Padding(14,2,14,2),Margin=Padding.Empty};
   var inner=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,
    BackColor=weak?PanelTheme.Background:PanelTheme.Card,
    Padding=Padding.Empty,Margin=Padding.Empty};
   inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   inner.Tag=weak?PanelTheme.Background:PanelTheme.Card;
   card.SuspendLayout();inner.SuspendLayout();
   card.Controls.Add(inner);
   AddRow(stack,card);
   return inner;
  }
  /* 行分隔判据（纯函数，Local43Tests 覆盖）：卡片内
     非首行之前加发丝线，首行不加。 */
  internal static bool RowNeedsDivider(int existingRows){return existingRows>0;}
  static void Divider(TableLayoutPanel cardStack){
   if(!RowNeedsDivider(cardStack.RowCount))return;
   var line=new Panel{Height=1,Dock=DockStyle.Top,
    BackColor=PanelTheme.RowLine,Margin=Padding.Empty};
   AddRow(cardStack,line);
  }
  void SettingRow(TableLayoutPanel stack,string title,string description,
   Control right,int rightWidth){
   Divider(stack);
   Color rowBack=stack.Tag is Color?(Color)stack.Tag:PanelTheme.Card;
   var row=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,
    BackColor=rowBack,Padding=new Padding(0,11,0,11),
    Margin=Padding.Empty};
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,rightWidth));
   var texts=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,
    BackColor=rowBack,Padding=new Padding(0,0,14,0)};
   row.SuspendLayout();texts.SuspendLayout();
   texts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   if(!string.IsNullOrEmpty(title)){
    texts.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var titleLabel=TextLabel(title,PanelTheme.Ink);
    titleLabel.BackColor=rowBack;
    texts.Controls.Add(titleLabel,0,0);
   }
   if(!string.IsNullOrEmpty(description)){
    int descRow=texts.RowCount;
    texts.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var desc=TextLabel(description,PanelTheme.Muted,false,8.5F);
    desc.BackColor=rowBack;
    desc.AutoSize=false;desc.Dock=DockStyle.Fill;desc.Height=30;
    desc.Margin=new Padding(0,string.IsNullOrEmpty(title)?0:3,0,0);
    texts.Controls.Add(desc,0,descRow);
    /* local.44：宽度没变不重复 MeasureText，高度没变不赋值，
       断 Resize→改高→再布局的级联（构造期行宽反复变）。 */
    int lastDescWidth=-1;
    row.Resize+=(s,e)=>{
     int width=Math.Max(60,row.ClientSize.Width-rightWidth-14);
     if(width==lastDescWidth)return;
     lastDescWidth=width;
     int height=TextRenderer.MeasureText(description,desc.Font,
      new Size(width,0),TextFormatFlags.WordBreak).Height+2;
     if(desc.Height!=height)desc.Height=height;
    };
   }
   row.Controls.Add(texts,0,0);
   if(right!=null){
    right.Anchor=AnchorStyles.Right|AnchorStyles.Top;
    right.Margin=new Padding(0,2,0,2);
    row.Controls.Add(right,1,0);
   }
   AddRow(stack,row);
  }
  PanelButton SmallButton(string title,string key,int width=72){
   var button=new PanelButton{Text=title,Kind=PanelButtonKind.Command,
    Width=width,Height=28,AccessibleName=title};
   button.Click+=(s,e)=>{
    Action action;
    if(actions!=null&&actions.TryGetValue(key,out action)){
     SelectedAction=action;
     if(ActionRequested!=null)ActionRequested(action);
    }
   };
   return button;
  }
  void CommandRow(TableLayoutPanel stack,string title,string description,
   string key,string buttonText="打开"){
   SettingRow(stack,title,description,SmallButton(buttonText,key,72),80);
  }
  void PathRow(TableLayoutPanel stack,string path,string description,
   string openKey,string changeKey,string changeText="更改…",string openText="打开"){
   Divider(stack);
   var row=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,
    BackColor=PanelTheme.Card,Padding=new Padding(0,11,0,11)};
   int buttonsWidth=(openKey!=null?(openText.Length>2?80:64):0)+(changeKey!=null?72:0);
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,buttonsWidth));
   var texts=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1,
    BackColor=PanelTheme.Card,Padding=new Padding(0,0,14,0)};
   row.SuspendLayout();texts.SuspendLayout();
   texts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   texts.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   var pathLabel=new Label{Text=path,Dock=DockStyle.Top,AutoEllipsis=true,
    BackColor=PanelTheme.Card,ForeColor=PanelTheme.Muted,
    Font=MonoFont,Margin=Padding.Empty};
   texts.Controls.Add(pathLabel,0,0);
   if(!string.IsNullOrEmpty(description)){
    texts.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var desc=TextLabel(description,PanelTheme.Muted,false,8.5F);
    desc.AutoSize=false;desc.Dock=DockStyle.Fill;desc.Height=30;
    desc.Margin=new Padding(0,3,0,0);
    texts.Controls.Add(desc,0,1);
    int lastDescWidth=-1;
    row.Resize+=(s,e)=>{
     int width=Math.Max(60,row.ClientSize.Width-buttonsWidth-14);
     if(width==lastDescWidth)return;
     lastDescWidth=width;
     int height=TextRenderer.MeasureText(description,desc.Font,
      new Size(width,0),TextFormatFlags.WordBreak).Height+2;
     if(desc.Height!=height)desc.Height=height;
    };
   }
   row.Controls.Add(texts,0,0);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,
    BackColor=PanelTheme.Card,WrapContents=false,Margin=Padding.Empty,
    Padding=Padding.Empty};
   buttons.SuspendLayout();
   if(openKey!=null){
    var open=SmallButton(openText,openKey,openText.Length>2?72:56);
    open.Margin=new Padding(0,2,6,2);buttons.Controls.Add(open);
   }
   if(changeKey!=null){
    var change=SmallButton(changeText,changeKey,64);
    change.Margin=new Padding(0,2,0,2);buttons.Controls.Add(change);
   }
   row.Controls.Add(buttons,1,0);
   AddRow(stack,row);
  }
  void BuildLibrarySection(TableLayoutPanel stack){
   GroupTitle(stack,"在线获取",true);
   var online=Card(stack);
   SettingRow(online,"获取元件时同时获取 3D 模型",
    "取消勾选后先获取符号和封装，也可在元件详情中单独补齐 3D。",download3d,52);
   GroupTitle(stack,"元件保存位置");
   var save=Card(stack);
   PathRow(save,root,
    "下载的符号、封装和模型保存在这里；放置时配套库会复制到工程 Libraries\\LibrarySearch。更改目录不会搬移已有文件。",
    "openRoot","changeRoot");
   SettingRow(save,"刷新已下载元件","重新扫描保存目录，更新已下载元件列表。",
    SmallButton("刷新","reload",56),64);
   SettingRow(save,"自动采纳总库修改",
    "开启后，改好工程总库或已下载总库，下一次放置时自动采纳修改，不用再点下面的按钮；关闭则恢复手动采纳。",
    autoAdopt,52);
   GroupTitle(stack,"本地元件库");
   var localCard=Card(stack);
   PathRow(localCard,
    string.IsNullOrWhiteSpace(local)?"尚未选择本地库目录":local,null,
    "scanLocal","chooseLocal","选择…","重新扫描");
   GroupTitle(stack,"总库维护");
   var maintenance=Card(stack,true);
   SettingRow(maintenance,"修复已下载总库…","总库文件损坏或与缓存不一致时使用。",
    SmallButton("修复…","repairUnified",64),72);
   SettingRow(maintenance,"采纳总库修改…",null,
    SmallButton("采纳…","adoptUnified",64),72);
   SettingRow(maintenance,"采纳工程总库修改…",null,
    SmallButton("采纳…","adoptProjectUnified",64),72);
  }
  void BuildAppearanceSection(TableLayoutPanel stack,UiTheme theme,
   SymbolAppearance appearance){
   GroupTitle(stack,"界面主题",true);
   var themeCard=Card(stack);
   var swatches=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,
    BackColor=PanelTheme.Card,Padding=new Padding(0,12,0,4),Margin=Padding.Empty};
   swatches.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   swatches.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   swatches.SuspendLayout();
   string[] presets=UiTheme.PresetNames();
   for(int i=0;i<presetButtons.Length&&i<presets.Length;i++){
    string preset=presets[i];
    var swatch=new ThemePresetSwatch(preset){Dock=DockStyle.Fill,Height=96,
     Margin=new Padding(i==0?0:5,0,i==0?5:0,0)};
    swatch.Click+=(s,e)=>{
     var chosen=UiTheme.FromPreset(preset);
     themeLoading=true;
     try{themeBackground.Value=chosen.Background;themeAccent.Value=chosen.Accent;}
     finally{themeLoading=false;}
     RaiseTheme(preset);
    };
    presetButtons[i]=swatch;
    swatches.Controls.Add(swatch,i,0);
   }
   AddRow(themeCard,swatches);
   SettingRow(themeCard,"背景颜色",null,themeBackground,198);
   SettingRow(themeCard,"强调颜色",null,themeAccent,198);
   themeBackground.Changed+=()=>{if(!themeLoading)RaiseTheme(null);};
   themeAccent.Changed+=()=>{if(!themeLoading)RaiseTheme(null);};
   var reset=new PanelButton{Text="恢复默认",Kind=PanelButtonKind.Command,
    Width=72,Height=28,AccessibleName="恢复默认主题"};
   reset.Click+=(s,e)=>{
    var chosen=new UiTheme();
    themeLoading=true;
    try{themeBackground.Value=chosen.Background;themeAccent.Value=chosen.Accent;}
    finally{themeLoading=false;}
    RaiseTheme(chosen.Preset);
   };
   SettingRow(themeCard,null,
    "背景色与强调色互相独立。面板层次、边框、文字和选中/悬停状态都由这两个颜色自动派生，预览区（原理图、封装、3D）使用同一套颜色。改动即时保存。",
    reset,80);
   themeError.BackColor=PanelTheme.Background;themeError.ForeColor=PanelTheme.Error;
   /* local.46 固定行高：冻结布局后错误文本出现不改
      stack 总高（原 AutoSize 空标签约同高，视觉不变）。 */
   themeError.AutoSize=false;themeError.Height=16;themeError.Dock=DockStyle.Top;
   AddRow(stack,themeError);
   LoadTheme(theme);
   GroupTitle(stack,"符号外观");
   var appearanceCard=Card(stack);
   appearancePreview.Height=200;appearancePreview.Dock=DockStyle.Top;
   appearancePreview.Margin=new Padding(0,12,0,4);
   AddRow(appearanceCard,appearancePreview);
   appearancePreset.Width=220;
   SettingRow(appearanceCard,"外观方案",null,appearancePreset,228);
   appearanceBackground.Width=140;
   SettingRow(appearanceCard,"预览底色",null,appearanceBackground,148);
   foreach(var pair in new[]{new[]{"主体填充","BodyFill"},
    new[]{"主体边框","BorderColor"},
    new[]{"图形填充","GraphicFillColor"},
    new[]{"图形边框","GraphicBorderColor"},new[]{"引脚","PinColor"},
    new[]{"名称与正文","TextColor"},
    new[]{"引脚编号","PinNumberColor"},new[]{"极性文字","AccentColor"}}){
    var editor=new ColorField{Width=190};
    appearanceColors.Add(pair[1],editor);
    SettingRow(appearanceCard,pair[0],null,editor,198);
    editor.Changed+=AppearanceCustomChanged;
   }
   appearanceFont.DropDownStyle=ComboBoxStyle.DropDownList;
   appearanceFont.FlatStyle=FlatStyle.Flat;
   appearanceFont.BackColor=PanelTheme.Input;
   appearanceFont.ForeColor=PanelTheme.Ink;
   appearanceFont.Width=190;
   /* local.44：InstalledFontCollection 枚举全部已装字体
      是打开外观页最贵的一步（GDI 枚举+逐族建 FontFamily），
      延后到字体下拉首次打开才枚举；构造期只放当前字体
      （LoadAppearance 补入并选中），外观不变。 */
   appearanceFont.DropDown+=(s,e)=>LoadFontList();
   SettingRow(appearanceCard,"字体",null,appearanceFont,198);
   SizeSettingRow(appearanceCard,"引脚名称字号",nameSize,5,14);
   SizeSettingRow(appearanceCard,"引脚编号字号",numberSize,5,14);
   SizeSettingRow(appearanceCard,"位号字号",labelSize,5,14);
   appearanceWidth.Width=140;
   SettingRow(appearanceCard,"图形线宽",null,appearanceWidth,148);
   SizeSettingRow(appearanceCard,"圆角半径 (mil)",radius,10,50);
   SettingRow(appearanceCard,"填充主体",null,fillBody,52);
   SettingRow(appearanceCard,"矩形主体圆角",null,rounded,52);
   SettingRow(appearanceCard,"隐藏与编号相同的引脚名称",null,deduplicate,52);
   SettingRow(appearanceCard,"显示型号",null,showComment,52);
   SettingRow(appearanceCard,null,
    "外观应用于之后下载的元件与搜索预览的原理图符号（经典 AD 为官方原图），已有工程中的元件不会自动改变。改动即时保存。",
    null,0);
   appearanceError.BackColor=PanelTheme.Background;
   appearanceError.ForeColor=PanelTheme.Error;
   appearanceError.AutoSize=false;appearanceError.Height=16;
   appearanceError.Dock=DockStyle.Top;
   AddRow(stack,appearanceError);
   appearancePreset.SelectedIndexChanged+=(s,e)=>{
    if(appearanceLoading)return;
    if(appearancePreset.SelectedIndex==0)LoadAppearance(new SymbolAppearance());
    else if(appearancePreset.SelectedIndex==1)
     LoadAppearance(SymbolAppearance.Classic());
    RaiseAppearance();
   };
   appearanceBackground.SelectedIndexChanged+=(s,e)=>AppearanceCustomChanged();
   appearanceWidth.SelectedIndexChanged+=(s,e)=>AppearanceCustomChanged();
   appearanceFont.SelectedIndexChanged+=(s,e)=>AppearanceCustomChanged();
   foreach(var size in new[]{nameSize,numberSize,labelSize,radius})
    size.ValueChanged+=(s,e)=>AppearanceCustomChanged();
   foreach(var toggle in new[]{fillBody,rounded,deduplicate,showComment})
    toggle.CheckedChanged+=(s,e)=>AppearanceCustomChanged();
   LoadAppearance(appearance);
   RaiseAppearancePreviewOnly();
  }
  void SizeSettingRow(TableLayoutPanel stack,string title,NumericUpDown input,
   int min,int max){
   input.Minimum=min;input.Maximum=max;input.Width=90;
   input.BackColor=PanelTheme.Input;input.ForeColor=PanelTheme.Ink;
   SettingRow(stack,title,null,input,98);
  }
  void LoadTheme(UiTheme theme){
   themeLoading=true;
   try{themeBackground.Value=theme.Background;themeAccent.Value=theme.Accent;}
   finally{themeLoading=false;}
   RefreshPresetButtons(theme.Preset);
  }
  void RefreshPresetButtons(string preset){
   string[] presets=UiTheme.PresetNames();
   for(int i=0;i<presetButtons.Length;i++)
    if(presetButtons[i]!=null)
     presetButtons[i].Active=i<presets.Length&&presets[i]==preset;
  }
  void RaiseTheme(string preset){
   if(!themeBackground.IsValid||!themeAccent.IsValid){
    themeError.Text="颜色请使用 #RRGGBB 格式。";return;}
   themeError.Text="";
   var theme=UiTheme.Effective(new UiTheme{
    Background=themeBackground.Value,Accent=themeAccent.Value,Preset=preset});
   RefreshPresetButtons(theme.Preset);
   if(themeChanged!=null)themeChanged(theme);
  }
  void LoadFontList(){
   if(fontsLoaded)return;
   fontsLoaded=true;
   string selected=Convert.ToString(appearanceFont.SelectedItem);
   var timer=System.Diagnostics.Stopwatch.StartNew();
   string[] names;
   using(var installed=new System.Drawing.Text.InstalledFontCollection())
    names=installed.Families.Select(f=>f.Name)
     .OrderBy(n=>n).ToArray();
   /* 补列表会改 SelectedIndex，压住事件免得误标「自定义」。 */
   bool wasLoading=appearanceLoading;appearanceLoading=true;
   appearanceFont.BeginUpdate();
   try{
    appearanceFont.Items.Clear();
    appearanceFont.Items.AddRange(names.Cast<object>().ToArray());
    if(!string.IsNullOrEmpty(selected)
     &&!appearanceFont.Items.Contains(selected))
     appearanceFont.Items.Add(selected);
    appearanceFont.SelectedItem=selected;
   }finally{appearanceFont.EndUpdate();appearanceLoading=wasLoading;}
   UserLog.Write("Settings font list "+names.Length+" families in "
    +timer.ElapsedMilliseconds+"ms");
  }
  void LoadAppearance(SymbolAppearance style){
   appearanceLoading=true;
   try{
    appearancePreset.SelectedIndex=
     style.Mode=="Classic"?1:style.Mode=="Custom"?2:0;
    appearanceBackground.SelectedIndex=style.Background=="#F8F9FA"?1:0;
    appearanceColors["BodyFill"].Value=style.BodyFill;
    appearanceColors["BorderColor"].Value=style.BorderColor;
    appearanceColors["PinColor"].Value=
     string.IsNullOrWhiteSpace(style.PinColor)?style.BorderColor:style.PinColor;
    appearanceColors["GraphicFillColor"].Value=
     string.IsNullOrWhiteSpace(style.GraphicFillColor)?"#0000FF":style.GraphicFillColor;
    appearanceColors["GraphicBorderColor"].Value=
     string.IsNullOrWhiteSpace(style.GraphicBorderColor)?"#0000FF":style.GraphicBorderColor;
    appearanceColors["TextColor"].Value=style.TextColor;
    appearanceColors["PinNumberColor"].Value=style.PinNumberColor;
    appearanceColors["AccentColor"].Value=style.AccentColor;
    if(!appearanceFont.Items.Contains(style.FontFamily))
     appearanceFont.Items.Add(style.FontFamily);
    appearanceFont.SelectedItem=style.FontFamily;
    nameSize.Value=style.PinNameSize;numberSize.Value=style.PinNumberSize;
    labelSize.Value=style.LabelSize;
    appearanceWidth.SelectedIndex=style.LineWidth;
    radius.Value=style.CornerRadius;
    fillBody.Checked=style.FillBody;rounded.Checked=style.RoundedCorners;
    deduplicate.Checked=style.HideDuplicatePinNames;
    showComment.Checked=style.ShowComment;
   }finally{appearanceLoading=false;}
  }
  SymbolAppearance ReadAppearance(){
   return new SymbolAppearance{
    Mode=appearancePreset.SelectedIndex==1?"Classic"
     :appearancePreset.SelectedIndex==2?"Custom":"Modern",
    Background=appearanceBackground.SelectedIndex==1?"#F8F9FA":"#FFFFFF",
    BodyFill=appearanceColors["BodyFill"].Value,
    BorderColor=appearanceColors["BorderColor"].Value,
    PinColor=appearanceColors["PinColor"].Value,
    GraphicFillColor=appearanceColors["GraphicFillColor"].Value,
    GraphicBorderColor=appearanceColors["GraphicBorderColor"].Value,
    TextColor=appearanceColors["TextColor"].Value,
    PinNumberColor=appearanceColors["PinNumberColor"].Value,
    AccentColor=appearanceColors["AccentColor"].Value,
    FontFamily=Convert.ToString(appearanceFont.SelectedItem),
    PinNameSize=(int)nameSize.Value,PinNumberSize=(int)numberSize.Value,
    LabelSize=(int)labelSize.Value,LineWidth=appearanceWidth.SelectedIndex,
    CornerRadius=(int)radius.Value,FillBody=fillBody.Checked,
    RoundedCorners=rounded.Checked,
    HideDuplicatePinNames=deduplicate.Checked,
    ShowComment=showComment.Checked};
  }
  void AppearanceCustomChanged(){
   if(appearanceLoading)return;
   appearanceLoading=true;
   try{appearancePreset.SelectedIndex=2;}finally{appearanceLoading=false;}
   RaiseAppearance();
  }
  void RaiseAppearancePreviewOnly(){
   try{
    var style=SymbolAppearance.Effective(ReadAppearance());
    appearancePreview.Style=style;appearancePreview.Invalidate();
    appearanceError.Text="";
   }catch(Exception failure){appearanceError.Text=failure.Message;}
  }
  void RaiseAppearance(){
   if(appearanceLoading)return;
   try{
    var style=SymbolAppearance.Effective(ReadAppearance());
    appearancePreview.Style=style;appearancePreview.Invalidate();
    appearanceError.Text="";
    if(appearanceChanged!=null)appearanceChanged(style);
   }catch(Exception failure){appearanceError.Text=failure.Message;}
  }
  void BuildUpdateSection(TableLayoutPanel stack){
   GroupTitle(stack,"版本更新",true);
   var card=Card(stack);
   SettingRow(card,"当前版本 v"+ReleaseInfo.DisplayVersion,
    "安装更新前请保存工程并关闭 AD。",
    SmallButton("立即检查","checkUpdate",72),80);
   SettingRow(card,"每天自动检查更新",null,automatic,52);
   SettingRow(card,"接收预览版更新","预览版包含尚未正式发布的功能，可能不稳定。",
    beta,52);
   var note=TextLabel("更新偏好会在离开设置时保存。",PanelTheme.Faint,false,8.5F);
   note.BackColor=PanelTheme.Background;
   note.Margin=new Padding(0,10,0,0);
   AddRow(stack,note);
   var websiteCard=Card(stack);
   websiteCard.Parent.Margin=new Padding(0,14,0,0);
   CommandRow(websiteCard,"打开官网下载页",null,"website");
  }
  void BuildHelpSection(TableLayoutPanel stack){
   GroupTitle(stack,"使用帮助",true);
   var help=Card(stack);
   CommandRow(help,"使用指南",null,"onlineHelp");
   CommandRow(help,"离线使用指南",null,"help");
   CommandRow(help,"元件使用须知",null,"notice");
   GroupTitle(stack,"问题反馈");
   var feedback=Card(stack);
   CommandRow(feedback,"导出诊断信息…",
    "遇到问题时可导出诊断信息并提交反馈。文件不会自动发送。",
    "feedback","导出…");
   CommandRow(feedback,"打开反馈页面",null,"feedbackPage");
   CommandRow(feedback,"关于 Libris",null,"about","查看");
  }
  /* 首次进入才建分区（local.44）；local.45 整树挂起：
     section/stack/卡片/行/文本容器创建即 SuspendLayout，
     每加一行不再逐层 AutoSize 重测；建完自底向上恢复，
     并按最终 bounds（contentHost 客户区）一次
     PerformLayout——不可见分区 Dock 不分配 bounds，
     不预设宽度则显示瞬间才在真实宽度全树重排。
     耗时记 UserLog，实机可回看哪一分区慢。 */
  void BuildSection(int index){
   if(index<0||index>=sections.Length||sectionBuilt[index])return;
   sectionBuilt[index]=true;
   var timer=System.Diagnostics.Stopwatch.StartNew();
   var section=sections[index];
   section.SuspendLayout();
   try{
    var stack=Stack(section);
    sectionStacks[index]=stack;
    if(index==0)BuildLibrarySection(stack);
    else if(index==1)BuildAppearanceSection(stack,initialTheme,initialAppearance);
    else if(index==2)BuildUpdateSection(stack);
    else BuildHelpSection(stack);
   }catch{
    ResumeRecursive(section);
    throw;
   }
   ResumeRecursive(section);
   if(contentHost!=null&&contentHost.IsHandleCreated
    &&contentHost.Width>0&&contentHost.Height>0)
    section.Bounds=contentHost.ClientRectangle;
   section.PerformLayout();
   if(section.Width>0)
    sectionLayoutWidth[index]=section.Width;
   PanelTheme.StyleTree(section);
   UserLog.Write("Settings section "+index+" built in "
    +timer.ElapsedMilliseconds+"ms");
  }
  /* 分区是否已建（纯判据，Local44Tests 覆盖懒建语义）。 */
  internal bool SectionBuilt(int index){
   return index>=0&&index<sectionBuilt.Length&&sectionBuilt[index];}
  /* local.49 预建句柄：整树逐控件 CreateControl
     显式建句柄，首次显示不再付约 180 个句柄创建
     （toggle 慢根因）。返回句柄数供日志/测试核对
     预建真落地。 */
  internal static int EnsureHandles(Control control){
   if(control==null||control.IsDisposed)return 0;
   int count=0;
   try{
    if(!control.IsHandleCreated)control.CreateControl();
   }catch(Exception){}
   if(control.IsHandleCreated)count++;
   foreach(Control child in control.Controls)
    count+=EnsureHandles(child);
   return count;
  }
  static int CountControls(Control control){
   if(control==null)return 0;
   int count=1;
   foreach(Control child in control.Controls)
    count+=CountControls(child);
   return count;
  }
  /* 内容底边（塌陷校验断言保留，local.47 口径）：
     stack 高必须容下末行底边且远超默认 100。 */
  internal static int StackContentBottom(
   TableLayoutPanel stack){
   int bottom=0;
   if(stack!=null)foreach(Control child in stack.Controls)
    if(child.Bottom>bottom)bottom=child.Bottom;
   return bottom+(stack!=null?stack.Padding.Bottom:0);
  }
  internal static bool StackCollapsed(
   TableLayoutPanel stack){
   return stack==null||stack.Height<200
    ||StackContentBottom(stack)>stack.Height+2;
  }
  /* 分区准备（local.49 常驻法）：构建（首次）→
     Dock=None 显式 bounds 定到内容区 → 整树建
     句柄 → 短暂可见在真实尺寸自然布局（宽度变
     或塌陷校验失败才排）→ 非目标分区隐藏回
     常驻。AutoSize/行列样式全程不动，stack 高
     度自然布局，内容不可能被冻结高度裁掉。 */
  int PrepareSection(int index,bool front,
   out long handleMs,out long layoutMs){
   handleMs=0;layoutMs=0;
   BuildSection(index);
   var section=sections[index];
   var stage=System.Diagnostics.Stopwatch.StartNew();
   if(contentHost!=null&&contentHost.Width>0
    &&contentHost.Height>0
    &&section.Bounds!=contentHost.ClientRectangle)
    section.Bounds=contentHost.ClientRectangle;
   int handles=EnsureHandles(section);
   handleMs=stage.ElapsedMilliseconds;
   stage.Restart();
   bool needLayout=section.Width>0
    &&(sectionLayoutWidth[index]!=section.Width
     ||StackCollapsed(sectionStacks[index]));
   if(needLayout){
    bool wasVisible=section.Visible;
    section.Visible=true;
    if(!front&&currentSection>=0
     &&currentSection<sections.Length
     &&currentSection!=index
     &&sectionBuilt[currentSection])
     sections[currentSection].BringToFront();
    section.PerformLayout();
    if(StackCollapsed(sectionStacks[index])
     &&sectionStacks[index]!=null)
     sectionStacks[index].PerformLayout();
    sectionLayoutWidth[index]=section.Width;
    if(!front)section.Visible=false;
    else if(!wasVisible&&index!=currentSection){
     /* 目标分区保持可见，ShowSection 随即隐藏其余，
        同步段内无绘制中间态。 */
    }
   }
   layoutMs=stage.ElapsedMilliseconds;
   if(!front){
    section.Visible=false;section.Enabled=false;
   }
   if(handles>0&&!sectionShownOnce[index])
    UserLog.Write("Settings section "+index
     +" resident handles="+handles+"/"
     +CountControls(section)
     +" handleMs="+handleMs+" layoutMs="+layoutMs
     +" width="+section.Width
     +" stack="+(sectionStacks[index]!=null
      ?sectionStacks[index].Height:0)
     +" bottom="+StackContentBottom(sectionStacks[index]));
   return handles;
  }
  /* idle 预建（local.45 起，local.49 改常驻法）：
     设置打开 300ms 后逐个预建未建分区（外观优先，
     再更新/帮助），构建+句柄+首布局在 idle 付掉，
     点击只剩 Visible 切换+绘制。抢先点击走
     ShowSection 同步同一路径。 */
  internal void PrebuildAppearance(){
   if(IsDisposed||sectionBuilt[1])return;
   var timer=System.Diagnostics.Stopwatch.StartNew();
   long handleMs,layoutMs;
   PrepareSection(1,false,out handleMs,out layoutMs);
   UserLog.Write("Settings appearance prebuilt idle in "
    +timer.ElapsedMilliseconds+"ms (handles="
    +handleMs+" layout="+layoutMs
    +" width="+sections[1].Width
    +" stack="+(sectionStacks[1]!=null
     ?sectionStacks[1].Height:0)+")");
  }
  void PrebuildNext(){
   if(IsDisposed||!Visible)return;
   foreach(int index in new[]{1,2,3}){
    if(sectionBuilt[index])continue;
    if(index==1)PrebuildAppearance();
    else{
     long handleMs,layoutMs;
     PrepareSection(index,false,out handleMs,out layoutMs);
    }
    break;
   }
   if(!sectionBuilt[1]||!sectionBuilt[2]||!sectionBuilt[3])
    prebuildTimer.Start();
  }
  protected override void OnVisibleChanged(EventArgs e){
   base.OnVisibleChanged(e);
   if(Visible&&(!sectionBuilt[1]||!sectionBuilt[2]
    ||!sectionBuilt[3]))prebuildTimer.Start();
   else prebuildTimer.Stop();
  }
  protected override void Dispose(bool disposing){
   if(disposing){prebuildTimer.Dispose();relayoutTimer.Dispose();}
   base.Dispose(disposing);
  }
  /* 切换分区（local.49 常驻法）：目标分区准备好
     （预建命中句柄/布局全就绪）后只翻 Visible+
     Enabled、整树 Invalidate 防旧色（48 重复进入
     跳过失效是内容缺失疑因之一，失效便宜、绘制
     只画可见区）。同一时刻只有一个 Visible。
     shown 日志拆 toggle 三段+首绘+GDI/USER
     定位耗时，stack/bottom 核对内容全高。 */
  public void ShowSection(int index){
   var timer=System.Diagnostics.Stopwatch.StartNew();
   if(index<0||index>=sections.Length)return;
   relayoutTimer.Stop();
   bool wasBuilt=sectionBuilt[index];
   bool repeat=sectionShownOnce[index];
   long handleMs,layoutMs;
   int handles=PrepareSection(index,true,
    out handleMs,out layoutMs);
   long buildMs=timer.ElapsedMilliseconds;
   int previous=currentSection;
   currentSection=index;
   /* toggle 三段打点（见 firstPaintWatch 注释）：
      visible=Visible/Enabled 状态翻转（只改真变
      的，旧分区先藏后禁用、目标先显后启用，减
      ShowWindow/绘制级联），front=BringToFront，
      resume=整树 ResumeLayout(false)。 */
   var stage=System.Diagnostics.Stopwatch.StartNew();
   SuspendRecursive(sections[index]);
   long suspendMs=stage.ElapsedMilliseconds;
   stage.Restart();
   for(int i=0;i<sections.Length;i++)
    navigation[i].Active=i==index;
   if(previous>=0&&previous<sections.Length
    &&previous!=index&&sectionBuilt[previous]
    &&sections[previous].Visible)
    sections[previous].Visible=false;
   if(!sections[index].Visible)sections[index].Visible=true;
   if(!sections[index].Enabled)sections[index].Enabled=true;
   for(int i=0;i<sections.Length;i++)
    if(i!=index&&sectionBuilt[i]&&sections[i].Enabled)
     sections[i].Enabled=false;
   long toggleVisibleMs=stage.ElapsedMilliseconds;
   stage.Restart();
   sections[index].BringToFront();
   long toggleFrontMs=stage.ElapsedMilliseconds;
   stage.Restart();
   ResumeRecursive(sections[index]);
   long toggleResumeMs=stage.ElapsedMilliseconds;
   stage.Restart();
   firstPaintWatch[index]=
    System.Diagnostics.Stopwatch.StartNew();
   sections[index].Invalidate(true);
   sectionShownOnce[index]=true;
   long invalidateMs=stage.ElapsedMilliseconds;
   UserLog.Write("Settings section "+index+" shown in "
    +timer.ElapsedMilliseconds+"ms (build="+buildMs
    +(wasBuilt?"(hit)":"")+" handles="+handleMs
    +" handlesCount="+handles
    +" layout="+layoutMs+" suspend="+suspendMs
    +" toggleVisible="+toggleVisibleMs
    +" toggleFront="+toggleFrontMs
    +" toggleResume="+toggleResumeMs
    +" invalidate="+invalidateMs
    +" width="+sections[index].Width
    +" stack="+(sectionStacks[index]!=null
     ?sectionStacks[index].Height:0)
    +" bottom="+StackContentBottom(sectionStacks[index])
    +" repeat="+(repeat?1:0)+" "+GuiCounts()+")");
  }
 }
}

using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LibrarySearch {
 /* 主题设置页：背景色与强调色两个独立颜色，其余语义色自动派生。
    改动即时预览（Changed），保存后持久化（Saved）。
    需求见 writing-block.md 第二节。 */
 internal sealed class ThemeColorField : UserControl {
  readonly TextBox input=new TextBox();
  readonly Panel sample=new Panel();
  /* local.44：原生 Button 在 AD 宿主里文字不可见（浅色整排
     空白，ForeColor/FlatStyle 都写了仍不见），换自绘
     PanelButton 按 PanelTheme 画字，深浅都可见。 */
  readonly PanelButton pick=new PanelButton();
  static readonly Font HexFont=new Font("Consolas",9.5F);
  public event Action Changed;
  static readonly Regex Hex=new Regex("^#[0-9A-Fa-f]{6}$",RegexOptions.Compiled);
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public string Value {
   get{return input.Text.Trim().ToUpperInvariant();}
   set{input.Text=value;}
  }
  public bool IsValid {get{return Hex.IsMatch(Value);}}
  public ThemeColorField(){
   /* local.43 定宽同 ColorField：色片 26 + hex 88 + 选择… 72，
      总宽写死，hex 完整 7 字符不被挤截断、按钮必可见。 */
   /* local.45 扁平化同 ColorField（差异证据与几何见
      PanelPages.ColorField 注释）：去内层 TableLayout+
      Dock=Fill，显式 Bounds 逐像素不变，pick 显式字体。 */
   Height=30;Width=190;BackColor=PanelTheme.Card;
   sample.Bounds=new Rectangle(0,5,26,20);
   sample.BorderStyle=BorderStyle.FixedSingle;sample.Tag=PanelTheme.KeepColorTag;
   Controls.Add(sample);
   input.Bounds=new Rectangle(34,3,80,24);
   input.BackColor=PanelTheme.Background;input.ForeColor=PanelTheme.Ink;
   input.BorderStyle=BorderStyle.FixedSingle;input.MaxLength=7;input.CharacterCasing=CharacterCasing.Upper;
   input.Font=HexFont;
   Controls.Add(input);
   pick.Text="选择…";pick.Kind=PanelButtonKind.Command;
   pick.Bounds=new Rectangle(122,2,64,26);
   pick.Font=DrawCache.UiFont();
   pick.AccessibleName="选择颜色";
   Controls.Add(pick);
   input.TextChanged+=(s,e)=>{RefreshSample();if(Changed!=null)Changed();};
   pick.Click+=(s,e)=>{
    Color start;
    if(!TryParse(Value,out start))start=Color.White;
    using(var dialog=new ColorDialog{FullOpen=true,Color=start}){
     if(dialog.ShowDialog(FindForm())==DialogResult.OK)Value="#"+dialog.Color.R.ToString("X2")+dialog.Color.G.ToString("X2")+dialog.Color.B.ToString("X2");
    }
   };
  }
  static bool TryParse(string hex,out Color color){
   color=Color.Empty;
   if(string.IsNullOrWhiteSpace(hex)||!Hex.IsMatch(hex.Trim()))return false;
   try{color=ColorTranslator.FromHtml(hex.Trim());return true;}catch{return false;}
  }
  void RefreshSample(){Color color;sample.BackColor=TryParse(Value,out color)?color:PanelTheme.Input;}
 }

 /* 实时主题预览：按派生出的语义色画一小块界面样例，
    让用户改色时立刻看到层次、选中态和文字对比度。 */
 internal sealed class ThemePreview : Control {
  ThemePalette palette=ThemePalette.Derive(UiTheme.FromPreset("深灰"));
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public ThemePalette Palette {get{return palette;}set{palette=value??ThemePalette.Derive(UiTheme.FromPreset("深灰"));Invalidate();}}
  public ThemePreview(){
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   AccessibleName="主题实时预览";Height=150;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;var p=palette;
   g.Clear(p.Background);
   int pad=8,x=pad,y=pad,w=Math.Max(40,Width-pad*2);
   // 顶栏：surface + 文字 + 强调色按钮
   using(var bar=new SolidBrush(p.Surface))g.FillRectangle(bar,x,y,w,26);
   using(var border=new Pen(p.Border))g.DrawRectangle(border,x,y,w-1,25);
   TextRenderer.DrawText(g,"在线库   本地库   已下载",Font,new Rectangle(x+8,y+5,Math.Max(20,w-110),18),p.TextPrimary,TextFormatFlags.Left|TextFormatFlags.NoPrefix);
   using(var accent=new SolidBrush(p.Accent))g.FillRectangle(accent,x+w-92,y+4,84,18);
   TextRenderer.DrawText(g,"主要操作",Font,new Rectangle(x+w-92,y+4,84,18),p.OnAccent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   y+=32;
   // 列表：未选中 / 悬停 / 选中三种状态
   int rowHeight=24;
   using(var row=new SolidBrush(p.SurfaceSecondary))g.FillRectangle(row,x,y,w,rowHeight);
   TextRenderer.DrawText(g,"未选中项   型号 · 品牌 · 封装",Font,new Rectangle(x+8,y,w-16,rowHeight),p.TextSecondary,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   y+=rowHeight+2;
   using(var hover=new SolidBrush(p.SurfaceHover))g.FillRectangle(hover,x,y,w,rowHeight);
   TextRenderer.DrawText(g,"悬停项   鼠标移入时的背景",Font,new Rectangle(x+8,y,w-16,rowHeight),p.TextPrimary,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   y+=rowHeight+2;
   using(var selected=new SolidBrush(p.AccentSelected))g.FillRectangle(selected,x,y,w,rowHeight);
   using(var marker=new SolidBrush(p.Accent))g.FillRectangle(marker,x,y,2,rowHeight);
   TextRenderer.DrawText(g,"选中项   明显但不过分醒目",Font,new Rectangle(x+10,y,w-18,rowHeight),p.TextPrimary,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   y+=rowHeight+6;
   // 次要文字与边框
   TextRenderer.DrawText(g,"次要文字 · 弱文字 · 面板层次自动派生",Font,new Rectangle(x,y,w,18),p.TextTertiary,TextFormatFlags.Left|TextFormatFlags.NoPrefix);
   using(var border=new Pen(p.Border))g.DrawRectangle(border,0,0,Math.Max(1,Width-1),Math.Max(1,Height-1));
  }
 }

 internal sealed class ThemePage : UserControl {
  readonly ThemedComboBox preset=new ThemedComboBox();
  readonly ThemeColorField background=new ThemeColorField();
  readonly ThemeColorField accent=new ThemeColorField();
  readonly ThemePreview preview=new ThemePreview();
  readonly Label error=new Label();
  readonly TableLayoutPanel fields=new TableLayoutPanel();
  bool loading;
  public event Action<UiTheme> Changed;
  public event Action<UiTheme> Saved;
  public ThemePage(UiTheme initial){
   BackColor=PanelTheme.Surface;ForeColor=PanelTheme.Ink;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=PanelTheme.Surface};
   shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   shell.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
   Controls.Add(shell);
   var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=PanelTheme.Surface};shell.Controls.Add(scroll,0,0);
   var stack=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=new Padding(4,0,12,8),BackColor=PanelTheme.Surface};
   stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(stack);
   preview.Dock=DockStyle.Top;preview.Height=160;stack.Controls.Add(preview,0,0);
   fields.Dock=DockStyle.Top;fields.AutoSize=true;fields.ColumnCount=2;fields.BackColor=PanelTheme.Surface;
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));
   fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   stack.Controls.Add(fields,0,1);
   preset.DropDownStyle=ComboBoxStyle.DropDownList;preset.FlatStyle=FlatStyle.Flat;preset.BackColor=PanelTheme.Input;preset.ForeColor=PanelTheme.Ink;
   preset.Items.AddRange(UiTheme.PresetNames().Cast<object>().ToArray());
   preset.Items.Add("自定义");
   Row("主题预设",preset);
   Row("背景颜色",background);
   Row("强调颜色",accent);
   var note=new Label{
    Text="背景色与强调色互相独立。面板层次、边框、文字和选中/悬停状态都由这两个颜色自动派生，"+
         "预览区（原理图、封装、3D）使用同一套颜色。",
    Dock=DockStyle.Top,AutoSize=true,BackColor=PanelTheme.Surface,ForeColor=PanelTheme.Faint,Margin=new Padding(4,10,4,10)
   };
   stack.Controls.Add(note,0,2);
   scroll.Resize+=(s,e)=>note.MaximumSize=new Size(Math.Max(100,scroll.ClientSize.Width-30),0);

   var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,BackColor=PanelTheme.Surface};
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));
   footer.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
   footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   shell.Controls.Add(footer,0,1);
   error.Dock=DockStyle.Fill;error.BackColor=PanelTheme.Surface;error.ForeColor=PanelTheme.Error;error.AutoEllipsis=true;
   footer.Controls.Add(error,0,0);footer.SetColumnSpan(error,2);
   var reset=new PanelButton{Text="恢复默认",Dock=DockStyle.Fill,Kind=PanelButtonKind.Command};
   reset.Click+=(s,e)=>{LoadValues(new UiTheme());Raise();};
   footer.Controls.Add(reset,0,1);
   var save=new PanelButton{Text="保存主题",Dock=DockStyle.Fill,Kind=PanelButtonKind.Primary};
   save.Click+=(s,e)=>{
    if(!background.IsValid||!accent.IsValid){error.Text="颜色请使用 #RRGGBB 格式。";return;}
    error.Text="";
    if(Saved!=null)Saved(Read());
   };
   footer.Controls.Add(save,1,1);

   preset.SelectedIndexChanged+=(s,e)=>{
    if(loading||preset.SelectedIndex<0||preset.SelectedIndex>=UiTheme.PresetNames().Length)return;
    var chosen=UiTheme.FromPreset(UiTheme.PresetNames()[preset.SelectedIndex]);
    background.Value=chosen.Background;accent.Value=chosen.Accent;Raise();
   };
   background.Changed+=Raise;
   accent.Changed+=Raise;
   LoadValues(UiTheme.Effective(initial));
  }
  void Row(string text,Control control){
   int row=fields.RowCount++;fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   fields.Controls.Add(new Label{Text=text,AutoSize=true,Anchor=AnchorStyles.Left,BackColor=PanelTheme.Surface,ForeColor=PanelTheme.Muted,Margin=new Padding(0,8,4,8)},0,row);
   control.Dock=DockStyle.Fill;control.Margin=new Padding(0,4,0,4);
   fields.Controls.Add(control,1,row);
  }
  UiTheme Read(){return new UiTheme{Background=background.Value,Accent=accent.Value,Preset=Convert.ToString(preset.SelectedItem)};}
  void LoadValues(UiTheme theme){
   loading=true;
   try{
    background.Value=theme.Background;accent.Value=theme.Accent;
    int index=Array.IndexOf(UiTheme.PresetNames(),theme.Preset);
    preset.SelectedIndex=index>=0?index:UiTheme.PresetNames().Length;
   }finally{loading=false;}
   preview.Palette=ThemePalette.Derive(theme);
  }
  void Raise(){
   if(loading)return;
   if(!background.IsValid||!accent.IsValid){error.Text="颜色请使用 #RRGGBB 格式。";return;}
   error.Text="";
   var theme=UiTheme.Effective(Read());
   preview.Palette=ThemePalette.Derive(theme);
   // 颜色不再对应任何预设时，预设框落到「自定义」
   int index=Array.IndexOf(UiTheme.PresetNames(),theme.Preset);
   int target=index>=0?index:UiTheme.PresetNames().Length;
   if(preset.SelectedIndex!=target){loading=true;try{preset.SelectedIndex=target;}finally{loading=false;}}
   if(Changed!=null)Changed(theme);
  }
 }
}

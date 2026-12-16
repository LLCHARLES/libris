using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LibrarySearch {
 internal sealed class PanelPageHost : UserControl {
  readonly Label title=new Label();
  readonly PanelButton back=new PanelButton();
  readonly Panel body=new Panel();
  Action closed;
  public event Action PageClosed;
  public bool HasPage {get{return body.Controls.Count>0;}}
  public PanelPageHost(){
   BackColor=PanelTheme.Surface;ForeColor=PanelTheme.Ink;Visible=false;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(12)};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(shell);
   var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,64));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.Controls.Add(header,0,0);
   back.Text="返回";back.Kind=PanelButtonKind.Command;back.Dock=DockStyle.Fill;back.Click+=(s,e)=>ClosePage();header.Controls.Add(back,0,0);title.Dock=DockStyle.Fill;title.TextAlign=ContentAlignment.MiddleLeft;title.Padding=new Padding(8,0,0,0);header.Controls.Add(title,1,0);
   body.Dock=DockStyle.Fill;shell.Controls.Add(body,0,1);
  }
  public void ShowPage(string heading,Control page,Action onClose=null,bool allowBack=true){
   while(body.Controls.Count>0){var old=body.Controls[0];body.Controls.RemoveAt(0);old.Dispose();}
   closed=onClose;title.Text=heading;back.Visible=allowBack;page.Dock=DockStyle.Fill;body.Controls.Add(page);Visible=true;BringToFront();page.Select();
  }
  public void ClosePage(){var callback=closed;closed=null;Visible=false;var old=body.Controls.Cast<Control>().ToArray();body.Controls.Clear();try{if(callback!=null)callback();}catch(Exception error){UserLog.Write("Panel page close callback",error);}finally{foreach(var page in old)try{page.Dispose();}catch(Exception error){UserLog.Write("Panel page dispose",error);}try{if(PageClosed!=null)PageClosed();}catch(Exception error){UserLog.Write("Panel page closed handler",error);}}}
 }
 internal sealed class NoticePage : UserControl {
  public event Action Accepted;
  public NoticePage(string text,string buttonText="我知道了"){
   BackColor=PanelTheme.Surface;ForeColor=PanelTheme.Ink;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(12,12,12,8)};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,40));Controls.Add(shell);
   var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};shell.Controls.Add(scroll,0,0);var copy=new Label{Text=text,Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(4),ForeColor=PanelTheme.Ink};scroll.Controls.Add(copy);scroll.Resize+=(s,e)=>copy.MaximumSize=new Size(Math.Max(60,scroll.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4),0);
   var ok=new PanelButton{Text=buttonText,Dock=DockStyle.Fill,Kind=PanelButtonKind.Primary};ok.Click+=(s,e)=>{if(Accepted!=null)Accepted();};shell.Controls.Add(ok,0,1);
  }
 }
 /* 颜色行（效果图 .color-field）：色片 26 + 完整 7 字符
    hex 定宽 84 + 「选择…」64，同行固定总宽不挤截断。
    local.43 删除效果图没有的调色板色块排。 */
 internal sealed class ColorField : UserControl {
  readonly TextBox input=new TextBox();
  readonly Panel sample=new Panel();
  /* local.44 换自绘 PanelButton；local.45 扁平化见下。 */
  readonly PanelButton pick=new PanelButton();
  public event Action Changed;
  [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
  public string Value {get{return input.Text.Trim().ToUpperInvariant();}set{input.Text=value;}}
  public bool IsValid {
   get{return System.Text.RegularExpressions.Regex.IsMatch(Value,"^#[0-9A-F]{6}$");}}
  /* local.45：pick 整排空白与同页可见 PanelButton 的代码差异
     只有四处——多套一层 UserControl+内层 TableLayout 且
     Dock=Fill、字体靠 ambient 穿过 UserControl 继承、
     文本带省略号走 EllipsisCharacter 裁剪、分区不可见时
     构建。颜色/Kind/Enabled/bounds 与「恢复默认」同口径
     （截图实测 pick 65×26、底 Header、前景 Ink 对比>4.5），
     不是字色。修法逐项去掉差异：扁平化显式 Bounds
     （几何与原列宽 26/88/72+Margin 逐像素一致：色片
     0,5,26,20、hex 34,3,80,24、pick 122,2,64,26）、
     pick 显式 YaHei 9F（同面板 ambient 字号）、
     SmoothText 放得下的文本不走省略号裁剪、分区显示时
     整树 Invalidate。 */
  static readonly Font HexFont=new Font("Consolas",9.5F);
  public ColorField(){
   Height=30;Width=190;BackColor=PanelTheme.Card;
   sample.Bounds=new Rectangle(0,5,26,20);
   sample.BorderStyle=BorderStyle.FixedSingle;sample.Tag=PanelTheme.KeepColorTag;
   Controls.Add(sample);
   input.Bounds=new Rectangle(34,3,80,24);
   input.BackColor=PanelTheme.Background;
   input.ForeColor=PanelTheme.Ink;input.BorderStyle=BorderStyle.FixedSingle;
   input.MaxLength=7;input.Font=HexFont;
   input.CharacterCasing=CharacterCasing.Upper;
   Controls.Add(input);
   pick.Text="选择…";pick.Kind=PanelButtonKind.Command;
   pick.Bounds=new Rectangle(122,2,64,26);
   pick.Font=DrawCache.UiFont();
   pick.AccessibleName="选择颜色";
   Controls.Add(pick);
   input.TextChanged+=(s,e)=>{
    try{if(IsValid)sample.BackColor=ColorTranslator.FromHtml(Value);}catch{}
    if(Changed!=null)Changed();
   };
   pick.Click+=(s,e)=>{
    Color start=Color.White;
    try{if(IsValid)start=ColorTranslator.FromHtml(Value);}catch{}
    using(var dialog=new ColorDialog{FullOpen=true,Color=start}){
     if(dialog.ShowDialog(FindForm())==DialogResult.OK)
      Value="#"+dialog.Color.R.ToString("X2")+dialog.Color.G.ToString("X2")
       +dialog.Color.B.ToString("X2");
    }
   };
  }
 }
 internal sealed class AppearancePage : UserControl {
  readonly ThemedComboBox preset=new ThemedComboBox(),font=new ThemedComboBox(),background=new ThemedComboBox(),width=new ThemedComboBox();
  readonly NumericUpDown nameSize=new NumericUpDown(),numberSize=new NumericUpDown(),labelSize=new NumericUpDown(),radius=new NumericUpDown();
  readonly CheckBox fill=new CheckBox(),round=new CheckBox(),deduplicate=new CheckBox(),comment=new CheckBox();
  readonly Dictionary<string,ColorField> colors=new Dictionary<string,ColorField>();
  readonly AppearancePreview preview=new AppearancePreview();
  readonly Label error=new Label();
  readonly TableLayoutPanel fields=new TableLayoutPanel();
  bool loading;
  public event Action<SymbolAppearance> Saved;
  public event Action<SymbolAppearance> Changed;
  public AppearancePage(SymbolAppearance initial){
   BackColor=PanelTheme.Surface;ForeColor=PanelTheme.Ink;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,72));Controls.Add(shell);
   var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};shell.Controls.Add(scroll,0,0);var stack=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=new Padding(4,0,12,8)};stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(stack);
   preview.Height=330;preview.Dock=DockStyle.Top;stack.Controls.Add(preview,0,0);
   fields.Dock=DockStyle.Top;fields.AutoSize=true;fields.ColumnCount=2;fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));stack.Controls.Add(fields,0,1);
   preset.Items.AddRange(new object[]{"现代浅色","经典 AD","自定义"});Row("外观方案",preset);background.Items.AddRange(new object[]{"白色","浅灰"});Row("预览底色",background);
   foreach(var pair in new[]{new[]{"主体填充","BodyFill"},new[]{"主体边框","BorderColor"},new[]{"图形填充","GraphicFillColor"},new[]{"图形边框","GraphicBorderColor"},new[]{"引脚","PinColor"},new[]{"名称与正文","TextColor"},new[]{"引脚编号","PinNumberColor"},new[]{"极性文字","AccentColor"}}){var editor=new ColorField();colors.Add(pair[1],editor);Row(pair[0],editor);editor.Changed+=CustomChanged;}
   /* local.44：字体枚举延后到下拉首次打开（同 SettingsPage）。 */
   bool fontsLoaded=false;
   font.DropDown+=(s,e)=>{
    if(fontsLoaded)return;fontsLoaded=true;
    string selected=Convert.ToString(font.SelectedItem);
    string[] names;
    using(var installed=new System.Drawing.Text.InstalledFontCollection())
     names=installed.Families.Select(f=>f.Name).OrderBy(n=>n).ToArray();
    bool wasLoading=loading;loading=true;
    font.BeginUpdate();
    try{
     font.Items.Clear();
     font.Items.AddRange(names.Cast<object>().ToArray());
     if(!string.IsNullOrEmpty(selected)&&!font.Items.Contains(selected))
      font.Items.Add(selected);
     font.SelectedItem=selected;
    }finally{font.EndUpdate();loading=wasLoading;}
   };
   Row("字体",font);
   SizeRow("引脚名称字号",nameSize,5,14);SizeRow("引脚编号字号",numberSize,5,14);SizeRow("位号字号",labelSize,5,14);width.Items.AddRange(new object[]{"细","中","粗"});Row("图形线宽",width);SizeRow("圆角半径 (mil)",radius,10,50);
   CheckRow(fill,"填充主体");CheckRow(round,"矩形主体圆角");CheckRow(deduplicate,"隐藏与编号相同的引脚名称");CheckRow(comment,"显示型号");
   var note=new Label{Text="外观应用于之后下载的元件与搜索预览的原理图符号（经典 AD 为官方原图），已有工程中的元件不会自动改变。",Dock=DockStyle.Top,AutoSize=true,ForeColor=PanelTheme.Muted,Margin=new Padding(4,8,4,8)};stack.Controls.Add(note,0,2);scroll.Resize+=(s,e)=>note.MaximumSize=new Size(Math.Max(100,scroll.ClientSize.Width-30),0);
   var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,28));footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.Controls.Add(footer,0,1);error.Dock=DockStyle.Fill;error.ForeColor=PanelTheme.Error;error.AutoEllipsis=true;footer.Controls.Add(error,0,0);var save=new PanelButton{Text="保存外观",Dock=DockStyle.Fill,Kind=PanelButtonKind.Primary};save.Click+=(s,e)=>{try{var style=SymbolAppearance.Effective(Read());if(Saved!=null)Saved(style);}catch(Exception failure){error.Text=failure.Message;}};footer.Controls.Add(save,0,1);
   preset.SelectedIndexChanged+=(s,e)=>{if(loading)return;if(preset.SelectedIndex==0)LoadValues(new SymbolAppearance());else if(preset.SelectedIndex==1)LoadValues(SymbolAppearance.Classic());UpdatePreview();};foreach(var box in new[]{font,background,width})box.SelectedIndexChanged+=(s,e)=>CustomChanged();foreach(var size in new[]{nameSize,numberSize,labelSize,radius})size.ValueChanged+=(s,e)=>CustomChanged();foreach(var box in new[]{fill,round,deduplicate,comment})box.CheckedChanged+=(s,e)=>CustomChanged();LoadValues(SymbolAppearance.Effective(initial));UpdatePreview();
  }
  void Row(string text,Control control){int row=fields.RowCount++;fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));fields.Controls.Add(new Label{Text=text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,8,4,8)},0,row);control.Dock=DockStyle.Fill;control.Margin=new Padding(0,4,0,4);control.BackColor=PanelTheme.Input;control.ForeColor=PanelTheme.Ink;var combo=control as ComboBox;if(combo!=null){combo.DropDownStyle=ComboBoxStyle.DropDownList;combo.FlatStyle=FlatStyle.Flat;}fields.Controls.Add(control,1,row);}
  void SizeRow(string text,NumericUpDown input,int min,int max){input.Minimum=min;input.Maximum=max;Row(text,input);}
  void CheckRow(CheckBox box,string text){box.Text=text;box.AutoSize=true;Row("",box);}
  void CustomChanged(){if(loading)return;loading=true;preset.SelectedIndex=2;loading=false;UpdatePreview();}
  void LoadValues(SymbolAppearance style){loading=true;try{preset.SelectedIndex=style.Mode=="Classic"?1:style.Mode=="Custom"?2:0;background.SelectedIndex=style.Background=="#F8F9FA"?1:0;colors["BodyFill"].Value=style.BodyFill;colors["BorderColor"].Value=style.BorderColor;colors["PinColor"].Value=string.IsNullOrWhiteSpace(style.PinColor)?style.BorderColor:style.PinColor;colors["GraphicFillColor"].Value=string.IsNullOrWhiteSpace(style.GraphicFillColor)?"#0000FF":style.GraphicFillColor;colors["GraphicBorderColor"].Value=string.IsNullOrWhiteSpace(style.GraphicBorderColor)?"#0000FF":style.GraphicBorderColor;colors["TextColor"].Value=style.TextColor;colors["PinNumberColor"].Value=style.PinNumberColor;colors["AccentColor"].Value=style.AccentColor;if(!font.Items.Contains(style.FontFamily))font.Items.Add(style.FontFamily);font.SelectedItem=style.FontFamily;nameSize.Value=style.PinNameSize;numberSize.Value=style.PinNumberSize;labelSize.Value=style.LabelSize;width.SelectedIndex=style.LineWidth;radius.Value=style.CornerRadius;fill.Checked=style.FillBody;round.Checked=style.RoundedCorners;deduplicate.Checked=style.HideDuplicatePinNames;comment.Checked=style.ShowComment;}finally{loading=false;}}
  SymbolAppearance Read(){return new SymbolAppearance{Mode=preset.SelectedIndex==1?"Classic":preset.SelectedIndex==2?"Custom":"Modern",Background=background.SelectedIndex==1?"#F8F9FA":"#FFFFFF",BodyFill=colors["BodyFill"].Value,BorderColor=colors["BorderColor"].Value,PinColor=colors["PinColor"].Value,GraphicFillColor=colors["GraphicFillColor"].Value,GraphicBorderColor=colors["GraphicBorderColor"].Value,TextColor=colors["TextColor"].Value,PinNumberColor=colors["PinNumberColor"].Value,AccentColor=colors["AccentColor"].Value,FontFamily=Convert.ToString(font.SelectedItem),PinNameSize=(int)nameSize.Value,PinNumberSize=(int)numberSize.Value,LabelSize=(int)labelSize.Value,LineWidth=width.SelectedIndex,CornerRadius=(int)radius.Value,FillBody=fill.Checked,RoundedCorners=round.Checked,HideDuplicatePinNames=deduplicate.Checked,ShowComment=comment.Checked};}
  void UpdatePreview(){if(loading)return;try{var style=SymbolAppearance.Effective(Read());preview.Style=style;preview.Invalidate();error.Text="";if(Changed!=null)Changed(style);}catch(Exception failure){error.Text=failure.Message;}}
 }
}

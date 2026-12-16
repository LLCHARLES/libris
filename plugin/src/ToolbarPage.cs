using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LibrarySearch {
 /* 工具栏自定义页：勾选控制类别显示与隐藏，拖动（或上移/下移）调整顺序。
    改动即时生效（Changed），保存后持久化（Saved）。
    需求见 writing-block.md 第三节第 2 条。 */
 internal sealed class ToolbarPage : UserControl {
  readonly ResultList items=new ResultList();
  readonly Label error=new Label();
  bool loading;
  public event Action<ToolbarLayout> Changed;
  public event Action<ToolbarLayout> Saved;

  public ToolbarPage(ToolbarLayout initial){
   BackColor=PanelTheme.Surface;ForeColor=PanelTheme.Ink;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=PanelTheme.Surface};
   shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   shell.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
   Controls.Add(shell);

   var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty,BackColor=PanelTheme.Surface};
   body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,96));
   body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   shell.Controls.Add(body,0,0);

   var note=new Label{
    Text="勾选决定类别是否显示，拖动条目调整顺序。顺序与显示状态同时作用于结果列表上方的类型筛选和在线搜索筛选行。",
    Dock=DockStyle.Fill,AutoSize=true,BackColor=PanelTheme.Surface,ForeColor=PanelTheme.Faint,Margin=new Padding(4,4,4,8)
   };
   body.Controls.Add(note,0,0);body.SetColumnSpan(note,2);

   items.Dock=DockStyle.Fill;items.View=View.Details;items.CheckBoxes=true;items.FullRowSelect=true;
   items.HideSelection=false;items.BorderStyle=BorderStyle.None;items.MultiSelect=false;items.OwnerDraw=true;
   items.BackColor=PanelTheme.Surface;items.ForeColor=PanelTheme.Ink;items.CustomHeaderDraw=true;items.SmallImageList=null;
   /* 原生表头/选中是白底蓝底：自绘表头与行，勾选框自绘黑白灰。 */
   /* OwnerDraw 判空：表头/条目未建好时 args.Header/Item/SubItem 可为
      null，一格抛错会在 AD 里连环弹窗；判空 + 只记一次日志。 */
   items.DrawColumnHeader+=(sender,args)=>{
    try{
     if(args==null||args.Graphics==null||args.Header==null){
      DrawGuard.LogOnce("ToolbarPage.DrawColumnHeader nulls="+DrawGuard.Nulls("args",args,"Graphics",args==null?null:args.Graphics,"Header",args==null?null:args.Header),new InvalidOperationException("DrawColumnHeader null argument"));
      return;
     }
     using(var brush=new SolidBrush(PanelTheme.Header))args.Graphics.FillRectangle(brush,args.Bounds);
     using(var pen=new Pen(PanelTheme.Border))args.Graphics.DrawLine(pen,args.Bounds.Left,args.Bounds.Bottom-1,args.Bounds.Right,args.Bounds.Bottom-1);
     using(var small=new Font(Font.FontFamily,8.5F))
      TextRenderer.DrawText(args.Graphics,args.Header.Text??"",small,new Rectangle(args.Bounds.X+8,args.Bounds.Y,Math.Max(0,args.Bounds.Width-12),args.Bounds.Height),PanelTheme.Faint,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }catch(Exception drawError){DrawGuard.LogOnce("ToolbarPage.DrawColumnHeader",drawError);}
   };
   items.DrawItem+=(sender,args)=>{};
   items.DrawSubItem+=(sender,args)=>{
    try{
    if(args==null||args.Graphics==null||args.Item==null||args.SubItem==null){
     DrawGuard.LogOnce("ToolbarPage.DrawSubItem nulls="+DrawGuard.Nulls("args",args,"Graphics",args==null?null:args.Graphics,"Item",args==null?null:args.Item,"SubItem",args==null?null:args.SubItem),new InvalidOperationException("DrawSubItem null argument"));
     return;
    }
    bool selected=args.Item.Selected;
    using(var brush=new SolidBrush(selected?PanelTheme.Selection:PanelTheme.Surface))args.Graphics.FillRectangle(brush,args.Bounds);
    using(var line=new Pen(PanelTheme.RowLine))args.Graphics.DrawLine(line,args.Bounds.Left,args.Bounds.Bottom-1,args.Bounds.Right,args.Bounds.Bottom-1);
    if(selected&&args.ColumnIndex==0){using(var marker=new SolidBrush(PanelTheme.Focus))args.Graphics.FillRectangle(marker,args.Bounds.Left,args.Bounds.Top,2,args.Bounds.Height);}
    int x=args.Bounds.X+8;
    if(args.ColumnIndex==0){
     /* 勾选框自绘黑白灰：系统字形在深色下是白框。 */
     int box=14,boxY=args.Bounds.Y+Math.Max(0,(args.Bounds.Height-box)/2);
     using(var fill=new SolidBrush(args.Item.Checked?PanelTheme.Focus:PanelTheme.Surface))args.Graphics.FillRectangle(fill,x,boxY,box,box);
     using(var border=new Pen(args.Item.Checked?PanelTheme.Focus:PanelTheme.Muted))args.Graphics.DrawRectangle(border,x,boxY,box-1,box-1);
     if(args.Item.Checked)using(var tick=new Pen(PanelTheme.OnAccent,2F)){
      args.Graphics.DrawLine(tick,x+3,boxY+7,x+6,boxY+10);
      args.Graphics.DrawLine(tick,x+6,boxY+10,x+11,boxY+4);
     }
     x+=box+8;
    }
    TextRenderer.DrawText(args.Graphics,args.SubItem.Text??"",Font,new Rectangle(x,args.Bounds.Y,Math.Max(0,args.Bounds.Right-x-4),args.Bounds.Height),args.ColumnIndex==0?PanelTheme.Ink:PanelTheme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }catch(Exception drawError){DrawGuard.LogOnce("ToolbarPage.DrawSubItem",drawError);}
   };
   items.AccessibleName="搜索类别列表";
   items.Columns.Add("类别",150);items.Columns.Add("说明",260);
   items.AllowDrop=true;
   body.Controls.Add(items,0,1);

   var side=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(8,0,0,0),BackColor=PanelTheme.Surface};
   side.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
   side.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
   side.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   body.Controls.Add(side,1,1);
   var up=new PanelButton{Text="上移",Dock=DockStyle.Fill,Kind=PanelButtonKind.Command,Margin=new Padding(0,0,0,4)};
   var down=new PanelButton{Text="下移",Dock=DockStyle.Fill,Kind=PanelButtonKind.Command,Margin=new Padding(0,0,0,4)};
   side.Controls.Add(up,0,0);side.Controls.Add(down,0,1);
   up.Click+=(s,e)=>MoveSelected(-1);down.Click+=(s,e)=>MoveSelected(1);

   var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,BackColor=PanelTheme.Surface};
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
   footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
   footer.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
   footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   shell.Controls.Add(footer,0,1);
   error.Dock=DockStyle.Fill;error.BackColor=PanelTheme.Surface;error.ForeColor=PanelTheme.Error;error.AutoEllipsis=true;
   footer.Controls.Add(error,0,0);footer.SetColumnSpan(error,3);
   var reset=new PanelButton{Text="恢复默认",Dock=DockStyle.Fill,Kind=PanelButtonKind.Command};
   reset.Click+=(s,e)=>{LoadValues(new ToolbarLayout());Raise();};
   footer.Controls.Add(reset,1,1);
   var save=new PanelButton{Text="保存布局",Dock=DockStyle.Fill,Kind=PanelButtonKind.Primary};
   save.Click+=(s,e)=>{error.Text="";if(Saved!=null)Saved(Read());};
   footer.Controls.Add(save,2,1);

   items.ItemChecked+=(s,e)=>{if(!loading)Raise();};
   // 拖动排序：用插入标记决定落点，避免 WinForms 默认拖放只能整行交换。
   items.ItemDrag+=(s,e)=>{if(e.Item!=null)items.DoDragDrop(e.Item,DragDropEffects.Move);};
   items.DragEnter+=(s,e)=>{e.Effect=e.Data.GetDataPresent(typeof(ListViewItem))?DragDropEffects.Move:DragDropEffects.None;};
   items.DragOver+=(s,e)=>{
    e.Effect=DragDropEffects.None;
    var point=items.PointToClient(new Point(e.X,e.Y));
    var target=ListHit.ItemAt(items,point);
    if(target==null){items.InsertionMark.Index=-1;return;}
    var bounds=target.GetBounds(ItemBoundsPortion.Entire);
    bool after=point.Y>bounds.Top+bounds.Height/2;
    items.InsertionMark.Index=target.Index;
    // ListViewInsertionMark 没有 Appearance/AppearanceAfter/AppearanceBefore，
    // 落点方向由 bool 属性 AppearsAfterItem 表示。
    items.InsertionMark.AppearsAfterItem=after;
    e.Effect=DragDropEffects.Move;
   };
   items.DragLeave+=(s,e)=>{items.InsertionMark.Index=-1;};
   items.DragDrop+=(s,e)=>{
    int index=items.InsertionMark.Index;
    bool after=items.InsertionMark.AppearsAfterItem;
    items.InsertionMark.Index=-1;
    var dragged=e.Data.GetData(typeof(ListViewItem)) as ListViewItem;
    if(dragged==null||index<0)return;
    int from=dragged.Index;
    int to=after?index+1:index;
    if(from<to)to--;
    if(to==from||to<0||to>items.Items.Count-1)return;
    var order=Read().Order.ToList();
    string key=order[from];order.RemoveAt(from);order.Insert(to,key);
    var layout=Read();layout.Order=order.ToArray();
    LoadValues(layout);Raise();
   };
   items.Resize+=(s,e)=>ResizeColumns();

   LoadValues(ToolbarLayout.Effective(initial));
  }

  void ResizeColumns(){
   if(items.Columns.Count<2)return;
   int width=Math.Max(0,items.ClientSize.Width-4);
   items.Columns[0].Width=Math.Min(150,width*40/100);
   items.Columns[1].Width=Math.Max(0,width-items.Columns[0].Width);
  }

  // 不能叫 Move：会遮蔽 Control.Move(int)（CS0108）。
  void MoveSelected(int delta){
   if(items.SelectedItems.Count!=1)return;
   int from=items.SelectedItems[0].Index,to=from+delta;
   if(to<0||to>=items.Items.Count)return;
   var order=Read().Order.ToList();
   string key=order[from];order.RemoveAt(from);order.Insert(to,key);
   var layout=Read();layout.Order=order.ToArray();
   LoadValues(layout);Raise();
   if(to<items.Items.Count)items.Items[to].Selected=true;
  }

  ToolbarLayout Read(){
   var layout=new ToolbarLayout();
   var order=new List<string>();var hidden=new List<string>();
   foreach(ListViewItem item in items.Items){
    string key=Convert.ToString(item.Tag);
    order.Add(key);
    if(!item.Checked)hidden.Add(key);
   }
   layout.Order=order.ToArray();layout.Hidden=hidden.ToArray();
   return ToolbarLayout.Effective(layout);
  }

  void LoadValues(ToolbarLayout layout){
   loading=true;
   try{
    items.BeginUpdate();
    try{
     items.Items.Clear();
     foreach(string key in layout.Order){
      var item=new ListViewItem(new[]{ToolbarLayout.Label(key),ToolbarLayout.Hint(key)});
      item.Tag=key;item.Checked=layout.IsVisible(key);
      item.ToolTipText=ToolbarLayout.Hint(key);
      items.Items.Add(item);
     }
    }finally{items.EndUpdate();}
   }finally{loading=false;}
   ResizeColumns();
  }

  void Raise(){if(loading)return;error.Text="";if(Changed!=null)Changed(Read());}
 }
}

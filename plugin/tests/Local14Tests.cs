using System;
using System.Drawing;
using System.Windows.Forms;
using LibrarySearch;

// local.14 纯逻辑回归：主按钮=强调色（悬停/按下混色）、分页纯函数、
// 产品图 cover 裁切、分隔条 Dock=Fill、滚动条宿主跳过布局面板、
// 详情表行高 28。不显示窗体，可在 Headless 回归里跑。
class Local14Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 static string Hex(Color color){return "#"+color.R.ToString("X2")+color.G.ToString("X2")+color.B.ToString("X2");}
 [STAThread] static int Main(string[] args){try{
  // 主按钮 = 强调色：深 #E6D29B、浅 #B08D4F，字 OnAccent 深色
  var dark=ThemePalette.Derive(UiTheme.FromPreset("深灰"));
  Check(Hex(dark.PrimaryBackground)=="#E6D29B"&&Hex(dark.PrimaryForeground)=="#1E1E20","dark primary is champagne accent");
  Check(Hex(dark.PrimaryHover)=="#E8D6A5","primary hover mixes white 0.10 got "+Hex(dark.PrimaryHover));
  Check(Hex(dark.PrimaryPressed)=="#CAB988","primary pressed mixes black 0.12 got "+Hex(dark.PrimaryPressed));
  var light=ThemePalette.Derive(UiTheme.FromPreset("浅灰"));
  Check(Hex(light.PrimaryBackground)=="#B08D4F"&&Hex(light.PrimaryForeground)=="#1E1E20","light primary is deep champagne");
  var custom=ThemePalette.Derive("#1E1E20","#7FB069");
  Check(Hex(custom.PrimaryBackground)=="#7FB069","custom accent drives primary");

  // 分页：20 条/页多页结果，上一页/下一页/总页数
  Check(ModelSearchClient.PageSize==20&&ModelSearchClient.CodePageSize==10,"page size 20 code 10");
  Check(ModelSearchClient.TotalPages(3519,20)==176,"total pages 3519/20");
  Check(ModelSearchClient.TotalPages(0,20)==0&&ModelSearchClient.TotalPages(20,20)==1&&ModelSearchClient.TotalPages(21,20)==2,"total pages edges");
  Check(!ModelSearchClient.HasPreviousPage(1)&&ModelSearchClient.HasPreviousPage(2),"previous page availability");
  Check(ModelSearchClient.HasNextPage(1,20,3519)&&ModelSearchClient.HasNextPage(175,20,3519)&&!ModelSearchClient.HasNextPage(176,20,3519),"next page availability");
  Check(!ModelSearchClient.HasNextPage(1,20,20)&&!ModelSearchClient.HasNextPage(1,20,0),"no next when single page");

  // 产品图 cover：宽图裁左右、高图裁上下、同比例不裁
  var imageBoxType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.DetailImageBox",true);
  var cover=imageBoxType.GetMethod("CoverSourceRect",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
  Func<int,int,int,int,RectangleF> coverRect=(iw,ih,bw,bh)=>(RectangleF)cover.Invoke(null,new object[]{iw,ih,bw,bh});
  var wide=coverRect(800,400,200,200);
  Check(Math.Abs(wide.Width-400)<0.1&&Math.Abs(wide.X-200)<0.1&&Math.Abs(wide.Height-400)<0.1,"cover crops wide image sides");
  var tall=coverRect(400,800,200,200);
  Check(Math.Abs(tall.Height-400)<0.1&&Math.Abs(tall.Y-200)<0.1&&Math.Abs(tall.Width-400)<0.1,"cover crops tall image top/bottom");
  var same=coverRect(400,300,200,150);
  Check(Math.Abs(same.Width-400)<0.1&&Math.Abs(same.Height-300)<0.1&&same.X==0&&same.Y==0,"cover keeps same aspect whole");

  // 分隔条构造即 Dock=Fill（TableLayoutPanel 格子里不再 0 尺寸）
  var splitterType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.DragSplitter",true);
  using(var splitter=(Control)Activator.CreateInstance(splitterType,true)){
   Check(splitter.Dock==DockStyle.Fill,"drag splitter docks fill by default");
   Check(splitter.MinimumSize.Width>=8&&splitter.MinimumSize.Height>=8,"drag splitter minimum hit size");
  }

  // 滚动条宿主跳过 TableLayoutPanel（双条根因），普通容器直挂
  var barType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ResultScrollBar",true);
  var hostOf=barType.GetMethod("ScrollHost",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
  using(var outer=new Panel())
  using(var table=new TableLayoutPanel())
  using(var list=new ListView()){
   outer.Controls.Add(table);table.Controls.Add(list,0,0);
   Check(object.ReferenceEquals(hostOf.Invoke(null,new object[]{list}),outer),"scroll host skips table layout panel");
   outer.Controls.Add(list);
   Check(object.ReferenceEquals(hostOf.Invoke(null,new object[]{list}),outer),"scroll host is plain parent");
  }

  // 详情表行高 28
  using(var rows=new ResultList()){
   rows.RowHeight=28;
   Check(rows.RowHeight==28&&rows.SmallImageList!=null,"detail table row height 28");
  }

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

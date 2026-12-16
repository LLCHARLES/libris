using System;
using System.Drawing;
using System.Reflection;
using LibrarySearch;

// local.15 纯逻辑回归：滚动条箭头区+悬停变粗、分页 20 条多页、
// 资源表删除后详情布局字段兼容。不显示窗体，Headless 可跑。
class Local15Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 [STAThread] static int Main(string[] args){try{
  var barType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ResultScrollBar",true);
  var thumb=barType.GetMethod("ThumbRect",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(Rectangle),typeof(bool),typeof(int),typeof(int),typeof(int),typeof(int),typeof(bool)},null);
  Func<Rectangle,bool,bool,Rectangle> thumbRect=(area,horizontal,expanded)=>
   (Rectangle)thumb.Invoke(null,new object[]{area,horizontal,0,90,10,0,expanded});
  var normal=thumbRect(new Rectangle(0,0,16,200),false,false);
  var hover=thumbRect(new Rectangle(0,0,16,200),false,true);
  Check(normal.Width==6&&hover.Width==10,"scrollbar thumb thickens on hover 6->10");
  Check(normal.Top==14,"thumb starts below up arrow");
  var hNormal=thumbRect(new Rectangle(0,0,200,16),true,false);
  var hHover=thumbRect(new Rectangle(0,0,200,16),true,true);
  Check(hNormal.Height==6&&hHover.Height==10,"horizontal thumb thickens on hover");
  var arrowHit=barType.GetMethod("ArrowHit",BindingFlags.Static|BindingFlags.NonPublic);
  Func<Rectangle,bool,Point,int> hit=(area,horizontal,point)=>
   (int)arrowHit.Invoke(null,new object[]{area,horizontal,point});
  Check(hit(new Rectangle(0,0,16,200),false,new Point(8,7))==-1,"up arrow hit");
  Check(hit(new Rectangle(0,0,16,200),false,new Point(8,193))==1,"down arrow hit");
  Check(hit(new Rectangle(0,0,16,200),false,new Point(8,100))==0,"track hit is not arrow");
  Check(hit(new Rectangle(0,0,200,16),true,new Point(7,8))==-1,"left arrow hit");
  Check(hit(new Rectangle(0,0,200,16),true,new Point(193,8))==1,"right arrow hit");

  // 分页：20 条/页、换页可用、页码总数
  Check(ModelSearchClient.PageSize==20,"page size 20");
  Check(ModelSearchClient.TotalPages(15876,20)==794,"total pages for 10k search");
  Check(ModelSearchClient.HasNextPage(1,20,15876)&&ModelSearchClient.HasPreviousPage(2),"paging both directions available");

  // 旧 settings 里的 DetailResourceHeight 仍可读（字段保留兼容），
  // 详情布局不再依赖它。
  var layout=PanelLayout.Effective(new PanelLayout{DetailHeaderHeight=42F,DetailResourceHeight=30F});
  Check(Math.Abs(layout.DetailHeaderHeight-42F)<0.01,"detail header height kept after resource table removal");

  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

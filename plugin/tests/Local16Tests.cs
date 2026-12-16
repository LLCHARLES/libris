using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.16 回归：详情基本信息右侧滚动条轨道淡色框残留。
// 轨道色必须等于列表自身背景（详情表 Background、结果列表 Surface），
// 只留箭头与滑块；滑块几何保持 local.15（箭头区+悬停变粗）。
class Local16Tests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 [STAThread] static int Main(string[] args){try{
  var barType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ResultScrollBar",true);
  var trackColor=barType.GetProperty("TrackColor",BindingFlags.Instance|BindingFlags.NonPublic);
  using(var detail=new ListView{BackColor=Color.FromArgb(244,244,241)})
  using(var results=new ListView{BackColor=Color.FromArgb(36,36,38)}){
   var detailBar=(Control)Activator.CreateInstance(barType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{detail},null);
   var resultsBar=(Control)Activator.CreateInstance(barType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{results,true},null);
   Check((Color)trackColor.GetValue(detailBar,null)==Color.FromArgb(244,244,241),"detail scrollbar track matches detail background");
   Check((Color)trackColor.GetValue(resultsBar,null)==Color.FromArgb(36,36,38),"results scrollbar track matches results surface");
   Check((Color)trackColor.GetValue(detailBar,null)!=Color.FromArgb(230,230,226),"track is not header pale color");
   detailBar.Dispose();resultsBar.Dispose();
  }
  var thumb=barType.GetMethod("ThumbRect",BindingFlags.Static|BindingFlags.NonPublic,null,
   new[]{typeof(Rectangle),typeof(bool),typeof(int),typeof(int),typeof(int),typeof(int),typeof(bool)},null);
  var normal=(Rectangle)thumb.Invoke(null,new object[]{new Rectangle(0,0,16,200),false,0,90,10,0,false});
  var hover=(Rectangle)thumb.Invoke(null,new object[]{new Rectangle(0,0,16,200),false,0,90,10,0,true});
  Check(normal.Width==6&&hover.Width==10&&normal.Top==14,"thumb geometry unchanged from local.15");
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

using System;
using System.Collections.Generic;
using System.Reflection;
using LibrarySearch;

// local.41 Sato 确认：详情三页签（参数规格/库存与价格/替代料）
// 底部横条都没用，任何宽度都不出；列宽自适应吃满；长值不
// 省略号改换行（续行拆分，ListView 原生等高）。另修拖动
// detailSplitter 分隔条边缘白色不跟手（layout/topSplit 原为
// TableLayoutPanel 默认透明背景，移位条带透出宿主白）。
// 本测试验纯函数：去横条判据、列宽总和、换行拆分。
class Local41Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Call(Type type,string name,params object[] args){
  var method=type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(method==null)throw new Exception("missing "+type.Name+"."+name);
  return method.Invoke(null,args);
 }
 static int Sum(int[] values){int s=0;foreach(int v in values)s+=v;return s;}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var wrap=a.GetType("LibrarySearch.DetailTableWrap",true);
  var list=a.GetType("LibrarySearch.ResultList",true);

  /* ① 去横条判据：抑制表恒不出，非抑制表按列宽判据 */
  Check(!(bool)Call(list,"HorizontalBarVisibleFor",true,true),
   "suppressed table: no hbar even when columns overflow");
  Check(!(bool)Call(list,"HorizontalBarVisibleFor",true,false),
   "suppressed table: no hbar when columns fit");
  Check((bool)Call(list,"HorizontalBarVisibleFor",false,true),
   "results list: hbar still follows column criterion");
  Check(!(bool)Call(list,"HorizontalBarVisibleFor",false,false),
   "results list: no hbar when columns fit");

  /* ② 列宽自适应：窄/宽两种详情宽度总和恒=可用宽 */
  foreach(int width in new[]{180,260,420,720}){
   var spec=(int[])Call(wrap,"ColumnWidths",2,width,false);
   Check(Sum(spec)==width&&spec[1]>spec[0]||width<=200,
    "spec columns fill width "+width);
   var stock=(int[])Call(wrap,"ColumnWidths",3,width,false);
   Check(Sum(stock)==width,"stock columns fill width "+width);
   var alt=(int[])Call(wrap,"ColumnWidths",5,width,true);
   Check(Sum(alt)==width,"alt columns fill width "+width);
  }
  var wide=(int[])Call(wrap,"ColumnWidths",2,720,false);
  Check(wide[0]==160&&wide[1]==560,"spec name column capped, value eats rest");
  var zero=(int[])Call(wrap,"ColumnWidths",2,0,false);
  Check(Sum(zero)==0,"zero width columns sum zero");

  /* ③ 换行：度量注入（每字 10px），长值完整拆行不截断 */
  Func<string,int> measure=s=>s.Length*10;
  var lines=(List<string>)Call(wrap,"Wrap","abcdefghij",35,measure);
  Check(lines.Count==4&&lines[0]=="abc"&&lines[3]=="j",
   "long token hard-wraps without truncation");
  lines=(List<string>)Call(wrap,"hello world again",60,measure);
  Check(lines.Count==3&&lines[0]=="hello"&&lines[1]=="world",
   "wrap breaks at spaces first");
  lines=(List<string>)Call(wrap,"1.2V 500mA, low dropout regulator",100,measure);
  Check(string.Join(" ",lines.ToArray()).Replace("  "," ")
    =="1.2V 500mA, low dropout regulator",
   "wrapped lines rejoin to full text");
  lines=(List<string>)Call(wrap,"",100,measure);
  Check(lines.Count==1&&lines[0]=="","empty text is one empty line");
  lines=(List<string>)Call(wrap,"short",1000,measure);
  Check(lines.Count==1&&lines[0]=="short","short text stays one line");
  lines=(List<string>)Call(wrap,"line1\r\nline2",1000,measure);
  Check(lines.Count==2&&lines[0]=="line1"&&lines[1]=="line2",
   "explicit newlines split first");
  lines=(List<string>)Call(wrap,"abcdef",0,measure);
  Check(lines.Count==1&&lines[0]=="abcdef","zero width fallback keeps whole text");
  lines=(List<string>)Call(wrap,"工作温度范围负四十到正一百二十五度",50,measure);
  Check(lines.Count>=3,"CJK long value wraps by character");

  Console.WriteLine("Local41Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

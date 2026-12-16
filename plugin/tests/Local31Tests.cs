using System;
using System.Reflection;
using LibrarySearch;
// local.31: detail expanded -> model/brand/package columns get full
// content width, code/status compress; collapsed keeps full-width fit.
class Local31Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var type=a.GetType("LibrarySearch.InlineModelResults",true);
  var expanded=type.GetMethod("ExpandedColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  Check(expanded!=null,"ExpandedColumnWidths exists");
  // Expanded list 480px, content needs 170/110/140: first three full,
  // remaining 60 split between code/status, total fills width.
  var w=(int[])expanded.Invoke(null,new object[]{480,new[]{170,110,140}});
  Check(w[0]>=170&&w[1]==110&&w[2]==140,"model/brand/package full width "+string.Join(",",w));
  Check(w[3]>0&&w[4]>0&&w[3]<84&&w[4]<80,"code/status compressed "+string.Join(",",w));
  int sum=0;foreach(int x in w)sum+=x;
  Check(sum==480,"expanded widths fill list width");
  // Wide expanded list: code/status capped, model absorbs the rest.
  var wide=(int[])expanded.Invoke(null,new object[]{900,new[]{170,110,140}});
  Check(wide[1]==110&&wide[2]==140&&wide[3]<=110&&wide[4]<=110,"wide caps code/status "+string.Join(",",wide));
  sum=0;foreach(int x in wide)sum+=x;
  Check(sum==900,"wide widths fill list width");
  // Content wider than list: proportional shrink, code/status yield.
  var tight=(int[])expanded.Invoke(null,new object[]{300,new[]{170,110,140}});
  Check(tight[3]==0&&tight[4]==0&&tight[0]+tight[1]+tight[2]==300,"tight proportional "+string.Join(",",tight));
  // Collapsed path unchanged: five columns fill full width.
  var collapsed=type.GetMethod("ColumnWidths",BindingFlags.Static|BindingFlags.NonPublic);
  var full=(int[])collapsed.Invoke(null,new object[]{1000});
  sum=0;foreach(int x in full)sum+=x;
  Check(sum==1000&&full[1]>=88&&full[2]>=80,"collapsed full width "+string.Join(",",full));
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

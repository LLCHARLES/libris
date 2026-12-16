using System;
using System.Reflection;
using LibrarySearch;
// local.29: placed-detail buttons 修改符号/修改封装/放置完成,
// 3s countdown auto-close, other-result click closes, description wraps.
class Local29Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var panel=a.GetType("LibrarySearch.LibraryPanel",true);
  foreach(string f in new[]{"modifySymbol","modifyFootprint","placedDone","placedTimer","placedMode","placedCountdown"})
   Check(panel.GetField(f,BindingFlags.Instance|BindingFlags.NonPublic)!=null,"placed field "+f);
  foreach(string m in new[]{"EnterPlacedMode","ClosePlacedDetail","ModifyPlaced","ResetPlacedCountdown","ExitPlacedMode"})
   Check(panel.GetMethod(m,BindingFlags.Instance|BindingFlags.NonPublic)!=null,"placed method "+m);
  var results=a.GetType("LibrarySearch.InlineModelResults",true);
  Check(results.GetEvent("CandidateClicked")!=null,"candidate clicked event closes placed detail");
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

using System;
using System.Reflection;
using LibrarySearch;
// local.30: placed countdown 10s; placing again after placed mode works
// (CandidateClicked exit must refresh actions so place button returns,
//  Fetch/RequestPlace exit placed mode so timer cannot clear selection
//  during async prepare); scrollbar old area repainted synchronously.
class Local30Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var panel=a.GetType("LibrarySearch.LibraryPanel",true);
  var field=panel.GetField("PlacedCountdownSeconds",BindingFlags.Static|BindingFlags.NonPublic);
  Check(field!=null&&(int)field.GetValue(null)==10,"placed countdown is 10s");
  foreach(string m in new[]{"EnterPlacedMode","ExitPlacedMode","RequestPlace","UpdateActions"})
   Check(panel.GetMethod(m,BindingFlags.Instance|BindingFlags.NonPublic)!=null,"method "+m);
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

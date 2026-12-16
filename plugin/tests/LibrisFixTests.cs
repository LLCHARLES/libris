using System;
using System.Reflection;
using LibrarySearch;

// Libris v0.1 fix regressions (2026-12-16):
// B: global auto-adopt must not block on only-in-baseline (a component
// missing from the edited total, e.g. AD saved an older in-memory copy
// over a rebuilt total); modified+missing mixed must adopt and rebuild.
// ChangedLibraryException must carry the recovery guidance.
// A (root cause proven 2026-12-17 from Sato's log): ListView.HitTest
// throws ArgumentOutOfRangeException index -1 on WM_MOUSEMOVE over the
// empty area of a short result list. ListHit must read that as no-hit
// (and only that), and UiGuard must contain UI throws (log + status
// bar, no rethrow into AD's message loop).
class LibrisFixTests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  var core=typeof(LibraryStore).Assembly;
  var unified=core.GetType("LibrarySearch.UnifiedLibrary",true);
  var changeType=unified.GetNestedType("LibraryChange");
  Func<string,string,object> change=(code,status)=>{
   var item=Activator.CreateInstance(changeType);
   changeType.GetField("Code").SetValue(item,code);
   changeType.GetField("SymbolName").SetValue(item,code);
   changeType.GetField("Status").SetValue(item,status);
   return item;
  };
  var blocking=unified.GetMethod("HasBlockingChanges",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<object[],bool,bool> has=(changes,ignore)=>{
   var typed=Array.CreateInstance(changeType,changes.Length);
   for(int i=0;i<changes.Length;i++)typed.SetValue(changes[i],i);
   return (bool)blocking.Invoke(null,new object[]{typed,ignore});
  };
  Check(!has(new[]{change("C6119842","only-in-baseline")},true),
   "only-in-baseline alone does not block global auto-adopt");
  Check(!has(new[]{change("C25741","modified"),change("C6119842","only-in-baseline")},true),
   "modified + only-in-baseline mixed does not block (adopt + restore missing)");
  Check(has(new[]{change("C6119842","only-in-baseline")},false),
   "only-in-baseline still blocks when not ignored (legacy path)");
  Check(has(new[]{change(null,"only-in-edited")},true),
   "only-in-edited still blocks auto-adopt");
  Check(has(new[]{change(null,"modified")},true),
   "modified without LCSC code still blocks auto-adopt");
  Check(!has(new[]{change("C1","unchanged")},true),
   "unchanged never blocks");

  var changedType=unified.GetNestedType("ChangedLibraryException",
   BindingFlags.NonPublic);
  var changed=(Exception)Activator.CreateInstance(changedType,
   BindingFlags.Instance|BindingFlags.NonPublic,null,
   new object[]{"C:\\Libris\\Unified\\Libris.SchLib"},null);
  Check(changed.Message.Contains("采纳总库修改")&&changed.Message.Contains("修复已下载总库"),
   "ChangedLibraryException carries recovery guidance");

  var guardType=core.GetType("LibrarySearch.UiGuard");
  Check(guardType!=null,"UiGuard present in core");
  var run=guardType.GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic);
  var handlerField=guardType.GetField("StatusHandler",
   BindingFlags.Static|BindingFlags.NonPublic);
  string reported=null;
  handlerField.SetValue(null,new Action<string>(text=>reported=text));
  try{
   bool contained=!(bool)run.Invoke(null,new object[]{"test index -1",
    new Action(delegate{throw new ArgumentOutOfRangeException("index",-1,
     "InvalidArgument");})});
   Check(contained,"UiGuard.Run contains index -1 (logs, returns false, no rethrow)");
   Check(reported!=null&&reported.Contains("操作未完成"),
    "UiGuard reports the captured throw on the status bar");
   bool ran=false;
   bool ok=(bool)run.Invoke(null,new object[]{"test ok",new Action(delegate{ran=true;})});
   Check(ok&&ran,"UiGuard.Run passes through a clean action");
  }finally{handlerField.SetValue(null,null);}


  var hitType=core.GetType("LibrarySearch.ListHit");
  Check(hitType!=null,"ListHit present in core");
  var safe=hitType.GetMethod("Safe",BindingFlags.Static|BindingFlags.NonPublic);
  var itemAt=hitType.GetMethod("ItemAt",BindingFlags.Static|BindingFlags.NonPublic);
  Check(safe!=null&&itemAt!=null,"ListHit.Safe/ItemAt present");
  Func<Func<System.Windows.Forms.ListViewItem>,object> safeCall=
   f=>safe.Invoke(null,new object[]{f});
  Check(safeCall(delegate{throw new ArgumentOutOfRangeException("index",-1,
    "InvalidArgument");})==null,
   "ListHit.Safe reads HitTest index -1 as no-hit");
  bool propagated=false;
  try{safeCall(delegate{throw new InvalidOperationException("boom");});}
  catch(TargetInvocationException wrap){
   propagated=wrap.InnerException is InvalidOperationException;}
  Check(propagated,"ListHit.Safe does not swallow other exceptions");
  var probe=new System.Windows.Forms.ListViewItem("x");
  Check(ReferenceEquals(safeCall(delegate{return probe;}),probe),
   "ListHit.Safe passes a real hit through");
  Check(safeCall(delegate{return null;})==null,
   "ListHit.Safe passes no-hit through");
  using(var empty=new System.Windows.Forms.ListView()){
   Check(itemAt.Invoke(null,new object[]{empty,
    new System.Drawing.Point(5,5)})==null,
    "ListHit.ItemAt on empty/handle-less list is no-hit, no throw");
  }
  using(var list=new System.Windows.Forms.ListView()){
   list.View=System.Windows.Forms.View.Details;
   list.Columns.Add("型号",150);
   for(int i=0;i<5;i++)list.Items.Add("row"+i);
   list.Size=new System.Drawing.Size(400,400);
   var handle=list.Handle;
   Check(itemAt.Invoke(null,new object[]{list,
    new System.Drawing.Point(10,390)})==null,
    "ListHit.ItemAt below last row of short list is no-hit, no throw");
   Check(itemAt.Invoke(null,new object[]{list,
    new System.Drawing.Point(-5,-5)})==null,
    "ListHit.ItemAt outside client area is no-hit, no throw");
   var first=list.Items[0].Bounds;
   var hit=itemAt.Invoke(null,new object[]{list,
    new System.Drawing.Point(first.Left+2,first.Top+2)})
    as System.Windows.Forms.ListViewItem;
   Check(hit==null||hit.Index==0,
    "ListHit.ItemAt on first row hits row 0 or no-hit, never throws");
  }

  Console.WriteLine("LibrisFixTests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

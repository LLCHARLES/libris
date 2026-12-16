using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.40 Sato 要求方案 B 帧级原子呈现与方案 A（local.39）
// 对比：拖动帧内 LockWindowUpdate(topSplit) 包住 Apply+
// RepaintFrame 的布局/失效部分，呈现动作（子树 Update、
// 旧 paintRect 擦除、覆盖条 PaintOnOwner 直画、抓手）排队
// 到解锁后按原帧序执行。Sato 定默认启用、无开关（方案 A
// 实测帧成本约 55-65ms 压不进 16ms）。锁深度
// 计数防嵌套重锁，try/finally 保证异常/Esc/松手都解锁。
// 本测试用注入的假 LockImpl 验配对逻辑，不依赖真实窗口站。
class Local40Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Call(Type type,string name,params object[] args){
  var method=type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(method==null)throw new Exception("missing "+type.Name+"."+name);
  return method.Invoke(null,args);
 }
 static object Get(Type type,string name){
  var field=type.GetField(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(field!=null)return field.GetValue(null);
  var prop=type.GetProperty(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(prop!=null)return prop.GetValue(null,null);
  throw new Exception("missing "+type.Name+"."+name);
 }
 static object Get2(object target,string name){
  var prop=target.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
  if(prop==null)throw new Exception("missing "+target.GetType().Name+"."+name);
  return prop.GetValue(target,null);
 }
 static object Call2(object target,string name,params object[] args){
  var method=target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
  if(method==null)throw new Exception("missing "+target.GetType().Name+"."+name);
  return method.Invoke(target,args);
 }
 static void Set(Type type,string name,object value){
  var field=type.GetField(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  if(field==null)throw new Exception("missing field "+type.Name+"."+name);
  field.SetValue(null,value);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var atomic=a.GetType("LibrarySearch.AtomicDrag",true);
  var log=a.GetType("LibrarySearch.DragFrameLog",true);

  /* ① 默认启用、无开关 */
  Check((bool)Get(atomic,"Enabled"),
   "atomic drag enabled by default, no switch");

  /* ② 上锁判据：开关+拖动+句柄三者齐全才锁 */
  Check((bool)Call(atomic,"ShouldLock",true,true,true),
   "enabled+dragging+handle: lock");
  Check(!(bool)Call(atomic,"ShouldLock",false,true,true),
   "disabled flag: no lock (defensive path)");
  Check(!(bool)Call(atomic,"ShouldLock",true,false,true),
   "not dragging (keyboard/double-click): no lock");
  Check(!(bool)Call(atomic,"ShouldLock",true,true,false),
   "no handle: no lock");

  /* ③ 帧日志 atomic 标注，关时与 local.39 格式一致 */
  string plain=(string)Call(log,"FormatFrame",3.24,9.86,0.0,false);
  Check(plain=="dragframe apply=3.2ms repaint=9.9ms image=0.0ms total=13.1ms",
   "frame log without atomic unchanged: "+plain);
  string marked=(string)Call(log,"FormatFrame",3.24,9.86,0.0,true);
  Check(marked==plain+" atomic=1","frame log atomic marker: "+marked);

  /* ④ 锁/解锁配对（假 LockImpl 记录调用） */
  var original=Get(atomic,"LockImpl");
  var calls=new List<IntPtr>();
  try{
   Set(atomic,"LockImpl",(Func<IntPtr,bool>)delegate(IntPtr h){calls.Add(h);return true;});
   using(var panel=new Panel()){
    var handle=panel.Handle; /* 建句柄 */
    Check(!(bool)Get(atomic,"IsLocked"),"initially unlocked");
    Check((bool)Call(atomic,"TryLock",panel),"first TryLock succeeds");
    Check((bool)Get(atomic,"IsLocked"),"locked after TryLock");
    Check(calls.Count==1&&calls[0]==handle,"lock called once with root handle");
    Check((bool)Call(atomic,"TryLock",panel),"nested TryLock succeeds by depth");
    Check(calls.Count==1,"nested lock does not re-lock window");
    Call(atomic,"Unlock");
    Check((bool)Get(atomic,"IsLocked"),"still locked after one Unlock (depth)");
    Check(calls.Count==1,"unlock not called while depth remains");
    Call(atomic,"Unlock");
    Check(!(bool)Get(atomic,"IsLocked"),"unlocked after paired Unlock");
    Check(calls.Count==2&&calls[1]==IntPtr.Zero,"unlock called with IntPtr.Zero");
    Call(atomic,"Unlock");
    Check(calls.Count==2,"extra Unlock is no-op");

    /* ⑤ 异常路径：try/finally 后不留锁 */
    calls.Clear();
    bool threw=false;
    try{
     Check((bool)Call(atomic,"TryLock",panel),"lock before simulated frame");
     throw new InvalidOperationException("simulated Apply failure");
    }catch(InvalidOperationException){threw=true;}
    finally{Call(atomic,"Unlock");}
    Check(threw&&!(bool)Get(atomic,"IsLocked"),
     "exception path unlocks in finally");
    Check(calls.Count==2&&calls[1]==IntPtr.Zero,
     "exception path unlock called once");

    /* ⑥ 锁失败退回非原子帧，不留半锁状态 */
    calls.Clear();
    Set(atomic,"LockImpl",(Func<IntPtr,bool>)delegate(IntPtr h){calls.Add(h);return false;});
    Check(!(bool)Call(atomic,"TryLock",panel),"lock failure reported");
    Check(!(bool)Get(atomic,"IsLocked"),"lock failure leaves unlocked");
    Call(atomic,"Unlock");
    Check(calls.Count==1,"unlock after failed lock is no-op");
   }
   /* ⑦ 无句柄/空根不上锁 */
   Set(atomic,"LockImpl",(Func<IntPtr,bool>)delegate(IntPtr h){calls.Add(h);return true;});
   calls.Clear();
   Check(!(bool)Call(atomic,"TryLock",(object)null),"null root: no lock");
   using(var bare=new Panel()){
    Check(!bare.IsHandleCreated,"bare panel has no handle yet");
    Check(!(bool)Call(atomic,"TryLock",bare),"no-handle root: no lock");
   }
   Check(calls.Count==0,"no lock call for null/no-handle roots");
   Check(!(bool)Get(atomic,"IsLocked"),"still unlocked at end");
  }finally{
   Set(atomic,"LockImpl",original);
  }

  /* ⑧ 横条冻结查修（local.39 快拖仍闪）：强制复核判据 +
     按下捕获/松手解冻状态机 */
  var list=a.GetType("LibrarySearch.ResultList",true);
  Check((bool)Call(list,"NeedsHorizontalForce",true,false,0),
   "native shown but frozen hidden: force");
  Check((bool)Call(list,"NeedsHorizontalForce",false,true,0),
   "native hidden but frozen shown: force");
  Check(!(bool)Call(list,"NeedsHorizontalForce",true,true,0),
   "native matches frozen: no force");
  Check(!(bool)Call(list,"NeedsHorizontalForce",false,false,0),
   "both hidden: no force");
  Check((bool)Call(list,"NeedsHorizontalForce",true,false,2),
   "fight-back within retry budget: force again");
  Check(!(bool)Call(list,"NeedsHorizontalForce",true,false,3),
   "retry budget exhausted: stop forcing");
  using(var resultList=new ResultList()){
   var handle=resultList.Handle; /* 建句柄 */
   Check(!(bool)Get2(resultList,"HorizontalFreezeActive"),
    "freeze inactive before drag");
   Call2(resultList,"BeginHorizontalBarFreeze");
   Check((bool)Get2(resultList,"HorizontalFreezeActive"),
    "begin captures freeze at drag start");
   bool frozen=(bool)Get2(resultList,"HorizontalFrozenVisible");
   Call2(resultList,"BeginHorizontalBarFreeze");
   Check((bool)Get2(resultList,"HorizontalFreezeActive")
    &&(bool)Get2(resultList,"HorizontalFrozenVisible")==frozen,
    "begin is idempotent, baseline unchanged");
   Call2(resultList,"EndHorizontalBarFreeze");
   Check(!(bool)Get2(resultList,"HorizontalFreezeActive"),
    "end releases freeze");
   Call2(resultList,"EndHorizontalBarFreeze");
   Check(!(bool)Get2(resultList,"HorizontalFreezeActive"),
    "double end is no-op");
  }

  /* ⑨ 横条单向锁存（Sato 线索：向左拖列表变窄应出现时闪，
     向右拖应消失时不闪）：冻结隐藏+判据成立锁存显示，
     拖动余程绝不回隐藏；误显才强制隐藏 */
  Check((int)Call(list,"HorizontalFreezeAction",false,false,true)==1,
   "drag left, needed, native not yet shown: latch visible");
  Check((int)Call(list,"HorizontalFreezeAction",false,true,true)==1,
   "drag left, needed, native shown: latch visible, no force-hide fight");
  Check((int)Call(list,"HorizontalFreezeAction",false,true,false)==3,
   "not needed but native shown: force hide");
  Check((int)Call(list,"HorizontalFreezeAction",false,false,false)==0,
   "not needed, native hidden: keep");
  Check((int)Call(list,"HorizontalFreezeAction",true,true,false)==0,
   "latched visible, drag back right: keep visible till release");
  Check((int)Call(list,"HorizontalFreezeAction",true,false,false)==2,
   "latched visible but native hid it: force show");
  Check((int)Call(list,"HorizontalFreezeAction",true,true,true)==0,
   "visible and needed: keep");

  Console.WriteLine("Local40Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){
  Console.WriteLine("FAIL: "+error.Message);
  return 1;
 }}
}

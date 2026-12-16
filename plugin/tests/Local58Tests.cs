using System;
using System.Reflection;
using LibrarySearch;

// local.58：Sato 实测 local.57 符号有四个框（主体/填充/边框副本
// 等）、边框仍未压引脚。根因：local.54-57 写入器每次写库都给每个
// 矩形再加一条边框描边副本，统一库放置重写一次翻一倍（2→4）。
// Sato 方案：删掉多余框，只留填充框，再画一个框在上层盖引脚；
// 上层边框用线或无填充矩形（填充会盖引脚字），且一定要最后画、
// 记录最后，否则盖不住。实现（写入器 body_layers）：直角主体=
// 填充矩形（引脚下）+无填充闭合折线边框（记录流最后、
// IndexInSheet 最高），圆角主体=填充圆角矩形+透明无填充描边
// 副本（同在最后）；旧四框（填充+透明副本×3）重写一次收敛为
// 两层，之后重写不增。引脚原长伸入边框不变。两类颜色、SS34
// 并排预览、性能改动不回退。Rust 回归 symbol.rs：RECORD=14 一条、
// RECORD=6 一条且在全部参数记录之后、回读矩形1/折线1、连写两遍
// 不增、旧四框与圆角收敛。Acquisition bump 到
// -16-borderlast，local.57 缓存（-15-indexinsheet，四框符号）
// 不可复用、强制重新获取。
class Local58Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  Check(ReleaseInfo.Acquisition=="source-pin-width-slot-path-18-filledfirst",
   "acquisition bumped to border-last two-layer version");
  var canReuse=typeof(LibraryStore).GetMethod("CanReuseAcquisition",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<string,bool> reuse=version=>(bool)canReuse.Invoke(null,
   new object[]{new LibraryPackage{AcquisitionVersion=version,
    Format=ReleaseInfo.Format,PinGeometryVersion="svg-line-1"}});
  Check(reuse(ReleaseInfo.Acquisition),
   "current acquisition cache reusable");
  Check(!reuse("source-pin-width-slot-path-15-indexinsheet"),
   "local.57 four-box acquisition cache not reusable, forces refetch");
  Console.WriteLine("Local58Tests "+checks+" checks passed");
  return 0;
 }catch(Exception ex){Console.WriteLine("FAIL: "+ex.Message);return 1;}}
}

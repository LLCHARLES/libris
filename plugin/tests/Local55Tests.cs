using System;
using System.Reflection;
using LibrarySearch;

// local.55：Sato 实测 local.54 放置 MT9700 引脚仍压边框。
// AD 绘制引脚恒在主体图形上层、与记录顺序无关，边框描边
// 副本压不住引脚线。改法在转换器：引脚内端退到主体矩形
// 边外（local.55 为 15mil，local.56 改 2mil 贴边框外缘）、长度同减，电气连接点不变（Rust 回归在
// symbol.rs：location -302mil/length 198mil（local.56 trim 15→2mil）/连接点 -500mil）。
// Acquisition bump 到 -12-border 强制旧缓存重取，否则已
// 获取器件仍是压边框的旧符号。预览/拖动/外观不动。
class Local55Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  Check(ReleaseInfo.Acquisition=="source-pin-width-slot-path-18-filledfirst",
   "acquisition bumped to border trim version");
  var canReuse=typeof(LibraryStore).GetMethod("CanReuseAcquisition",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<string,bool> reuse=version=>(bool)canReuse.Invoke(null,
   new object[]{new LibraryPackage{AcquisitionVersion=version,
    Format=ReleaseInfo.Format,PinGeometryVersion="svg-line-1"}});
  Check(reuse(ReleaseInfo.Acquisition),
   "current acquisition cache reusable");
  Check(!reuse("source-pin-width-slot-path-11-comment"),
   "local.54 acquisition cache not reusable, forces refetch");
  Console.WriteLine("Local55Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

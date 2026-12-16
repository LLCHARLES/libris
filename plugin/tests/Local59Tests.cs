using System;
using System.Reflection;
using LibrarySearch;

// local.59：Sato 定除引脚外都最后画、不需区分图形类型——
// 引脚先写，其余图形记录后写（二极管三角/竖条、MOSFET
// 沟道/栅极线、箭头、弧、圆、主体填充全在引脚后盖引脚线），
// 文字记录（标签/参数）仍在图形后，边框无填充层仍记录流
// 最后（local.58 两层/边框最后原则不变），拖动不动。
// Rust 回归 symbol.rs diode_and_mosfet_graphics_are_written_
// after_pins：RECORD=7/6/13/12/8/14 全在引脚后、边框折线
// 最后，IndexInSheet 同序。Acquisition bump 到
// -17-pinsfirst，local.58 缓存（-16-borderlast，图形在引脚
// 下）不可复用、强制重新获取。
class Local59Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  Check(ReleaseInfo.Acquisition=="source-pin-width-slot-path-18-filledfirst",
   "acquisition bumped to pins-first graphics-last version");
  var canReuse=typeof(LibraryStore).GetMethod("CanReuseAcquisition",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<string,bool> reuse=version=>(bool)canReuse.Invoke(null,
   new object[]{new LibraryPackage{AcquisitionVersion=version,
    Format=ReleaseInfo.Format,PinGeometryVersion="svg-line-1"}});
  Check(reuse(ReleaseInfo.Acquisition),
   "current acquisition cache reusable");
  Check(!reuse("source-pin-width-slot-path-16-borderlast"),
   "local.58 graphics-under-pins cache not reusable, forces refetch");
  Console.WriteLine("Local59Tests "+checks+" checks passed");
  return 0;
 }catch(Exception ex){Console.WriteLine("FAIL: "+ex.Message);return 1;}}
}

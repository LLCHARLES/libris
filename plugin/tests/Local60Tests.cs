using System;
using System.Reflection;
using LibrarySearch;

// local.60：Sato 新规则「凡是你要填充的都先画再画引脚最后再用
// 线画一个边框或者用无填充的多边形」——local.59 引脚先写、全部
// 图形后写，芯片主体填充盖住引脚名（RT9013 截图）。改 SchLib
// 记录顺序：填充图形（主体填充矩形/圆角、二极管填充三角、
// MOSFET 填充箭头、填充椭圆/扇形，is_filled 且非透明）先画，
// 再画引脚（引脚名/号在填充之上），最后线/无填充图形与填充
// 多边形/椭圆/扇形的无填充轮廓副本在引脚后盖引脚线，主体
// 边框折线仍关闭记录流最后（local.58 两层不增框），重写库
// 轮廓副本识别收敛不翻倍。引脚原长/连接点/两类颜色/SS34
// 并排预览/拖动不动。Rust 回归 symbol.rs
// diode_and_mosfet_filled_first_outlines_after_pins 与边框
// 测试：填充在引脚前、线/轮廓在引脚后、边框最后、
// IndexInSheet 同序、连写三遍轮廓不增。Acquisition bump 到
// -18-filledfirst，local.59 缓存（-17-pinsfirst，填充盖引脚
// 名）不可复用、强制重新获取。
class Local60Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  Check(ReleaseInfo.Acquisition=="source-pin-width-slot-path-18-filledfirst",
   "acquisition bumped to filled-first pins-middle outlines-last version");
  var canReuse=typeof(LibraryStore).GetMethod("CanReuseAcquisition",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<string,bool> reuse=version=>(bool)canReuse.Invoke(null,
   new object[]{new LibraryPackage{AcquisitionVersion=version,
    Format=ReleaseInfo.Format,PinGeometryVersion="svg-line-1"}});
  Check(reuse(ReleaseInfo.Acquisition),
   "current acquisition cache reusable");
  Check(!reuse("source-pin-width-slot-path-17-pinsfirst"),
   "local.59 fill-covers-pin-names cache not reusable, forces refetch");
  // C56175742: source footprint C0603 was rejected as an LCSC code and
  // placement fell back to the LS_ identity name.
  Func<string,string,string> fp=(code,source)=>UnifiedLibrary.FootprintName(
   new LibraryPackage{Code=code,SourceFootprintName=source,
    FootprintHash="0123456789abcdef0123456789abcdef"});
  Check(fp("C56175742","C0603")=="C0603","capacitor footprint C0603 kept, not LS_ identity");
  Check(fp("C56175742","C1206")=="C1206","capacitor footprint C1206 kept");
  Check(fp("C56175742","C56175742").StartsWith("LS_"),"own LCSC code still rejected as footprint name");
  Check(fp("C56175742","R0603")=="R0603","resistor footprint R0603 unchanged");
  Console.WriteLine("Local60Tests "+checks+" checks passed");
  return 0;
 }catch(Exception ex){Console.WriteLine("FAIL: "+ex.Message);return 1;}}
}

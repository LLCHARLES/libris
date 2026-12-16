using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.52 抓屏覆盖层改顶层窗（Sato 实测 local.51
// 慢拖还好快拖明显闪，日志五次 fallback
// reason=affinity-marker affinity=0 verifyDiff=0.000
// screenFrames=0，覆盖层根本没启用）。根因：
// local.51 覆盖层是子控件，
// SetWindowDisplayAffinity 只接受顶层窗、子窗调用
// 返回 FALSE，洋红标记被抓到、验证必然失败。
// 改无边框顶层 Form（NOACTIVATE+TRANSPARENT、
// ShowWithoutActivation、屏幕坐标、owner 挂 AD
// 根窗），亲和回读不对直接 affinity-set 回退不闪
// 标记；去每帧 DwmFlush、采样步长 4->8、重叠差异
// 早退、覆盖在场不强制 RedrawWindow，降快拖帧成本。
// 断言：顶层窗类型/样式/不激活/底边锚定贴图、
// 亲和 P/Invoke 带 SetLastError、接线不变、
// local.44 子控件覆盖层与盾牌保留。
class Local52Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(target);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var formType=a.GetType("LibrarySearch.LiveCaptureOverlayForm",true);
  Check(typeof(Form).IsAssignableFrom(formType),
   "live capture overlay is a top-level form, not a child control");
  using(var overlay=(Form)Activator.CreateInstance(formType)){
   Check(overlay.TopLevel&&overlay.Parent==null,
    "overlay form is top-level with no parent");
   Check(overlay.FormBorderStyle==FormBorderStyle.None
    &&!overlay.ShowInTaskbar,
    "overlay form borderless and not in taskbar");
   var showWithout=formType.GetProperty("ShowWithoutActivation",
    BindingFlags.Instance|BindingFlags.NonPublic);
   Check(showWithout!=null&&(bool)showWithout.GetValue(overlay,null),
    "overlay shows without activation");
   var createParams=formType.GetProperty("CreateParams",
    BindingFlags.Instance|BindingFlags.NonPublic);
   int exStyle=((CreateParams)createParams.GetValue(overlay,null)).ExStyle;
   Check((exStyle&0x08000000)!=0&&(exStyle&0x00000020)!=0,
    "overlay exstyle has NOACTIVATE and TRANSPARENT click-through");
   /* 底边锚定：旧图原尺寸贴底，提示条不跳、不拉伸。 */
   var image=new Bitmap(40,20);
   using(var g=Graphics.FromImage(image)){
    g.Clear(Color.White);
    g.FillRectangle(Brushes.Black,0,16,40,4);
   }
   formType.GetField("Image").SetValue(overlay,image);
   overlay.ClientSize=new Size(200,100);
   using(var shot=new Bitmap(200,100)){
    overlay.DrawToBitmap(shot,new Rectangle(0,0,200,100));
    Check(shot.GetPixel(20,98).R<40,
     "hint strip anchored at top-level overlay bottom");
    Check(shot.GetPixel(20,85).R>200,
     "old image body unscaled above hint");
   }
   image.Dispose();
  }
  /* 亲和 P/Invoke 带 SetLastError，失败错误码进日志；
     回读函数在，affinity-set 门控不闪标记。 */
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);
  var setAffinity=splitterType.GetMethod("SetWindowDisplayAffinity",
   BindingFlags.Static|BindingFlags.NonPublic);
  var import=(System.Runtime.InteropServices.DllImportAttribute)
   Attribute.GetCustomAttribute(setAffinity,
    typeof(System.Runtime.InteropServices.DllImportAttribute));
  Check(import!=null&&import.SetLastError,
   "SetWindowDisplayAffinity import captures last error");
  Check(splitterType.GetMethod("GetWindowDisplayAffinity",
   BindingFlags.Static|BindingFlags.NonPublic)!=null,
   "affinity readback import present");
  Check(splitterType.GetField("liveOverlay",
   BindingFlags.Instance|BindingFlags.NonPublic).FieldType==formType,
   "splitter live overlay field is the top-level form");
  /* 接线不变：预览抓屏、详情 local.44 覆盖、盾牌与
     搜索框回调保留；子控件覆盖层类保留给主区/盾牌。 */
  using(var results=(Control)Activator.CreateInstance(
   a.GetType("LibrarySearch.InlineModelResults",true),
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   var previewSplitter=Field(results,"previewSplitter");
   var detailSplitter=Field(results,"detailSplitter");
   Check(Field(previewSplitter,"LiveCaptureHost")!=null
    &&Field(previewSplitter,"ShieldRoot")!=null
    &&Field(previewSplitter,"FramePresented")!=null,
    "preview capture host, shield and search callback kept");
   Check(Field(detailSplitter,"LiveCaptureHost")==null
    &&Field(detailSplitter,"OverlayRoot")!=null,
    "detail splitter local.44 overlay kept, no screen capture");
  }
  Check(a.GetType("LibrarySearch.DragSnapshotOverlay",true)!=null,
   "child snapshot overlay kept for main area and shield");
  Console.WriteLine("Local52Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

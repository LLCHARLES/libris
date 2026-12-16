using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;
// local.57: Sato 不要引脚贴边框外缘。恢复引脚原长伸入边框，
// 靠 IndexInSheet 记录流顺序边框压引脚：写入器给图形记录按流
// 顺序写 INDEXINSHEET（二进制 Pin 占序号），边框描边副本在
// Pin 后序号更大。此前所有图形 index 均为默认 0，AD 无序可循。
// 外观预览：二极管与芯片并排，不再叠在芯片肚皮上。
class Local57Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 [STAThread] static int Main(){try{
  Check(ReleaseInfo.Acquisition=="source-pin-width-slot-path-18-filledfirst",
   "acquisition bumped to indexinsheet version");
  var a=typeof(ModelSearchClient).Assembly;
  var previewType=a.GetType("LibrarySearch.AppearancePreview",true);
  var flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
  var bodyRect=(Rectangle)previewType.GetMethod("PreviewBodyRect",flags)
   .Invoke(null,new object[]{480,200});
  var diode=(PointF)previewType.GetMethod("PreviewDiodeCenter",flags)
   .Invoke(null,new object[]{480,200});
  Check(diode.X>bodyRect.Right+40,
   "diode sample beside chip, not on chip body");
  using(var preview=(Control)Activator.CreateInstance(previewType)){
   preview.Size=new Size(480,200);
   var style=SymbolAppearance.Effective(new SymbolAppearance{
    Mode="Custom",BorderColor="#800000",PinColor="#333333",
    BodyFill="#FFFFFF",FillBody=true,RoundedCorners=false,
    GraphicBorderColor="#0000FF",GraphicFillColor="#0000FF"});
   previewType.GetField("Style").SetValue(preview,style);
   using(var shot=new Bitmap(480,200)){
    preview.DrawToBitmap(shot,new Rectangle(0,0,480,200));
    // 二极管三角内部=图形填充蓝（中心左侧 8px 在三角内）。
    var triPx=shot.GetPixel((int)diode.X-8,(int)diode.Y);
    Check(triPx.B>180&&triPx.R<90&&triPx.G<90,
     "diode triangle uses graphic fill beside chip");
    // 芯片肚皮底部中央不再有图形蓝小图。
    bool bellyBlue=false;
    for(int x=bodyRect.Left+10;x<bodyRect.Right-10&&!bellyBlue;x++)
     for(int y=bodyRect.Bottom-24;y<bodyRect.Bottom-4;y++){
      var px=shot.GetPixel(x,y);
      if(px.B>180&&px.R<90&&px.G<90)bellyBlue=true;
     }
    Check(!bellyBlue,"no graphic sample on chip belly");
   }
  }
  Console.WriteLine("Local57Tests "+checks+" checks passed");
  return 0;
 }catch(Exception ex){Console.WriteLine("FAIL: "+ex.Message);return 1;}}
}

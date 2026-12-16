using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.50 预览拖分隔闪烁（含底部提示条跟着闪，
// Sato 补截图：滚轮缩放·拖动平移·双击复位/尺寸/
// 点击空白切3D）：local.49 旧位同步擦已跑
// （日志 frames=presentedCallbacks、vacatedPx 大）
// 仍双像，旧表面在新旧矩形交集内、父容器擦不到
// WebView2 子窗口合成表面，resize 后 DWM 先呈现
// 旧表面裁剪/拉伸帧、新 fit 帧随后到，交替闪。
// 修法：CapturePreviewAsync 连续截页面自身帧覆盖
// 预览整区（含提示条）整块换图，截图下照常实时
// resize；非空白才上屏，空白/失败/600ms 无新帧
// 撤覆盖回退实时呈现，松手等终帧撤。断言：
// 非空白/节流/过期/松手纯函数、接线、覆盖层铺满
// 含底部提示条区、未就绪截图返回 false 回退。
class Local50Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(target);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var splitterType=a.GetType("LibrarySearch.DragSplitter",true);

  /* 非空白判据：单色空白拒、真实预览采样收、
     主色占满拒。 */
  var nonBlank=(Func<int[],bool>)Delegate.CreateDelegate(
   typeof(Func<int[],bool>),splitterType.GetMethod(
   "CaptureNonBlank",BindingFlags.Static|BindingFlags.NonPublic));
  Check(!nonBlank(new int[100]),"uniform blank capture rejected");
  Check(!nonBlank(new int[0])&&!nonBlank(null),
   "empty capture rejected");
  var varied=new List<int>();
  for(int i=0;i<50;i++)varied.Add(Color.White.ToArgb());
  for(int i=0;i<40;i++)varied.Add(Color.Black.ToArgb());
  for(int i=0;i<10;i++)varied.Add(Color.FromArgb(i*20,100,200).ToArgb());
  Check(nonBlank(varied.ToArray()),"varied preview capture accepted");
  var dominant=new List<int>();
  for(int i=0;i<999;i++)dominant.Add(Color.White.ToArgb());
  for(int i=0;i<8;i++)dominant.Add(Color.FromArgb(i*30,0,0).ToArgb());
  Check(!nonBlank(dominant.ToArray()),
   "near-uniform capture rejected despite color kinds");

  /* local.51 起缩放与异步截图已删（见
     Local51Tests），本文件只保留非空白判据回归。 */
  var splitterType2=splitterType;
  Check(splitterType2.GetField("LiveScaleBegin",
   BindingFlags.Instance|BindingFlags.Public)==null,
   "local.50 scale path removed in local.51");

  Console.WriteLine("Local50Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

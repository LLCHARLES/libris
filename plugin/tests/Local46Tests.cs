using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using LibrarySearch;

// local.46 Sato 实测 local.45 两项：
// ①分页行拖窄上移+页码截断（截图 340 宽「第 1 / 798
//   页 · 共 ..」、宽宽完整）。上移根因：topSplit 没给
//   行样式，缺省 AutoSize 行高=内容偏好高，详情隐藏/
//   换行变化时 viewport 底边随之上移。截断根因：
//   30/40/30 中间列窄宽只有约130px < 全文约170px。
//   修法：topSplit/paging 行 Percent(100) 锚定、
//   按钮定宽收缩+中间吃剩余、极窄两行。
// ②外观 shown 慢（日志 built 29ms/prebuilt 29ms，
//   shown 1414ms、再进 1322ms）：ShowSection 无条件
//   PerformLayout 全树重测且不缓存。修法：真实可见
//   布局一次后冻结 stack，同宽再进跳过重排；预建
//   在当前分区底下做真实布局。选择… 不动。
class Local46Tests {
 static int checks;
 static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
 static object Field(object target,string name){
  return target.GetType().GetField(name,
   BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
 }
 [STAThread] static int Main(){try{
  var a=typeof(ModelSearchClient).Assembly;
  var resultsType=a.GetType("LibrarySearch.InlineModelResults",true);
  var widths=resultsType.GetMethod("PagingColumnWidths",
   BindingFlags.Static|BindingFlags.NonPublic);
  Func<int,int,object[]> cols=(inner,text)=>{
   object[] args={inner,text,false};
   var result=(int[])widths.Invoke(null,args);
   return new object[]{result,args[2]};
  };

  /* ① 纯函数：宽宽保持 30/40/30 等效单行。 */
  var wide=cols(546,170);
  var wideCols=(int[])wide[0];
  Check(!(bool)wide[1],"wide paging single line");
  Check(wideCols.Sum()==546,"wide columns sum to inner width");
  Check(wideCols[1]>=178,"wide label column fits full text");
  Check(Math.Abs(wideCols[0]-wideCols[2])<=1
   &&Math.Abs(wideCols[0]-164)<=2,
   "wide buttons keep ~30% visual actual "+wideCols[0]);

  /* ① 窄宽 340（截图）：按钮收缩，中间放得下全文。 */
  var narrow=cols(324,170);
  var narrowCols=(int[])narrow[0];
  Check(!(bool)narrow[1],"340px paging single line");
  Check(narrowCols.Sum()==324,"340px columns sum to inner width");
  Check(narrowCols[1]>=178,
   "340px label column fits full text actual "+narrowCols[1]);
  Check(narrowCols[0]>=64&&narrowCols[0]<97,
   "340px buttons shrunk but usable actual "+narrowCols[0]);

  /* ① 极窄 280：两行，按钮不低于 52，列和恒定。 */
  var tiny=cols(264,170);
  var tinyCols=(int[])tiny[0];
  Check((bool)tiny[1],"280px paging two lines");
  Check(tinyCols.Sum()==264&&tinyCols[0]>=52,
   "280px columns sum and button floor");
  var twoLine=(string)resultsType.GetMethod("PageLabelTwoLineText",
   BindingFlags.Static|BindingFlags.NonPublic)
   .Invoke(null,new object[]{1,15941,20});
  Check(twoLine.Contains("\n")&&twoLine.Contains("第 1 / 798 页")
   &&twoLine.Contains("共 15941 个结果"),
   "two-line text keeps page and total: "+twoLine.Replace("\n"," / "));

  /* ① 真实控件：topSplit 行 Percent 锚定，窄宽下
     分页底边=viewport 底边=topSplit 底边，label
     宽放得下全文（实测字体宽）不截断。 */
  using(var results=(Control)Activator.CreateInstance(resultsType,
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
   null,null,null)){
   results.Size=new Size(340,600);
   var topSplit=(TableLayoutPanel)Field(results,"topSplit");
   Check(topSplit.RowStyles.Count==1
    &&topSplit.RowStyles[0].SizeType==SizeType.Percent,
    "topSplit row is Percent anchored");
   var viewport=(TableLayoutPanel)Field(results,"viewport");
   var paging=(TableLayoutPanel)Field(results,"paging");
   var pageLabel=(Label)Field(results,"pageLabel");
   resultsType.GetField("current",
    BindingFlags.Instance|BindingFlags.NonPublic)
    .SetValue(results,new ModelSearchPage{
     Page=1,Total=15941,PageSize=20,Items=new ModelCandidate[0]});
   resultsType.GetMethod("UpdateActions",
    BindingFlags.Instance|BindingFlags.NonPublic)
    .Invoke(results,null);
   results.PerformLayout();
   Check(viewport.Bottom==topSplit.Height,
    "viewport bottom anchored to topSplit bottom "
    +viewport.Bottom+"/"+topSplit.Height);
   Check(paging.Bottom==viewport.Height,
    "paging bottom anchored to viewport bottom "
    +paging.Bottom+"/"+viewport.Height);
   int textWidth=TextRenderer.MeasureText(
    "第 1 / 798 页 · 共 15941 个结果",pageLabel.Font).Width;
   bool twoLineShown=pageLabel.Text.Contains("\n");
   Check(twoLineShown||pageLabel.Width>=textWidth,
    "340px label width fits full text or two lines: label="
    +pageLabel.Width+" text="+textWidth+" shown="+pageLabel.Text);
   Check(!pageLabel.AutoEllipsis,"page label no ellipsis trimming");
   /* 拖宽再拖窄，底边锚定不随宽度上移。 */
   int bottomNarrow=paging.Bottom+viewport.Top;
   results.Size=new Size(900,600);
   results.PerformLayout();
   results.Size=new Size(340,600);
   results.PerformLayout();
   Check(paging.Bottom+viewport.Top==bottomNarrow,
    "paging bottom unchanged after wide->narrow "
    +(paging.Bottom+viewport.Top)+"/"+bottomNarrow);
  }

  /* ② 真实控件（local.49 常驻法，冻结路线已撤）：
     外观进入后常驻可见、stack AutoSize 不关、内容
     完整；同宽再进高度不变；宽度变化切入自然
     重排内容仍完整。 */
  var pageType=a.GetType("LibrarySearch.SettingsPage",true);
  var commands=new Dictionary<string,Action>();
  foreach(string key in new[]{"changeRoot","openRoot","reload","repairUnified",
   "adoptUnified","adoptProjectUnified","chooseLocal","scanLocal",
   "checkUpdate","website","help","onlineHelp","notice","feedback",
   "feedbackPage","about"})commands[key]=()=>{};
  using(var page=(Control)Activator.CreateInstance(pageType,
   BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,
   new object[]{"C:\\LibrarySearch","",null,null,null,true,false,commands,
    true,true,new UiTheme(),null,null,null},null)){
   page.Size=new Size(720,800);
   page.PerformLayout();
   var show=pageType.GetMethod("ShowSection");
   var stacks=(TableLayoutPanel[])Field(page,"sectionStacks");
   var sections=(Panel[])Field(page,"sections");
   show.Invoke(page,new object[]{1});
   Check(sections[1].Visible&&!sections[0].Visible,
    "appearance resident visible, library hidden");
   Check(stacks[1]!=null&&stacks[1].AutoSize
    &&stacks[1].Height>200,
    "appearance stack natural AutoSize height="
    +stacks[1].Height);
   int height=stacks[1].Height;
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height==height,
    "appearance re-entry same width height unchanged");
   page.Size=new Size(520,800);
   page.PerformLayout();
   show.Invoke(page,new object[]{0});
   show.Invoke(page,new object[]{1});
   Check(stacks[1].Height>200&&stacks[1].AutoSize,
    "appearance relayout after width change height="
    +stacks[1].Height);
  }

  Console.WriteLine("Local46Tests: "+checks+" checks passed");
  return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

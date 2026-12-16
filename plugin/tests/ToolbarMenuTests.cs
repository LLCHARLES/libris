using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using LibrarySearch;

// 漏斗菜单生命周期回归（local.14 moreMenu 口径）：
// 菜单实例按 owner 复用、关闭绝不 Dispose；Click 只排队动作，
// 等 ToolStrip 点击/关闭收尾后执行；反复打开/点选不抛
// ObjectDisposed / Object reference not set。
class ToolbarMenuTests {
 static int checks;
 static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Console.WriteLine("PASS: "+label);}
 static void PumpUntil(Func<bool> complete,string label){
  var limit=DateTime.UtcNow.AddSeconds(10);
  while(!complete()){
   if(DateTime.UtcNow>limit)throw new Exception("timeout: "+label);
   Application.DoEvents();Thread.Sleep(5);
  }
  Application.DoEvents();
 }
 static ToolStripMenuItem FindItem(ContextMenuStrip menu,string text){
  foreach(ToolStripItem item in menu.Items){
   var menuItem=item as ToolStripMenuItem;
   if(menuItem==null)continue;
   if(menuItem.Text==text)return menuItem;
   foreach(ToolStripItem child in menuItem.DropDownItems){
    var childItem=child as ToolStripMenuItem;
    if(childItem!=null&&childItem.Text==text)return childItem;
   }
  }
  return null;
 }
 [STAThread] static int Main(){try{
  Application.EnableVisualStyles();
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  var menuType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ToolbarMenu",true);
  var show=menuType.GetMethod("Show",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
  using(var form=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000),ClientSize=new Size(400,300)})
  using(var owner=new Button{Text="筛选",Location=new Point(10,10),Size=new Size(80,32)}){
   form.Controls.Add(owner);form.Show();Application.DoEvents();

   // 选择子菜单勾选：动作推迟、菜单关闭后释放、不抛 disposed
   int changedCalls=0;ToolbarLayout changedLayout=null;
   var menu=(ContextMenuStrip)show.Invoke(null,new object[]{owner,new Point(0,owner.Height),new ToolbarLayout(),
    new Action<ToolbarLayout>(layout=>{changedCalls++;changedLayout=layout;}),
    new Action(delegate{})});
   Check(menu!=null&&menu.Visible,"toolbar menu opens");
   var select=FindItem(menu,"选择");
   Check(select!=null&&select.DropDownItems.Count==8,"select submenu has eight categories");
   var first=(ToolStripMenuItem)select.DropDownItems[0];
   first.PerformClick();
   Check(changedCalls==0,"toggle action is deferred, not synchronous in Click");
   PumpUntil(()=>changedCalls==1,"toggle action runs after menu closes");
   Check(changedLayout!=null,"toggle delivers new layout");
   Application.DoEvents();
   Check(!menu.IsDisposed,"menu not disposed after close (moreMenu pattern)");

   // 第二次打开：同一实例复用，自定义工具栏动作同样推迟且不崩
   int customizeCalls=0;
   var menu2=(ContextMenuStrip)show.Invoke(null,new object[]{owner,new Point(0,owner.Height),new ToolbarLayout(),
    new Action<ToolbarLayout>(delegate{}),
    new Action(delegate{customizeCalls++;})});
   Check(menu2!=null&&object.ReferenceEquals(menu,menu2)&&menu2.Visible,"second open reuses same menu instance");
   var custom=FindItem(menu2,"自定义工具栏…");
   Check(custom!=null,"customize item present");
   custom.PerformClick();
   Check(customizeCalls==0,"customize action is deferred, not synchronous in Click");
   PumpUntil(()=>customizeCalls==1,"customize runs after menu closes");
   Application.DoEvents();
   Check(!menu2.IsDisposed,"reused menu still alive after second close");

   // 不点选直接关闭（Esc/点外）：无动作、菜单正常释放
   int idleCalls=0;
   var menu3=(ContextMenuStrip)show.Invoke(null,new object[]{owner,new Point(0,owner.Height),new ToolbarLayout(),
    new Action<ToolbarLayout>(layout=>idleCalls++),
    new Action(delegate{idleCalls++;})});
   Check(object.ReferenceEquals(menu,menu3),"third open still same instance");
   menu3.Close();Application.DoEvents();
   Check(!menu3.IsDisposed,"idle close keeps menu alive");
   Check(idleCalls==0,"idle close runs no action");

   // 第四次打开再点选：复用菜单条目重建后仍可点（点不了回归）
   int againCalls=0;
   var menu4=(ContextMenuStrip)show.Invoke(null,new object[]{owner,new Point(0,owner.Height),new ToolbarLayout(),
    new Action<ToolbarLayout>(layout=>againCalls++),
    new Action(delegate{})});
   var select4=FindItem(menu4,"选择");
   ((ToolStripMenuItem)select4.DropDownItems[1]).PerformClick();
   PumpUntil(()=>againCalls==1,"reused menu item still clickable on fourth open");

   form.Close();
  }
  Console.WriteLine("RESULT: "+checks+" checks passed");return 0;
 }catch(Exception error){Console.Error.WriteLine(error);return 1;}}
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using LibrarySearch;
class OnlineSearchCacheTests {
 static int checks;
 const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
 static object Field(object value,string name){return value.GetType().GetField(name,Hidden).GetValue(value);}
 static object Call(object value,string name,params object[] args){return value.GetType().GetMethod(name,Hidden).Invoke(value,args);}
 static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;Console.WriteLine("PASS "+message);}
 static void Wait(Func<bool> complete){var limit=DateTime.UtcNow.AddSeconds(10);while(!complete()){if(DateTime.UtcNow>limit)throw new Exception("UI timeout");Application.DoEvents();Thread.Sleep(5);}Application.DoEvents();}
 static ModelSearchPage Page(int page,int size){return new ModelSearchPage{Page=page,PageSize=size,Total=35,Items=Enumerable.Range((page-1)*size+1,size).Select(i=>new ModelCandidate{Code="C"+i,Model="PART "+i,Package="SOT-23",HasLibrary=true}).ToArray()};}
 [STAThread] static int Main(){try{
  Application.EnableVisualStyles();Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  var type=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.InlineModelResults");
  using(var form=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000),ClientSize=new Size(900,1200)})
  using(var view=(Control)Activator.CreateInstance(type,true)){
   view.Dock=DockStyle.Fill;form.Controls.Add(view);form.Show();
   var requests=new List<string>();int failures=0;var started=new ManualResetEvent(false);bool cancelNext=true;
   type.GetField("SizedSearchProvider",Hidden).SetValue(view,new Func<string,int,CancellationToken,int,ModelSearchPage>((q,p,t,size)=>{
    lock(requests)requests.Add(q+"/"+p+"/"+size);
    if(q=="failure"&&p==1&&failures++==0)throw new IOException("deliberate test failure");
    if(q=="cancel"&&p==1&&cancelNext){cancelNext=false;started.Set();t.WaitHandle.WaitOne();t.ThrowIfCancellationRequested();}
    return Page(p,size);
   }));
   Action<string,int> search=(q,p)=>{Call(view,"Search",q,p);Wait(()=>!(bool)Field(view,"running"));};
   search("ESP32",1);var rows=(ListView)Field(view,"rows");var detail=(RichTextBox)Field(view,"detail");
   Wait(()=>requests.Count==2);
   Check(requests.Contains("ESP32/1/10")&&requests.Contains("ESP32/2/10"),"first page and page 2 prefetched in parallel, ten each");
   Check(rows.Items.Count==10&&((ModelCandidate)rows.Items[0].Tag).Code=="C1","first page shows ten components");
   Check(detail.Text.Length>0&&!detail.Text.Contains("PART"),"detail shows the empty state before any selection");
   var preview=(Control)Field(view,"preview");
   Check(!detail.Visible&&!preview.Visible,"detail and preview stay hidden until a part is selected");
   rows.Items[0].Selected=true;Application.DoEvents();
   Check(detail.Text.Contains("PART 1")&&detail.Text.Contains("C1"),"selecting a row shows its product detail");
   Check(detail.Visible&&preview.Visible,"selecting a row reveals detail and preview");
   rows.Items[1].Selected=true;Application.DoEvents();
   Check(detail.Text.Contains("PART 2")&&!detail.Text.Contains("PART 1"),"switching selection replaces the previous detail");
   search("ESP32",2);Check(requests.Count==2,"prefetched next page is served from cache (in-flight coalesced)");
   Check(rows.SelectedItems.Count==0&&!detail.Text.Contains("PART"),"new search results do not keep the previous component detail");
   Check(!detail.Visible&&!preview.Visible,"new search results hide detail and preview again");
   Check(((ModelCandidate)rows.Items[0].Tag).Code=="C11","second page has distinct component identities");
   form.ClientSize=new Size(280,520);search("ESP32",1);Check(requests.Count==2&&((ModelCandidate)rows.Items[0].Tag).Code=="C1","previous page is reused after resizing");
   search(" esp32 ",1);Check(requests.Count==2,"case and surrounding whitespace reuse the same keyword");
   search("TP4057",1);Wait(()=>requests.Count==4);Check(requests.Contains("TP4057/1/10")&&requests.Contains("TP4057/2/10"),"different keywords keep separate cached results");
   search("failure",1);Check(rows.Items.Count==10,"failed search keeps old results");
   search("failure",1);Wait(()=>requests.Count==7);Check(rows.Items.Count==10,"failed request is retried instead of cached");
   rows.Items[0].Selected=true;Application.DoEvents();
   Check(detail.Text.Contains("PART 1"),"detail repopulates before the cancel check");
   Call(view,"Search","cancel",1);Wait(()=>started.WaitOne(0));
   Check(detail.Text.Contains("PART 1")&&rows.Items.Count==10,"searching keeps old results and detail");
   Check(((Control)Field(view,"loading")).Visible,"searching badge overlays old results");
   Call(view,"CancelSearch");Wait(()=>!(bool)Field(view,"running"));
   Check(detail.Text.Contains("PART 1"),"cancelling a search keeps old detail");
   search("cancel",1);Wait(()=>requests.Count==10);Check(rows.Items.Count==10,"cancelled request does not block or poison a later search");
   rows.Items[0].Selected=true;Application.DoEvents();
   Check(detail.Text.Contains("PART 1"),"detail shows the newly selected component after a cancelled search");
   rows.Items[0].Selected=false;Application.DoEvents();
   Check(!detail.Text.Contains("PART"),"clearing the selection clears the detail");
   type.GetField("LocalFallbackProvider",Hidden).SetValue(view,new Func<string,ModelCandidate>(code=>code=="C5301791"?new ModelCandidate{Code=code,Model="SMTSOM430BTR",Package="SMD_BD8.7-D6.2",Highlight="本机已下载",HasLibrary=true}:null));
   search("C5301791",1);
   Check(((ModelCandidate)rows.Items[0].Tag).Code=="C5301791","exact C-code search merges the local pair into one candidate row");
   Check(!detail.Visible&&!preview.Visible,"C-code results also wait for selection before showing detail");
   rows.Items[0].Selected=true;Application.DoEvents();
   Check(detail.Text.Contains("SMTSOM430BTR")&&detail.Visible,"selecting the local C-code row shows its detail");
   started.Dispose();form.Close();
  }
  var cacheType=typeof(ModelSearchClient).Assembly.GetType("LibrarySearch.ModelSearchPageCache");
  DateTime now=new DateTime(2026,11,7,0,0,0,DateTimeKind.Utc);
  var cache=Activator.CreateInstance(cacheType,Hidden,null,new object[]{new Func<DateTime>(()=>now),TimeSpan.FromMinutes(5),2},null);
  var original=Page(1,10);Call(cache,"Store","A",1,10,original);original.Items[0].Model="changed source";
  Check(((ModelSearchPage)Call(cache,"Get","A",1,10)).Items[0].Model=="PART 1","cache owns a snapshot of network data");
  var returned=(ModelSearchPage)Call(cache,"Get","A",1,10);returned.Items[0].Model="changed result";
  Check(((ModelSearchPage)Call(cache,"Get","A",1,10)).Items[0].Model=="PART 1","caller cannot mutate later cached results");
  Check(Call(cache,"Get","A",2,10)==null&&Call(cache,"Get","A",1,50)==null,"pages and page sizes are separate cache keys");
  Call(cache,"Store","B",1,10,Page(1,10));Call(cache,"Get","A",1,10);Call(cache,"Store","C",1,10,Page(1,10));
  Check(Call(cache,"Get","B",1,10)==null&&Call(cache,"Get","A",1,10)!=null,"least recently used page is evicted at capacity");
  now=now.AddMinutes(5);Check(Call(cache,"Get","A",1,10)==null,"cached pages expire after five minutes");
  Call(cache,"Store","A",1,10,Page(1,10));Check(Call(cache,"Get","A",1,10)!=null,"expired page can be fetched and cached again");
  Console.WriteLine("RESULT "+checks+" online search cache checks passed");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}

using System;using System.Reflection;using LibrarySearch;
// local.32: grip circle fits 8px splitter with margin, hot dot smaller.
class Local32Tests{static int checks;static void Check(bool v,string l){if(!v)throw new Exception(l);checks++;Console.WriteLine("PASS: "+l);}
[STAThread]static int Main(){try{var a=typeof(ModelSearchClient).Assembly;var t=a.GetType("LibrarySearch.DragSplitter",true);
var circle=t.GetMethod("GripCircle",BindingFlags.Static|BindingFlags.NonPublic);var dots=t.GetMethod("GripDots",BindingFlags.Static|BindingFlags.NonPublic);
foreach(bool v in new[]{true,false}){var c=(System.Drawing.RectangleF)circle.Invoke(null,new object[]{v,v?8:200,v?200:8,true});
Check(c.Width==c.Height&&c.Width<=7,"grip circle round with margin "+c);
var d=(System.Drawing.RectangleF[])dots.Invoke(null,new object[]{v,v?8:200,v?200:8,true});
Check(d[1].Width<=4.5F&&c.Width-d[1].Width>=2,"grip ring visible dot="+d[1].Width+" circle="+c.Width);}
Console.WriteLine("RESULT: "+checks+" checks passed");return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}}

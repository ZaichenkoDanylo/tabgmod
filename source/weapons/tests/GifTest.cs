using System;using System.IO;using HungerGames.Weapons;
class G{static void Main(string[] a){foreach(var f in Directory.GetFiles(a[0],"*.gif")){var t=System.Diagnostics.Stopwatch.StartNew();var g=Gif.Read(File.ReadAllBytes(f));Console.WriteLine(Path.GetFileName(f)+"|"+g.Width+"|"+g.Height+"|"+g.Frames.Count+"|"+g.Seconds+"|"+t.ElapsedMilliseconds);
using(var o=File.Create(a[1]+"/"+Path.GetFileName(f)+".raw"))foreach(var x in g.Frames)o.Write(x,0,x.Length);}
var d=File.ReadAllBytes(Directory.GetFiles(a[0],"*.gif")[0]);var r=new Random(1);for(int i=0;i<300;i++){var c=(byte[])d.Clone();Array.Resize(ref c,Math.Min(d.Length,r.Next(5,200000)));for(int k=0;k<20;k++)c[r.Next(Math.Min(c.Length,3000))]=(byte)r.Next(256);Gif.Read(c);}
Console.WriteLine("broken files ok");}}

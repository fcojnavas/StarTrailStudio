using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.DocumentationExamples;

// This standalone documentation fixture intentionally keeps rendering cases together.
#pragma warning disable S3776, S1541
// Deterministic noise is required for reproducible comparisons; no security use.
#pragma warning disable S2245
// Run from the repository root. Uses disposable deterministic fixtures and the real linear renderer.
internal static class Program
{
 const int W=640,H=360,N=41;
 static readonly WpfImageCodec Codec=new();
 static readonly SkyMask Mask=new(){Polygon=[new(0,0),new(1,0),new(1,.72),new(0,.72)],Feather=0};
 [STAThread] static void Main()
 {
  string input=Path.GetFullPath("artifacts/documentation-examples/input"); Directory.CreateDirectory(input);
  string[] paths=Enumerable.Range(0,N).Select(i=>Path.Combine(input,$"{i:000}.tiff")).ToArray();
  for(int i=0;i<N;i++) Codec.EncodeLinear(Frame(i),paths[i]);
  LinearImage Render(GroundStackingMethod ground,bool comet=false,double length=70,bool both=false,TimelapseMode mode=TimelapseMode.Accumulative,bool still=true)
  {
   var frames=new FramePipeline(Codec,paths,null,new(false,null,30),default);
   var regional=new StackingSettings{SkyMethod=GroundStackingMethod.Lighten,GroundMethod=ground,ReferenceFramePath=paths[0]};
   var renderer=new SequenceRenderer(frames,new(),Mask,default,groundMethod:ground,regional:regional);
   var settings=new TimelapseSettings{Mode=mode,Comet=comet,Height=0,Window=10};
   int[] indices=Enumerable.Range(0,N).ToArray();renderer.Analyze(indices,settings);
   return renderer.Render(indices,N-1,settings,still,both,length);
  }
  var plain=Render(GroundStackingMethod.Lighten);
  var shortTail=Render(GroundStackingMethod.Lighten,true,30);
  var longTail=Render(GroundStackingMethod.Lighten,true,80);
  var bothEnds=Render(GroundStackingMethod.Lighten,true,50,true);
  var mean=Render(GroundStackingMethod.RejectionMean);
  var dark=Render(GroundStackingMethod.Darken);
  var reference=Render(GroundStackingMethod.SingleFrame);
  var normal=Render(GroundStackingMethod.Lighten,mode:TimelapseMode.Normal,still:false);
  var moving=Render(GroundStackingMethod.Lighten,mode:TimelapseMode.Moving,still:false);
  if(plain.Data.SequenceEqual(shortTail.Data)||shortTail.Data.SequenceEqual(longTail.Data))throw new InvalidOperationException("Comet outputs must differ");
  if(!plain.Data.AsSpan(290*W*3).SequenceEqual(shortTail.Data.AsSpan(290*W*3)))throw new InvalidOperationException("Protected ground changed");
  if(plain.Data.SequenceEqual(mean.Data)||mean.Data.SequenceEqual(reference.Data))throw new InvalidOperationException("Ground outputs must differ");
  if(normal.Data.SequenceEqual(moving.Data)||moving.Data.SequenceEqual(plain.Data))throw new InvalidOperationException("Temporal outputs must differ");
  foreach(bool es in new[]{true,false})
  {
   string lang=es?"es":"en";
   Sheet($"docs/manual-assets/result-comet.{lang}.png",[plain,shortTail,longTail,bothEnds],es?["Aclarar · sin cometa","Cometa · 30 % · un extremo","Cometa · 80 % · un extremo","Cometa · 50 % · ambos extremos"]:["Lighten · comet off","Comet · 30% · one end","Comet · 80% · one end","Comet · 50% · both ends"],es);
   Sheet($"docs/manual-assets/result-ground.{lang}.png",[plain,mean,dark,reference],es?["Suelo · Aclarar","Suelo · Promedio con rechazo","Suelo · Oscurecer","Suelo · Foto de referencia (1)"]:["Ground · Lighten","Ground · Mean with rejection","Ground · Darken","Ground · Reference photo (1)"],es);
   Sheet($"docs/manual-assets/result-timelapse.{lang}.png",[normal,plain,moving],es?["Normal · salida 41","Acumulativo · salida 41","Trazas móviles · ventana 10 · salida 41"]:["Normal · output 41","Accumulative · output 41","Moving trails · window 10 · output 41"],es);
  }
  Console.WriteLine("Generated six comparisons. Verified distinct effects and unchanged protected ground.");
 }
 static LinearImage Frame(int index)
 {
  var image=new LinearImage(W,H,new float[W*H*3]);var random=new Random(1000+index);
  for(int y=0;y<H;y++)for(int x=0;x<W;x++)
  {
   bool ground=y>=H*.72;double noise=(random.NextDouble()-.5)*(ground?.014:.002);
   double level=ground?.025+.03*(y-260)/100:.006+.006*y/H;
   if(ground)level+=.012*Math.Sin(x/13d)*Math.Cos(y/8d);
   if(ground&&index is >=17 and <=19&&x>330&&x<480)level+=.22;
   int p=(y*W+x)*3;image.Data[p]=(float)Math.Max(0,level+noise);image.Data[p+1]=(float)Math.Max(0,level*.9+noise);image.Data[p+2]=(float)Math.Max(0,level*(ground?.7:1.8)+noise);
  }
  foreach(var(sx,sy,brightness)in new[]{(50,50,.8),(150,110,.45),(280,175,.65),(360,65,.25)})
  for(int dy=-3;dy<=3;dy++)for(int dx=-3;dx<=3;dx++)
  {
   int x=sx+index*5+dx,y=sy+(int)(8*Math.Sin(index/18d))+dy,p=(y*W+x)*3;
   double signal=brightness*Math.Exp(-(dx*dx+dy*dy)/1.7);
   image.Data[p]+=(float)signal;image.Data[p+1]+=(float)(signal*.85);image.Data[p+2]+=(float)(signal*.65);
  }
  return image;
 }
 static void Sheet(string path,LinearImage[] images,string[] labels,bool es)
 {
  int columns=images.Length==3?1:2,rows=(images.Length+columns-1)/columns;
  var visual=new DrawingVisual();using(var draw=visual.RenderOpen())
  {
   draw.DrawRectangle(new SolidColorBrush(Color.FromRgb(20,27,34)),null,new Rect(0,0,columns*W,rows*(H+40)+40));
   for(int i=0;i<images.Length;i++)
   {
    var pixels=images[i].ToPixels();var bitmap=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,pixels.Pixels,W*4);
    int x=i%columns*W,y=i/columns*(H+40);draw.DrawText(Text(labels[i],19),new Point(x+12,y+8));draw.DrawImage(bitmap,new Rect(x,y+40,W,H));
   }
   draw.DrawText(Text(es?"Ejemplo sintético · 41 tomas · mismo revelado · motor real":"Synthetic example · 41 photos · identical development · actual engine",15),new Point(12,rows*(H+40)+9));
  }
  var result=new RenderTargetBitmap(columns*W,rows*(H+40)+40,96,96,PixelFormats.Pbgra32);result.Render(visual);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(result));using var stream=File.Create(path);encoder.Save(stream);
 }
 static FormattedText Text(string s,double size)=>new(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),size,Brushes.White,1);
}



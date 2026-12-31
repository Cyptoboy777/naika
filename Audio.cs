using System;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

// WinMM polling keeps audio entirely in process. No disk recording.
sealed class Capture : IDisposable {
 [StructLayout(LayoutKind.Sequential,Pack=2)]struct Format{public ushort tag,channels;public uint rate,bytes;public ushort align,bits,extra;}
 [StructLayout(LayoutKind.Sequential)]struct Header{public IntPtr data;public uint length,used;public IntPtr user;public uint flags,loops;public IntPtr next,reserved;}
 [DllImport("winmm.dll")]static extern int waveInOpen(out IntPtr h,uint id,ref Format format,IntPtr cb,IntPtr state,uint flags);
 [DllImport("winmm.dll")]static extern int waveInPrepareHeader(IntPtr h,IntPtr b,int size);
 [DllImport("winmm.dll")]static extern int waveInUnprepareHeader(IntPtr h,IntPtr b,int size);
 [DllImport("winmm.dll")]static extern int waveInAddBuffer(IntPtr h,IntPtr b,int size);
 [DllImport("winmm.dll")]static extern int waveInStart(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveInReset(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveInClose(IntPtr h);
 [DllImport("winmm.dll")]public static extern uint waveInGetNumDevs();
 IntPtr device;
 readonly Queue<IntPtr> buffers=new Queue<IntPtr>();
 readonly Timer timer=new Timer{Interval=25};
 readonly int size=Marshal.SizeOf(typeof(Header));
 readonly List<short> samples=new List<short>();
 readonly Queue<short[]> lead=new Queue<short[]>();
 int quiet;double floor=100;
 static void Require(int code){if(code!=0)throw new InvalidOperationException("Audio input error "+code);}
 public bool Workspace;
 public void Start(Action<short[]> phrase,Action<int> meter){
  var format=new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
  Require(waveInOpen(out device,uint.MaxValue,ref format,IntPtr.Zero,IntPtr.Zero,0));
  for(int i=0;i<16;i++){
   var p=Marshal.AllocHGlobal(size);
   var header=new Header{data=Marshal.AllocHGlobal(1280),length=1280};
   Marshal.StructureToPtr(header,p,false);buffers.Enqueue(p);
   Require(waveInPrepareHeader(device,p,size));Require(waveInAddBuffer(device,p,size));
  }
  Require(waveInStart(device));
  timer.Tick+=(o,e)=>{
   for(int n=0;n<16&&device!=IntPtr.Zero;n++){
    var p=buffers.Peek();var header=(Header)Marshal.PtrToStructure(p,typeof(Header));
    if((header.flags&1)==0)break;
    short[] block=new short[header.used/2];Marshal.Copy(header.data,block,0,block.Length);
    buffers.Enqueue(buffers.Dequeue());
    if(waveInAddBuffer(device,p,size)!=0){Dispose();meter(-1);return;}
    if(block.Length==0)continue;
    double rms=Math.Sqrt(block.Average(x=>(double)x*x));meter(Math.Min(100,(int)(rms/42)));
    if(rms>Math.Max(145,2.55*floor)){
     while(lead.Count>0)samples.AddRange(lead.Dequeue());
     quiet=0;
    }
    else if(samples.Count==0){floor=.96*floor+.04*rms;lead.Enqueue(block);if(lead.Count>4)lead.Dequeue();continue;}else quiet++;
    samples.AddRange(block);
    if(quiet>=(Workspace?21:15)||samples.Count>=(Workspace?320000:150400)){
     var clip=samples.Take(samples.Count-Math.Max(0,quiet-2)*640).ToArray();samples.Clear();quiet=0;
     if(clip.Length>=2560)phrase(clip);
    }
   }
  };timer.Start();
 }
 public void Dispose(){
  timer.Stop();timer.Dispose();
  if(device==IntPtr.Zero)return;
  waveInReset(device);
  while(buffers.Count>0){
   var p=buffers.Dequeue();
   if(waveInUnprepareHeader(device,p,size)==0){
    Marshal.FreeHGlobal(Marshal.ReadIntPtr(p));Marshal.FreeHGlobal(p);
   }
  }
  waveInClose(device);device=IntPtr.Zero;samples.Clear();lead.Clear();
 }
}
class Ear {
 public static readonly string[] Commands={"hey naika","stop","time","open notepad","open calculator","check screen","open folder","save note","new note","lock privacy","next tab","previous tab","scroll down","scroll up","maximize","minimize","restore window","switch notepad","switch browser","help"};
 public readonly Dictionary<int,double[][]> Bank=new Dictionary<int,double[][]>();
 static readonly double[] coeff=Enumerable.Range(0,20).Select(i=>2*Math.Cos(Math.PI*2*150*Math.Pow(1.21,i)/16000)).ToArray();
 public static double[][] Encode(short[] pcm){
  List<double[]> frames=new List<double[]>();
  for(int i=0;i+400<=pcm.Length;i+=240){
   double[] bands=new double[coeff.Length];
   for(int k=0;k<bands.Length;k++){
    double a=0,b=0;
    for(int j=i;j<i+400;j++){
     double z=pcm[j]+coeff[k]*a-b;b=a;a=z;
    }
    bands[k]=Math.Log(100000+a*a+b*b-coeff[k]*a*b);
   }
   double mean=bands.Average(),len=Math.Sqrt(bands.Sum(x=>(x-mean)*(x-mean)));
   frames.Add(bands.Select(x=>(x-mean)/Math.Max(len,1)).ToArray());
  }
  return frames.ToArray();
 }
 public static double Distance(double[][] a,double[][] b){
  if(a.Length<8||b.Length<8||Math.Max(a.Length,b.Length)>2*Math.Min(a.Length,b.Length))return 10;
  var prev=Enumerable.Repeat(10000d,b.Length+1).ToArray();prev[0]=0;
  foreach(var f in a){
   var row=new double[b.Length+1];row[0]=10000;
   for(int j=1;j<=b.Length;j++){
    double cost=1;for(int k=0;k<f.Length;k++)cost-=f[k]*b[j-1][k];
    row[j]=cost+Math.Min(prev[j-1],.06+Math.Min(prev[j],row[j-1]));
   }
   prev=row;
  }
  return prev[b.Length]/Math.Max(a.Length,b.Length);
 }
 public string Match(double[][] frames){
  var best=Bank.Select(x=>new{cmd=Commands[x.Key/2],d=Distance(frames,x.Value)}).GroupBy(x=>x.cmd).Select(g=>g.OrderBy(x=>x.d).First()).OrderBy(x=>x.d).Take(2).ToArray();
  if(best.Length==0||best[0].d>(best[0].cmd=="stop"?.48:.32)||best.Length>1&&best[1].d-best[0].d<.035&&best[0].cmd!="stop")return "";
  return best[0].cmd;
 }
 public void Learn(Vault v,int slot,double[][] frames){
  if(slot<0||slot>=Commands.Length*2||frames.Length<8)throw new ArgumentException();
  using(var buf=new MemoryStream())using(var w=new BinaryWriter(buf)){
   foreach(var f in frames)foreach(var n in f)w.Write((float)n);
   v.Write("phrase"+slot,Convert.ToBase64String(buf.ToArray()));Bank[slot]=frames;
  }
 }
 public static double[][] SpeechFrames(short[] pcm){
  // Drop non-speech frames before aligning short phrases. Smooth within 45 ms.
  var raw=Encode(pcm);var active=new List<double[]>();
  for(int i=0;i<raw.Length;i++){
   double power=0;
   for(int j=i*240;j<i*240+400;j++)power+=pcm[j]*(double)pcm[j];
   if(power<400*65*65)continue;
   active.Add(raw[i]);
  }
  var result=new List<double[]>();
  for(int i=0;i<active.Count;i++){
   var v=new double[20];
   for(int j=Math.Max(0,i-1);j<=Math.Min(active.Count-1,i+1);j++)
    for(int k=0;k<v.Length;k++)v[k]+=active[j][k];
   var norm=Math.Sqrt(v.Sum(x=>x*x));
   if(norm>0.1)result.Add(v.Select(x=>x/norm).ToArray());
  }
  return result.ToArray();
 }
 public static Ear MixedPhrases(){
  var result=new Ear();
  string[] labels={"notepad","calculator","time","scroll"};
  string[] actions={"open notepad","open calculator","time","scroll down"};
  for(int j=0;j<labels.Length;j++){
   using(var stream=typeof(Ear).Assembly.GetManifestResourceStream("mixed-"+labels[j]+".pcm")){
    if(stream==null)continue;
    using(var reader=new BinaryReader(stream)){
     byte[] b=reader.ReadBytes((int)stream.Length);
     var pcm=new short[b.Length/2];Buffer.BlockCopy(b,0,pcm,0,b.Length);
     result.Bank[2*Array.IndexOf(Commands,actions[j])]=SpeechFrames(pcm);
    }
   }
  }
  return result;
 }
 public static Ear BuiltIn(){
  var result=new Ear();
  for(int i=2;i<=5;i++){
   var file=(i%2==0?"te":"en")+"-"+Commands[i/2]+".pcm";
   using(var stream=typeof(Ear).Assembly.GetManifestResourceStream(file)){
    if(stream==null)continue;
    using(var reader=new BinaryReader(stream)){
     var bytes=reader.ReadBytes((int)stream.Length);
     var samples=new short[bytes.Length/2];Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
     result.Bank[i]=Encode(samples);
    }
   }
  }
  return result;
 }
 public void Load(Vault v){
  Bank.Clear();
  for(int i=0;i<Commands.Length*2;i++){
   string raw=v.Read("phrase"+i);if(raw=="")continue;
   using(var buf=new MemoryStream(Convert.FromBase64String(raw)))using(var r=new BinaryReader(buf)){
    Bank[i]=Enumerable.Range(0,(int)buf.Length/80).Select(z=>Enumerable.Range(0,20).Select(k=>(double)r.ReadSingle()).ToArray()).ToArray();
   }
  }
 }
}

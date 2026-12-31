using System;
using System.Drawing;
using System.IO;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

class Insight {
 public string State;
 public string Source="OCR";
 public bool Found;
 public int Words;
 public bool Ready { get {return State=="ready"||State=="no text";} }
 public static Insight Analyze(string text,string goal){
  string line=Regex.Replace(text.ToLowerInvariant(),@"\s+"," ").Trim();
  string status=Regex.IsMatch(line,@"పాస్‌వర్డ్|పాస్వర్డ్|చెల్లింపు|ఓటీపీ|రహస్య సంకేతం")?"protected":
   Regex.IsMatch(line,@"లోపం సంభవించింది|ప్రాప్యత నిరాకరించబడింది|తెరవడం సాధ్యం కాలేదు")?"error":
   Regex.IsMatch(line,@"వేచి ఉండండి|లోడ్ అవుతోంది|కనెక్ట్ అవుతోంది")?"waiting":line.Length==0?"no text":
   Regex.IsMatch(line,@"\b(sign in|log in|password|verification code|checkout|payment|banking|wallet|passwords|one.time code|private key|pin code|passkey)\b")?"protected":
   Regex.IsMatch(line,@"\b(not responding|something went wrong|could not connect|access denied|unable to open|try again|failed to load)\b")?"error":
   Regex.IsMatch(line,@"\b(loading|please wait|starting up|connecting|working on it)\b")?"waiting":"ready";
  return new Insight{State=status,Words=line==""?0:line.Split(' ').Length,
   Found=status=="ready"&&!string.IsNullOrWhiteSpace(goal)&&line.Contains(goal.Trim().ToLowerInvariant())};
 }
}
partial class Hands {
 [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
 static readonly SemaphoreSlim visionLock=new SemaphoreSlim(1,1);
 public static string Recognize(Bitmap image,CancellationToken t){
  var engine=OcrEngine.TryCreateFromUserProfileLanguages();
  if(engine==null)throw new NotSupportedException("Install Windows OCR language support");
  using(var sw=new SoftwareBitmap(BitmapPixelFormat.Bgra8,image.Width,image.Height,BitmapAlphaMode.Ignore)){
   var data=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
   byte[] pixels=new byte[image.Width*image.Height*4];
   try{
    Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
    using(var writer=new DataWriter()){writer.WriteBytes(pixels);sw.CopyFromBuffer(writer.DetachBuffer());}
   }finally{image.UnlockBits(data);Array.Clear(pixels,0,pixels.Length);}
   var op=engine.RecognizeAsync(sw);
   try{
    for(int i=0;op.Status==Windows.Foundation.AsyncStatus.Started;i++){
     if(t.IsCancellationRequested||i>180){op.Cancel();t.ThrowIfCancellationRequested();throw new TimeoutException();}
     Thread.Sleep(25);
    }
    return op.GetResults().Text;
   }finally{op.Close();}
  }
 }
 static Insight AccessibleLabels(AutomationElement root,string goal,CancellationToken t){
  var visible=root.FindAll(TreeScope.Descendants,new OrCondition(
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));
  var lines=new System.Text.StringBuilder();
  var window=root.Current.BoundingRectangle;
  foreach(AutomationElement item in visible){
   t.ThrowIfCancellationRequested();
   if(lines.Length>=6000)break;
   if(item.Current.IsPassword||item.Current.IsOffscreen||!item.Current.BoundingRectangle.IntersectsWith(window))continue;
   var label=item.Current.Name;
   if(!string.IsNullOrWhiteSpace(label)&&label.Length<250)lines.Append(label).Append(' ');
  }
  var insight=Insight.Analyze(lines.ToString(),goal);
  insight.Source="accessible labels";return insight;
 }
 public Insight See(View v,string goal,CancellationToken t){
  visionLock.Wait(t);
  try{
   t.ThrowIfCancellationRequested();
   if(Watched!=v||v==null||!v.Vision||!v.Current()||GetForegroundWindow()!=v.Window||IsIconic(v.Window))return new Insight{State="paused"};
   var root=AutomationElement.FromHandle(v.Window);
   if(root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsPasswordProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))!=null)return new Insight{State="protected"};
   Rect r;if(!GetClientRect(v.Window,out r)||r.right<32||r.bottom<32||r.right>5000||r.bottom>4000)throw new InvalidOperationException();
   using(var full=new Bitmap(r.right,r.bottom,PixelFormat.Format32bppArgb)){
    t.ThrowIfCancellationRequested();
    if(Watched!=v||!v.Current()||GetForegroundWindow()!=v.Window)return new Insight{State="paused"};
    using(var g=Graphics.FromImage(full)){
     var h=g.GetHdc();
     try{if(!PrintWindow(v.Window,h,3))return AccessibleLabels(root,goal,t);}finally{g.ReleaseHdc(h);}
    }
    if(Watched!=v||GetForegroundWindow()!=v.Window||!v.Current())return new Insight{State="paused"};
    double scale=Math.Min(1.0,1600.0/Math.Max(full.Width,full.Height));
    using(var small=new Bitmap(full,(int)(scale*full.Width),(int)(scale*full.Height))){
     Insight result;
     try{result=Insight.Analyze(Recognize(small,t),goal);}
     catch(Exception ex){
      if(!(ex is COMException||ex is NotSupportedException||ex is TypeLoadException||ex is FileNotFoundException))throw;
      result=AccessibleLabels(root,goal,t);
     }
     if(result.Words==0)result=AccessibleLabels(root,goal,t);
     if(Watched!=v||!v.Current()||GetForegroundWindow()!=v.Window)return new Insight{State="paused"};
     return result;
    }
   }
  }finally{visionLock.Release();}
 }
 public async Task<Insight> ReadyView(View v,string goal,CancellationToken t){
  for(int i=0;i<8;i++){
   t.ThrowIfCancellationRequested();
   if(v==null||v!=Watched||!v.Current())throw new UnauthorizedAccessException();
   var x=await Task.Run(()=>See(v,goal,t),t).ConfigureAwait(false);
   if(x.Ready)return x;
   if(x.State=="error"&&i<2){await Task.Delay(650,t).ConfigureAwait(false);continue;}
   if(x.State!="waiting"&&x.State!="paused")throw new UnauthorizedAccessException();
   await Task.Delay(500,t).ConfigureAwait(false);
  }
  throw new TimeoutException();
 }
 public async Task<string> FindOnScreen(View v,string goal,Gate gate,CancellationToken t){
  if(v==null||!v.Vision||string.IsNullOrWhiteSpace(goal)||goal.Length>80||Planner.Sensitive(goal))throw new UnauthorizedAccessException();
  for(int page=0;page<=5;page++){
   var result=await ReadyView(v,goal,t).ConfigureAwait(false);
   if(result.Found)return "Found via "+result.Source+" • page "+(page+1);
   if(page==5)break;
   bool advanced=await Task.Run(()=>Advance(v,gate,t),t).ConfigureAwait(false);
   if(!advanced)break;
   await Task.Delay(550,t).ConfigureAwait(false);
  }
  throw new InvalidOperationException("Label not found in six views");
 }
 bool Advance(View v,Gate gate,CancellationToken t){
  if(v!=Watched||!v.Current()||GetForegroundWindow()!=v.Window)throw new UnauthorizedAccessException();
  var root=AutomationElement.FromHandle(v.Window);
  foreach(AutomationElement el in root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty,true))){
   if(el.Current.IsOffscreen||el.Current.IsPassword||el.Current.ControlType!=ControlType.Document&&el.Current.ControlType!=ControlType.List)continue;
   var pattern=(ScrollPattern)el.GetCurrentPattern(ScrollPattern.Pattern);
   if(!pattern.Current.VerticallyScrollable||pattern.Current.VerticalScrollPercent>=100)continue;
   double before=pattern.Current.VerticalScrollPercent;
   gate.Run(Job.Window,t,()=>{if(v!=Watched||!v.Current()||GetForegroundWindow()!=v.Window)throw new UnauthorizedAccessException();pattern.Scroll(ScrollAmount.NoAmount,ScrollAmount.LargeIncrement);},DateTime.MinValue);
   t.WaitHandle.WaitOne(380);t.ThrowIfCancellationRequested();
   return pattern.Current.VerticalScrollPercent>before;
  }
  if(v.Name=="browser"){Interact(v,Gesture.Parse("key pagedown"),gate,t);return true;}
  return false;
 }
}

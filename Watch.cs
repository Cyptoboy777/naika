using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

class View {
 internal readonly IntPtr Window;
 internal readonly int Id;
 internal readonly string Name;
 internal readonly DateTime Expires;
 internal string Summary;
 internal int Changes,Unchanged;
 internal long NextPoll;
 internal bool Vision;
 internal string LastState="idle";
 internal View(IntPtr h,int id,string name){Window=h;Id=id;Name=name;Expires=DateTime.UtcNow.AddMinutes(10);}
 public bool Current(){
  int owner;Hands.GetWindowThreadProcessId(Window,out owner);
  return owner==Id&&owner!=0&&DateTime.UtcNow<Expires;
 }
}
partial class Hands {
 public volatile View Watched;
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 public static View Pick(){
  IntPtr h=GetForegroundWindow();int id;GetWindowThreadProcessId(h,out id);
  using(var p=Process.GetProcessById(id)){
   string name=Identify(p);
   if(name==""&&p.Id!=Process.GetCurrentProcess().Id&&p.SessionId==Process.GetCurrentProcess().SessionId&&!System.Text.RegularExpressions.Regex.IsMatch(p.ProcessName,@"(?i)(password|vault|credential|terminal|powershell|cmd$|pwsh|keepass|wallet|logon|security|auth|bank|consent|conhost|mmc$|regedit)"))name="app";
   if(name==""||p.MainWindowHandle!=h)throw new UnauthorizedAccessException();
   return new View(h,id,name);
  }
 }
 public static string Describe(View v){
  if(!v.Current()||!IsWindowVisible(v.Window))throw new InvalidOperationException();
  if(IsIconic(v.Window))return v.Name+" • minimized";
  var root=AutomationElement.FromHandle(v.Window);
  if(root.Current.ProcessId!=v.Id)throw new UnauthorizedAccessException();
  int buttons=0,docs=0,tabs=0,fields=0,selected=0,enabled=0;
  var nodes=root.FindAll(TreeScope.Descendants,new OrCondition(
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit)));
  foreach(AutomationElement n in nodes){
   if(n.Current.IsOffscreen||n.Current.IsPassword)continue;
   var role=n.Current.ControlType;
   if(role==ControlType.Button){buttons++;if(n.Current.IsEnabled)enabled++;}
   if(role==ControlType.Document)docs++;
   if(role==ControlType.Edit)fields++;
   if(role==ControlType.TabItem){
    tabs++;object item;
    if(n.TryGetCurrentPattern(SelectionItemPattern.Pattern,out item)&&((SelectionItemPattern)item).Current.IsSelected)selected=tabs;
   }
  }
  string focus="background";
  if(GetForegroundWindow()==v.Window){
   focus="active";
   var f=AutomationElement.FocusedElement;
   if(f!=null&&f.Current.ProcessId==v.Id)focus=f.Current.IsPassword?"protected":f.Current.ControlType.ProgrammaticName.Replace("ControlType.","");
  }
  return v.Name+" • "+focus+" • buttons "+enabled+"/"+buttons+" • tabs "+selected+"/"+tabs+" • docs "+docs+" • edits "+fields;
 }
 public string Observe(){
  var v=Watched;
  return v==null?Desktop.Screen():Describe(v);
 }
}
static class Recovery {
 public static async Task<T> Read<T>(Func<T> read,CancellationToken t,Action<int> report){
  for(int i=0;;i++){
   t.ThrowIfCancellationRequested();
   try{T value=await Task.Run(read,t).ConfigureAwait(false);t.ThrowIfCancellationRequested();return value;}
   catch(Exception ex){
    if(i>=2||!(ex is ElementNotAvailableException||ex is InvalidOperationException||ex is COMException||ex is TimeoutException))throw;
    t.ThrowIfCancellationRequested();report(i+1);
   }
   await Task.Delay(150<<i,t).ConfigureAwait(false);
  }
 }
 public static bool Repeatable(Step s){
  return s.Kind==Job.Screen||s.Kind==Job.Window&&new[]{"maximize","minimize","restore window","switch calculator","switch browser","switch notepad"}.Contains(s.Value);
 }
}
partial class App {
 Button watchBtn;Label watchStatus;CheckBox visual;
 int watchGeneration;
 bool scanning;
 void WatchPanel(){
  visual=Add(new CheckBox(),"Local vision",438,580,298,29);
  watchBtn=Btn("Watch window",437,616,151,ToggleWatch);
  Btn("Commands",596,616,140,()=>MessageBox.Show(this,
   "Choose Watch window and switch to your target within four seconds. Use voice or type a command. For typed commands the target must regain focus during the countdown.\n\nCalculator: move 40 60, click 40 60, press 7+5=\nNotepad: click 40 60, drag 20 50 70 50, key ctrl+a, key right, key end, write Hello\nPaint canvas: move, click, drag with percentages\nBrowser: key ctrl+tab, key pageup, key pagedown, next tab, previous tab, scroll down\n\nCoordinates are percentages of the client area. Only supported controls receive input. F8 stops work. Check Local vision before Watch to enable local OCR. Find TEXT searches six views. Point to LABEL moves to one matching button or link. Select tab LABEL switches to a matching accessible tab. Keep private content out of the watched window.","NAIKA tools"));
  watchStatus=Add(new Label(),"Window watch off • local only",22,651,710,26);watchStatus.ForeColor=mint;
 }
 void DropWatch(){
  watchGeneration++;hands.Watched=null;visual.Enabled=true;watchBtn.Text="Watch window";
  watchStatus.Text="Window watch off • local only";
 }
 async void ToggleWatch(){
  if(hands.Watched!=null||watchBtn.Text=="Cancel watch"){DropWatch();return;}
  if(gate.Stopped||!gate.Control||busy||mini){state.Text="Enable control in full view first";return;}
  var t=gate.Ticket;
  bool useVision=visual.Checked;
  if(!Yes("Watch one app for up to 10 minutes? Switch to it within four seconds. This enables supported controls and local accessibility checks. F8 stops it. "+(useVision?"Local vision captures this window while active and reads visible text on this PC to identify loading, errors and requested labels. No images or OCR text saved or sent. Choose public or synthetic content only.":"No image capture.")))return;
  visual.Enabled=false;
  if(t.IsCancellationRequested||gate.Stopped){DropWatch();return;}
  int version=++watchGeneration;watchBtn.Text="Cancel watch";
  try{
   for(int i=4;i>0;i--){
    if(version!=watchGeneration)return;
    watchStatus.Text="Switch to the target window • "+i;
    await Task.Delay(1000,t);
   }
   if(version!=watchGeneration)return;
   View chosen=Hands.Pick();
   if(useVision||chosen.Name=="app"){
    var name=Process.GetProcessById(chosen.Id).ProcessName;
    if(!Yes("Allow "+name+" (process "+chosen.Id+") for this session? "+(useVision?"Visible content will be read locally while foreground. ":"Only accessible roles and focus are inspected. ")+"Return to that window to continue.")){DropWatch();return;}
   }
   if(version!=watchGeneration||t.IsCancellationRequested||!chosen.Current()){DropWatch();return;}
   chosen.Vision=useVision;
   gate.Run(Job.Screen,t,()=>hands.Watched=chosen,DateTime.MinValue);
   watchBtn.Text="Stop watch";PollWindow();
  }catch{if(version==watchGeneration){DropWatch();state.Text="No supported foreground window";}}
 }
 async void PollWindow(){
  var v=hands.Watched;
  if(v==null||scanning)return;
  if(!v.Current()||!gate.Control||gate.Stopped){DropWatch();return;}
  if(Stopwatch.GetTimestamp()<v.NextPoll)return;
  scanning=true;
  var t=gate.Ticket;
  try{
   var text=await Recovery.Read(()=>Hands.Describe(v),t,n=>Post(()=>{if(v==hands.Watched)watchStatus.Text="Refreshing window • retry "+n;}));
   if(v!=hands.Watched||t.IsCancellationRequested)return;
   if(v.Vision){
    var x=await Task.Run(()=>hands.See(v,"",t),t);
    if(v!=hands.Watched||t.IsCancellationRequested)return;
    v.LastState=x.State;
    if(x.State=="protected"){DropWatch();state.Text="Sensitive screen • watch ended";return;}
    text=x.Source+" "+x.State+" • "+x.Words+" words • "+text;
   }
   if(text!=v.Summary){v.Changes++;v.Unchanged=0;}
   else if(++v.Unchanged>=4)v.NextPoll=Stopwatch.GetTimestamp()+2*Stopwatch.Frequency;
   v.Summary=text;
   watchStatus.Text="LIVE "+DateTime.Now.ToString("HH:mm:ss")+" • "+text+" • updates "+v.Changes;
  }catch{if(v==hands.Watched){DropWatch();state.Text=v.Vision?"Vision unavailable • check Windows OCR":"Watch ended • target unavailable";}}
  finally{scanning=false;}
 }
}

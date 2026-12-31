using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Collections.Generic;

partial class Hands {
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll")]static extern bool IsChild(IntPtr parent,IntPtr child);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string text,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")]static extern IntPtr SendNumber(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 IntPtr target;int pid;string kind;
 static string Identify(Process p){
  try{
   string path=p.MainModule.FileName;
   string file=Path.GetFileName(path).ToLowerInvariant();
   var dirs=new[]{Environment.SystemDirectory,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)};
   if(!dirs.Any(x=>x.Length>0&&path.StartsWith(x+"\\",StringComparison.OrdinalIgnoreCase)))return "";
   if(file=="msedge.exe"||file=="chrome.exe")return "browser";
   if(file=="mspaint.exe")return "paint";
   if(file=="notepad.exe")return "notepad";
   if(file=="calculatorapp.exe"||file=="calculator.exe"||file=="win32calc.exe")return "calculator";
  }catch{}return "";
 }
 bool Valid(){
  int id;GetWindowThreadProcessId(target,out id);return target!=IntPtr.Zero&&id==pid;
 }
 void Bind(string app,CancellationToken t){
  var watched=Watched;
  if(watched!=null&&watched.Name==app){
   if(!watched.Current())throw new InvalidOperationException();
   target=watched.Window;pid=watched.Id;kind=app;return;
  }
  target=IntPtr.Zero;
  for(int i=0;i<12;i++){
   t.ThrowIfCancellationRequested();
   var hits=new List<Tuple<IntPtr,int>>();
   foreach(var p in Process.GetProcesses())using(p){
    try{
     if(!new[]{"notepad","msedge","chrome","calculatorapp","calculator","win32calc"}.Contains(p.ProcessName.ToLowerInvariant()))continue;
     if(p.MainWindowHandle!=IntPtr.Zero&&Identify(p)==app)hits.Add(Tuple.Create(p.MainWindowHandle,p.Id));
    }catch{}
   }
   var match=hits.FirstOrDefault(x=>x.Item1==GetForegroundWindow());
   if(match==null&&hits.Count==1)match=hits[0];
   if(match!=null){target=match.Item1;pid=match.Item2;kind=app;return;}
   if(hits.Count>1)throw new InvalidOperationException();
   t.WaitHandle.WaitOne(220);
  }
  throw new InvalidOperationException();
 }
 public static string Button(char c){
  if(c>='0'&&c<='9')return "num"+c+"Button";
  return new Dictionary<char,string>{{'+',"plusButton"},{'-',"minusButton"},{'*',"multiplyButton"},{'/',"divideButton"},{'=',"equalButton"}}[c];
 }
 public string Do(Step s,Gate gate,CancellationToken t){
  string a=s.Value;
  Action<Action> step=action=>gate.Run(s.Kind,t,action,DateTime.MinValue);
  if(s.Kind==Job.Folder){step(()=>Desktop.Launch(Job.Folder,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NaikaPreview")));return "Folder launch requested";}
  if(s.Kind==Job.Calculator||s.Kind==Job.Notepad||a=="open browser"&&s.Kind==Job.Window){
   step(()=>{
    if(s.Kind==Job.Window){
     var edge=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Microsoft\Edge\Application\msedge.exe");
     Process.Start(new ProcessStartInfo(edge,"--new-window about:blank"){UseShellExecute=false});
    }else Desktop.Launch(s.Kind,"");
   });
   t.WaitHandle.WaitOne(600);t.ThrowIfCancellationRequested();
   a="switch "+(s.Kind==Job.Window?"browser":s.Kind==Job.Calculator?"calculator":"notepad");
  }
  if(s.Kind!=Job.Type&&a.StartsWith("switch ")){
   Bind(a.Substring(7),t);
   step(()=>{if(!Valid())throw new InvalidOperationException();if(IsIconic(target))ShowWindowAsync(target,9);SetForegroundWindow(target);});
   t.WaitHandle.WaitOne(300);t.ThrowIfCancellationRequested();
   if(!Valid()||GetForegroundWindow()!=target)throw new InvalidOperationException();
   return "Focused "+kind;
  }
  string required=s.Kind==Job.Type?"notepad":s.Kind==Job.CalcKey?"calculator":a.Contains("tab")||a.StartsWith("scroll")?"browser":kind;
  if(s.Kind==Job.Window&&Watched!=null&&new[]{"maximize","minimize","restore window"}.Contains(a))required=Watched.Name;
  if(required==null)throw new InvalidOperationException();
  if(!Valid()||kind!=required||(Watched!=null&&Watched.Name==required))Bind(required,t);
  IntPtr handle=target;
  Action<Action> guard=act=>step(()=>{if(!Valid()||target!=handle)throw new InvalidOperationException();act();});
  if(s.Kind==Job.Window&&(a=="maximize"||a=="minimize"||a=="restore window")){
   guard(()=>ShowWindowAsync(handle,a=="maximize"?3:a=="minimize"?6:9));
   t.WaitHandle.WaitOne(350);t.ThrowIfCancellationRequested();
   if(!Valid()||IsZoomed(handle)!=(a=="maximize")&&a!="minimize"||IsIconic(handle)!=(a=="minimize"))throw new InvalidOperationException();
   return "Window state verified";
  }
  var root=AutomationElement.FromHandle(handle);
  Func<ControlType,AutomationElementCollection> all=type=>root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,type));
  if(s.Kind==Job.CalcKey){
   foreach(char c in a){
    t.ThrowIfCancellationRequested();
    var el=root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,Button(c)),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));
    var invoke=(InvokePattern)el.GetCurrentPattern(InvokePattern.Pattern);
    guard(()=>invoke.Invoke());t.WaitHandle.WaitOne(110);
   }
   var result=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"CalculatorResults"));
   if(result==null)throw new InvalidOperationException();
   return "Calculator display detected";
  }
  if(s.Kind==Job.Type){
   var docs=all(ControlType.Document).Cast<AutomationElement>().Concat(all(ControlType.Edit).Cast<AutomationElement>()).Where(e=>!e.Current.IsOffscreen&&!e.Current.IsPassword&&e.Current.IsEnabled&&e.Current.ClassName.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase)).ToArray();
   var editor=new IntPtr(docs.Single().Current.NativeWindowHandle);
   Func<int> length=()=>{IntPtr n;if(!IsChild(handle,editor)||SendNumber(editor,14,IntPtr.Zero,IntPtr.Zero,2,150,out n)==IntPtr.Zero)throw new InvalidOperationException();return n.ToInt32();};
   int before=length();
   if(before!=0)throw new InvalidOperationException();
   foreach(var ch in a){
    guard(()=>{IntPtr n;if(!IsChild(handle,editor)||SendMessageTimeout(editor,0xc2,new IntPtr(1),ch.ToString(),2,160,out n)==IntPtr.Zero)throw new InvalidOperationException();});
    t.WaitHandle.WaitOne(20);
   }
   if(length()!=a.Length)throw new InvalidOperationException();
   return "Notepad length verified";
  }
  if(s.Kind!=Job.Window||kind!="browser")throw new UnauthorizedAccessException();
  if(a=="next tab"||a=="previous tab"){
   var tabs=all(ControlType.TabItem).Cast<AutomationElement>().Where(e=>!e.Current.IsOffscreen&&e.Current.IsEnabled&&e.Current.FrameworkId=="Chrome").ToArray();
   var walker=TreeWalker.ControlViewWalker;
   tabs=tabs.Where(e=>{for(var parent=walker.GetParent(e);parent!=null&&!Automation.Compare(parent,root);parent=walker.GetParent(parent))if(parent.Current.ControlType==ControlType.Document)return false;return true;}).ToArray();
   if(tabs.Length<2)throw new InvalidOperationException();
   var choices=tabs.Select(x=>(SelectionItemPattern)x.GetCurrentPattern(SelectionItemPattern.Pattern)).ToArray();
   int pos=Enumerable.Range(0,choices.Length).Single(x=>choices[x].Current.IsSelected);
   var next=choices[(pos+(a=="next tab"?1:-1)+choices.Length)%choices.Length];
   guard(()=>next.Select());t.WaitHandle.WaitOne(230);t.ThrowIfCancellationRequested();
   if(!next.Current.IsSelected)throw new InvalidOperationException();
   return "Tab selection verified";
  }
  if(a=="scroll up"||a=="scroll down"){
   foreach(AutomationElement doc in all(ControlType.Document)){
    object pattern;if(doc.Current.IsOffscreen||!doc.TryGetCurrentPattern(ScrollPattern.Pattern,out pattern))continue;
    var scroll=(ScrollPattern)pattern;if(!scroll.Current.VerticallyScrollable)continue;
    double start=scroll.Current.VerticalScrollPercent;
    guard(()=>scroll.Scroll(ScrollAmount.NoAmount,a=="scroll up"?ScrollAmount.LargeDecrement:ScrollAmount.LargeIncrement));
    t.WaitHandle.WaitOne(300);t.ThrowIfCancellationRequested();
    if(scroll.Current.VerticalScrollPercent==start)throw new InvalidOperationException();
    return "Page scroll verified";
   }
  }
  throw new InvalidOperationException();
 }
}

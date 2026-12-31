using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;
using System.Speech.Recognition;
using System.Speech.Synthesis;

class Brake : NativeWindow {
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 Action stop,toggle;
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 System.Windows.Forms.Timer fallback;
 bool held;
 public bool Registered;
 public bool MicReady {get{return Registered||fallback!=null&&fallback.Enabled;}}
 internal void Chord(bool ctrl,bool shift,bool space){
  bool active=ctrl&&shift&&space;
  if(active&&!held&&toggle!=null)toggle();
  held=active;
 }
 public bool Ready;
 public Brake(Action a,Action mic=null){
  toggle=mic;
  stop=a;CreateHandle(new CreateParams());
  Ready=RegisterHotKey(Handle,91,0x4000,119);
  Registered=mic!=null&&RegisterHotKey(Handle,92,0x4006,32);
  if(mic!=null&&!Registered){
   fallback=new System.Windows.Forms.Timer{Interval=35};
   fallback.Tick+=(o,e)=>Chord(GetAsyncKeyState(17)<0,GetAsyncKeyState(16)<0,GetAsyncKeyState(32)<0);
   fallback.Start();
  }
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&m.WParam.ToInt32()==91)stop();
  if(m.Msg==0x312&&m.WParam.ToInt32()==92&&Registered)toggle();
  base.WndProc(ref m);
 }
 public void Close(){if(fallback!=null)fallback.Dispose();if(Registered)UnregisterHotKey(Handle,92);if(Ready)UnregisterHotKey(Handle,91);DestroyHandle();}
 public static void Watch(Action stop,Action mic,Action<bool,bool> ready){
  var thread=new Thread(delegate(){
   var b=new Brake(stop,mic);ready(b.Ready,b.MicReady);
   if(b.Ready)Application.Run();
   b.Close();
  });thread.IsBackground=true;thread.SetApartmentState(ApartmentState.STA);thread.Start();
 }
}
class Voice {
 SpeechRecognitionEngine mic;
 SpeechSynthesizer speaker;
 public volatile int Level;
 public volatile bool Hold;
 public volatile bool Pushing;
 public bool On {get{return mic!=null;}}
 public string Start(Action<string> heard){
  var info=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x=>x.Culture.TwoLetterISOLanguageName=="en");
  if(info==null)throw new InvalidOperationException();
  var r=Create(info);mic=r;
  LoadCommands(r,info);
  DateTime awake=DateTime.MinValue;
  Setup(r,heard,awake);
  r.SetInputToDefaultAudioDevice();r.RecognizeAsync(RecognizeMode.Multiple);return info.Culture.Name;
 }
 public static SpeechRecognitionEngine Create(RecognizerInfo info){
  try{return new SpeechRecognitionEngine(info);}catch(ArgumentException){
   var r=new SpeechRecognitionEngine();
   if(r.RecognizerInfo.Culture.Name!=info.Culture.Name){r.Dispose();throw;}
   return r;
  }
 }
 public static void LoadCommands(SpeechRecognitionEngine r,RecognizerInfo info){
  var commands=Planner.Words.Keys.Where(k=>k.All(c=>c<128)).ToArray();
  var grammar=new GrammarBuilder{Culture=info.Culture};
  grammar.Append(new Choices(commands.Concat(commands.Select(k=>"hey naika "+k)).Concat(new[]{"hey naika"}).ToArray()));
  r.LoadGrammar(new Grammar(grammar));
  try{
   var phrase=new GrammarBuilder{Culture=info.Culture};
   phrase.Append(new Choices("ask","search","note","hey naika ask","hey naika search","hey naika note"));
   phrase.AppendDictation();
   r.LoadGrammar(new Grammar(phrase));
  }catch(NotSupportedException){}catch(ArgumentException){}catch(InvalidOperationException){}
  }
 void Setup(SpeechRecognitionEngine r,Action<string> heard,DateTime awake){
  r.AudioLevelUpdated+=(o,e)=>Level=e.AudioLevel;
  r.SpeechRecognized+=(o,e)=>{
   if(mic!=r)return;
   string s=e.Result.Text.ToLowerInvariant();
   string data;Job j=Planner.Parse(s,out data);
   bool emergency=j==Job.Stop||j==Job.Lock;
   if(e.Result.Confidence<(emergency?.40f:.72f))return;
   if(s=="hey naika"){awake=DateTime.UtcNow.AddSeconds(6);Silence();return;}
   if(emergency||Hold||Pushing||s.StartsWith("hey naika ")||DateTime.UtcNow<awake){
    awake=DateTime.MinValue;heard(s);
   }
  };
 }
 public void Off(){var r=mic;mic=null;Level=0;if(r!=null){try{r.RecognizeAsyncCancel();r.Dispose();}catch{}}}
 public void Say(string s,int rate){
  try{if(speaker==null)speaker=new SpeechSynthesizer();speaker.Rate=rate;speaker.SpeakAsync(s);}catch{}
 }
 public void Silence(){try{if(speaker!=null)speaker.SpeakAsyncCancelAll();}catch{}}
}
class Desktop {
 public static string Screen(){
  var list=AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window));
  return "Windows detected: "+list.Count+". No titles or contents read.";
 }
 internal static string EditorPath(){
  var paths=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Microsoft VS Code","Code.exe"),
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Microsoft VS Code","Code.exe")};
  return paths.FirstOrDefault(File.Exists);
 }
 public static void Launch(Job j,string arg){
  if(j==Job.Editor){
   if(arg==null||arg!=EditorPath())throw new UnauthorizedAccessException();
   Process.Start(new ProcessStartInfo(arg,"--new-window"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(arg)});return;
  }
  if(j==Job.Settings){Process.Start(new ProcessStartInfo("ms-settings:"){UseShellExecute=true});return;}
  if(j==Job.Explorer){Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false});return;}
  if(j==Job.Search){Process.Start(new ProcessStartInfo("https://www.google.com/search?q="+Uri.EscapeDataString(arg)){UseShellExecute=true});return;}
  if(j==Job.Folder){Vault.Check(arg);Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+arg+"\"");return;}
  if(j!=Job.Notepad&&j!=Job.Calculator)throw new UnauthorizedAccessException();
  Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,j==Job.Notepad?"notepad.exe":"calc.exe")){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory});
 }
 public static async Task<string> Assess(Job j,CancellationToken t){
  if(j==Job.Editor||j==Job.Settings||j==Job.Explorer||j==Job.Folder||j==Job.Search)return "Request sent. Check the destination window.";
  for(int n=0;n<5;n++){
   await Task.Delay(500,t).ConfigureAwait(false);
   foreach(string name in j==Job.Notepad?new[]{"notepad"}:new[]{"CalculatorApp","Calculator","Win32Calc"})
   foreach(var p in Process.GetProcessesByName(name))using(p){
    t.ThrowIfCancellationRequested();
    try{if(p.MainWindowHandle!=IntPtr.Zero&&AutomationElement.FromHandle(p.MainWindowHandle).Current.ProcessId==p.Id)return "Application window detected.";}catch{}
   }
  }
  return "Launch requested. Window could not be verified.";
 }
}




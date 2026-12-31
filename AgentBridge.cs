using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class App {
 bool agentActive,agentReady;
 readonly System.Collections.Generic.Queue<string> pendingVoice=new System.Collections.Generic.Queue<string>();
 readonly System.Collections.Concurrent.ConcurrentQueue<string> outbox=new System.Collections.Concurrent.ConcurrentQueue<string>();
 int writing;
 static string Pack(string text){return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));}
 void AgentLine(string line){
  if(!agentActive||gate.Stopped)return;
  if(!agentReady){
   if(pendingVoice.Count<5)pendingVoice.Enqueue(line);
   return;
  }
  var p=agentProcess;
  if(p==null||outbox.Count>=8)return;
  outbox.Enqueue(line);
  Pump(p);
 }
 void Pump(Process p){
  if(Interlocked.Exchange(ref writing,1)!=0)return;
  Task.Run(()=>{
   try{
    string line;
    while(p==agentProcess&&!gate.Stopped&&outbox.TryDequeue(out line)){
     p.StandardInput.WriteLine(line);p.StandardInput.Flush();
    }
   }catch(IOException){}catch(InvalidOperationException){}
   finally{Interlocked.Exchange(ref writing,0);if(!outbox.IsEmpty&&p==agentProcess&&!gate.Stopped)Pump(p);}
  });
 }
 void ReportMic(){
  Caption(Live?"వింటున్నాను…":"");
  tray.Text=Live?"NAIKA • Mic ON • Ctrl+Shift+Space to mute":"NAIKA • Mic off";
  if(!Live)pendingVoice.Clear();
  AgentLine(Live?"mic on":"mic off");
 }
 static string AudioLine(short[] pcm){
  var bytes=new byte[pcm.Length*2];Buffer.BlockCopy(pcm,0,bytes,0,bytes.Length);
  return "pcm "+Convert.ToBase64String(bytes);
 }
 volatile Process agentProcess;
 static string DrivePath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NAIKA","My_AI_Drive");}}
 void OpenDrive(){
  if(gate.Stopped)return;
  Directory.CreateDirectory(DrivePath);
  Process.Start("explorer.exe","\""+DrivePath+"\"");
 }
 void StopAgent(){
  var p=agentProcess;
  if(p!=null)try{p.StandardInput.Close();}catch{}
 }
 async void OpenAgent(string goal){
  if(!armed||gate.Stopped||busy||agentActive){state.Text="Resume or finish the active task first";return;}
  if(!gate.Control){state.Text="Allow control before starting Agent";return;}
  if(goal.Length>4000){state.Text="Use a shorter goal";return;}
  var t=gate.Ticket;
  if(voice.On){EndAudio();mode.SelectedIndex=4;Mic(true);}
  agentActive=true;agentReady=false;if(capture!=null)capture.Workspace=true;DropWatch();voice.Silence();
  if(voice.Pushing)voice.Pushing=false;
  state.Text="Starting Agent workspace…";
  try{
   await Task.Run(()=>RunAgent(goal,false,t,line=>Post(()=>{
    if(t.IsCancellationRequested)return;
    if(line.StartsWith("heard ")){Caption(Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(6))));}
    else if(line.StartsWith("reply ")){
     output.Text=Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(6)));
     Caption(output.Text);state.Text="Agent replied";
    }else if(line=="ready"){
     agentReady=true;
     ReportMic();
     AgentLine(sound.Checked?"sound on":"sound off");
     while(pendingVoice.Count>0)AgentLine(pendingVoice.Dequeue());
     state.Text="Agent workspace open • F8 stops both";
    }else if(line=="toggle")ToggleMic();
    else if(line=="mute")Mic(false);
    else if(line=="working")state.Text="Agent working • F8 stops both";
   })),t);
   if(!t.IsCancellationRequested)state.Text="Agent closed";
  }catch{if(!t.IsCancellationRequested)state.Text="Agent unavailable • check disk space and permissions";}
  finally{agentActive=false;agentReady=false;pendingVoice.Clear();string unused;while(outbox.TryDequeue(out unused)){}if(Live&&!IsDisposed)Mic(false);}
 }
 internal void RunAgent(string goal,bool test,CancellationToken token,Action<string> receive){
  var path=Path.Combine(Path.GetTempPath(),"naika-agent-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(path);Vault.Check(path);
  string exe=Path.Combine(path,"Workspace.exe");
  try{
   using(var src=typeof(App).Assembly.GetManifestResourceStream("workspace.exe"))
   using(var dest=new FileStream(exe,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    if(src==null)throw new FileNotFoundException();
    src.CopyTo(dest);
   }
   token.ThrowIfCancellationRequested();
   var info=new ProcessStartInfo(exe,test?"--check-workspace":"--naika"){
    WorkingDirectory=path,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
    RedirectStandardError=test,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
   };
   using(var p=Process.Start(info)){
    var errors=test?p.StandardError.ReadToEndAsync():null;
    agentProcess=p;
    try{
     p.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(goal)));
     p.StandardInput.Flush();
     if(test){
      for(int k=0;k<4;k++){
       var file="voices/human"+k;
       var bytes=File.ReadAllBytes(file+".pcm");var pcm=new short[bytes.Length/2];Buffer.BlockCopy(bytes,0,pcm,0,bytes.Length);
       p.StandardInput.WriteLine(AudioLine(pcm));p.StandardInput.WriteLine(Pack(File.ReadAllText(file+".txt")));
      }
      p.StandardInput.Flush();
     }
     if(token.IsCancellationRequested)StopAgent();
     string line;
     while((line=p.StandardOutput.ReadLine())!=null){
      if(line.StartsWith("heard ")||line=="toggle"||line=="mute"||line=="ready"||line=="working"||line.StartsWith("reply ")||test&&line.StartsWith("E2E "))receive(line);
     }
     p.WaitForExit();
     if(p.ExitCode!=0)throw new InvalidOperationException("Workspace exited "+p.ExitCode+(test?" "+errors.Result:""));
    }finally{agentProcess=null;try{p.StandardInput.Close();}catch{}}
   }
  }finally{try{File.Delete(exe);Directory.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
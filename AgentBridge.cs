using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class App {
 bool agentActive;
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
  agentActive=true;DropWatch();Mic(false);voice.Silence();
  state.Text="Starting Agent workspace…";
  try{
   await Task.Run(()=>RunAgent(goal,false,t,line=>Post(()=>{
    if(t.IsCancellationRequested)return;
    if(line.StartsWith("reply ")){
     output.Text=Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(6)));
     state.Text="Agent replied";
    }else if(line=="ready")state.Text="Agent workspace open • F8 stops both";
    else if(line=="working")state.Text="Agent working • F8 stops both";
   })),t);
   if(!t.IsCancellationRequested)state.Text="Agent closed";
  }catch{if(!t.IsCancellationRequested)state.Text="Agent unavailable • check disk space and permissions";}
  finally{agentActive=false;}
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
     if(token.IsCancellationRequested)StopAgent();
     string line;
     while((line=p.StandardOutput.ReadLine())!=null){
      if(line=="ready"||line=="working"||line.StartsWith("reply ")||test&&line.StartsWith("E2E "))receive(line);
     }
     p.WaitForExit();
     if(p.ExitCode!=0)throw new InvalidOperationException("Workspace exited "+p.ExitCode+(test?" "+errors.Result:""));
    }finally{agentProcess=null;try{p.StandardInput.Close();}catch{}}
   }
  }finally{try{File.Delete(exe);Directory.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
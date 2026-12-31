using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Step {
 public Job Kind; public string Value,Command;
}
static class Agent {
 public const string Instruction="Convert this user's English, Telugu or mixed desktop request to a JSON array of 1 to 8 command strings. No markdown. Valid commands: open notepad, switch notepad, type TEXT (literal user-provided single line text in an empty Notepad tab), open calculator, switch calculator, press 7+5= (digits and +-*/= only), switch browser, open browser, next tab, previous tab, scroll up, scroll down, maximize, minimize, restore window, note TEXT, save note, check screen, time, open folder, open settings, open file explorer. For local vision use point to LABEL for a visible button, select tab LABEL for a visible tab, or find LABEL for user-specified public text. For an explicitly watched window you can also request move X Y, click X Y, drag X Y X Y (coordinates as integer percentages 1-99 only if explicitly given by user), key ctrl+a, key ctrl+tab, key pagedown, write TEXT (Notepad only). Never guess coordinates. Switch target before window commands if needed. No other tools. No sending, secrets or web submission. Never invent user content. Return [] if impossible.";
 static readonly string split=@"\s+(?:and then|then|తర్వాత|తరువాత|tarvata|taruvatha|tharvatha|tarvatha|తర్వాతగా)\s+";
 public static bool Multi(string s){return Regex.IsMatch(s,split,RegexOptions.IgnoreCase);}
 public static Step[] Local(string s){return Validate(Regex.Split(s.Trim(),split,RegexOptions.IgnoreCase));}
 public static Step[] Parse(string raw){
  if(string.IsNullOrEmpty(raw)||raw.Length>2000||!raw.Trim().StartsWith("["))throw new FormatException();
  var xs=new JavaScriptSerializer{RecursionLimit=4}.DeserializeObject(raw) as object[];
  if(xs==null||xs.Any(x=>!(x is string)))throw new FormatException();
  return Validate(xs.Cast<string>().ToArray());
 }
 public static Step[] Validate(string[] list){
  if(list.Length==0||list.Length>8)throw new FormatException();
  return list.Select(x=>{
   if(x.Length>380||Regex.IsMatch(x,@"[\p{Cc}\p{Cf}]"))throw new FormatException();
   string data;Job j=Planner.Parse(x,out data);
   switch(j){
    case Job.Locate:if(data.Length>85||Planner.Sensitive(data))throw new FormatException();break;
    case Job.Find:if(data.Length==0||data.Length>80||Planner.Sensitive(data))throw new FormatException();break;
    case Job.Input:Gesture.Parse(data);break;
    case Job.Note:case Job.Type:
     if(data.Length==0||Planner.Sensitive(data))throw new FormatException();break;
    case Job.CalcKey:
     if(!Regex.IsMatch(data,@"\A[0-9+*/=-]{1,32}\z"))throw new FormatException();break;
    case Job.Settings:case Job.Explorer:case Job.Window:case Job.Time:case Job.Save:case Job.Screen:case Job.Notepad:case Job.Calculator:case Job.Folder:break;
    default:throw new FormatException();
   }
   return new Step{Kind=j,Value=data,Command=x};
  }).ToArray();
 }
 public static async Task Execute(Step[] steps,Gate gate,CancellationToken token,Func<Step,Task<string>> run,Action<int,string> progress){
  for(int i=0;i<steps.Length;i++){
   token.ThrowIfCancellationRequested();
   Step s=steps[i];progress(i,"Working • "+s.Kind);
   string receipt;
   for(int attempt=0;;attempt++){
    try{
     Task<string> result=null;
     gate.Run(s.Kind,token,()=>result=run(s),DateTime.MinValue);
     receipt=await result;token.ThrowIfCancellationRequested();break;
    }catch(Exception e){
     if(!Recovery.Repeatable(s)||attempt>=2||!(e is InvalidOperationException||e is System.Windows.Automation.ElementNotAvailableException||e is System.Runtime.InteropServices.COMException))throw;
     token.ThrowIfCancellationRequested();progress(i,"Checking again • "+(attempt+1));
    }
    await Task.Delay(200<<attempt,token);
   }
   if(string.IsNullOrWhiteSpace(receipt))throw new InvalidOperationException();
   progress(i,receipt);
  }
 }
}
partial class App{
 readonly Hands hands=new Hands();
 async Task RunGoal(string input,string goal,CancellationToken t){
  if(!gate.Control){state.Text="Allow control first";return;}
  Step[] steps=null;
  try{steps=Agent.Local(input);}catch(FormatException){}
  bool generated=steps==null;
  if(generated){
   if(string.IsNullOrWhiteSpace(goal)||Planner.Sensitive(goal)){state.Text="Blocked • sensitive or invalid task";return;}
   int i=providers.SelectedIndex;var m=model.Text;
   if(i!=0&&i!=7&&vault.Read("api"+i)==""){state.Text="Select a provider and save its key";return;}
   var watched=hands.Watched;
   if(watched!=null){
    var summary=await Recovery.Read(()=>Hands.Describe(watched),t,n=>Post(()=>state.Text="Refreshing window"));
    if(watched!=hands.Watched||!watched.Current())return;
    goal=goal+" | Approved window state: "+summary;
   }
   var deadline=DateTime.UtcNow.AddSeconds(45);
   if(!Yes("Plan this task with "+Router.Origins[i]+" / "+m+"?\n\n"+goal+"\n\nOnly the text above (including any listed window state) and tool definitions will be sent. No screenshots. Approve within 45s. Retries and provider costs may apply."))return;
   Task<string> pending=null;state.Text="Planning • "+Router.Names[i];
   gate.Run(Job.Ask,t,()=>pending=Router.Ask(i,m,vault.Read("api"+i),goal,t,new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=false},true),deadline);
   string raw=await pending;t.ThrowIfCancellationRequested();
   try{steps=Agent.Parse(raw);}catch{state.Text="No usable plan • check model or task";return;}
  }
  var plan=string.Join("\r\n",steps.Select((x,n)=>(n+1)+". "+x.Command));
  output.Text=plan;
  if(steps.Any(x=>x.Kind==Job.Input)){
   var v=hands.Watched;
   if(v==null||!v.Current()){state.Text="Choose Watch window first";return;}
   if(steps.Any(x=>x.Kind==Job.Input&&!Gesture.Parse(x.Value).Allowed(v.Name))){state.Text="Input not supported in "+v.Name;return;}
   plan="Watched "+v.Name+" • "+plan;
  }
  if(generated||steps.Any(x=>x.Kind==Job.Type||x.Kind==Job.Input&&x.Value.StartsWith("write ",StringComparison.OrdinalIgnoreCase))){
   var expires=DateTime.UtcNow.AddSeconds(45);
   if(!Yes("Run these steps once on this PC?\n\n"+plan+"\n\nTyping requires an empty Notepad tab. Confirm the target first. Approval expires in 45 seconds.")||DateTime.UtcNow>expires){state.Text="Plan declined or expired";return;}
  }
  t.ThrowIfCancellationRequested();
  try{
   await Agent.Execute(steps,gate,t,async s=>{
    await Task.Yield();t.ThrowIfCancellationRequested();
    if(s.Kind==Job.Settings||s.Kind==Job.Explorer){
     gate.Run(s.Kind,t,()=>Desktop.Launch(s.Kind,""),DateTime.MinValue);
     return await Desktop.Assess(s.Kind,t);
    }
    if(s.Kind==Job.Time)return DateTime.Now.ToString("t");
    var active=hands.Watched;
    if(s.Kind==Job.Locate){
     state.Text="Focus watched window • locating control";
     await hands.ReadyView(active,"",t);
     bool tab=s.Value.StartsWith("select tab ",StringComparison.OrdinalIgnoreCase);
     return await Task.Run(()=>hands.Locate(active,s.Value.Substring(tab?11:9),tab,gate,t),t);
    }
    if(s.Kind==Job.Find){
     state.Text="Focus watched window • locating label";
     return await hands.FindOnScreen(active,s.Value,gate,t);
    }
    if(active!=null&&active.Vision&&(s.Kind==Job.Input||s.Kind==Job.Type||s.Kind==Job.CalcKey||s.Kind==Job.Window&&!s.Value.StartsWith("switch ")&&!s.Value.StartsWith("open "))){
     state.Text="Checking visible state • focus target";
     await hands.ReadyView(active,"",t);
    }
    if(s.Kind==Job.Input){
     var receipt=await ApplyInput(s,t);
     var current=hands.Watched;
     if(current!=null){
      var summary=await Recovery.Read(()=>Hands.Describe(current),t,n=>Post(()=>state.Text="Rechecking target"));
      if(current!=hands.Watched)throw new UnauthorizedAccessException();
      current.Summary=summary;watchStatus.Text="LIVE • "+summary;
     }
     return receipt;
    }
    if(s.Kind==Job.Screen)return await Task.Run(()=>hands.Observe(),t);
    if(s.Kind==Job.Note||s.Kind==Job.Save){
     gate.Run(s.Kind,t,()=>{if(s.Kind==Job.Note)note.AppendText(s.Value+Environment.NewLine);else vault.SaveNote(note.Text);},DateTime.MinValue);
     return s.Kind==Job.Note?"Note updated":"Encrypted copy verified";
    }
    return await Task.Run(()=>hands.Do(s,gate,t),t);
   },(i,msg)=>{
    state.Text=(i+1)+" / "+steps.Length+"   "+msg;
    history.Items.Insert(0,DateTime.Now.ToString("T")+"   "+msg);
    if(history.Items.Count>80)history.Items.RemoveAt(80);
   });
   output.AppendText(Environment.NewLine+"Completed "+steps.Length+" steps.");
   state.Text="Completed • "+steps.Length+" steps";
   if(sound.Checked&&!t.IsCancellationRequested)voice.Say("Task complete",(int)rate.Value);
  }catch(OperationCanceledException){throw;}
  catch{if(!t.IsCancellationRequested)state.Text="Stopped at "+state.Text+" • check target";}
 }
}

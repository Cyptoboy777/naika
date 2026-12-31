using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;

class Whisper : IDisposable {
 string root;
 public static bool Available {get{return Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains("voice.bin");}}
 public static string Transcribe(short[] samples,string lang,CancellationToken t,string path){
  if(!new[]{"auto","te","en","mixed"}.Contains(lang))throw new ArgumentException();
  t.ThrowIfCancellationRequested();
  var start=new ProcessStartInfo(Path.Combine(path,"ears.exe"),lang){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=path,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
  using(var p=Process.Start(start))
  using(t.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}})){
   var result=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
   using(var stdin=p.StandardInput.BaseStream){byte[] data=new byte[Math.Min(samples.Length,383990)*2];Buffer.BlockCopy(samples,0,data,0,data.Length);stdin.Write(data,0,data.Length);}
   if(!p.WaitForExit(120000)){p.Kill();throw new TimeoutException();}
   t.ThrowIfCancellationRequested();
   if(p.ExitCode!=0)throw new IOException("Speech worker failed");
   err.Wait();return result.Result.Trim().TrimEnd('.','!',',','।');
  }
 }
 internal static string Route(string text,bool actions){
  string data;
  var job=Planner.Parse(text,out data);
  if(job==Job.Stop||job==Job.Lock||job==Job.Time||job==Job.Help||job==Job.Ask)return text;
  if(actions&&(job!=Job.Unknown||Agent.Multi(text)))return text;
  return "ask "+Conversation.Clean(text);
 }
 internal static short[] LevelSpeech(short[] pcm){
  int peak=pcm.Aggregate(0,(p,x)=>Math.Max(p,Math.Abs((int)x)));
  if(peak<180||peak>=16000)return pcm;
  double gain=Math.Min(6.0,16000.0/peak);
  return pcm.Select(x=>(short)(x*gain)).ToArray();
 }
 public string Read(short[] samples,string lang,CancellationToken t){
  if(root==null){
   root=Path.Combine(Path.GetTempPath(),"naika-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);Vault.Check(root);
   foreach(var name in new[]{"ears.exe","voice.bin"}){
    using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
    using(var f=new FileStream(Path.Combine(root,name),FileMode.CreateNew,FileAccess.Write))r.CopyTo(f);
   }
  }
  return Transcribe(samples,lang,t,root);
 }
 public void Dispose(){if(root==null)return;try{File.Delete(Path.Combine(root,"ears.exe"));File.Delete(Path.Combine(root,"voice.bin"));Directory.Delete(root);}catch(IOException){}catch(UnauthorizedAccessException){}}
}
partial class App{
 readonly Ear ear=new Ear();readonly Whisper whisper=new Whisper();Capture capture;
 string lastHeard="";
 CheckBox voiceActions;
 ComboBox mode;int learn=-1;bool decoding;DateTime awake;CancellationTokenSource audio;
 bool Live {get{return capture!=null||voice.On;}}
 void AudioPanel(){
  ear.Load(vault);
  voiceActions=Add(new CheckBox(),"Voice actions",248,76,160,27);
  mode=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",22,620,182,29);
  mode.Items.AddRange(new[]{"Personal phrases","Windows English"});
  if(Whisper.Available)mode.Items.AddRange(new[]{"Whisper • తెలుగు","Whisper • English","Natural • తెలుగు + EN"});
  mode.SelectedIndex=Whisper.Available?4:ear.Bank.Count>0?0:1;
  Btn("Teach voice",212,615,118,Teach);
  Btn("Privacy",338,615,70,()=>Process.Start("ms-settings:privacy-microphone"));

 }
 void Teach(){
  if(gate.Stopped||Live||decoding){state.Text="Resume and turn the microphone off first";return;}
  using(var f=new Form{Text="Teach a short phrase",ClientSize=new Size(432,203),StartPosition=FormStartPosition.CenterParent,BackColor=BackColor,ForeColor=ForeColor,Font=Font}){
   var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Left=16,Top=79,Width=395};
   for(int i=0;i<Ear.Commands.Length*2;i++)c.Items.Add((ear.Bank.ContainsKey(i)?"✓ ":"")+Ear.Commands[i/2]+(i%2==0?"    /    తెలుగు":"    /    English"));
   c.SelectedIndex=0;
   var b=new Button{Text="Record once",DialogResult=DialogResult.OK,Top=134,Left=16,Width=165,Height=40,BackColor=panel};
   f.Controls.AddRange(new Control[]{new Label{Left=16,Top=12,Width=395,Height=60,Text="Choose a command. Say it once after pressing Record. Save encrypted voice features locally. Teach Stop and Hey Naika first. Recording ends in 8 seconds."},c,b});
   if(f.ShowDialog(this)==DialogResult.OK&&!gate.Stopped){
    mode.SelectedIndex=0;learn=c.SelectedIndex;Mic(true);if(capture!=null)Expire(capture);
   }
  }
 }
 async void Expire(Capture c){await Task.Delay(8000);if(capture==c){Mic(false);state.Text="Recording timed out";}}
 void EndAudio(){
  if(audio!=null){audio.Cancel();audio.Dispose();audio=null;}
  if(capture!=null){capture.Dispose();capture=null;}
  learn=-1;mode.Enabled=true;awake=DateTime.MinValue;voice.Level=0;voice.Pushing=false;voice.Off();listen.Text="Mic on";mic.Text="Microphone off";
 }
 void Mic(bool on){
  if(!on||gate.Stopped){EndAudio();return;}
  if(Live)return;
  mode.Enabled=false;
  if(mode.SelectedIndex==1){
   WindowsMic(true);
   if(voice.On)return;
   mode.Enabled=true;mode.SelectedIndex=Whisper.Available?4:0;mode.Enabled=false;
   state.Text="Windows speech unavailable • switched mode";
  }
  if(learn<0&&mode.SelectedIndex==0&&ear.Bank.Count==0){EndAudio();state.Text="Select Teach voice to add a phrase";return;}
  try{
   audio=new CancellationTokenSource();capture=new Capture{Holding=()=>voice.Hold&&mode.SelectedIndex>=2};
   mic.Text=learn>=0?"Recording • "+Ear.Commands[learn/2]:"Listening • "+mode.Text;
   listen.Text="Mic off";
   capture.Start(Decode,x=>{if(x<0){EndAudio();state.Text="Audio device disconnected";}else voice.Level=x;});
  }catch{EndAudio();state.Text="Check Privacy and default input device";}
 }
 async void Decode(short[] pcm){
  if(gate.Stopped||capture==null)return;
  var t=audio.Token;var ticket=gate.Ticket;
  try{
   bool direct=voice.Pushing||voice.Hold||DateTime.UtcNow<awake;
   string s;
   bool natural=mode.SelectedIndex==4;
   if(mode.SelectedIndex==0){
    var frames=Ear.Encode(pcm);
    if(learn>=0){ear.Learn(vault,learn,frames);EndAudio();state.Text="Voice phrase saved";return;}
    s=ear.Match(frames);
   }else{
    if(decoding)return;
    decoding=true;
    var lang=new[]{"te","en","mixed"}[mode.SelectedIndex-2];
    state.Text="Transcribing on this PC…";
    try{s=await Task.Run(()=>whisper.Read(Whisper.LevelSpeech(pcm),lang,t),t);}
    finally{decoding=false;}
   }
   if(ticket.IsCancellationRequested||t.IsCancellationRequested||gate.Stopped)return;
   if(string.IsNullOrWhiteSpace(s)){state.Text="No clear speech • try again";return;}
   s=Planner.Normalize(s);
   if(s.Equals("hey naika",StringComparison.OrdinalIgnoreCase)){awake=DateTime.UtcNow.AddSeconds(9);voice.Silence();state.Text="Listening for command";return;}
   string d;Job j=Planner.Parse(s,out d);
   if(j==Job.Stop||j==Job.Lock||direct||s.StartsWith("hey naika ")){
    awake=DateTime.MinValue;
    if(natural&&j!=Job.Stop&&j!=Job.Lock){
     if(busy){state.Text="Finish current request first";return;}
     var heard=Conversation.Clean(s);
     mic.Text="Heard • "+heard;
     if(cmd.TextLength==0||cmd.Text==lastHeard)cmd.Text=heard;
     lastHeard=heard;
     Act(Whisper.Route(s,voiceActions.Checked));return;
    }
    if(j==Job.Unknown&&!Agent.Multi(s)&&Conversation.Answer(s)==null&&!Conversation.Question(s)){
     if(!busy){
      if(cmd.TextLength==0)cmd.Text=Conversation.Clean(s);
      output.Text="I heard: "+Conversation.Clean(s)+"\r\nCheck the text. Choose Ask for an answer or Run for a task.";
      state.Text="Review speech • no action taken";
      if(mini)Toggle();
     }
     return;
    }
    if(j!=Job.Stop&&j!=Job.Lock)mic.Text="Heard • "+s;
    Act(s);
   }else state.Text="Say Hey Naika first or hold to talk";
  }catch{if(!t.IsCancellationRequested)state.Text="Voice unavailable • retry or teach a phrase";}
 }
}

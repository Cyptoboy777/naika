using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Net.Http;

partial class App:Form {
 [STAThread]static int Main(string[] args){
  if(args.Contains("--test"))Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  if(args.Contains("--speech-test"))return Tests.SpeechDiagnostic();
  if(args.Contains("--test"))return Tests.Run();
  try{using(var app=new App(new Vault(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NaikaPreview"))))Application.Run(app);}
  catch{MessageBox.Show("Unable to start. Check local storage and Windows .NET Framework.");return 1;}return 0;
 }
 readonly Gate gate=new Gate();readonly Vault vault;readonly Voice voice=new Voice();
 readonly Color mint=Color.FromArgb(99,243,208),panel=Color.FromArgb(30,38,56);
 Label state,mic,stats;TextBox cmd,output,note,key,model;ComboBox providers;Button control,listen,resume;
 CheckBox sound;NumericUpDown rate;ListBox history;NotifyIcon tray;bool busy,armed,mini;volatile bool stoppedByUser;int tick;
 System.Windows.Forms.Timer clock;
 T Add<T>(T x,string s,int l,int y,int w,int h)where T:Control{
  x.Text=s;x.SetBounds(l,y,w,h);x.ForeColor=ForeColor;x.BackColor=panel;
  var b=x as Button;if(b!=null){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;}
  var a=x as Label;if(a!=null){a.BackColor=BackColor;a.TextAlign=ContentAlignment.MiddleLeft;}
  Controls.Add(x);return x;
 }
 Button Btn(string s,int x,int y,int w,Action f){
  var b=Add(new Button(),s,x,y,w,35);b.Click+=(o,e)=>{try{f();}catch{state.Text="Action unavailable";}};return b;
 }
 bool Yes(string s){return MessageBox.Show(this,s,"NAIKA   /   Permission",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
 public App(Vault v){
  vault=v;Text="NAIKA    /    Windows • 1.4.0";Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(13,18,31);ForeColor=Color.WhiteSmoke;
  ClientSize=new Size(760,685);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;AutoScroll=true;
  Add(new Label(),"N A I K A     /     1.4",22,12,190,32).ForeColor=mint;
  Btn("Mini",219,11,65,Toggle);
  Btn("STOP   F8",293,11,115,StopNow).BackColor=Color.FromArgb(193,46,70);
  state=Add(new Label(),"Starting",22,49,390,30);state.ForeColor=mint;
  mic=Add(new Label(),"Microphone off",22,225,380,25);
  listen=Btn("Mic on",22,258,100,()=>Mic(!Live));
  var talk=Btn("Hold to talk",130,258,130,()=>{});
  talk.MouseDown+=(o,e)=>{if(agentActive){ToggleMic();return;}voice.Silence();voice.Hold=true;if(!Live){voice.Pushing=true;Mic(true);}};
  talk.MouseUp+=(o,e)=>{voice.Hold=false;if(voice.Pushing)FinishHold();};
  listen.Click+=(o,e)=>listen.Tag=Live?(object)true:null;
  resume=Btn("Resume",268,258,140,()=>{if(armed&&gate.Stopped&&Yes("Allow new commands? Cancelled tasks will stay cancelled.")){gate.Resume();state.Text="Ready";}});
  control=Btn("Control off",22,301,184,()=>{
   if(gate.Control){Lock();return;}
   var t=gate.Ticket;
   if(!gate.Stopped&&Yes("Allow opening Settings, File Explorer and confirmed VS Code launches, Calculator buttons, Notepad typing, browser tabs and scrolling, window management, local notes and workspace for this profile? Searches still require approval. Lock privacy revokes this.")&&!t.IsCancellationRequested){vault.Write("control","v3");gate.Control=true;}
  });
  Btn("Lock privacy",214,301,194,Lock);
  cmd=Add(new TextBox(),"",22,351,290,30);
  var run=Btn("Run",320,346,88,()=>{string s=cmd.Text;cmd.Clear();Act(s);});
  cmd.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;run.PerformClick();}};
  output=Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None},"నమస్తే! Ask me a question or try “open calculator then press 7+5=”.",22,106,386,108);
  output.ForeColor=mint;
  Add(new Label(),"NAIKA   /   REPLY",22,78,210,25);
  Btn("Ask",320,388,88,()=>{var question=cmd.Text.Trim();if(question.Length>0){cmd.Clear();Act("ask "+question);}});
  Add(new Label(),"Ask for answers   •   Run for commands",22,390,295,30);
  Btn("Agent workspace",22,440,185,()=>OpenAgent(cmd.Text)).BackColor=Color.FromArgb(24,98,90);
  Btn("My AI Drive",216,440,192,OpenDrive);
  Add(new Label(),"Ctrl + Shift + Space   •   Mic on / off",22,484,386,42);
  sound=Add(new CheckBox{Checked=true},"Speak",22,545,94,31);rate=Add(new NumericUpDown{Minimum=-6,Maximum=6},"0",174,548,60,28);
  Add(new Label(),"Rate",128,545,46,30);Btn("Clear data",265,544,143,ClearData);
  stats=Add(new Label(),"",22,582,384,27);
  Add(new Label(),"MODEL   /   PLAN + ASK",438,14,295,30).ForeColor=mint;
  providers=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},"",438,55,298,30);
  providers.Items.AddRange(Router.Names);
  model=Add(new TextBox(),"",438,90,298,30);
  key=Add(new TextBox{UseSystemPasswordChar=true},"",438,126,183,30);
  Btn("Save key",628,121,108,SaveKey);
  providers.SelectedIndexChanged+=(o,e)=>{key.Clear();model.Text=Router.Models[providers.SelectedIndex];};
  providers.SelectedIndex=0;
  Add(new Label(),"PRIVATE NOTES   /   LOCAL",438,168,298,30).ForeColor=mint;
  note=Add(new TextBox{Multiline=true,ScrollBars=ScrollBars.Vertical},"",438,201,298,127);
  Btn("Save copy",438,338,144,()=>Act("save note"));
  Btn("Load latest",590,338,146,()=>{var t=gate.Ticket;gate.Run(Job.Note,t,()=>{var k=vault.Notes().FirstOrDefault();if(k!=null)note.Text=vault.Read(k);else state.Text="No saved notes";},DateTime.MinValue);});
  Add(new Label(),"ACTIVITY   /   SESSION",438,389,298,28).ForeColor=mint;
  history=Add(new ListBox{BorderStyle=BorderStyle.None},"",438,422,298,150);
  tray=new NotifyIcon{Icon=SystemIcons.Application,Text="NAIKA • Double click to restore"};
  tray.DoubleClick+=(o,e)=>{Show();WindowState=FormWindowState.Normal;Activate();};
  Resize+=(o,e)=>{if(WindowState==FormWindowState.Minimized){if(Live&&!agentActive)Mic(false);DropWatch();Hide();}};
  clock=new System.Windows.Forms.Timer{Interval=80};
  clock.Tick+=(o,e)=>{tick++;if(tick%15==0)PollWindow();if(tick%6==0){
   stats.Text="F8 "+(armed?"registered":"unavailable")+"     •     "+Environment.WorkingSet/1048576+" MB     •     "+(gate.Control?"Control allowed":"Control off");
   control.Text=gate.Control?"Revoke control":"Allow control";resume.Enabled=armed&&gate.Stopped;
  }};
  AudioPanel();WatchPanel();gate.Control=vault.Read("control")=="v3";gate.Stop(false);
  var startup=gate.Ticket;
  Shown+=(o,e)=>{if(ShowInTaskbar){bar=new ControlBar(ControlClick);bar.Show();}tray.Visible=ShowInTaskbar;clock.Start();Brake.Watch(StopNow,()=>Post(ControlClick),(ok,hot)=>Post(()=>{armed=ok;if(ok&&!stoppedByUser&&startup==gate.Ticket){gate.Resume();state.Text=hot?"Ready":"Mic shortcut busy • use Mic on";}else if(ok){state.Text="Stopped";}else state.Text="F8 unavailable • close conflict and restart";}));};
  FormClosing+=(o,e)=>{
   if(bar!=null)bar.Dispose();clock.Stop();gate.Stop(false);StopAgent();watchGeneration++;hands.Watched=null;
   voice.Silence();if(Live)EndAudio();whisper.Dispose();
   if(tray.Visible)tray.Visible=false;
  };
  FormClosed+=(o,e)=>{clock.Dispose();tray.Dispose();};
 }
 void SaveKey(){
  int i=providers.SelectedIndex;if(i==0||i==7){key.Clear();state.Text="Local route needs no key";return;}
  if(!gate.Stopped&&key.TextLength>0){vault.Write("api"+i,key.Text.Trim());key.Clear();state.Text="Key saved for "+Router.Names[i];}
 }
 void Toggle(){DropWatch();mini=!mini;AutoScroll=!mini;ClientSize=mini?new Size(426,343):new Size(760,685);TopMost=mini;}
 internal bool BusyForTest {get{return busy;}}
 internal string ReplyForTest {get{return output.Text;}}
 void Post(Action a){try{BeginInvoke(a);}catch(InvalidOperationException){}}
 async void FinishHold(){
  var t=gate.Ticket;
  await Task.Delay(850);while(decoding&&!t.IsCancellationRequested)await Task.Delay(80);
  if(!t.IsCancellationRequested&&voice.Pushing&&!voice.Hold)Mic(false);
 }
 void ToggleMic(){
  if(gate.Stopped||!armed){state.Text="Resume first";return;}
  if(Live){Mic(false);return;}
  if(gate.Control&&!agentActive&&!busy){
   if(mode.SelectedIndex<2)mode.SelectedIndex=Whisper.Available?4:mode.SelectedIndex;
   Mic(true);
   if(Live)OpenAgent("");
  }else Mic(true);
 }
 void WindowsMic(bool on){
  if(on&&!gate.Stopped)try{
   mic.Text="Listening • "+voice.Start(s=>{
    string d;Job j=Planner.Parse(s,out d);
    if(j==Job.Stop){StopNow();return;}
    if(j==Job.Lock){gate.Stop(true);Post(Lock);return;}
    var t=gate.Ticket;Post(()=>{if(!t.IsCancellationRequested&&!gate.Stopped){if(agentActive)AgentLine("text "+Pack(s));else Act(s);}});
   });listen.Text="Mic off";return;
  }catch{on=false;mic.Text="No English recognizer or microphone access";voice.Off();return;}
  voice.Pushing=false;voice.Off();listen.Text="Mic on";mic.Text="Microphone off";listen.Tag=null;
 }
 void StopNow(){
  stoppedByUser=true;StopAgent();
  gate.Stop(false);voice.Silence();
  Post(()=>{if(gate.Stopped){DropWatch();Mic(false);output.Clear();Caption("ఆపివేశాను • Resume");state.Text="Stopped • click Resume to allow new work";}});
 }
 void Lock(){
  gate.Stop(true);StopNow();cmd.Clear();output.Clear();note.Clear();key.Clear();history.Items.Clear();vault.Erase("control");
 }
 void ClearData(){
  if(!Yes("Delete all NAIKA saved notes, keys and permissions permanently?"))return;
  Lock();ear.Bank.Clear();for(int slot=0;slot<Ear.Commands.Length*2;slot++)vault.Erase("phrase"+slot);foreach(var k in vault.Notes())vault.Erase(k);
  for(int i=0;i<Router.Names.Length;i++)vault.Erase("api"+i);
 }
 internal bool ReadyForTest {get{return armed&&!gate.Stopped;}}
 internal void MuteForTest(){sound.Checked=false;}
 public async void Act(string input){
  var request=Planner.Normalize(input).Trim();
  if(request.StartsWith("hey naika ",StringComparison.OrdinalIgnoreCase))request=request.Substring(10).Trim();
  if(request.Equals("agent",StringComparison.OrdinalIgnoreCase)||request.StartsWith("agent ",StringComparison.OrdinalIgnoreCase)){
   OpenAgent(request.Substring(5).Trim());return;
  }
  string data;Job j=Planner.Parse(input,out data);
  if(j==Job.Stop){StopNow();return;}if(j==Job.Lock){Lock();return;}
  if(j==Job.Resume){state.Text="Use the Resume button";return;}
  if(gate.Stopped||busy||string.IsNullOrWhiteSpace(input))return;
  if(agentActive){state.Text="Finish the Agent task first";return;}
  if(j==Job.Unknown&&Conversation.Question(input)&&(!Agent.Multi(input)||input.TrimEnd().EndsWith("?"))){j=Job.Ask;data=Conversation.Clean(input);}
  output.Text="Working…";
  busy=true;var t=gate.Ticket;voice.Silence();state.Text="Planning • "+j;
  try{
   if(j==Job.Unknown||j==Job.Ask){
    var local=Conversation.Answer(j==Job.Ask?data:input);
    if(local!=null){output.Text=local;state.Text="Answered locally";if(sound.Checked&&!Live)voice.Say(local,(int)rate.Value);return;}
   }
   if((j==Job.Find||j==Job.Locate)&&hands.Watched==null){state.Text="Choose Local vision and Watch window first";return;}
   if(j==Job.Input||j==Job.Find||j==Job.Locate){
    try{Agent.Local(input);}catch(FormatException){state.Text="Unsupported input • see Commands";return;}
   }
   if(j==Job.Locate||j==Job.Find||j==Job.Input||j==Job.Unknown||j==Job.Plan||j==Job.Window||j==Job.Type||j==Job.CalcKey||(j!=Job.Ask&&Agent.Multi(input))){
    await RunGoal(input,j==Job.Plan?data:input,t);return;
   }
   int i=providers.SelectedIndex;string m=model.Text;DateTime until=DateTime.MinValue;
   if(j==Job.Editor){
    if(!gate.Control){state.Text="Allow control first";return;}
    data=Desktop.EditorPath();
    if(data==null){state.Text="VS Code missing from standard install folders";return;}
    if(!Yes("Open a new VS Code window?\n"+data)){state.Text="Cancelled";return;}
   }
   if(j==Job.Ask||j==Job.Search){
    if(Planner.Sensitive(data)||data.Length==0)throw new UnauthorizedAccessException();
    if(j==Job.Ask&&i!=0&&i!=7&&vault.Read("api"+i)==""){state.Text="Save a key for "+Router.Names[i]+" first";return;}
    until=DateTime.UtcNow.AddSeconds(45);
    if(!Yes("Send this text for "+j+" to "+(j==Job.Ask?Router.Origins[i]+" / "+m:"Google via default browser")+"?\n\n"+data+"\n\nOne request with rate-limit retries. Approve within 45 seconds. Provider charges may apply. Do not send secrets.")){state.Text="Cancelled";return;}
   }
   state.Text="Working • "+j;string result="";Task<string> task=null;
   gate.Run(j,t,()=>{
    switch(j){
     case Job.Time:result=DateTime.Now.ToString("t");break;
     case Job.Help:result="Say Hey Naika + time, open calculator, open notepad, check screen, open folder, new note, save note. Stop or lock privacy anytime while listening.\r\nTry open vs code, open settings, open file explorer, do TASK, switch browser, next tab, scroll down, maximize, note TEXT, search TERMS, ask QUESTION. ఆపు / ఆగు = stop.";break;
     case Job.Note:if(data.Length>0)note.AppendText(data+Environment.NewLine);note.Focus();result="Note ready";break;
     case Job.Save:vault.SaveNote(note.Text);result="Encrypted copy verified";break;
     case Job.Screen:task=Recovery.Read(()=>hands.Observe(),t,n=>Post(()=>state.Text="Refresh attempt "+n));break;
     case Job.Ask:task=Router.Ask(i,m,vault.Read("api"+i),data,t,new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=false});break;
     default:Desktop.Launch(j,j==Job.Folder?vault.Root:data);task=Desktop.Assess(j,t);break;
    }
   },until);
   state.Text=j==Job.Ask?"Waiting for provider":"Verifying";
   if(task!=null)result=await task;
   t.ThrowIfCancellationRequested();output.Text=string.IsNullOrWhiteSpace(result)?"No answer received. Try another model.":result;state.Text="Ready";
   history.Items.Insert(0,DateTime.Now.ToString("T")+"    "+j);
   if(history.Items.Count>80)history.Items.RemoveAt(80);
   if(sound.Checked&&j!=Job.Help&&j!=Job.Ask&&!gate.Stopped)voice.Say(result,(int)rate.Value);
  }catch(UnauthorizedAccessException){state.Text="Blocked • check control or sensitive text";}
  catch(OperationCanceledException){if(!gate.Stopped)state.Text="Timed out";}
  catch(HttpRequestException){if(!gate.Stopped)state.Text="Check model service or internet connection";}
  catch{if(!gate.Stopped)state.Text="Failed • check device, service or workspace";}
  finally{busy=false;if(!gate.Stopped&&output.Text=="Working…")output.Text=state.Text;if(!gate.Stopped&&state.Text.StartsWith("Planning"))state.Text="Ready";}
 }
}




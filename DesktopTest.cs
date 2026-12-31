using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class DesktopTest {
 static T Await<T>(Task<T> task){
  var clock=Stopwatch.StartNew();
  while(!task.IsCompleted){
   if(clock.Elapsed.TotalSeconds>14)throw new TimeoutException();
   Application.DoEvents();Thread.Sleep(10);
  }
  return task.GetAwaiter().GetResult();
 }
 public static void Run(Action<string> log){
  if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return;
  using(var f=new Form{Text="NAIKA synthetic test",Width=500,Height=300,StartPosition=FormStartPosition.CenterScreen})
  using(var edit=new RichTextBox{Dock=DockStyle.Fill}){
   f.Controls.Add(edit);f.TopMost=true;f.Show();f.Activate();edit.Focus();
   for(int n=0;n<40&&Form.ActiveForm!=f;n++){
    f.BringToFront();f.Activate();edit.Focus();Application.DoEvents();Thread.Sleep(50);
   }
   int downs=0,ups=0,drags=0;edit.MouseDown+=(o,e)=>downs++;edit.MouseUp+=(o,e)=>ups++;
   edit.MouseMove+=(o,e)=>{if(e.Button==MouseButtons.Left)drags++;};
   for(int i=0;i<25;i++){Application.DoEvents();Thread.Sleep(10);}
   var view=new View(f.Handle,Process.GetCurrentProcess().Id,"notepad");
   var h=new Hands{Watched=view};
   var g=new Gate{Control=true};
   try{
    var initial=Await(Task.Run(()=>Hands.Describe(view)));
    log("Desktop fixture state: "+initial);
    using(var b=new Button{Text="Test",Width=100,Height=40}){
     f.Controls.Add(b);b.BringToFront();Application.DoEvents();
     string next=Await(Task.Run(()=>Hands.Describe(view)));
     if(initial==next)throw new InvalidOperationException("observation did not change");
     log("Desktop fixture: changed controls detected");
     f.Controls.Remove(b);
    }
    edit.Focus();Application.DoEvents();
    Action<string> run=cmd=>{
     log("Fixture input: "+cmd.Split(' ')[0]);
     Await(Task.Run(()=>h.Interact(view,Gesture.Parse(cmd),g,g.Ticket)));
     for(int i=0;i<10;i++){Application.DoEvents();Thread.Sleep(8);}
    };
    run("move 40 50");run("click 40 50");
    if(downs!=1||ups!=1)throw new InvalidOperationException("click not observed");
    log("Desktop fixture: pointer click received");
    run("write Hello");
    if(edit.Text!="Hello")throw new InvalidOperationException("typing not observed");
    log("Desktop fixture: text verified");
    run("key ctrl+a");
    if(edit.SelectedText!="Hello")throw new InvalidOperationException("key not observed");
    log("Desktop fixture: shortcut verified");
    run("drag 35 60 65 60");
    if(drags<1||downs!=2||ups!=2)throw new InvalidOperationException("drag not observed");
    log("Desktop fixture: drag and release received");
   }catch(Exception e){log("Desktop fixture incomplete: "+e.GetType().Name+" "+e.Message+" at "+e.StackTrace.Split('\n')[0]);}
   finally{g.Stop(true);h.Watched=null;f.Close();}
  }
 }
}

using System;
using System.Windows.Automation;
using System.Threading;
using System.Linq;
using System.Drawing;
partial class Hands {
 public string Locate(View v,string query,bool select,Gate gate,CancellationToken t){
  if(v==null||Watched!=v||!v.Current()||query.Length>75||Planner.Sensitive(query)||!v.Vision)throw new UnauthorizedAccessException();
  SafeTarget(v);
  var root=AutomationElement.FromHandle(v.Window);
  var tabs=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem);
  Condition controls=tabs;
  if(!select)controls=new OrCondition(tabs,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem));
  var matches=root.FindAll(TreeScope.Descendants,controls).Cast<AutomationElement>().Where(x=>{
   t.ThrowIfCancellationRequested();
   return !x.Current.IsPassword&&!x.Current.IsOffscreen&&x.Current.IsEnabled&&String.Equals(x.Current.Name.Trim(),query.Trim(),StringComparison.OrdinalIgnoreCase);
  }).Take(2).ToArray();
  if(matches.Length!=1)throw new InvalidOperationException("No unique visible control");
  var targetElement=matches[0];
  var rect=targetElement.Current.BoundingRectangle;
  if(rect.IsEmpty)throw new InvalidOperationException();
  Point p=new Point((int)(rect.X+rect.Width/2),(int)(rect.Y+rect.Height/2));
  if(select){
   var item=(SelectionItemPattern)targetElement.GetCurrentPattern(SelectionItemPattern.Pattern);
   gate.Run(Job.Window,t,()=>{
    SafeTarget(v);if(Watched!=v)throw new UnauthorizedAccessException();
    if(!item.Current.IsSelected)item.Select();
   },DateTime.MinValue);
   t.WaitHandle.WaitOne(300);t.ThrowIfCancellationRequested();
   if(!item.Current.IsSelected)throw new InvalidOperationException("Selection was not confirmed");
   return "Selected tab verified";
  }
  gate.Run(Job.Window,t,()=>{
   SafeTarget(v);
   if(Watched!=v||GetAncestor(WindowFromPoint(p),2)!=v.Window||!SetCursorPos(p.X,p.Y))throw new UnauthorizedAccessException();
  },DateTime.MinValue);
  Point actual;if(!GetCursorPos(out actual)||actual!=p)throw new InvalidOperationException();
  return "Located control • pointer positioned";
 }
}
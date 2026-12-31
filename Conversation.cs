using System;
using System.Text.RegularExpressions;

static class Conversation {
 public static string Clean(string s){
  s=Planner.Normalize(s);
  return s.StartsWith("hey naika ",StringComparison.OrdinalIgnoreCase)?s.Substring(10).Trim():s;
 }
 public static string Answer(string input){
  string s=Regex.Replace(Clean(input).ToLowerInvariant(),@"[\s,.!?।]+"," ").Trim();
  switch(s){
   case "hi":case "hello":case "hi naika":case "హలో":case "నమస్తే":case "namaste":
    return "నమస్తే! How can I help? Ask a question or say “Notepad open cheyyi”.";
   case "how are you":case "ela unnav":case "ela unnava":case "ఎలా ఉన్నావు":
    return "నేను బాగున్నాను. మీకు ఏం సహాయం కావాలి?";
   case "who are you":case "what is your name":case "nee peru enti":case "నీ పేరు ఏంటి":case "నువ్వు ఎవరు":
    return "నేను NAIKA, మీ Windows assistant. I can answer questions and run supported desktop commands.";
   case "what can you do":case "em cheyagalavu":case "ఏం చేయగలవు":
    return "Try “time”, “open settings”, or “open calculator then press 7+5=”. Use “do” for a model plan. Press F8 to stop.";
   case "today date":case "what is the date":case "date cheppu":case "ఈరోజు తేదీ ఎంత":case "today's date":
    return DateTime.Now.ToString("dddd, dd MMMM yyyy");
   case "thanks":case "thank you":case "ధన్యవాదాలు":return "You’re welcome!";
  }
  return null;
 }
 public static bool Question(string input){
  string s=Clean(input);
  return s.EndsWith("?")||Regex.IsMatch(s,@"(?i)^(what|why|where|who|which|how|when|explain|describe|tell me|can you explain|ఏమిటి|ఎలా|ఎందుకు|ఎప్పుడు|ఎవరు|ఏంటి|enti|ela|enduku|evaru)(?:\s|$)|\s(అంటే ఏమిటి|చెప్పు|చెప్పండి|ఏంటి|ఎలా|ఎందుకు|enti|enduku|cheppu|chepu|evaru)[. !।]*$");
 }
}

using System.Collections.Generic;
using Godot;

namespace gpnt.scripts.debug {
    public class Logger {
        public record LogEntry(string Type, string Message, Color Color);
        
        public List<LogEntry> Queue = [];
        
        public void Log(string message) {
            if (Console.Instance == null) Queue.Add(new LogEntry("INFO", message, Colors.CornflowerBlue));
            string log = Console.Instance?.Write("INFO", message, Colors.CornflowerBlue);
            
            GD.Print(log ?? message);
        }

        public void Error(string message) {
            if (Console.Instance == null) Queue.Add(new LogEntry("ERR", message, Colors.IndianRed));
            string log = Console.Instance?.Write("ERR", message, Colors.IndianRed);
            
            GD.PrintErr(log ?? message);
        }
    }
}

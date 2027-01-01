using System.Collections.Generic;
using Godot;

namespace gpnt.scripts.debug {
    public class Logger {
        public enum LogType {
            Info,
            Error,
            Rpc,
            RpcIn,
            RpcOut
        }

        public record LogEntry(LogType Type, string Message, LogType? SubType = null);
        
        public static (string Name, Color Color) GetLogStyle(LogType type) {
            return type switch {
                LogType.Info => ("INFO", Colors.CornflowerBlue),
                LogType.Error => ("ERR", Colors.IndianRed),
                LogType.Rpc => ("RPC", Colors.MediumSeaGreen),
                LogType.RpcIn => ("<<", Colors.Goldenrod),
                LogType.RpcOut => (">>", Colors.DarkGray),
                _ => ("", Colors.White)
            };
        }
        
        public List<LogEntry> Queue = [];
        
        public void Write(LogType type, string message, LogType? subType = null) {
            if (Console.Instance == null) {
                Queue.Add(new LogEntry(type, message, subType));
            }

            string log = Console.Instance?.Write(type, message, subType);

            if (type == LogType.Error) GD.PrintErr(log ?? message);
            else GD.Print(log ?? message);
        }
        
        public void Log(string message) => Write(LogType.Info, message);

        public void Error(string message) => Write(LogType.Error, message);

        public void Rpc(string message, bool dir = true) => Write(LogType.Rpc, message, dir ? LogType.RpcIn : LogType.RpcOut);
    }
}

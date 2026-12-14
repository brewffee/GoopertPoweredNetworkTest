using Godot;

namespace gpnt.scripts.debug {
    public static class Logger {
        public static void Log(string message) {
            string log = Console.Instance?.Write("INFO", message, Colors.CornflowerBlue);
            GD.Print(log);
        }

        public static void Error(string message) {
            string log = Console.Instance?.Write("ERR", message, Colors.IndianRed);
            GD.PrintErr(log);
        }
    }
}

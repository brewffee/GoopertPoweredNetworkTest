using Godot;

namespace gpnt.scripts.debug {
    public static class Logger {
        public static void Log(string message) {
            GD.Print(message);
            Console.Instance?.Write($"[INFO]: {message}");
        }

        public static void Error(string message) {
            GD.PrintErr(message);
            Console.Instance?.Write($"[ERR]: {message}");
        }
    }
}
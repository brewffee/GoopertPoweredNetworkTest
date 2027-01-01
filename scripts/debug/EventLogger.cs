using System.Linq;
using Godot;

namespace gpnt.scripts.debug {
    public static class EventLogger {
        public static void SendRpcId(this Node node, long peerId, StringName method, params Variant[] args) {
            string arguments = string.Join(", ", args.Select(arg => arg.ToString()));
            
            Gpnt.Logger.Rpc($"{method} → peer {peerId} ({arguments})", false);
            node.RpcId(peerId, method, args);
        }
                
        public static void SendRpc(this Node node, StringName method, params Variant[] args) {
            string arguments = string.Join(", ", args.Select(arg => arg.ToString()));

            Gpnt.Logger.Rpc($"{method} ({arguments})", false);
            node.Rpc(method, args);
        }
        
        public static void LogRpcReceived(this Node node, StringName method, params Variant[] args) {
            long sender = node.Multiplayer.GetRemoteSenderId();
            string arguments = string.Join(", ", args.Select(arg => arg.ToString()));

            Gpnt.Logger.Rpc($"{method} <{(sender == 0 ? "local" : sender)}> {arguments}");
        }
    }
}

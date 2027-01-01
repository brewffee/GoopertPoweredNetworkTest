using System.Collections.Generic;
using System.Linq;
using Godot;

namespace gpnt.scripts.debug {
    public static class EventLogger {
        public static void SendRpcId(this Node node, long peerId, StringName method, params Variant[] args) {
            #if DEBUG
            string arguments = string.Join(", ", args.Select(arg => arg.ToString()));
            Gpnt.Logger.Rpc($"<{peerId}> {method} ({arguments})", false);
            string username = Gpnt.PlayerManager.Players.GetValueOrDefault(peerId)?.Username ?? "Unknown";
            Gpnt.Logger.Rpc($"\t\t{username}", false);
            #endif
            
            node.RpcId(peerId, method, args);
        }


        public static void SendRpc(this Node node, StringName method, params Variant[] args) {
            #if DEBUG
            string arguments = string.Join(", ", args.Select(arg => arg.ToString()));
            string players = string.Join(", ", Gpnt.PlayerManager.Players.Values.Select(player => player.Username));            
            string peers = string.Join(", ", node.Multiplayer.GetPeers());
            Gpnt.Logger.Rpc($"{method} ({arguments})", false);
            Gpnt.Logger.Rpc($"\t\t{players}", false);
            if (node.Multiplayer.GetPeers().Length > 0) Gpnt.Logger.Rpc($"\t\t{peers}", false);
            #endif
            
            node.Rpc(method, args);
        }
        
        public static void LogRpcReceived(this Node node, StringName method, params Variant[] args) {
            #if DEBUG
            long sender = node.Multiplayer.GetRemoteSenderId();
            string arguments = string.Join(", ", args.Select(arg => arg.ToString()));
            #endif
            
            Gpnt.Logger.Rpc($"<{(sender == 0 ? "local" : sender)}>{method}  ({arguments})");
        }
    }
}

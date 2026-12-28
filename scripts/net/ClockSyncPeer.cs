namespace gpnt.scripts.net {
    public class ClockSyncPeer {
        public int SamplesReceived;
        public int PendingSampleId;
        public long HostTimestampUsec;
        public long NextRequestUsec;

        public long BestOffsetUsec;
        public long BestRttUsec = long.MaxValue;

        public bool Pending;
        public bool Synchronized;
    }
}

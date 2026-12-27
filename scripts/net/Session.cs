namespace gpnt.scripts.net {
    public enum Session {
        None = 0,               // offline/no lobby
        Lobby = 1,
        Loading = 2,            // loading game instance
        WaitingForPlayers = 3,  // waiting for other players to load
        Synchronizing = 4,      // synchronizing clocks
        Starting = 5,           // scheduling game start, countdown
        InProgress = 6,         // game active
        Ended = 7               // results 
        // todo: lobby loading might be needed??? tests first
    }
}

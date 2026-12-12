namespace gpnt.scripts.net {
    
    // mm, lobby, scene load, players load, ??????
    // clock sync, starting, running, result screen
    public enum Session {
        None = 0,
        Lobby = 1,
        Loading = 2,
        WaitingForPlayers = 3,
        Synchronizing = 4,
        Starting = 5,
        InProgress = 6,
        Ended = 7
    }
}

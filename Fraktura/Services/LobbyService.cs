using System.Security.Cryptography;
using Fraktura.Engine;
using Fraktura.Enums;
using Fraktura.Models.Lobby;

namespace Fraktura.Services;

public sealed class LobbyService(CatalogService catalog)
{
    private readonly Dictionary<string, GameRoom> _rooms = [];
    private readonly Dictionary<string, RoomPlayer> _queue = [];
    private readonly Dictionary<string, GameRoom> _roomByToken = [];
    private readonly Dictionary<string, int> _activeConnections = [];
    private readonly Lock _lock = new();

    private static readonly TimeSpan WaitTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan RoomTtl = TimeSpan.FromHours(6);
    private static readonly TimeSpan ReconnectTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan BattleAnimationDelay = TimeSpan.FromMilliseconds(4000);
    private static readonly TimeSpan BattleExitCollapseDelay = TimeSpan.FromMilliseconds(550);

    public event Action? OnStateChanged;

    public void RegisterConnection(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        bool changed = false;
        string? roomIdToMonitor = null;
        int pauseVersionToMonitor = 0;
        TimeSpan monitorDelay = TimeSpan.Zero;

        lock (_lock)
        {
            _activeConnections[token] = _activeConnections.GetValueOrDefault(token) + 1;

            if (_roomByToken.TryGetValue(token, out var room) && room.Game is { State.IsFinished: false })
            {
                var player = room.Players.FirstOrDefault(p => p.Token == token);
                if (player is not null && player.DisconnectedAtUtc is not null && !player.LeftToLobby)
                {
                    player.DisconnectedAtUtc = null;
                    player.Touched = DateTime.UtcNow;
                    TryResumeRoomUnsafe(room, player.Name, out roomIdToMonitor, out pauseVersionToMonitor, out monitorDelay);
                    changed = true;
                }
            }
        }

        if (changed)
            Notify();

        if (roomIdToMonitor is not null)
            _ = MonitorPauseTimeoutAsync(roomIdToMonitor, pauseVersionToMonitor, monitorDelay);
    }

    public void UnregisterConnection(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        bool changed = false;
        string? roomIdToMonitor = null;
        int pauseVersionToMonitor = 0;

        lock (_lock)
        {
            int remaining = _activeConnections.GetValueOrDefault(token) - 1;
            if (remaining > 0)
            {
                _activeConnections[token] = remaining;
                return;
            }

            _activeConnections.Remove(token);

            if (_queue.Remove(token))
            {
                changed = true;
            }

            if (_roomByToken.TryGetValue(token, out var room) && room.Game is { State.IsFinished: false })
            {
                var player = room.Players.FirstOrDefault(p => p.Token == token);
                if (player is not null)
                {
                    player.DisconnectedAtUtc ??= DateTime.UtcNow;
                    EnsurePauseStartedUnsafe(room, player.Name, out roomIdToMonitor, out pauseVersionToMonitor);
                    changed = true;
                }
            }
        }

        if (changed)
            Notify();

        if (roomIdToMonitor is not null)
            _ = MonitorPauseTimeoutAsync(roomIdToMonitor, pauseVersionToMonitor, ReconnectTimeout);
    }

    public LobbySnapshot GetView(string token)
    {
        lock (_lock)
        {
            CleanupUnsafe();

            if (_queue.TryGetValue(token, out var queuedPlayer))
            {
                queuedPlayer.Touched = DateTime.UtcNow;
            }

            if (!_roomByToken.TryGetValue(token, out var room))
            {
                return new LobbySnapshot
                {
                    Status = _queue.ContainsKey(token) ? LobbyStatus.Queue : LobbyStatus.Lobby
                };
            }

            room.Touched = DateTime.UtcNow;
            int seat = room.Players.FindIndex(p => p.Token == token);
            var me = seat >= 0 ? room.Players[seat] : null;
            var opponent = room.Players.FirstOrDefault(p => p.Token != token);

            if (room.Game is { State.IsFinished: false } && me is { LeftToLobby: true })
            {
                return new LobbySnapshot
                {
                    Status = LobbyStatus.Lobby,
                    RoomId = room.Id,
                    Seat = seat,
                    Names = room.Players.Select(p => p.Name).ToArray(),
                    Version = room.Version,
                    CanRejoinMatch = true,
                    PauseDeadlineUtc = room.PauseDeadlineUtc,
                    RejoinOpponentName = opponent?.Name ?? "Soupeř"
                };
            }

            var missingPlayer = room.Players.FirstOrDefault(p => p.IsUnavailable);

            return new LobbySnapshot
            {
                Status = room.Game is not null ? LobbyStatus.InGame : LobbyStatus.PrivateWaiting,
                RoomId = room.Id,
                Seat = seat,
                Names = room.Players.Select(p => p.Name).ToArray(),
                Version = room.Version,
                Engine = room.Game,
                IsPaused = room.IsPaused,
                PauseDeadlineUtc = room.PauseDeadlineUtc,
                DisconnectedPlayerName = missingPlayer?.Name
            };
        }
    }

    public (string? Error, LobbySnapshot View) FindMatch(string token, string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 24)
            return ("Zadej jméno o délce 1 až 24 znaků.", GetView(token));

        lock (_lock)
        {
            CleanupUnsafe();
            if (_roomByToken.TryGetValue(token, out var existing))
            {
                var me = existing.Players.FirstOrDefault(p => p.Token == token);
                if (existing.Game is { State.IsFinished: false } && me is { LeftToLobby: true })
                    return ("Máš pozastavený zápas. Vrať se do něj nebo ho nejdříve vzdej.", GetView(token));

                return (null, GetView(token));
            }

            var player = new RoomPlayer { Token = token, Name = name, Touched = DateTime.UtcNow };
            var opponent = _queue.Values.FirstOrDefault(c => c.Token != token);

            if (opponent is not null)
            {
                CreateRoomUnsafe(opponent, player);
            }
            else
            {
                _queue[token] = player;
            }
        }

        Notify();
        return (null, GetView(token));
    }

    public (string? Error, LobbySnapshot View) CreatePrivateMatch(string token, string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 24)
            return ("Zadej jméno o délce 1 až 24 znaků.", GetView(token));

        lock (_lock)
        {
            CleanupUnsafe();
            if (_roomByToken.TryGetValue(token, out var existing))
            {
                var me = existing.Players.FirstOrDefault(p => p.Token == token);
                if (existing.Game is { State.IsFinished: false } && me is { LeftToLobby: true })
                    return ("Máš pozastavený zápas. Vrať se do něj nebo ho nejdříve vzdej.", GetView(token));

                return (null, GetView(token));
            }

            var player = new RoomPlayer { Token = token, Name = name, Touched = DateTime.UtcNow };
            CreateRoomUnsafe(player, second: null);
        }

        Notify();
        return (null, GetView(token));
    }

    public (string? Error, LobbySnapshot View) JoinPrivateMatch(string token, string name, string? roomId)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 24)
            return ("Zadej jméno o délce 1 až 24 znaků.", GetView(token));

        string? roomIdToMonitor = null;
        int pauseVersionToMonitor = 0;

        lock (_lock)
        {
            CleanupUnsafe();
            if (_roomByToken.TryGetValue(token, out var current))
            {
                if (current.Id != roomId)
                    return ("Nejdřív opusť nebo vzdej aktuální zápas.", GetView(token));
                return (null, GetView(token));
            }

            if (string.IsNullOrWhiteSpace(roomId) || !_rooms.TryGetValue(roomId, out var invited) || invited.Game is not null)
            {
                return ("Pozvánka není dostupná nebo je zápas už obsazený.", GetView(token));
            }

            var player = new RoomPlayer { Token = token, Name = name, Touched = DateTime.UtcNow };
            invited.Game = new GameEngine(catalog);
            invited.Players.Add(player);
            invited.Version++;
            invited.Touched = DateTime.UtcNow;
            _queue.Remove(token);
            _roomByToken[token] = invited;

            var host = invited.Players[0];
            if (_activeConnections.GetValueOrDefault(host.Token) <= 0)
            {
                host.DisconnectedAtUtc ??= DateTime.UtcNow;
                EnsurePauseStartedUnsafe(invited, host.Name, out roomIdToMonitor, out pauseVersionToMonitor);
            }
        }

        Notify();

        if (roomIdToMonitor is not null)
            _ = MonitorPauseTimeoutAsync(roomIdToMonitor, pauseVersionToMonitor, ReconnectTimeout);

        return (null, GetView(token));
    }

    public LobbySnapshot Leave(string token)
    {
        string? roomIdToMonitor = null;
        int pauseVersionToMonitor = 0;

        lock (_lock)
        {
            _queue.Remove(token);

            if (_roomByToken.TryGetValue(token, out var current))
            {
                if (current.Game is null)
                {
                    RemoveRoomUnsafe(current);
                }
                else if (current.Game.State.IsFinished)
                {
                    _roomByToken.Remove(token);
                    if (!current.Players.Any(p => _roomByToken.ContainsKey(p.Token)))
                    {
                        _rooms.Remove(current.Id);
                    }
                }
                else
                {
                    var player = current.Players.FirstOrDefault(p => p.Token == token);
                    if (player is not null)
                    {
                        player.LeftToLobby = true;
                        player.DisconnectedAtUtc ??= DateTime.UtcNow;
                        EnsurePauseStartedUnsafe(current, player.Name, out roomIdToMonitor, out pauseVersionToMonitor);
                    }
                }
            }
        }

        Notify();

        if (roomIdToMonitor is not null)
            _ = MonitorPauseTimeoutAsync(roomIdToMonitor, pauseVersionToMonitor, ReconnectTimeout);

        return GetView(token);
    }

    public (string? Error, LobbySnapshot View) RejoinMatch(string token)
    {
        string? roomIdToMonitor = null;
        int pauseVersionToMonitor = 0;
        TimeSpan monitorDelay = TimeSpan.Zero;

        lock (_lock)
        {
            CleanupUnsafe();

            if (!_roomByToken.TryGetValue(token, out var room) || room.Game is null || room.Game.State.IsFinished)
                return ("Pozastavený zápas už vypršel nebo byl ukončen.", GetView(token));

            var player = room.Players.FirstOrDefault(p => p.Token == token);
            if (player is null)
                return ("V tomto zápase nemáš místo.", GetView(token));

            player.LeftToLobby = false;
            player.DisconnectedAtUtc = null;
            player.Touched = DateTime.UtcNow;

            TryResumeRoomUnsafe(room, player.Name, out roomIdToMonitor, out pauseVersionToMonitor, out monitorDelay);
        }

        Notify();

        if (roomIdToMonitor is not null)
            _ = MonitorPauseTimeoutAsync(roomIdToMonitor, pauseVersionToMonitor, monitorDelay);

        return (null, GetView(token));
    }

    public LobbySnapshot ForfeitMatch(string token)
    {
        lock (_lock)
        {
            _queue.Remove(token);

            if (_roomByToken.TryGetValue(token, out var room))
            {
                if (room.Game is { State.IsFinished: false })
                {
                    int seat = room.Players.FindIndex(p => p.Token == token);
                    string playerName = seat >= 0 ? room.Players[seat].Name : $"Hráč {seat + 1}";

                    room.PauseVersion++;
                    room.PauseDeadlineUtc = null;
                    room.Game.FinishByForfeit(seat, playerName, explicitForfeit: true);
                    room.Version++;
                    room.Touched = DateTime.UtcNow;
                }

                _roomByToken.Remove(token);

                if (room.Game is null || !room.Players.Any(p => _roomByToken.ContainsKey(p.Token)))
                {
                    RemoveRoomUnsafe(room);
                }
            }
        }

        Notify();
        return GetView(token);
    }

    public string? PerformGameAction(
        string token,
        TurnActionType actionType,
        string? id = null,
        EraType era = EraType.Past,
        string? unitId = null,
        string? sacrificeUnitId = null,
        string? targetUnitId = null)
    {
        string? error;
        string? roomIdToSchedule = null;
        int scheduledRound = 0;
        bool scheduleFullSequence = false;
        bool scheduleExitCompletion = false;

        lock (_lock)
        {
            if (!_roomByToken.TryGetValue(token, out var current) || current.Game is null)
                return "Zápas už není dostupný.";

            if (current.IsPaused)
                return "Hra je pozastavena – čeká se na návrat soupeře.";

            var phaseBefore = current.Game.BattlePhase;
            int seat = current.Players.FindIndex(p => p.Token == token);
            error = current.Game.ApplyAction(seat, actionType, id, era, unitId, sacrificeUnitId, targetUnitId);

            if (error is null)
            {
                current.Version++;
                current.Touched = DateTime.UtcNow;

                var phaseAfter = current.Game.BattlePhase;
                if (phaseBefore == BattlePhase.None && phaseAfter == BattlePhase.Animating)
                {
                    roomIdToSchedule = current.Id;
                    scheduledRound = current.Game.State.Round;
                    scheduleFullSequence = true;
                }
                else if (phaseBefore == BattlePhase.Animating && phaseAfter == BattlePhase.Exiting)
                {
                    roomIdToSchedule = current.Id;
                    scheduledRound = current.Game.State.Round;
                    scheduleExitCompletion = true;
                }
            }
        }

        Notify();

        if (roomIdToSchedule is not null)
        {
            if (scheduleFullSequence)
                _ = RunBattleSequenceAsync(roomIdToSchedule, scheduledRound);
            else if (scheduleExitCompletion)
                _ = CompleteBattleExitAfterDelayAsync(roomIdToSchedule, scheduledRound);
        }

        return error;
    }

    private void EnsurePauseStartedUnsafe(
        GameRoom room,
        string disconnectedPlayerName,
        out string? roomIdToMonitor,
        out int pauseVersionToMonitor)
    {
        roomIdToMonitor = null;
        pauseVersionToMonitor = 0;

        if (room.Game is null || room.Game.State.IsFinished)
            return;

        if (room.PauseDeadlineUtc is null)
        {
            room.PauseVersion++;
            room.PauseDeadlineUtc = DateTime.UtcNow + ReconnectTimeout;
            room.Version++;
            room.Touched = DateTime.UtcNow;
            room.Game.RecordPause(disconnectedPlayerName, (int)ReconnectTimeout.TotalSeconds);

            roomIdToMonitor = room.Id;
            pauseVersionToMonitor = room.PauseVersion;
        }
    }

    private void TryResumeRoomUnsafe(
        GameRoom room,
        string resumedPlayerName,
        out string? roomIdToMonitor,
        out int pauseVersionToMonitor,
        out TimeSpan monitorDelay)
    {
        roomIdToMonitor = null;
        pauseVersionToMonitor = 0;
        monitorDelay = TimeSpan.Zero;

        if (room.Game is null || room.Game.State.IsFinished)
            return;

        var stillMissing = room.Players.FirstOrDefault(p => p.IsUnavailable);
        if (stillMissing is null)
        {
            room.PauseVersion++;
            room.PauseDeadlineUtc = null;
            room.Version++;
            room.Touched = DateTime.UtcNow;
            room.Game.RecordResume(resumedPlayerName);
        }
        else
        {
            var newDeadline = (stillMissing.DisconnectedAtUtc ?? DateTime.UtcNow) + ReconnectTimeout;
            var remaining = newDeadline - DateTime.UtcNow;
            if (remaining < TimeSpan.FromSeconds(1))
                remaining = TimeSpan.FromSeconds(1);

            room.PauseVersion++;
            room.PauseDeadlineUtc = DateTime.UtcNow + remaining;
            room.Version++;
            room.Touched = DateTime.UtcNow;

            roomIdToMonitor = room.Id;
            pauseVersionToMonitor = room.PauseVersion;
            monitorDelay = remaining;
        }
    }

    private async Task MonitorPauseTimeoutAsync(string roomId, int expectedPauseVersion, TimeSpan delay)
    {
        try
        {
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay);

            bool changed = false;

            lock (_lock)
            {
                if (!_rooms.TryGetValue(roomId, out var room) || room.Game is null || room.Game.State.IsFinished)
                    return;

                if (room.PauseVersion != expectedPauseVersion || !room.IsPaused)
                    return;

                var availablePlayers = room.Players.Where(p => !p.IsUnavailable).ToList();
                if (availablePlayers.Count == 0)
                {
                    RemoveRoomUnsafe(room);
                    changed = true;
                }
                else
                {
                    int disconnectedSeat = room.Players.FindIndex(p => p.IsUnavailable);
                    if (disconnectedSeat >= 0)
                    {
                        var missing = room.Players[disconnectedSeat];
                        room.PauseVersion++;
                        room.PauseDeadlineUtc = null;
                        room.Game.FinishByForfeit(disconnectedSeat, missing.Name, explicitForfeit: false);
                        room.Version++;
                        room.Touched = DateTime.UtcNow;

                        if (missing.LeftToLobby)
                        {
                            _roomByToken.Remove(missing.Token);
                        }

                        changed = true;
                    }
                }
            }

            if (changed)
                Notify();
        }
        catch
        {
            // Zabránění neošetřené výjimce v background tasku
        }
    }

    private async Task RunBattleSequenceAsync(string roomId, int round)
    {
        try
        {
            await Task.Delay(BattleAnimationDelay);

            bool transitionedToExit = false;
            lock (_lock)
            {
                if (_rooms.TryGetValue(roomId, out var room) && room.Game is not null)
                {
                    if (room.Game.BeginBattleExit(round))
                    {
                        room.Version++;
                        room.Touched = DateTime.UtcNow;
                        transitionedToExit = true;
                    }
                }
            }

            if (!transitionedToExit)
                return;

            Notify();
            await CompleteBattleExitAfterDelayAsync(roomId, round);
        }
        catch
        {
            // Zabránění neošetřené výjimce v background tasku
        }
    }

    private async Task CompleteBattleExitAfterDelayAsync(string roomId, int round)
    {
        try
        {
            await Task.Delay(BattleExitCollapseDelay);

            bool completed = false;
            lock (_lock)
            {
                if (_rooms.TryGetValue(roomId, out var room) && room.Game is not null)
                {
                    if (room.Game.CompleteBattleExit(round))
                    {
                        room.Version++;
                        room.Touched = DateTime.UtcNow;
                        completed = true;
                    }
                }
            }

            if (completed)
            {
                Notify();
            }
        }
        catch
        {
            // Zabránění neošetřené výjimce v background tasku
        }
    }

    private GameRoom CreateRoomUnsafe(RoomPlayer first, RoomPlayer? second)
    {
        string id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
        var players = second is not null ? new List<RoomPlayer> { first, second } : [first];
        var room = new GameRoom
        {
            Id = id,
            Players = players,
            Version = 0,
            Touched = DateTime.UtcNow,
            Game = second is not null ? new GameEngine(catalog) : null
        };

        _rooms[id] = room;
        foreach (var p in players)
        {
            _queue.Remove(p.Token);
            _roomByToken[p.Token] = room;
        }

        return room;
    }

    private void RemoveRoomUnsafe(GameRoom room)
    {
        room.PauseVersion++;
        room.PauseDeadlineUtc = null;
        _rooms.Remove(room.Id);
        foreach (var p in room.Players)
        {
            if (_roomByToken.TryGetValue(p.Token, out var mapped) && mapped.Id == room.Id)
            {
                _roomByToken.Remove(p.Token);
            }
        }
    }

    private void CleanupUnsafe()
    {
        var now = DateTime.UtcNow;
        foreach (var (token, player) in _queue.ToList())
        {
            if (now - player.Touched > WaitTtl)
                _queue.Remove(token);
        }

        foreach (var (_, room) in _rooms.ToList())
        {
            if (now - room.Touched <= RoomTtl)
                continue;

            RemoveRoomUnsafe(room);
        }
    }

    private void Notify() => OnStateChanged?.Invoke();
}
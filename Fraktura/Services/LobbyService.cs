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
    private readonly Lock _lock = new();

    private static readonly TimeSpan WaitTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan RoomTtl = TimeSpan.FromHours(6);
    private static readonly TimeSpan BattleAnimationDelay = TimeSpan.FromMilliseconds(4000);
    private static readonly TimeSpan BattleExitCollapseDelay = TimeSpan.FromMilliseconds(550);

    public event Action? OnStateChanged;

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

            return new LobbySnapshot
            {
                Status = room.Game is not null ? LobbyStatus.InGame : LobbyStatus.PrivateWaiting,
                RoomId = room.Id,
                Seat = seat,
                Names = room.Players.Select(p => p.Name).ToArray(),
                Version = room.Version,
                Engine = room.Game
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
            if (_roomByToken.ContainsKey(token))
                return (null, GetView(token));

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
            if (_roomByToken.ContainsKey(token))
                return (null, GetView(token));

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

        lock (_lock)
        {
            CleanupUnsafe();
            if (_roomByToken.TryGetValue(token, out var current))
            {
                if (current.Id != roomId)
                    return ("Nejdřív opusť aktuální zápas.", GetView(token));
                return (null, GetView(token));
            }

            if (string.IsNullOrWhiteSpace(roomId) || !_rooms.TryGetValue(roomId, out var invited) || invited.Game is not null)
            {
                return ("Pozvánka není dostupná nebo je zápas už obsazený.", GetView(token));
            }

            var player = new RoomPlayer { Token = token, Name = name, Touched = DateTime.UtcNow };
            invited.Game = new GameEngine(catalog);
            invited.Players.Add(player);
            invited.Touched = DateTime.UtcNow;
            _queue.Remove(token);
            _roomByToken[token] = invited;
        }

        Notify();
        return (null, GetView(token));
    }

    public LobbySnapshot Leave(string token)
    {
        lock (_lock)
        {
            _queue.Remove(token);
            if (_roomByToken.TryGetValue(token, out var current))
            {
                _rooms.Remove(current.Id);
                foreach (var p in current.Players)
                {
                    _roomByToken.Remove(p.Token);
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

    private void CleanupUnsafe()
    {
        var now = DateTime.UtcNow;
        foreach (var (token, player) in _queue.ToList())
        {
            if (now - player.Touched > WaitTtl)
                _queue.Remove(token);
        }

        foreach (var (id, room) in _rooms.ToList())
        {
            if (now - room.Touched <= RoomTtl)
                continue;

            _rooms.Remove(id);
            foreach (var p in room.Players)
            {
                _roomByToken.Remove(p.Token);
            }
        }
    }

    private void Notify() => OnStateChanged?.Invoke();
}
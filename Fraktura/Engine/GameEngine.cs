using Fraktura.Enums;
using Fraktura.Extensions;
using Fraktura.Models.Board;
using Fraktura.Models.Cards;
using Fraktura.Models.Match;

namespace Fraktura.Engine;

public sealed class GameEngine
{
    private readonly CatalogService _catalog;
    private MatchState? _turnStart;
    private readonly Dictionary<string, EraType> _phantomEras = [];

    public MatchState State { get; private set; } = new();
    public BattleReport? PendingBattle { get; private set; }
    public BattlePhase BattlePhase { get; private set; } = BattlePhase.None;
    public bool IsBattleInProgress => BattlePhase != BattlePhase.None;
    public List<TurnActionRecord> TurnActions { get; private set; } = [];
    public List<CasualtyRecord>[] LastRoundCasualties { get; private set; } = [[], []];
    public string LastMessage { get; private set; } = "Přetáhni kartu z ruky na své bojiště v povoleném období.";

    public GameEngine(CatalogService catalog)
    {
        _catalog = catalog;
        Reset();
    }

    public static int OpponentOf(int playerIndex) => 1 - playerIndex;

    public PlayerState ActivePlayer => State.Players[State.ActivePlayerIndex];

    public List<UnitManifestation> GetUnitsInEra(int playerIndex, EraType era) =>
        State.Players[playerIndex].Units.Where(u => u.Era == era).ToList();

    public void Reset()
    {
        TurnActions.Clear();
        _turnStart = null;
        _phantomEras.Clear();
        PendingBattle = null;
        BattlePhase = BattlePhase.None;
        LastRoundCasualties = [[], []];

        string matchId = "m" + Guid.NewGuid().ToString("N")[..7];
        State = new MatchState
        {
            MatchId = matchId,
            Round = 1,
            ActivePlayerIndex = 0,
            Energy = 3,
            MaxEnergy = 3,
            Players = [new PlayerState(), new PlayerState()],
            Log = [],
            IsFinished = false
        };

        for (int owner = 0; owner < 2; owner++)
        {
            var player = State.Players[owner];
            player.Deck = _catalog.CreateShuffledDeck(matchId, owner);
            for (int i = 0; i < 4; i++)
            {
                DrawCard(player);
            }
        }

        WriteLog("Začíná první společné kolo.");
        LastMessage = "Začíná první společné kolo. Hráč 1 je na tahu.";
    }

    public void RecordPause(string playerName, int timeoutSeconds)
    {
        if (State.IsFinished)
            return;

        WriteLog($"⏸ Hra pozastavena – {playerName} opustil zápas (čekání {timeoutSeconds} s).");
        LastMessage = $"⏸ Hra je pozastavena. Čeká se na návrat hráče {playerName}.";
    }

    public void RecordResume(string playerName)
    {
        if (State.IsFinished)
            return;

        WriteLog($"▶ {playerName} se znovu připojil. Hra pokračuje.");
        LastMessage = $"▶ {playerName} je zpět ve hře! Na tahu je Hráč {State.ActivePlayerIndex + 1}.";
    }

    public void FinishByForfeit(int disconnectedSeat, string? disconnectedPlayerName = null, bool explicitForfeit = false)
    {
        if (State.IsFinished)
            return;

        BattlePhase = BattlePhase.None;
        PendingBattle = null;
        State.IsFinished = true;

        int winner = OpponentOf(disconnectedSeat) + 1;
        string who = string.IsNullOrWhiteSpace(disconnectedPlayerName)
            ? $"Hráč {disconnectedSeat + 1}"
            : disconnectedPlayerName;

        if (explicitForfeit)
        {
            WriteLog($"🏳 {who} vzdal zápas. Vítěz: Hráč {winner}.");
            LastMessage = $"🏆 Vítězí Hráč {winner}! {who} vzdal zápas.";
        }
        else
        {
            WriteLog($"⏱ {who} se v časovém limitu nevrátil. Kontumační vítěz: Hráč {winner}.");
            LastMessage = $"🏆 Vítězí Hráč {winner} (kontumačně)! {who} se nestihl vrátit v časovém limitu.";
        }
    }

    private static void DrawCard(PlayerState player)
    {
        if (player.Deck.Count > 0)
        {
            var top = player.Deck[^1];
            player.Deck.RemoveAt(player.Deck.Count - 1);
            player.Hand.Add(top);
        }
    }

    private void WriteLog(string text)
    {
        State.Log.Insert(0, $"Kolo {State.Round}: {text}");
        if (State.Log.Count > 70)
        {
            State.Log.RemoveRange(70, State.Log.Count - 70);
        }
    }

    private string Fail(string message)
    {
        LastMessage = message;
        return message;
    }

    public string? ApplyAction(
        int seat,
        TurnActionType actionType,
        string? id = null,
        EraType era = EraType.Past,
        string? unitId = null,
        string? sacrificeUnitId = null,
        string? targetUnitId = null)
    {
        if (State.IsFinished)
            return "Zápas už skončil.";

        if (actionType == TurnActionType.ContinueAfterBattle)
        {
            if (BattlePhase != BattlePhase.Animating || PendingBattle is null)
                return null;

            PendingBattle.ReadyPlayers.Add(seat);
            bool bothReady = PendingBattle.ReadyPlayers.Count >= 2;
            bool animationFinished = (DateTime.UtcNow - PendingBattle.StartedAtUtc).TotalSeconds >= 3.8;

            if (bothReady || animationFinished)
            {
                BeginBattleExit(State.Round);
            }
            return null;
        }

        if (seat != State.ActivePlayerIndex || IsBattleInProgress)
            return "Teď nemůžeš provést tuto akci.";

        switch (actionType)
        {
            case TurnActionType.EndTurn:
                EndTurn();
                return null;

            case TurnActionType.PlayCard:
                {
                    if (!Enum.IsDefined(era))
                        return "Neplatné období.";

                    int cardIdx = ActivePlayer.Hand.FindIndex(inst => inst.InstanceId == id);
                    if (cardIdx < 0)
                        return "Karta už není v ruce.";

                    var card = _catalog.Get(ActivePlayer.Hand[cardIdx].CardId);
                    if (card.IsParadox && (string.IsNullOrEmpty(sacrificeUnitId) || string.IsNullOrEmpty(targetUnitId)))
                        return "Vyber vlastní oběť a nepřátelský cíl.";

                    bool ok = PlayCardInternal(cardIdx, era, replay: null, dropUnitId: unitId, dropSacrificeId: sacrificeUnitId, dropTargetId: targetUnitId);
                    return ok ? null : LastMessage;
                }

            case TurnActionType.ReturnCard:
                {
                    if (string.IsNullOrEmpty(id) || !TurnActions.Any(a => a.InstanceId == id))
                        return "Tuto kartu nelze vrátit.";

                    ReturnPlayedCard(id);
                    return null;
                }

            case TurnActionType.MoveUnitEra:
                {
                    var source = ActivePlayer.Units.FirstOrDefault(u => u.Id == id);
                    if (source is null || !CanMoveUnit(source, era))
                        return "Jednotku do tohoto období nelze přesunout.";

                    var before = State;
                    MoveUnitToEra(source.Id, era);
                    return ReferenceEquals(State, before) ? LastMessage : null;
                }

            case TurnActionType.ReorderUnit:
                {
                    var source = ActivePlayer.Units.FirstOrDefault(u => u.Id == id);
                    var target = ActivePlayer.Units.FirstOrDefault(u => u.Id == targetUnitId);
                    if (source is null || target is null || source == target || source.Era != target.Era)
                        return "Neplatné pořadí.";

                    ReorderUnit(source.Id, target.Id);
                    return null;
                }

            default:
                return "Neznámá akce.";
        }
    }

    private bool PlayCardInternal(
        int handIndex,
        EraType selectedEra,
        TurnActionRecord? replay,
        string? dropUnitId = null,
        string? dropSacrificeId = null,
        string? dropTargetId = null)
    {
        if (State.IsFinished || IsBattleInProgress)
            return false;

        var player = ActivePlayer;
        if (handIndex < 0 || handIndex >= player.Hand.Count)
        {
            Fail("Nejdříve vyber kartu.");
            return false;
        }

        var instance = player.Hand[handIndex];
        var card = _catalog.TryGet(instance.CardId);
        if (card is null)
            return false;

        if (State.Energy < card.Cost)
        {
            Fail("Nedostatek energie.");
            return false;
        }

        EraType era = selectedEra;
        if (!card.IsQuickCard && !card.Eras.Contains(era))
        {
            Fail("Tuto kartu nelze vyložit do zvoleného období.");
            return false;
        }

        if (card.Id == "phantom")
        {
            if (replay is not null)
                era = replay.Era;
            else if (_phantomEras.TryGetValue(instance.InstanceId, out var savedEra))
                era = savedEra;
            else
                era = (EraType)Random.Shared.Next(3);
        }

        if (!card.IsSpell && GetUnitsInEra(State.ActivePlayerIndex, era).Count >= 3)
        {
            Fail("V tomto období máš už tři projevy.");
            return false;
        }

        if (!card.IsSpell && player.HasActiveScar(era, State.Round))
        {
            Fail("Časová jizva brání vyložení jednotky v tomto období.");
            return false;
        }

        UnitManifestation? anchoredUnit = null;
        UnitManifestation? sacrificeUnit = null;
        UnitManifestation? targetUnit = null;

        if (card.Id == "anchor")
        {
            var eligible = player.Units.Where(u => !u.IsAnchored && !u.IsPhantom).ToList();
            if (eligible.Count == 0)
            {
                Fail("Nemáš žádný vhodný projev pro ukotvení.");
                return false;
            }

            string? targetId = replay?.AnchoredUnitId ?? dropUnitId;
            anchoredUnit = eligible.FirstOrDefault(u => u.Id == targetId);
            if (anchoredUnit is null)
            {
                Fail("Časovou kotvu přetáhni na vlastní projev bez kotvy nebo vyber cíl.");
                return false;
            }
        }

        if (card.IsParadox)
        {
            var ownInPast = GetUnitsInEra(State.ActivePlayerIndex, EraType.Past).Where(u => !u.IsAnchored).ToList();
            var foeInPast = GetUnitsInEra(OpponentOf(State.ActivePlayerIndex), EraType.Past).Where(u => !u.IsAnchored && u.Power <= 4).ToList();
            if (ownInPast.Count == 0 || foeInPast.Count == 0)
            {
                Fail("Paradox vyžaduje neukotvenou vlastní oběť i nepřátelský cíl síly nejvýše 4 v Minulosti.");
                return false;
            }

            string? sacId = replay?.SacrificeUnitId ?? dropSacrificeId;
            string? trgId = replay?.TargetUnitId ?? dropTargetId;
            sacrificeUnit = ownInPast.FirstOrDefault(u => u.Id == sacId);
            targetUnit = foeInPast.FirstOrDefault(u => u.Id == trgId);
            if (sacrificeUnit is null || targetUnit is null)
            {
                Fail("Vyber platnou vlastní oběť a nepřátelský cíl v Minulosti.");
                return false;
            }
        }

        if (replay is null)
        {
            if (card.Id == "phantom")
                _phantomEras[instance.InstanceId] = era;

            _turnStart ??= State.Clone();
            TurnActions.Add(new TurnActionRecord
            {
                InstanceId = instance.InstanceId,
                CardId = card.Id,
                Era = era,
                AnchoredUnitId = anchoredUnit?.Id,
                SacrificeUnitId = sacrificeUnit?.Id,
                TargetUnitId = targetUnit?.Id
            });
        }

        State.Energy -= card.Cost;
        player.Hand.RemoveAt(handIndex);

        int opponentIdx = OpponentOf(State.ActivePlayerIndex);

        if (card.Id == "anchor" && anchoredUnit is not null)
        {
            anchoredUnit.IsAnchored = true;
            WriteLog($"Hráč {State.ActivePlayerIndex + 1} zahrál Časovou kotvu na {_catalog.Get(anchoredUnit.CardId).Name} ({anchoredUnit.Era.ToDisplayName()}).");
        }
        else if (card.Id == "heal")
        {
            player.Stability = Math.Min(20, player.Stability + 3);
            WriteLog($"Hráč {State.ActivePlayerIndex + 1} obnovil 3 stability.");
        }
        else if (card.Id == "scar")
        {
            State.Players[opponentIdx].ApplyScar(era, State.Round + 2);
            WriteLog($"Hráč {State.ActivePlayerIndex + 1} vytvořil jizvu v období {era.ToDisplayName()}.");
        }
        else
        {
            SpawnUnit(State.ActivePlayerIndex, instance, era, parent: null);
            WriteLog($"Hráč {State.ActivePlayerIndex + 1} vyložil {card.Name} do {era.ToDisplayName()}.");

            if (card.Id == "assassin")
            {
                var firstFoe = GetUnitsInEra(opponentIdx, era).FirstOrDefault();
                if (firstFoe is not null)
                {
                    firstFoe.Hp--;
                    WriteLog($"Lovkyně paradoxů zasáhla {_catalog.Get(firstFoe.CardId).Name} za 1.");
                    if (firstFoe.Hp <= 0)
                        RemoveUnitCascadeImmediate(opponentIdx, firstFoe.Id);
                }
            }

            if (card.Id == "lasttitan")
            {
                foreach (var foe in GetUnitsInEra(opponentIdx, EraType.Future).ToList())
                {
                    foe.Hp--;
                    if (foe.Hp <= 0)
                        RemoveUnitCascadeImmediate(opponentIdx, foe.Id);
                }
                WriteLog("Titán poslední éry poškodil nepřátele v Budoucnosti.");
            }

            if (card.IsParadox && sacrificeUnit is not null && targetUnit is not null)
            {
                RemoveUnitCascadeImmediate(State.ActivePlayerIndex, sacrificeUnit.Id);
                RemoveUnitCascadeImmediate(opponentIdx, targetUnit.Id);
                player.ApplyScar(EraType.Past, State.Round + 2);
                State.Players[opponentIdx].ApplyScar(EraType.Past, State.Round + 2);
                WriteLog("Zpětný paradox přepsal Minulost a vytvořil dvě jizvy.");
            }
        }

        if (replay is null)
        {
            LastMessage = "Karta zahrána. Boj proběhne po tahu obou hráčů.";
        }

        return true;
    }

    private UnitManifestation SpawnUnit(int playerIdx, CardInstance instance, EraType era, UnitManifestation? parent)
    {
        var card = _catalog.Get(instance.CardId);
        int power = parent is not null ? (int)Math.Ceiling(parent.Power * 1.5) : card.Power;

        var unit = new UnitManifestation
        {
            Id = $"{instance.InstanceId}_t{(int)era}",
            InstanceId = instance.InstanceId,
            CardId = card.Id,
            Era = era,
            Power = power,
            Hp = card.Hp,
            IsAnchored = false,
            ParentId = parent?.Id,
            IsReady = false,
            HasAttacked = false,
            BornRound = State.Round,
            IsPhantom = card.IsPhantom
        };

        var player = State.Players[playerIdx];

        if (parent is not null && card.Id == "epoch")
            unit.Hp++;

        if (parent is not null && card.Id == "root")
            player.Stability = Math.Min(20, player.Stability + 1);

        if (era == EraType.Future && parent is not null)
        {
            if (card.Id == "guardian")
                unit.Hp += 2;
            if (card.Id == "mage")
                player.BonusEnergy += 1;
            if (card.Id is "scout" or "hunter" or "warden")
                unit.Power += card.Id == "scout" ? 2 : 1;
            if (card.Id is "sentinel" or "epoch")
                unit.Hp++;
            if (card.Id is "archivist" or "oracle")
                DrawCard(player);
        }

        player.Units.Add(unit);
        return unit;
    }

    private void RemoveUnitCascadeImmediate(int playerIdx, string unitId)
    {
        var units = State.Players[playerIdx].Units;
        var target = units.FirstOrDefault(u => u.Id == unitId);
        if (target is null)
            return;

        var toRemove = new HashSet<string> { unitId };
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var u in units)
            {
                if (u.ParentId is not null && toRemove.Contains(u.ParentId) && !u.IsAnchored && !toRemove.Contains(u.Id))
                {
                    toRemove.Add(u.Id);
                    changed = true;
                }
            }
        }

        units.RemoveAll(u => toRemove.Contains(u.Id));
        WriteLog($"Hráč {playerIdx + 1}: zaniklo {toRemove.Count} časových projevů ({_catalog.Get(target.CardId).Name}).");
    }

    public void ReturnPlayedCard(string instanceId)
    {
        if (State.IsFinished || IsBattleInProgress || _turnStart is null || !TurnActions.Any(p => p.InstanceId == instanceId))
            return;

        var previousOrder = ActivePlayer.Units.Select(u => u.Id).ToList();
        var kept = new List<TurnActionRecord>();
        var returnedNames = new List<string>();

        State = _turnStart.Clone();
        foreach (var play in TurnActions)
        {
            int idx = ActivePlayer.Hand.FindIndex(inst => inst.InstanceId == play.InstanceId);
            if (play.InstanceId != instanceId && idx >= 0 && PlayCardInternal(idx, play.Era, replay: play))
            {
                kept.Add(play);
            }
            else
            {
                returnedNames.Add(_catalog.Get(play.CardId).Name);
            }
        }

        TurnActions = kept;
        if (kept.Count == 0)
            _turnStart = null;

        RestoreUnitOrder(previousOrder);
        WriteLog($"Hráč {State.ActivePlayerIndex + 1} vrátil do ruky: {string.Join(", ", returnedNames)}.");
        LastMessage = returnedNames.Count == 1
            ? $"Vráceno do ruky: {returnedNames[0]}."
            : $"Vráceny byly i navazující karty, které už nelze zahrát: {string.Join(", ", returnedNames)}.";
    }

    public bool CanMoveUnit(UnitManifestation? unit, EraType targetEra)
    {
        if (unit is null || unit.Era == targetEra || !TurnActions.Any(play => play.InstanceId == unit.InstanceId))
            return false;

        var card = _catalog.Get(unit.CardId);
        return !unit.IsPhantom
            && card.Eras.Contains(targetEra)
            && GetUnitsInEra(State.ActivePlayerIndex, targetEra).Count < 3
            && !ActivePlayer.HasActiveScar(targetEra, State.Round);
    }

    public void MoveUnitToEra(string unitId, EraType targetEra)
    {
        if (State.IsFinished || IsBattleInProgress || _turnStart is null)
            return;

        var unit = ActivePlayer.Units.FirstOrDefault(u => u.Id == unitId);
        if (!CanMoveUnit(unit, targetEra) || unit is null)
            return;

        var oldState = State;
        string newId = $"{unit.InstanceId}_t{(int)targetEra}";

        var updatedPlays = TurnActions.Select(play =>
        {
            var copy = play.Clone();
            if (copy.InstanceId == unit.InstanceId)
                copy.Era = targetEra;
            if (copy.AnchoredUnitId == unitId)
                copy.AnchoredUnitId = newId;
            return copy;
        }).ToList();

        State = _turnStart.Clone();
        foreach (var play in updatedPlays)
        {
            int idx = ActivePlayer.Hand.FindIndex(inst => inst.InstanceId == play.InstanceId);
            if (idx < 0 || !PlayCardInternal(idx, play.Era, replay: play))
            {
                State = oldState;
                LastMessage = "Přesun by zneplatnil některou ze zahraných karet.";
                return;
            }
        }

        TurnActions = updatedPlays;
        RestoreUnitOrder(oldState.Players[State.ActivePlayerIndex].Units.Select(u => u.Id).ToList());
        string cardName = _catalog.Get(unit.CardId).Name;
        WriteLog($"Hráč {State.ActivePlayerIndex + 1} přesunul {cardName} do období {targetEra.ToDisplayName()}.");
        LastMessage = $"{cardName} přesunuta do období {targetEra.ToDisplayName()}.";
    }

    public void ReorderUnit(string sourceId, string targetId)
    {
        if (State.IsFinished || IsBattleInProgress || sourceId == targetId)
            return;

        var list = ActivePlayer.Units;
        var source = list.FirstOrDefault(u => u.Id == sourceId);
        var target = list.FirstOrDefault(u => u.Id == targetId);
        if (source is null || target is null || source.Era != target.Era)
            return;

        var lane = GetUnitsInEra(State.ActivePlayerIndex, source.Era);
        int destination = lane.IndexOf(target);
        lane.Remove(source);
        lane.Insert(destination, source);

        int index = 0;
        for (int slot = 0; slot < list.Count; slot++)
        {
            if (list[slot].Era == source.Era)
                list[slot] = lane[index++];
        }

        WriteLog($"Hráč {State.ActivePlayerIndex + 1} změnil pořadí jednotek v období {source.Era.ToDisplayName()}.");
        LastMessage = $"{_catalog.Get(source.CardId).Name} je nyní na pozici {destination + 1}.";
    }

    private void RestoreUnitOrder(List<string> previousOrder)
    {
        var rank = previousOrder.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        var list = ActivePlayer.Units;
        foreach (var era in EraTypeExtensions.All)
        {
            var ordered = list
                .Where(u => u.Era == era && rank.ContainsKey(u.Id))
                .OrderBy(u => rank[u.Id])
                .ToList();

            int index = 0;
            for (int slot = 0; slot < list.Count; slot++)
            {
                if (list[slot].Era == era && rank.ContainsKey(list[slot].Id))
                    list[slot] = ordered[index++];
            }
        }
    }

    public void EndTurn()
    {
        if (State.IsFinished || IsBattleInProgress)
            return;

        TurnActions.Clear();
        _turnStart = null;
        _phantomEras.Clear();

        if (State.ActivePlayerIndex == 0)
        {
            State.ActivePlayerIndex = 1;
            State.Energy = State.MaxEnergy + State.Players[1].BonusEnergy;
            State.Players[1].BonusEnergy = 0;
            DrawCard(State.Players[1]);
            LastMessage = "Nyní hraje Hráč 2.";
        }
        else
        {
            ResolveCombat();
        }
    }

    private void ResolveCombat()
    {
        int[] stabilityBefore = [State.Players[0].Stability, State.Players[1].Stability];
        string? lastEntry = State.Log.FirstOrDefault();

        WriteLog("⚔ Automatický střet na konci společného kola.");
        var damage = new[] { new Dictionary<string, int>(), new Dictionary<string, int>() };
        int[] directDamage = [0, 0];

        foreach (var era in EraTypeExtensions.All)
        {
            var a = GetUnitsInEra(0, era).Where(u => u.BornRound < State.Round).ToList();
            var b = GetUnitsInEra(1, era).Where(u => u.BornRound < State.Round).ToList();
            int max = Math.Max(a.Count, b.Count);

            for (int i = 0; i < max; i++)
            {
                var x = i < a.Count ? a[i] : null;
                var y = i < b.Count ? b[i] : null;

                if (x is not null && y is not null)
                {
                    x.IsAttacking = true;
                    y.IsAttacking = true;
                    damage[0][x.Id] = damage[0].GetValueOrDefault(x.Id) + y.Power;
                    damage[1][y.Id] = damage[1].GetValueOrDefault(y.Id) + x.Power;
                    WriteLog($"{era.ToDisplayName()}: {_catalog.Get(x.CardId).Name} ({x.Power}) × {_catalog.Get(y.CardId).Name} ({y.Power}).");
                }
                else if (x is not null)
                {
                    x.IsAttacking = true;
                    x.HitStability = true;
                    directDamage[1]++;
                    WriteLog($"{era.ToDisplayName()}: Hráč 1 zasahuje stabilitu hráče 2.");
                }
                else if (y is not null)
                {
                    y.IsAttacking = true;
                    y.HitStability = true;
                    directDamage[0]++;
                    WriteLog($"{era.ToDisplayName()}: Hráč 2 zasahuje stabilitu hráče 1.");
                }
            }
        }

        for (int p = 0; p < 2; p++)
        {
            State.Players[p].Stability -= directDamage[p];
            foreach (var u in State.Players[p].Units)
            {
                int dmg = damage[p].GetValueOrDefault(u.Id);
                u.PendingDamage = dmg;
                u.Hp -= dmg;
                if (u.Hp <= 0)
                {
                    u.Destruction = DestructionType.Combat;
                }
            }
        }

        for (int p = 0; p < 2; p++)
        {
            var units = State.Players[p].Units;
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var u in units)
                {
                    if (u.Destruction == DestructionType.None && u.ParentId is not null && !u.IsAnchored)
                    {
                        var parent = units.FirstOrDefault(x => x.Id == u.ParentId);
                        if (parent is not null && parent.Destruction != DestructionType.None)
                        {
                            u.Destruction = DestructionType.TimelineCollapse;
                            changed = true;
                        }
                    }
                }
            }
        }

        WriteLog($"Stabilita po střetu: {State.Players[0].Stability} : {State.Players[1].Stability}.");

        var casualties = new List<CasualtyRecord>[2];
        for (int p = 0; p < 2; p++)
        {
            var destroyed = State.Players[p].Units.Where(u => u.Destruction != DestructionType.None).ToList();
            if (destroyed.Count > 0)
            {
                WriteLog($"Hráč {p + 1}: zaniklo {destroyed.Count} časových projevů.");
            }

            casualties[p] = destroyed
                .Select(u => new CasualtyRecord(
                    Name: _catalog.Get(u.CardId).Name,
                    CardId: u.CardId,
                    Era: u.Era,
                    Reason: u.Destruction == DestructionType.Combat
                        ? "Poražena v boji"
                        : "Zanikla přepsáním času"
                ))
                .ToList();
        }

        LastRoundCasualties = casualties;

        int stopIdx = lastEntry is not null && State.Log.Contains(lastEntry)
            ? State.Log.IndexOf(lastEntry)
            : State.Log.Count;

        var events = State.Log.Take(stopIdx).Reverse().ToList();

        PendingBattle = new BattleReport
        {
            StartedAtUtc = DateTime.UtcNow,
            Casualties = casualties,
            Events = events,
            StabilityBefore = stabilityBefore,
            StabilityAfter = [State.Players[0].Stability, State.Players[1].Stability],
            DirectDamageTaken = directDamage
        };

        BattlePhase = BattlePhase.Animating;
        LastMessage = "⚔ Probíhá vyhodnocení střetu na bojišti!";
    }

    public bool BeginBattleExit(int expectedRound)
    {
        if (BattlePhase != BattlePhase.Animating || State.Round != expectedRound)
            return false;

        BattlePhase = BattlePhase.Exiting;
        PendingBattle = null;

        foreach (var p in State.Players)
        {
            foreach (var u in p.Units.Where(u => u.Destruction != DestructionType.None))
            {
                u.IsExiting = true;
            }
        }

        return true;
    }

    public bool CompleteBattleExit(int expectedRound)
    {
        if (BattlePhase != BattlePhase.Exiting || State.Round != expectedRound)
            return false;

        BattlePhase = BattlePhase.None;

        for (int p = 0; p < 2; p++)
        {
            State.Players[p].Units.RemoveAll(u => u.Destruction != DestructionType.None);
            foreach (var u in State.Players[p].Units)
            {
                u.PendingDamage = 0;
                u.IsAttacking = false;
                u.HitStability = false;
                u.IsExiting = false;
            }
        }

        if (State.Players.Any(p => p.Stability <= 0) || State.Round >= 10)
        {
            FinishMatch();
            return true;
        }

        State.Round++;
        PropagateTimeline();
        State.ActivePlayerIndex = 0;
        State.MaxEnergy = Math.Min(7, 3 + State.Round - 1);
        State.Energy = State.MaxEnergy + State.Players[0].BonusEnergy;
        State.Players[0].BonusEnergy = 0;
        DrawCard(State.Players[0]);
        LastMessage = $"Začíná kolo {State.Round}. Časové projevy se rozšířily. Nyní hraje Hráč 1.";
        return true;
    }

    private void PropagateTimeline()
    {
        for (int p = 0; p < 2; p++)
        {
            var player = State.Players[p];
            var snapshot = player.Units
                .Where(u => u.Era < EraType.Future && !u.IsPhantom)
                .OrderByDescending(u => u.Era)
                .ToList();

            foreach (var u in snapshot)
            {
                if (!player.Units.Any(x => x.Id == u.Id))
                    continue;
                if (player.Units.Any(x => x.ParentId == u.Id))
                    continue;

                EraType dest = u.Era + 1;
                string expectedChildId = $"{u.InstanceId}_t{(int)dest}";

                if (player.Units.Any(x => x.Id == expectedChildId))
                    continue;

                if (player.HasActiveScar(dest, State.Round) || GetUnitsInEra(p, dest).Count >= 3)
                    continue;

                var child = SpawnUnit(p, new CardInstance { CardId = u.CardId, InstanceId = u.InstanceId }, dest, parent: u);
                WriteLog($"Hráč {p + 1}: {_catalog.Get(u.CardId).Name} se rozšířil do {dest.ToDisplayName()} (síla {child.Power}).");
            }

            foreach (var u in player.Units.ToList())
            {
                if (u.IsPhantom && State.Round - u.BornRound >= 2)
                    RemoveUnitCascadeImmediate(p, u.Id);
            }

            foreach (var u in player.Units)
            {
                u.IsReady = u.BornRound < State.Round;
                u.HasAttacked = false;
            }
        }
    }

    private void FinishMatch()
    {
        State.IsFinished = true;
        var a = State.Players[0];
        var b = State.Players[1];
        int powerA = a.Units.Sum(u => u.Power);
        int powerB = b.Units.Sum(u => u.Power);

        int winner = a.Stability == b.Stability
            ? (powerA == powerB ? 0 : (powerA > powerB ? 1 : 2))
            : (a.Stability > b.Stability ? 1 : 2);

        WriteLog(winner > 0 ? $"Vítěz: Hráč {winner}." : "Remíza.");
        LastMessage = $"{(winner > 0 ? $"Vítězí Hráč {winner}" : "Remíza")}! Stabilita: {a.Stability} : {b.Stability}. Síla projevů: {powerA} : {powerB}.";
    }
}
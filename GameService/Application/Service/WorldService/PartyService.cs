using Application.Interface.Cache;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Application.Interface.Utility;
using Application.Service.MetaService;
using Application.Service.WorldService.Creation;
using Application.Service.WorldService.Persistence;
using Contract;
using Contract.DTO.Feature.Party.Response;
using Contract.DTO.Runtime.WorldDomain;
using Contract.Enum.MetaDomain.Effect;
using Contract.Enum.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Microsoft.Extensions.DependencyInjection;
using ResponseCode;
using System.Collections.Concurrent;

namespace Application.Service.WorldService
{
    internal class PartyMember
    {
        public string UserID { get; init; } = string.Empty;
        public string PlayerName { get; init; } = string.Empty;
        public string PlayerInstanceID { get; init; } = string.Empty;
        public string EntityDefinitionID { get; init; } = string.Empty;
        public int Level { get; set; }
        public float ReviveProgress { get; set; } // seconds of one-reviver work done while downed
        public int ReviverCount { get; set; }
        public float ExitTimer { get; set; } // final level: this player's own exit countdown
    }

    internal class Party
    {
        public string Code { get; init; } = string.Empty;
        public string OwnerUserID { get; set; } = string.Empty;
        public string RunDefinitionID { get; init; } = string.Empty;
        public int StartLevel { get; init; }
        public int CurrentLevel { get; set; }
        public PartyState State { get; set; }
        public string? RoomSpatialID { get; set; }
        public string? RoomDefinitionID { get; set; }
        public List<PartyMember> Members { get; } = new();
        public int BossesRemaining { get; set; }
        public float ExitTimer { get; set; } // all live players on an exit (not the final level)
        public float NoLiveTimer { get; set; } // live players exist but all are offline
        public float OfflineTimer { get; set; } // pending: every member offline
        public bool AnyoneCleared { get; set; } // someone left through the final level's exit: the run is won, no wipe penalty
        public string LastSentSignature { get; set; } = string.Empty;
    }

    /// <summary>
    /// Parties and the team rooms they play in. One party plays one run: Pending (on the travel board) -> Running -> deleted.
    /// Team rooms live only in RAM (Ephemeral) and are destroyed when the party leaves them.
    /// shortcut: parties live in this process's memory, so a restart drops them and this only works on one server instance; move to a shared store to scale out.
    /// </summary>
    public class PartyService
    {
        #region Attributes
        private readonly ICacheProvider cacheProvider;
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly IConnectionManager connectionManager;
        private readonly IEventBus eventBus;
        private readonly ITelemetryQueue telemetryQueue;
        private readonly RoomMigrationService roomMigrationService;
        private readonly ResidencyService residencyService;
        private readonly InitializationService initializationService;
        private readonly VitalService vitalService;
        private readonly DeathService deathService;
        private readonly IServiceScopeFactory scopeFactory;

        // Every party change runs under this gate: handlers and the world tick never interleave on a party
        private readonly SemaphoreSlim gate = new(1, 1);
        private readonly ConcurrentDictionary<string, Party> parties = new();
        private string lastPendingSignature = string.Empty;
        private readonly ConcurrentDictionary<string, string> partyCodeByUser = new();
        private float pendingDt;
        #endregion

        public PartyService(
            ICacheProvider cacheProvider,
            WorldContext worldContext,
            ISessionManager sessionManager,
            IConnectionManager connectionManager,
            IEventBus eventBus,
            ITelemetryQueue telemetryQueue,
            RoomMigrationService roomMigrationService,
            ResidencyService residencyService,
            InitializationService initializationService,
            VitalService vitalService,
            DeathService deathService,
            IServiceScopeFactory scopeFactory)
        {
            this.cacheProvider = cacheProvider;
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;
            this.connectionManager = connectionManager;
            this.eventBus = eventBus;
            this.telemetryQueue = telemetryQueue;
            this.roomMigrationService = roomMigrationService;
            this.residencyService = residencyService;
            this.initializationService = initializationService;
            this.vitalService = vitalService;
            this.deathService = deathService;
            this.scopeFactory = scopeFactory;
        }

        #region Queries
        public List<PartyDTO> GetPending()
        {
            return parties.Values
                .Where(p => p.State == PartyState.Pending)
                .Select(BuildDTO)
                .ToList();
        }

        public PartyDTO? GetMine(
            string userId)
        {
            var party = FindByUser(userId);
            return party == null ? null : BuildDTO(party);
        }

        public string? GetRunRoom(
            string userId)
        {
            var party = FindByUser(userId);
            return party?.State == PartyState.Running ? party.RoomSpatialID : null;
        }
        #endregion

        #region Commands
        public async Task<PartyDTO> CreateAsync(
            string userId,
            string runDefinitionId,
            int startLevel)
        {
            await gate.WaitAsync();
            try
            {
                EnsureNotInParty(userId);
                var player = GetSessionPlayer(userId);
                int level = LevelOf(player);

                if (cacheProvider.Run.Get(runDefinitionId) == null)
                    throw new NotFound(
                        ApplicationCode.PartyServiceCode.RunDefinitionNotFound,
                        $"Run definition '{runDefinitionId}' does not exist.");

                if (cacheProvider.Run.GetRooms(runDefinitionId, startLevel).Count == 0)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.RunLevelNotFound,
                        $"Run '{runDefinitionId}' has no level {startLevel}.");

                if (startLevel > level)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.LevelTooLow,
                        $"Player level {level} cannot start a run at level {startLevel}.");

                var party = new Party
                {
                    Code = NewCode(),
                    OwnerUserID = userId,
                    RunDefinitionID = runDefinitionId,
                    StartLevel = startLevel,
                    CurrentLevel = startLevel,
                    State = PartyState.Pending
                };
                party.Members.Add(NewMember(userId, player, level));

                parties[party.Code] = party;
                partyCodeByUser[userId] = party.Code;
                NotifyPendingIfChanged();

                return BuildDTO(party);
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task<PartyDTO> JoinAsync(
            string userId,
            string code)
        {
            await gate.WaitAsync();
            try
            {
                EnsureNotInParty(userId);
                var player = GetSessionPlayer(userId);
                int level = LevelOf(player);

                if (!parties.TryGetValue(code, out var party))
                    throw new NotFound(
                        ApplicationCode.PartyServiceCode.PartyNotFound,
                        $"Party '{code}' does not exist.");

                if (party.State != PartyState.Pending)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PartyNotPending,
                        $"Party '{code}' has already started its run.");

                if (party.Members.Count >= Constraint.PARTY_MAX_MEMBERS)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PartyFull,
                        $"Party '{code}' is full.");

                if (level < party.StartLevel)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.LevelTooLow,
                        $"Player level {level} is below the party's start level {party.StartLevel}.");

                party.Members.Add(NewMember(userId, player, level));
                partyCodeByUser[userId] = party.Code;

                Notify(party);
                return BuildDTO(party);
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task LeaveAsync(
            string userId)
        {
            await gate.WaitAsync();
            try
            {
                var party = FindByUser(userId);
                if (party == null)
                    return;

                var player = RemoveLeaver(party, userId);
                PublishRemoved(userId, party.Code, "left");

                if (player != null)
                    await SendHomeAsync(player, userId);

                await AfterMemberRemovedAsync(party);
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task<RoomInstanceDTO?> LeaveRunAsync(
            string userId,
            string destinationRoomId,
            bool useEntrySpawn)
        {
            // Moves the player here, not in the caller: the last member leaving destroys the team room.
            // Null = not in a running party, the caller moves them as usual
            await gate.WaitAsync();
            try
            {
                var party = FindByUser(userId);
                if (party?.State != PartyState.Running)
                    return null;

                var player = RemoveLeaver(party, userId);
                PublishRemoved(userId, party.Code, "left");

                RoomInstanceDTO? room = null;
                if (player != null)
                {
                    room = await roomMigrationService.EnterRoomAsync(player, destinationRoomId, useEntrySpawn);
                    await SaveAsync(new[] { player });
                }

                await AfterMemberRemovedAsync(party);
                return room;
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task KickAsync(
            string ownerUserId,
            string targetUserId)
        {
            await gate.WaitAsync();
            try
            {
                var party = FindByUser(ownerUserId)
                    ?? throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PlayerNotInParty,
                        $"User '{ownerUserId}' is not in a party.");

                EnsureOwner(party, ownerUserId);

                if (party.State != PartyState.Pending)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PartyNotPending,
                        "Players cannot be kicked during a run.");

                var target = party.Members.FirstOrDefault(m => m.UserID == targetUserId);
                if (target == null || targetUserId == ownerUserId)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.KickTargetInvalid,
                        $"User '{targetUserId}' cannot be kicked from party '{party.Code}'.");

                RemoveMember(party, target);
                PublishRemoved(targetUserId, party.Code, "kicked");
                Notify(party);
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task StartAsync(
            string userId)
        {
            await gate.WaitAsync();
            try
            {
                var party = FindByUser(userId)
                    ?? throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PlayerNotInParty,
                        $"User '{userId}' is not in a party.");

                EnsureOwner(party, userId);

                if (party.State != PartyState.Pending)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PartyNotPending,
                        $"Party '{party.Code}' has already started its run.");

                // Members offline at start are removed; they can find another party
                foreach (var member in party.Members.ToList())
                {
                    if (!IsOnline(member) || worldContext.GetEntity(member.PlayerInstanceID) == null)
                    {
                        RemoveMember(party, member);
                        PublishRemoved(member.UserID, party.Code, "left");
                    }
                }

                // The run may have been redesigned since the party was created
                var roomDefinitionId = PickRoom(party.RunDefinitionID, party.StartLevel);

                party.CurrentLevel = party.StartLevel;
                await MoveIntoNewRoomAsync(party, roomDefinitionId);
                party.State = PartyState.Running;
                Notify(party);
            }
            finally
            {
                gate.Release();
            }
        }
        #endregion

        #region Tick
        public async Task Tick(
            float dt)
        {
            pendingDt += dt;

            // A handler holds the gate: try again next tick and keep the time for then
            if (!await gate.WaitAsync(0))
                return;

            try
            {
                float elapsed = pendingDt;
                pendingDt = 0f;

                foreach (var party in parties.Values.ToList())
                {
                    try
                    {
                        if (party.State == PartyState.Pending)
                            await TickPendingAsync(party, elapsed);
                        else
                            await TickRunningAsync(party, elapsed);

                        if (parties.ContainsKey(party.Code))
                            NotifyIfChanged(party);
                    }
                    catch (Exception ex)
                    {
                        telemetryQueue.EnqueueAlert(
                            ApplicationCode.PartyServiceCode.TickFailed,
                            $"Party '{party.Code}' tick failed: {ex.Message}",
                            TelemetrySeverity.Error);
                    }
                }
            }
            finally
            {
                gate.Release();
            }
        }

        private async Task TickPendingAsync(
            Party party,
            float dt)
        {
            RefreshLevels(party);
            HandOverIfOwnerOffline(party);

            if (party.Members.Any(IsOnline))
            {
                party.OfflineTimer = 0f;
                return;
            }

            party.OfflineTimer += dt;
            if (party.OfflineTimer >= Constraint.PARTY_PENDING_OFFLINE_TIMEOUT_SECONDS)
                await DeletePartyAsync(party);
        }

        private async Task TickRunningAsync(
            Party party,
            float dt)
        {
            // Members whose entity is gone from the team room are no longer playing it
            foreach (var member in party.Members.ToList())
            {
                if (EntityInRoom(party, member) == null)
                    RemoveMember(party, member);
            }
            if (party.Members.Count == 0)
            {
                await EndRunAsync(party, "disbanded", penalty: false);
                return;
            }

            RefreshLevels(party);
            HandOverIfOwnerOffline(party);

            var players = party.Members.Select(m => (Member: m, Entity: EntityInRoom(party, m)!)).ToList();
            var downed = players.Where(p => DeathService.IsDowned(p.Entity)).ToList();
            var liveOnline = players.Where(p => !DeathService.IsDowned(p.Entity) && IsOnline(p.Member)).ToList();

            TickRevives(downed, liveOnline, dt);

            // Wipe: nobody alive, or the live players have all been offline for a while
            if (downed.Count == players.Count)
            {
                await EndRunAsync(party, party.AnyoneCleared ? "cleared" : "wiped", penalty: !party.AnyoneCleared);
                return;
            }
            if (liveOnline.Count == 0)
            {
                party.NoLiveTimer += dt;
                if (party.NoLiveTimer >= Constraint.PARTY_NO_LIVE_WIPE_SECONDS)
                    await EndRunAsync(party, party.AnyoneCleared ? "cleared" : "wiped", penalty: !party.AnyoneCleared);
                return;
            }
            party.NoLiveTimer = 0f;

            // Exits open once every boss is dead
            party.BossesRemaining = CountBosses(party);
            if (party.BossesRemaining > 0)
            {
                party.ExitTimer = 0f;
                foreach (var member in party.Members)
                    member.ExitTimer = 0f;
                return;
            }

            if (party.CurrentLevel < cacheProvider.Run.GetFinalLevel(party.RunDefinitionID))
            {
                // Every live online player on an exit, for the whole countdown, moves the team on
                if (liveOnline.All(p => IsOnExit(party, p.Entity)))
                {
                    party.ExitTimer += dt;
                    if (party.ExitTimer >= Constraint.PARTY_EXIT_COUNTDOWN_SECONDS)
                        await AdvanceLevelAsync(party);
                }
                else
                {
                    party.ExitTimer = 0f;
                }
                return;
            }

            // Final level: each player leaves alone, so the others can keep looting
            foreach (var (member, entity) in liveOnline)
            {
                if (!IsOnExit(party, entity))
                {
                    member.ExitTimer = 0f;
                    continue;
                }

                member.ExitTimer += dt;
                if (member.ExitTimer < Constraint.PARTY_EXIT_COUNTDOWN_SECONDS)
                    continue;

                party.AnyoneCleared = true;
                RemoveMember(party, member);
                await SendHomeAsync(entity, member.UserID);
                PublishRemoved(member.UserID, party.Code, "cleared");
            }

            if (party.Members.Count == 0)
                await EndRunAsync(party, "cleared", penalty: false);
        }

        private void TickRevives(
            List<(PartyMember Member, EntityInstance Entity)> downed,
            List<(PartyMember Member, EntityInstance Entity)> liveOnline,
            float dt)
        {
            foreach (var (member, entity) in downed)
            {
                var transform = entity.GetComponent<TransformInstance>()!;
                int revivers = liveOnline.Count(p =>
                {
                    var t = p.Entity.GetComponent<TransformInstance>()!;
                    return t.LayerZ == transform.LayerZ
                        && Contract.Common.Vector2.Distance(t.Position, transform.Position) <= Constraint.PARTY_REVIVE_RANGE;
                });

                member.ReviverCount = revivers;

                // Progress resets as soon as nobody stands next to them; more revivers work faster
                if (revivers == 0)
                {
                    member.ReviveProgress = 0f;
                    continue;
                }

                member.ReviveProgress += dt * revivers;
                if (member.ReviveProgress >= Constraint.PARTY_REVIVE_SECONDS)
                {
                    member.ReviveProgress = 0f;
                    member.ReviverCount = 0;
                    vitalService.RestoreVitalByRate(entity, AttributeType.Health, Constraint.PARTY_REVIVE_HEALTH_RATE);
                }
            }

            foreach (var (member, _) in liveOnline)
            {
                member.ReviveProgress = 0f;
                member.ReviverCount = 0;
            }
        }
        #endregion

        #region Run flow
        private async Task AdvanceLevelAsync(
            Party party)
        {
            var oldRoomId = party.RoomSpatialID;
            int nextLevel = cacheProvider.Run.GetNextLevel(party.RunDefinitionID, party.CurrentLevel);
            var roomDefinitionId = PickRoom(party.RunDefinitionID, nextLevel);

            // Downed players are revived and carried along
            foreach (var member in party.Members)
            {
                var entity = EntityInRoom(party, member);
                if (entity != null && DeathService.IsDowned(entity))
                    vitalService.RestoreVitalByRate(entity, AttributeType.Health, Constraint.PARTY_REVIVE_HEALTH_RATE);
            }

            party.CurrentLevel = nextLevel;
            await MoveIntoNewRoomAsync(party, roomDefinitionId);

            // Progress is saved at every new level
            await SaveAsync(party.Members
                .Select(m => worldContext.GetEntity(m.PlayerInstanceID))
                .OfType<EntityInstance>());

            if (oldRoomId != null)
                await residencyService.DestroyRoom(oldRoomId);
        }

        private async Task EndRunAsync(
            Party party,
            string reason,
            bool penalty)
        {
            foreach (var member in party.Members.ToList())
            {
                var entity = EntityInRoom(party, member);
                RemoveMember(party, member);
                PublishRemoved(member.UserID, party.Code, reason);
                if (entity == null)
                    continue;

                if (penalty)
                    deathService.ApplyPenalty(entity, dropInWorld: false);

                if (DeathService.IsDowned(entity))
                    vitalService.RestoreVitalByRate(entity, AttributeType.Health, Constraint.PLAYER_RESPAWN_HEALTH_RATE);

                await SendHomeAsync(entity, member.UserID);
            }

            await DeletePartyAsync(party);
        }

        private async Task MoveIntoNewRoomAsync(
            Party party,
            string roomDefinitionId)
        {
            var roomSpatialId = $"team_{party.Code}_{party.CurrentLevel}_{Guid.NewGuid():N}";
            initializationService.InitializeRoom(roomDefinitionId, roomSpatialId, RoomLifecyclePolicy.Ephemeral);

            party.RoomSpatialID = roomSpatialId;
            party.RoomDefinitionID = roomDefinitionId;
            party.ExitTimer = 0f;
            party.NoLiveTimer = 0f;
            party.BossesRemaining = CountBosses(party);

            var moved = new List<(PartyMember Member, EntityInstance Player)>();
            foreach (var member in party.Members)
            {
                member.ExitTimer = 0f;
                member.ReviveProgress = 0f;
                member.ReviverCount = 0;

                var player = worldContext.GetEntity(member.PlayerInstanceID);
                if (player == null)
                    continue;

                await roomMigrationService.EnterRoomAsync(player, roomSpatialId);
                moved.Add((member, player));
            }

            // Snapshot only after everyone is in: an early member's client rebuilds its world from this
            // after the transition fade, which would wipe the later members' spawns
            foreach (var (member, player) in moved)
                PublishRoomChanged(player, member.UserID, await roomMigrationService.RejoinRoomAsync(player));
        }

        private async Task SendHomeAsync(
            EntityInstance player,
            string userId)
        {
            // An offline player is unloaded here: their disconnect grace was skipped while they were in the run
            var ownership = player.GetComponent<OwnershipInstance>();
            if (ownership == null)
                return;

            var room = await roomMigrationService.EnterRoomAsync(player, ownership.PersonalRoomID);

            if (connectionManager.Get(userId) == null)
            {
                // Saves the player as part of quitting
                await roomMigrationService.PlayerQuitGame(ownership.PersonalRoomID, userId, player);
                sessionManager.Remove(userId);
                return;
            }

            await SaveAsync(new[] { player });
            PublishRoomChanged(player, userId, room);
        }
        #endregion

        #region Helpers
        private EntityInstance? RemoveLeaver(
            Party party,
            string userId)
        {
            // Removes the member; returns their entity when they were in the run (healed if downed), else null
            var member = party.Members.First(m => m.UserID == userId);
            bool wasRunning = party.State == PartyState.Running;
            RemoveMember(party, member);

            var player = wasRunning ? worldContext.GetEntity(member.PlayerInstanceID) : null;

            // Leaving while downed must not carry 0 health out of the team room (they would stay downed)
            if (player != null && DeathService.IsDowned(player))
                vitalService.RestoreVitalByRate(player, AttributeType.Health, Constraint.PLAYER_RESPAWN_HEALTH_RATE);

            return player;
        }

        private Party? FindByUser(
            string userId)
        {
            return partyCodeByUser.TryGetValue(userId, out var code) && parties.TryGetValue(code, out var party)
                ? party
                : null;
        }

        private void EnsureNotInParty(
            string userId)
        {
            if (FindByUser(userId) != null)
                throw new BadRequest(
                    ApplicationCode.PartyServiceCode.PlayerAlreadyInParty,
                    $"User '{userId}' is already in a party.");
        }

        private static void EnsureOwner(
            Party party,
            string userId)
        {
            if (party.OwnerUserID != userId)
                throw new Unauthorized(
                    ApplicationCode.PartyServiceCode.NotPartyOwner,
                    $"User '{userId}' does not own party '{party.Code}'.");
        }

        private EntityInstance GetSessionPlayer(
            string userId)
        {
            var playerInstanceId = sessionManager.Get(userId);
            var player = playerInstanceId == null ? null : worldContext.GetEntity(playerInstanceId);
            return player ?? throw new Unauthorized(
                ApplicationCode.PartyServiceCode.SessionNotFound,
                $"User '{userId}' has no loaded player.");
        }

        private static int LevelOf(
            EntityInstance player)
        {
            return player.GetComponent<CharacteristicInstance>()?.CurrentLevel ?? Constraint.DEFAULT_CHARACTERISTIC_LEVEL;
        }

        private bool IsOnline(
            PartyMember member)
        {
            return connectionManager.Get(member.UserID) != null;
        }

        private EntityInstance? EntityInRoom(
            Party party,
            PartyMember member)
        {
            var entity = worldContext.GetEntity(member.PlayerInstanceID);
            return entity?.GetComponent<TransformInstance>()?.RoomSpatialID == party.RoomSpatialID ? entity : null;
        }

        private void RefreshLevels(
            Party party)
        {
            foreach (var member in party.Members)
            {
                var entity = worldContext.GetEntity(member.PlayerInstanceID);
                if (entity != null)
                    member.Level = LevelOf(entity);
            }
        }

        private void RemoveMember(
            Party party,
            PartyMember member)
        {
            party.Members.Remove(member);
            partyCodeByUser.TryRemove(new KeyValuePair<string, string>(member.UserID, party.Code));

            if (party.OwnerUserID == member.UserID && party.Members.Count > 0)
                party.OwnerUserID = PickNewOwner(party, party.Members);
        }

        private void HandOverIfOwnerOffline(
            Party party)
        {
            // The owner went offline: hand over to an online member (ownership never comes back)
            var owner = party.Members.FirstOrDefault(m => m.UserID == party.OwnerUserID);
            if (owner != null && IsOnline(owner))
                return;

            var online = party.Members.Where(m => m.UserID != party.OwnerUserID && IsOnline(m)).ToList();
            if (online.Count > 0)
                party.OwnerUserID = PickNewOwner(party, online);
        }

        private string PickNewOwner(
            Party party,
            IReadOnlyCollection<PartyMember> candidates)
        {
            // Lowest level wins; ties are broken at random. Online members are preferred.
            var pool = candidates.Where(IsOnline).ToList();
            if (pool.Count == 0)
                pool = candidates.ToList();

            int lowest = pool.Min(m => m.Level);
            var tied = pool.Where(m => m.Level == lowest).ToList();
            return tied[Random.Shared.Next(tied.Count)].UserID;
        }

        private async Task AfterMemberRemovedAsync(
            Party party)
        {
            if (party.Members.Count == 0)
            {
                if (party.State == PartyState.Running)
                    await EndRunAsync(party, "disbanded", penalty: false);
                else
                    await DeletePartyAsync(party);
                return;
            }

            Notify(party);
        }

        private async Task DeletePartyAsync(
            Party party)
        {
            // Every player must have been moved out of the team room first
            parties.TryRemove(party.Code, out _);
            foreach (var member in party.Members)
                partyCodeByUser.TryRemove(new KeyValuePair<string, string>(member.UserID, party.Code));

            if (party.RoomSpatialID != null && party.State == PartyState.Running)
                await residencyService.DestroyRoom(party.RoomSpatialID);

            NotifyPendingIfChanged();
        }

        private string NewCode()
        {
            while (true)
            {
                var code = Random.Shared.Next(0, 1_000_000).ToString("D" + Constraint.PARTY_CODE_LENGTH);
                if (!parties.ContainsKey(code))
                    return code;
            }
        }

        private string PickRoom(
            string runDefinitionId,
            int level)
        {
            var rooms = cacheProvider.Run.GetRooms(runDefinitionId, level);
            if (rooms.Count == 0)
                throw new BadRequest(
                    ApplicationCode.PartyServiceCode.RunLevelNotFound,
                    $"Run '{runDefinitionId}' has no level {level}.");

            return rooms[Random.Shared.Next(rooms.Count)];
        }

        private int CountBosses(
            Party party)
        {
            if (party.RoomSpatialID == null)
                return 0;

            return worldContext.GetEntitiesByRoom(party.RoomSpatialID)
                .Count(e => e.GetComponent<OwnershipInstance>() == null
                    && cacheProvider.AI.GetByEntity(e.DefinitionID)?.IsBoss == true);
        }

        private bool IsOnExit(
            Party party,
            EntityInstance entity)
        {
            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null || party.RoomDefinitionID == null)
                return false;

            var cell = cacheProvider.Room.GetTopCell(
                party.RoomDefinitionID,
                (int)MathF.Floor(transform.Position.X),
                (int)MathF.Floor(transform.Position.Y));
            return cell?.Type == CellType.Exit;
        }

        private async Task SaveAsync(
            IEnumerable<EntityInstance> players)
        {
            // EntityPersistence is scoped (it holds a unit of work), this service is a singleton
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<EntityPersistence>().SaveManyAsync(players);
        }

        // The character's name and class, taken at join; a later rename is not reflected
        private static PartyMember NewMember(
            string userId,
            EntityInstance player,
            int level)
        {
            return new PartyMember
            {
                UserID = userId,
                PlayerName = player.GetComponent<OwnershipInstance>()?.Name ?? string.Empty,
                PlayerInstanceID = player.ID,
                EntityDefinitionID = player.DefinitionID,
                Level = level
            };
        }

        private PartyDTO BuildDTO(
            Party party)
        {
            bool finalLevel = party.CurrentLevel >= cacheProvider.Run.GetFinalLevel(party.RunDefinitionID);

            return new PartyDTO
            {
                Code = party.Code,
                OwnerUserID = party.OwnerUserID,
                RunDefinitionID = party.RunDefinitionID,
                StartLevel = party.StartLevel,
                CurrentLevel = party.CurrentLevel,
                FinalLevel = cacheProvider.Run.GetFinalLevel(party.RunDefinitionID),
                State = party.State,
                BossesRemaining = party.BossesRemaining,
                ExitCountdown = party.ExitTimer > 0f ? Constraint.PARTY_EXIT_COUNTDOWN_SECONDS - party.ExitTimer : null,
                Members = party.Members.Select(m =>
                {
                    var entity = worldContext.GetEntity(m.PlayerInstanceID);
                    return new PartyMemberDTO
                    {
                        UserID = m.UserID,
                        PlayerName = m.PlayerName,
                        PlayerInstanceID = m.PlayerInstanceID,
                        EntityDefinitionID = m.EntityDefinitionID,
                        Level = m.Level,
                        IsOnline = IsOnline(m),
                        IsDowned = party.State == PartyState.Running && entity != null && DeathService.IsDowned(entity),
                        ReviveRemaining = m.ReviverCount > 0
                            ? (Constraint.PARTY_REVIVE_SECONDS - m.ReviveProgress) / m.ReviverCount
                            : null,
                        ExitRemaining = finalLevel && m.ExitTimer > 0f ? Constraint.PARTY_EXIT_COUNTDOWN_SECONDS - m.ExitTimer : null
                    };
                }).ToList()
            };
        }
        #endregion

        #region Notify
        private void Notify(
            Party party)
        {
            party.LastSentSignature = Signature(party);
            eventBus.Publish(new PartyUpdatedEvent(
                party.Members.Select(m => m.UserID).ToList(),
                BuildDTO(party)));
            NotifyPendingIfChanged();
        }

        // The travel board lists pending parties for everyone; send the list only when it changes
        private void NotifyPendingIfChanged()
        {
            var pending = parties.Values.Where(p => p.State == PartyState.Pending).OrderBy(p => p.Code).ToList();
            var signature = string.Join(';', pending.Select(p => p.Code + "#" + Signature(p)));
            if (signature == lastPendingSignature)
                return;

            lastPendingSignature = signature;
            eventBus.Publish(new PendingPartiesUpdatedEvent(pending.Select(BuildDTO).ToList()));
        }

        private void NotifyIfChanged(
            Party party)
        {
            // Timers tick every frame; clients only hear about state changes (a countdown or revive starting/stopping, not each step)
            if (Signature(party) != party.LastSentSignature)
                Notify(party);
        }

        private string Signature(
            Party party)
        {
            return string.Join('|',
                party.OwnerUserID, party.State, party.CurrentLevel, party.BossesRemaining, party.ExitTimer > 0f,
                string.Join(',', party.Members.Select(m =>
                {
                    var entity = worldContext.GetEntity(m.PlayerInstanceID);
                    bool downed = entity != null && DeathService.IsDowned(entity);
                    return $"{m.UserID}:{m.Level}:{IsOnline(m)}:{downed}:{m.ReviverCount}:{m.ExitTimer > 0f}";
                })));
        }

        private void PublishRemoved(
            string userId,
            string code,
            string reason)
        {
            eventBus.Publish(new PartyRemovedEvent(userId, code, reason));
        }

        private void PublishRoomChanged(
            EntityInstance player,
            string userId,
            RoomInstanceDTO room)
        {
            eventBus.Publish(new PartyRoomChangedEvent(userId, player.ID, room));
        }
        #endregion
    }
}

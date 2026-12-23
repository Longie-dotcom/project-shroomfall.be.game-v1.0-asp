using Application.Feature.Connection.Command;
using Application.Feature.Connection.Handler;
using Application.Interface.Cache;
using Application.Interface.Cache.WorldDomain;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using Application.Service.WorldService.Persistence;
using AutoMapper;
using Contract.Common;
using Contract.DTO.Definition.WorldDomain;
using Contract.DTO.Feature.Connection.Command;
using Contract.DTO.Feature.Game.Command;
using Contract.Enum.EntityDomain;
using Contract.Enum.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Snapshot.EntityDomain;
using Domain.Snapshot.EntityDomain.Component;
using Moq;
using Xunit;

namespace GameUnitTests
{
    // Create validates before any room is built, so the initialization service is never reached in these cases
    public class UC_CreateSession
    {
        private readonly Mock<IRoomCache> rooms = new();
        private readonly World w = new();
        private readonly Mock<IUnitOfWork> uow = new();
        private readonly Mock<IEntitySnapshotRepository> repo = new();

        public UC_CreateSession()
        {
            uow.Setup(u => u.GetRepository<IEntitySnapshotRepository>()).Returns(repo.Object);
            repo.Setup(r => r.GetPlayerSnapshotByUserIdAsync("u1")).ReturnsAsync(new List<EntitySnapshot>());
        }

        private CreateSessionHandler Sut
        {
            get
            {
                var cache = new Mock<ICacheProvider>();
                cache.Setup(c => c.Room).Returns(rooms.Object);
                return new CreateSessionHandler(null!, cache.Object, uow.Object, w.Context);
            }
        }

        private static EntitySnapshot Session(string id, TutorialStep? step) => new()
        {
            ID = id,
            DefinitionID = "witch",
            Components = new() { new OwnershipSnapshot { UserID = "u1", Name = "Mira", TutorialStep = step } }
        };

        private Task<bool> Finished(params EntitySnapshot[] sessions)
        {
            repo.Setup(r => r.GetPlayerSnapshotByUserIdAsync("u1")).ReturnsAsync(sessions);
            return Sut.HasFinishedTutorial("u1");
        }

        private void DefineRoom(string id, RoomType type, string? playerFrom)
        {
            rooms.Setup(r => r.Get(id)).Returns(new RoomDefinitionDTO { Id = id, Type = type });
            rooms.Setup(r => r.GetSpawnRules(id)).Returns(new List<EntitySpawnRuleDTO>
            {
                new() { Type = SpawnRuleType.Player, EntityDefinitionID = "witch", FromRoomDefinitionID = playerFrom }
            });
        }

        private static CreateSessionDTO Dto(string room, HSV? color = null, string hair = "hair-long") => new()
        {
            RoomDefinitionID = room,
            PlayerName = "Mira",
            Appearance = new UpdatePlayerAppearanceDTO { SkinColor = color ?? new HSV(0.1f, 0.5f, 0.9f), HairID = hair }
        };

        private Task Create(CreateSessionDTO dto) => Sut.Handle(new CreateSessionCommand("u1", dto));

        [Fact]
        public async Task UTCID01_A_PublicRoom_IsRejected()
        {
            DefineRoom("village", RoomType.PublicSpace, null);
            await Assert.ThrowsAsync<BadRequest>(() => Create(Dto("village")));
        }

        [Fact]
        public async Task UTCID02_A_PersonalRoomWithOnlyTravelSpawns_IsRejected()
        {
            DefineRoom("hut", RoomType.PersonalSpace, playerFrom: "village");
            await Assert.ThrowsAsync<BadRequest>(() => Create(Dto("hut")));
        }

        [Fact]
        public async Task UTCID03_A_UnknownRoom_IsRejected()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Create(Dto("nowhere")));
        }

        [Fact]
        public async Task UTCID04_A_SkinColorOutOfRange_IsRejected()
        {
            DefineRoom("witch-house", RoomType.PersonalSpace, null);
            await Assert.ThrowsAsync<BadRequest>(() => Create(Dto("witch-house", new HSV(1.5f, 0f, 0f))));
        }

        [Fact]
        public async Task UTCID05_A_OverlongLayerId_IsRejected()
        {
            DefineRoom("witch-house", RoomType.PersonalSpace, null);
            await Assert.ThrowsAsync<BadRequest>(() => Create(Dto("witch-house", hair: new string('x', 65))));
        }

        [Fact]
        public async Task UTCID06_N_FirstSessionEver_PlaysTutorial()
        {
            Assert.False(await Finished());
        }

        [Fact]
        public async Task UTCID07_N_OnlyUnfinishedSessions_StillPlaysTutorial()
        {
            Assert.False(await Finished(Session("s1", TutorialStep.Story), Session("s2", TutorialStep.DefeatEnemies)));
        }

        [Fact]
        public async Task UTCID08_N_AFinishedSession_SkipsTutorial()
        {
            Assert.True(await Finished(Session("s1", TutorialStep.Move), Session("s2", TutorialStep.Done)));
        }

        [Fact]
        public async Task UTCID09_N_SessionFromBeforeTutorial_CountsAsFinished()
        {
            Assert.True(await Finished(Session("s1", null)));
        }

        [Fact]
        public async Task UTCID10_N_LiveSession_UsesInMemoryStep()
        {
            // Saved at the story, but finished since in RAM
            var ownership = new OwnershipInstance("u1", "room", tutorialStep: TutorialStep.Done);
            w.Player.AddComponent(ownership);

            Assert.True(await Finished(Session("p1", TutorialStep.Story)));
        }
    }

    public class TutorialProgress
    {
        private static OwnershipInstance New(bool playsTutorial)
        {
            var o = new OwnershipInstance("u1", "room");
            o.InitializeNew("Mira", DateTime.UtcNow, playsTutorial);
            return o;
        }

        [Fact]
        public void UTCID01_N_NewSessions_StartAtStoryOrDone()
        {
            Assert.Equal(TutorialStep.Story, New(true).TutorialStep);
            Assert.Equal(TutorialStep.Done, New(false).TutorialStep);
        }

        [Fact]
        public void UTCID02_N_CompletingCurrentStep_MovesToNext()
        {
            var o = New(true);
            Assert.True(o.CompleteTutorialStep(TutorialStep.Story));
            Assert.Equal(TutorialStep.Move, o.TutorialStep);
        }

        [Fact]
        public void UTCID03_A_OutOfOrderOrRepeatedStep_IsIgnored()
        {
            var o = New(true);
            Assert.False(o.CompleteTutorialStep(TutorialStep.Move));
            Assert.True(o.CompleteTutorialStep(TutorialStep.Story));
            Assert.False(o.CompleteTutorialStep(TutorialStep.Story));
            Assert.Equal(TutorialStep.Move, o.TutorialStep);
        }

        [Fact]
        public void UTCID04_N_LastStep_EndsAtDoneAndStays()
        {
            var o = new OwnershipInstance("u1", "room", tutorialStep: TutorialStep.VisitTravelBoard);
            Assert.True(o.CompleteTutorialStep(TutorialStep.VisitTravelBoard));
            Assert.Equal(TutorialStep.Done, o.TutorialStep);
            Assert.False(o.CompleteTutorialStep(TutorialStep.Done));
            Assert.Equal(TutorialStep.Done, o.TutorialStep);
        }
    }

    public class OwnershipSessionDates
    {
        [Fact]
        public void UTCID01_N_InitializeNew_SetsTrimmedNameAndCreatedAt()
        {
            var o = new OwnershipInstance("u1", "room");
            var now = DateTime.UtcNow;
            o.InitializeNew("  Mira ", now);
            Assert.Equal("Mira", o.Name);
            Assert.Equal(now, o.CreatedAt);
            Assert.Null(o.LastLoadedAt);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("abcdefghijklmnopqrstu")] // 21 characters
        public void UTCID02_A_InvalidName_IsRejected(string name)
        {
            Assert.Throws<BadRequest>(() => new OwnershipInstance("u1", "room").InitializeNew(name, DateTime.UtcNow));
        }

        [Fact]
        public async Task UTCID03_N_Save_StampsLastSavedAt()
        {
            var uow = new Mock<IUnitOfWork>();
            uow.Setup(u => u.GetRepository<IEntitySnapshotRepository>()).Returns(Mock.Of<IEntitySnapshotRepository>());
            var mapper = new Mock<IMapper>();
            mapper.Setup(m => m.Map<EntitySnapshot>(It.IsAny<object>())).Returns(new EntitySnapshot());

            var player = new EntityInstance("p1", "witch");
            var ownership = new OwnershipInstance("u1", "room");
            player.AddComponent(ownership);

            var before = DateTime.UtcNow;
            await new EntityPersistence(mapper.Object, uow.Object, null!).SaveManyAsync(new[] { player });

            Assert.NotNull(ownership.LastSavedAt);
            Assert.True(ownership.LastSavedAt >= before);
        }
    }

    public class UC_FetchSession
    {
        private readonly World w = new();
        private readonly Mock<IUnitOfWork> uow = new();
        private readonly Mock<IEntitySnapshotRepository> repo = new();

        public UC_FetchSession()
        {
            uow.Setup(u => u.GetRepository<IEntitySnapshotRepository>()).Returns(repo.Object);
        }

        private static EntitySnapshot Cold(string id, DateTime? created, DateTime? loaded, DateTime? saved) => new()
        {
            ID = id,
            DefinitionID = "witch",
            Components = new() { new OwnershipSnapshot { UserID = "u1", Name = "Mira", CreatedAt = created, LastLoadedAt = loaded, LastSavedAt = saved } }
        };

        private async Task<List<Contract.DTO.Feature.Connection.Response.ExistedSessionEntryDTO>> Fetch(params EntitySnapshot[] snapshots)
        {
            repo.Setup(r => r.GetPlayerSnapshotByUserIdAsync("u1")).ReturnsAsync(snapshots);
            var result = await new FetchSessionHandler(uow.Object, w.Context).Handle(new FetchSessionCommand("u1"));
            return result.Sessions;
        }

        [Fact]
        public async Task UTCID01_N_NeverLoaded_IsNewWithNameClassAndDates()
        {
            var created = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
            var entry = Assert.Single(await Fetch(Cold("s1", created, null, created)));
            Assert.True(entry.IsNew);
            Assert.Equal("Mira", entry.PlayerName);
            Assert.Equal("witch", entry.PlayerDefinitionID);
            Assert.Equal(created, entry.CreatedAt);
            Assert.Equal(created, entry.LastSavedAt);
        }

        [Fact]
        public async Task UTCID02_N_LoadedOnce_IsNotNew()
        {
            var t = DateTime.UtcNow;
            Assert.False(Assert.Single(await Fetch(Cold("s1", t, t, t))).IsNew);
        }

        [Fact]
        public async Task UTCID03_N_OldSessionWithoutDates_IsNotNew()
        {
            var entry = Assert.Single(await Fetch(Cold("s1", null, null, null)));
            Assert.False(entry.IsNew);
            Assert.Null(entry.CreatedAt);
            // Saved before the tutorial existed
            Assert.Equal(TutorialStep.Done, entry.TutorialStep);
        }

        [Fact]
        public async Task UTCID05_N_ColdSession_ReportsSavedTutorialStep()
        {
            var snapshot = Cold("s1", DateTime.UtcNow, null, null);
            snapshot.GetComponent<OwnershipSnapshot>()!.TutorialStep = TutorialStep.MeetOldMan;
            Assert.Equal(TutorialStep.MeetOldMan, Assert.Single(await Fetch(snapshot)).TutorialStep);
        }

        [Fact]
        public async Task UTCID04_N_LiveEntity_UsesInMemoryOwnership()
        {
            var ownership = new OwnershipInstance("u1", "room", "Live");
            ownership.InitializeNew("Live", DateTime.UtcNow);
            ownership.MarkLoaded(DateTime.UtcNow);
            w.Player.AddComponent(ownership);

            var entry = Assert.Single(await Fetch(Cold("p1", DateTime.UtcNow, null, null)));
            Assert.Equal("Live", entry.PlayerName);
            Assert.False(entry.IsNew);
        }
    }
}

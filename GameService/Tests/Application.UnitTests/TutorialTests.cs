using Application.Feature.Game.Command;
using Application.Feature.Game.Handler;
using Application.Interface.Cache;
using Application.Interface.Cache.EntityDomain;
using Application.Interface.Realtime.Events;
using Application.Interface.Utility;
using Application.Service.WorldService;
using Contract;
using Contract.Common;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.Enum.EntityDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.WorldDomain.Spatial;
using Moq;
using Xunit;

namespace GameUnitTests
{
    public class TutorialRooms
    {
        [Theory]
        [InlineData(TutorialStep.Story, TutorialService.HOME_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.Move, TutorialService.HOME_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.BoardBoat, TutorialService.HOME_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.MeetOldMan, TutorialService.LAND_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.DefeatEnemies, TutorialService.LAND_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.UseEnergyPotion, TutorialService.LAND_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.BackHome, TutorialService.LAND_ROOM_DEFINITION_ID)]
        [InlineData(TutorialStep.VisitVillage, null)]
        [InlineData(TutorialStep.Done, null)]
        public void UTCID01_N_EachStep_PlaysInItsRoom(TutorialStep step, string? expected)
        {
            Assert.Equal(expected, TutorialService.GetRoomDefinitionId(step));
        }

        [Fact]
        public void UTCID02_N_OnlyTutorialSpatialIds_CountAsTutorialRooms()
        {
            Assert.True(TutorialService.IsTutorialRoom("tutorial_tutorial-home_p1"));
            Assert.False(TutorialService.IsTutorialRoom("PLAYER_ROOM_u1_abc"));
            Assert.False(TutorialService.IsTutorialRoom("village"));
            Assert.False(TutorialService.IsTutorialRoom(null));
        }

        [Fact]
        public void UTCID03_N_FinishedTutorial_GoesToPersonalRoom()
        {
            var w = new World();
            var service = new TutorialService(null!, null!, w.Context, Mock.Of<ICacheProvider>());
            var ownership = new OwnershipInstance("u1", "PLAYER_ROOM_u1");

            Assert.Equal("PLAYER_ROOM_u1", service.ResolveRoom(w.Player, ownership));
        }

        // First load of a new session: saved in the personal room, which is not in memory, while only the tutorial room is
        [Theory]
        [InlineData(false, "tutorial")]
        [InlineData(true, "personal")]
        public void UTCID04_N_PlayerJoinsWorld_FromALoadedRoom(bool personalRoomLoaded, string expectedRoom)
        {
            var world = new Domain.Runtime.WorldDomain.World();
            world.AddRoom(new RoomSpatial("tutorial", TutorialService.HOME_ROOM_DEFINITION_ID, null));
            if (personalRoomLoaded)
                world.AddRoom(new RoomSpatial("personal", "archer-house", null));

            var context = new WorldContext(Mock.Of<ITelemetryQueue>(), world, world, world);
            var player = new EntityInstance("p1", "archer");
            player.AddComponent(new TransformInstance("personal", 1, new Vector2(3, 4)));

            new ResidencyService(Mock.Of<ITelemetryQueue>(), Mock.Of<IEventBus>(), context, null!).EnsurePlayerResident(player, "tutorial");

            Assert.Same(player, world.GetEntity("p1"));
            Assert.Equal(expectedRoom, player.GetComponent<TransformInstance>()!.RoomSpatialID);
        }
    }

    public class UC_CompleteTutorialStep
    {
        private readonly World w = new();
        private readonly OwnershipInstance ownership;

        public UC_CompleteTutorialStep()
        {
            ownership = new OwnershipInstance("u1", "room", tutorialStep: TutorialStep.Story);
            w.Player.AddComponent(ownership);
        }

        private Task Complete(TutorialStep step) =>
            new CompleteTutorialStepHandler(w.Sessions.Object, new TutorialService(null!, null!, w.Context, Mock.Of<ICacheProvider>()))
                .Handle(new CompleteTutorialStepCommand("u1", step));

        [Fact]
        public async Task UTCID01_N_StoryThenMove_Advance()
        {
            await Complete(TutorialStep.Story);
            await Complete(TutorialStep.Move);
            Assert.Equal(TutorialStep.BoardBoat, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID02_A_StepAheadOfPlayer_IsRejected()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Complete(TutorialStep.Move));
            Assert.Equal(TutorialStep.Story, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID03_A_ServerOnlyStep_IsRejected()
        {
            await Complete(TutorialStep.Story);
            await Complete(TutorialStep.Move);
            await Assert.ThrowsAsync<BadRequest>(() => Complete(TutorialStep.BoardBoat));
            Assert.Equal(TutorialStep.BoardBoat, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID04_N_RetriedStep_IsIgnored()
        {
            await Complete(TutorialStep.Story);
            await Complete(TutorialStep.Story);
            Assert.Equal(TutorialStep.Move, ownership.TutorialStep);
        }
    }

    public class UC_BoardTutorialBoat
    {
        [Fact]
        public async Task UTCID01_A_WrongStep_IsRejected()
        {
            var w = new World();
            w.Player.AddComponent(new OwnershipInstance("u1", "room", tutorialStep: TutorialStep.Move));

            // Rejected before the tutorial service or the migration is reached
            var handler = new BoardTutorialBoatHandler(null!, w.Sessions.Object, w.Context, null!, null!);
            await Assert.ThrowsAsync<BadRequest>(() => handler.Handle(new BoardTutorialBoatCommand("u1")));
        }
    }

    public class UC_TutorialLand
    {
        private const string LandRoomId = "tutorial_tutorial-land_p1";
        private readonly World w = new();
        private readonly Mock<IEntityCache> entities = new();
        private readonly OwnershipInstance ownership;
        private readonly TutorialService tutorial;

        public UC_TutorialLand()
        {
            ownership = new OwnershipInstance("u1", "room", tutorialStep: TutorialStep.MeetOldMan);
            w.Player.AddComponent(ownership);
            w.Player.AddComponent(new TransformInstance(LandRoomId, 0, new Vector2(0, 0)));
            w.Query.Setup(q => q.GetRoom(LandRoomId)).Returns(new RoomSpatial(LandRoomId, TutorialService.LAND_ROOM_DEFINITION_ID, null));

            var cache = new Mock<ICacheProvider>();
            cache.Setup(c => c.Entity).Returns(entities.Object);
            tutorial = new TutorialService(null!, null!, w.Context, cache.Object);
        }

        private Task Complete(TutorialStep step) =>
            new CompleteTutorialStepHandler(w.Sessions.Object, tutorial).Handle(new CompleteTutorialStepCommand("u1", step));

        private Task Meet() => Complete(TutorialStep.MeetOldMan);

        // Every case below fails a check before the room migration
        private Task Finish() =>
            new FinishTutorialLandHandler(null!, w.Sessions.Object, null!, tutorial).Handle(new FinishTutorialLandCommand("u1"));

        [Fact]
        public async Task UTCID02_N_MeetingOldMan_StartsTheFight()
        {
            await Meet();
            Assert.Equal(TutorialStep.DefeatEnemies, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID03_N_SecondMeeting_IsIgnored()
        {
            await Meet();
            await Meet();
            Assert.Equal(TutorialStep.DefeatEnemies, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID05_A_FinishingBeforeBackHome_IsRejected()
        {
            await Meet();
            await Assert.ThrowsAsync<BadRequest>(Finish);
            await Assert.ThrowsAsync<BadRequest>(() => Complete(TutorialStep.BackHome));
        }

        [Fact]
        public async Task UTCID06_A_DefeatWithCreaturesLeft_IsRejected()
        {
            await Meet();
            var shroom = new EntityInstance("s1", "fire-shroom");
            shroom.AddComponent(new TransformInstance(LandRoomId, 0, new Vector2(2, 2)));
            w.Query.Setup(q => q.GetEntities()).Returns(new[] { w.Player, shroom });
            entities.Setup(e => e.Get("fire-shroom")).Returns(new EntityDefinitionDTO { Id = "fire-shroom", Type = EntityType.Creature });

            var ex = await Assert.ThrowsAsync<BadRequest>(() => Complete(TutorialStep.DefeatEnemies));
            Assert.Equal(ResponseCode.ApplicationCode.GameHandlerCode.TutorialEnemiesRemaining, ex.Code);
            Assert.Equal(TutorialStep.DefeatEnemies, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID08_N_LandSteps_LeadToBackHome()
        {
            w.Query.Setup(q => q.GetEntities()).Returns(new[] { w.Player });
            for (var step = TutorialStep.MeetOldMan; step < TutorialStep.BackHome; step++)
                await Complete(step);

            Assert.Equal(TutorialStep.BackHome, ownership.TutorialStep);
        }

        [Fact]
        public void UTCID07_N_CreaturesInOtherRooms_DoNotCount()
        {
            var shroom = new EntityInstance("s1", "fire-shroom");
            shroom.AddComponent(new TransformInstance("village", 0, new Vector2(2, 2)));
            w.Query.Setup(q => q.GetEntities()).Returns(new[] { w.Player, shroom });
            entities.Setup(e => e.Get("fire-shroom")).Returns(new EntityDefinitionDTO { Id = "fire-shroom", Type = EntityType.Creature });

            Assert.False(tutorial.HasCreatures(LandRoomId));
        }
    }
}

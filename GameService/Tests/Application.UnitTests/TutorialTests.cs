using Application.Feature.Game.Command;
using Application.Feature.Game.Handler;
using Application.Interface.Cache;
using Application.Interface.Cache.EntityDomain;
using Application.Interface.Cache.WorldDomain;
using Application.Service.WorldService;
using Contract;
using Contract.Common;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.DTO.Definition.WorldDomain;
using Contract.Enum.EntityDomain;
using Contract.Enum.WorldDomain;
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
            new CompleteTutorialStepHandler(w.Sessions.Object, w.Context).Handle(new CompleteTutorialStepCommand("u1", step));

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
        private const string HomeRoomId = "tutorial_tutorial-home_p1";
        private readonly World w = new();
        private readonly Mock<IRoomCache> rooms = new();
        private readonly OwnershipInstance ownership;

        public UC_BoardTutorialBoat()
        {
            ownership = new OwnershipInstance("u1", "room", tutorialStep: TutorialStep.BoardBoat);
            w.Player.AddComponent(ownership);
            w.Query.Setup(q => q.GetRoom(HomeRoomId)).Returns(new RoomSpatial(HomeRoomId, TutorialService.HOME_ROOM_DEFINITION_ID, null));
        }

        private TutorialService Tutorial
        {
            get
            {
                var cache = new Mock<ICacheProvider>();
                cache.Setup(c => c.Room).Returns(rooms.Object);
                return new TutorialService(null!, null!, w.Context, cache.Object);
            }
        }

        // The migration is never reached in these cases: every one fails a check first
        private Task Board() =>
            new BoardTutorialBoatHandler(null!, w.Sessions.Object, w.Context, null!, Tutorial).Handle(new BoardTutorialBoatCommand("u1"));

        private void StandAt(float x, float y, CellType cell)
        {
            w.Player.AddComponent(new TransformInstance(HomeRoomId, 0, new Vector2(x, y)));
            rooms.Setup(r => r.GetTopCell(TutorialService.HOME_ROOM_DEFINITION_ID, (int)MathF.Floor(x), (int)MathF.Floor(y)))
                .Returns(new CellDTO { Type = cell });
        }

        [Fact]
        public void UTCID01_N_OnExitTile_CountsAsOnBoat()
        {
            StandAt(3.5f, -2.2f, CellType.Exit);
            Assert.True(Tutorial.IsOnExit(w.Player, TutorialService.HOME_ROOM_DEFINITION_ID));
        }

        [Fact]
        public async Task UTCID02_A_NotOnBoat_IsRejected()
        {
            StandAt(1f, 1f, CellType.Walkable);
            await Assert.ThrowsAsync<BadRequest>(Board);
            Assert.Equal(TutorialStep.BoardBoat, ownership.TutorialStep);
        }

        [Fact]
        public async Task UTCID03_A_WrongStep_IsRejected()
        {
            StandAt(3.5f, -2.2f, CellType.Exit);
            ownership.CompleteTutorialStep(TutorialStep.BoardBoat);
            await Assert.ThrowsAsync<BadRequest>(Board);
        }

        [Fact]
        public void UTCID04_A_ExitOutsideTutorialRoom_DoesNotCount()
        {
            w.Player.AddComponent(new TransformInstance("village", 0, new Vector2(0, 0)));
            rooms.Setup(r => r.GetTopCell(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>())).Returns(new CellDTO { Type = CellType.Exit });
            Assert.False(Tutorial.IsOnExit(w.Player, TutorialService.HOME_ROOM_DEFINITION_ID));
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

        private Task Meet() =>
            new CompleteTutorialStepHandler(w.Sessions.Object, w.Context).Handle(new CompleteTutorialStepCommand("u1", TutorialStep.MeetOldMan));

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
        public async Task UTCID05_A_FinishingBeforeMeeting_IsRejected()
        {
            await Assert.ThrowsAsync<BadRequest>(Finish);
        }

        [Fact]
        public async Task UTCID06_A_FinishingWithCreaturesLeft_IsRejected()
        {
            await Meet();
            var shroom = new EntityInstance("s1", "fire-shroom");
            shroom.AddComponent(new TransformInstance(LandRoomId, 0, new Vector2(2, 2)));
            w.Query.Setup(q => q.GetEntities()).Returns(new[] { w.Player, shroom });
            entities.Setup(e => e.Get("fire-shroom")).Returns(new EntityDefinitionDTO { Id = "fire-shroom", Type = EntityType.Creature });

            var ex = await Assert.ThrowsAsync<BadRequest>(Finish);
            Assert.Equal(ResponseCode.ApplicationCode.GameHandlerCode.TutorialEnemiesRemaining, ex.Code);
            Assert.Equal(TutorialStep.DefeatEnemies, ownership.TutorialStep);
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

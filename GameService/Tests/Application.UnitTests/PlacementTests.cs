using Application.Interface.Cache;
using Application.Interface.Cache.WorldDomain;
using Application.Service.EntityService;
using Contract;
using Contract.Common;
using Contract.DTO.Definition.WorldDomain;
using Contract.Enum.EntityDomain;
using Contract.Enum.WorldDomain;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.WorldDomain.Spatial;
using Domain.Shared;
using Moq;
using Xunit;

namespace GameUnitTests
{
    // A 1x1 non-blocking decoration already sits at (1.5, 1.5)
    public class PlacementOverlap
    {
        private readonly World w = new();
        private readonly Mock<IRoomCache> roomCache = new();
        private readonly RoomSpatial room = new("r1", "room-def", null);
        private readonly CollisionService sut;

        public PlacementOverlap()
        {
            var cache = new Mock<ICacheProvider>();
            cache.Setup(c => c.Room).Returns(roomCache.Object);
            roomCache.Setup(r => r.GetTopCell("room-def", It.IsAny<int>(), It.IsAny<int>()))
                .Returns(new CellDTO { Type = CellType.Walkable });
            w.Query.Setup(q => q.GetRoom("r1")).Returns(room);
            sut = new CollisionService(cache.Object, w.Context);

            var existing = new EntityInstance("a", "flower");
            existing.AddComponent(new TransformInstance("r1", 0, new Vector2(1.5f, 1.5f)));
            existing.AddComponent(Flower());
            var (cx, cy, x, y) = ChunkMath.ToChunk(1, 1, Constraint.CHUNK_SIZE);
            room.AddEntity(existing, cx, cy, x, y, 0);
        }

        private static CollisionInstance Flower() =>
            new(Guid.Empty, new BoxShape(1, 1, false), new Vector2(0, 0), CollisionLayer.Wall, CollisionLayer.None);

        private bool Free(float x, float y) =>
            sut.IsPlacementFree(new CollisionBody("new", "r1", new Vector2(x, y), new Vector2(0, 0), 0,
                new BoxShape(1, 1, false), CollisionLayer.Wall, CollisionLayer.None));

        [Fact]
        public void SideBySide_IsAllowed() => Assert.True(Free(2.5f, 1.5f));

        [Fact]
        public void HalfTileOverlap_IsRejected() => Assert.False(Free(2.0f, 1.5f));

        [Fact]
        public void SameSpot_IsRejected() => Assert.False(Free(1.5f, 1.5f));

        [Fact]
        public void NonWalkableTile_IsRejected()
        {
            roomCache.Setup(r => r.GetTopCell("room-def", It.IsAny<int>(), It.IsAny<int>()))
                .Returns(new CellDTO { Type = CellType.NonWalkable });
            Assert.False(Free(5.5f, 5.5f));
        }
    }
}

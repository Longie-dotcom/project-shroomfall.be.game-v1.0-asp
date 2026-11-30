using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Feature.Game.Command;
using Contract.Grpc.Player;
using Grpc.Core;

namespace API.GrpcService
{
    public class PlayerGrpcService : PlayerService.PlayerServiceBase
    {
        #region Attributes
        private readonly IDispatcher dispatcher;
        #endregion

        #region Properties
        #endregion

        public PlayerGrpcService(
            IDispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
        }

        #region Methods
        public override async Task<GetPlayerOwnerResponse> GetPlayerOwner(
            GetPlayerOwnerRequest request,
            ServerCallContext context)
        {
            var userId = await dispatcher.Send<GetPlayerOwnerCommand, string?>(
                new GetPlayerOwnerCommand(request.PlayerInstanceId));

            return new GetPlayerOwnerResponse
            {
                UserId = userId ?? string.Empty
            };
        }

        public override async Task<KickPlayerResponse> KickPlayer(
            KickPlayerRequest request,
            ServerCallContext context)
        {
            await dispatcher.Send<KickPlayerCommand>(
                new KickPlayerCommand(request.UserId, request.Reason));

            return new KickPlayerResponse();
        }
        #endregion
    }
}

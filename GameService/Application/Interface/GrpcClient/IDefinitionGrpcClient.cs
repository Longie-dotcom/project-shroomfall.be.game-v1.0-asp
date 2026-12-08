namespace Application.Interface.GrpcClient
{
    public interface IDefinitionGrpcClient
    {
        Task RequestGameStartupAsync(
            CancellationToken cancellationToken = default);

        // Asks for the whole cache again without rebooting the world (after a missed partial release)
        Task RequestFullResyncAsync(
            CancellationToken cancellationToken = default);
    }
}
using Application.Feature;
using Application.Feature.Abstraction;
using Application.Feature.Admin.Command;
using Application.Feature.Admin.Handler;
using Application.Feature.Connection.Command;
using Application.Feature.Connection.Handler;
using Application.Feature.Game.Command;
using Application.Feature.Game.Handler;
using Application.Feature.Party.Command;
using Application.Feature.Party.Handler;
using Application.Feature.Payment.Command;
using Application.Feature.Payment.Handler;
using Application.Feature.Quest.Command;
using Application.Feature.Quest.Handler;
using Contract.DTO.Feature.Admin.Command;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Abstraction;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Feature.Design.Response;
using Contract.DTO.Feature.Game.Response;
using Contract.DTO.Feature.Party.Response;
using Contract.DTO.Runtime.MetaDomain;
using Contract.DTO.Runtime.WorldDomain;
using Microsoft.Extensions.DependencyInjection;

namespace Application.Configuration
{
    public static class FeatureConfiguration
    {
        #region Attributes
        #endregion

        #region Properties
        #endregion

        #region Methods
        public static IServiceCollection AddFeatureConfiguration(
            this IServiceCollection services)
        {
            // CORE FEATURE
            services.AddScoped<IDispatcher, Dispatcher>();

            // ADMIN FEATURE
            services.AddScoped<IHandler<FetchRoomInstanceCommand, RoomInstanceDTO>, FetchRoomInstanceHandler>();
            services.AddScoped<IHandler<FetchRoomSpatialsCommand, List<RoomSpatialDTO>>, FetchRoomSpatialsHandler>();
            services.AddScoped<IHandler<PushNotificationCommand, NotificationDTO>, PushNotificationHandler>();

            // CONNECTION FEATURE
            services.AddScoped<IHandler<BanPlayerCommand>, BanPlayerHandler>();
            services.AddScoped<IHandler<CreateSessionCommand>, CreateSessionHandler>();
            services.AddScoped<IHandler<FetchSessionCommand, ExistedSessionDTO>, FetchSessionHandler>();
            services.AddScoped<IHandler<LoadSessionCommand, SaveGameDTO>, LoadSessionHandler>();
            services.AddScoped<IHandler<ResyncSessionCommand, SaveGameDTO>, ResyncSessionHandler>();
            services.AddScoped<IHandler<UnloadSessionCommand>, UnloadSessionHandler>();
            services.AddScoped<IHandler<UserConnectCommand>, UserConnectHandler>();
            services.AddScoped<IHandler<UserDisconnectCommand>, UserDisconnectHandler>();

            // GAME FEATURE
            services.AddScoped<IHandler<BackHomeCommand, SaveGameDTO>, BackHomeHandler>();
            services.AddScoped<IHandler<BoardTutorialBoatCommand, SaveGameDTO>, BoardTutorialBoatHandler>();
            services.AddScoped<IHandler<BuyItemCommand>, BuyItemHandler>();
            services.AddScoped<IHandler<CompleteTutorialStepCommand>, CompleteTutorialStepHandler>();
            services.AddScoped<IHandler<FinishTutorialLandCommand, SaveGameDTO>, FinishTutorialLandHandler>();
            services.AddScoped<IHandler<CraftItemCommand>, CraftItemHandler>();
            services.AddScoped<IHandler<ChatCommand>, ChatHandler>();
            services.AddScoped<IHandler<DropItemCommand>, DropItemHandler>();
            services.AddScoped<IHandler<DestroyWorldObjectCommand>, DestroyWorldObjectHandler>();
            services.AddScoped<IHandler<EnterHubCommand, SaveGameDTO>, EnterHubHandler>();
            services.AddScoped<IHandler<FetchChatsCommand, List<ChatDTO>>, FetchChatsHandler>();
            services.AddScoped<IHandler<FetchNotificationsCommand, List<NotificationDTO>>, FetchNotificationsHandler>();
            services.AddScoped<IHandler<FetchTopPlayersCommand, List<TopPlayerDTO>>, FetchTopPlayersHandler>();
            services.AddScoped<IHandler<GetPlayerOwnerCommand, string?>, GetPlayerOwnerHandler>();
            services.AddScoped<IHandler<MoveCommand>, MoveHandler>();
            services.AddScoped<IHandler<SellItemCommand>, SellItemHandler>();
            services.AddScoped<IHandler<UpdateAppearanceCommand>, UpdateAppearanceHandler>();
            services.AddScoped<IHandler<UpdateOwnershipCommand>, UpdateOwnershipHandler>();
            services.AddScoped<IHandler<UpgradeItemCommand>, UpgradeItemHandler>();
            services.AddScoped<IHandler<UseItemCommand>, UseItemHandler>();
            services.AddScoped<IHandler<UserRefreshCommand, DefinitionSnapshotDTO?>, UserRefreshHandler>();

            // PARTY FEATURE
            services.AddScoped<IHandler<FetchPartiesCommand, List<PartyDTO>>, FetchPartiesHandler>();
            services.AddScoped<IHandler<FetchMyPartyCommand, PartyDTO?>, FetchMyPartyHandler>();
            services.AddScoped<IHandler<CreatePartyCommand, PartyDTO>, CreatePartyHandler>();
            services.AddScoped<IHandler<JoinPartyCommand, PartyDTO>, JoinPartyHandler>();
            services.AddScoped<IHandler<LeavePartyCommand>, LeavePartyHandler>();
            services.AddScoped<IHandler<KickPartyMemberCommand>, KickPartyMemberHandler>();
            services.AddScoped<IHandler<StartPartyRunCommand>, StartPartyRunHandler>();

            // QUEST FEATURE
            services.AddScoped<IHandler<AcceptQuestCommand, QuestInstanceDTO>, AcceptQuestHandler>();
            services.AddScoped<IHandler<CreateQuestCommand>, CreateQuestHandler>();
            services.AddScoped<IHandler<GachaRewardCommand, ItemInstanceDTO>, GachaRewardHandler>();
            services.AddScoped<IHandler<QueryQuestsCommand, PagedResponseDTO<QuestInstanceDTO>>, QueryQuestsHandler>();
            services.AddScoped<IHandler<SubmitQuestResultCommand>, SubmitQuestResultHandler>();

            // PAYMENT FEATURE
            services.AddScoped<IHandler<CreditCurrencyCommand, bool>, CreditCurrencyHandler>();

            return services;
        }
        #endregion
    }
}
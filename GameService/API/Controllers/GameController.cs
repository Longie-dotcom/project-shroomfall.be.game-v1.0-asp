using API.Helper;
using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Contract.DTO.Feature.Admin.Command;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Feature.Design.Command;
using Contract.DTO.Feature.Design.Response;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Feature.Game.Response;
using Contract.Enum.EntityDomain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class GameController : ControllerBase
    {
        #region Attributes
        private readonly IDispatcher dispatcher;
        #endregion

        #region Properties
        #endregion

        public GameController(
            IDispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
        }

        #region Methods
        [Authorize]
        [HttpPost("back-home")]
        public async Task<IActionResult> BackHome()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var snapshot = await dispatcher.Send<BackHomeCommand, SaveGameDTO>(
                new BackHomeCommand(userId)
            );

            return Ok(snapshot);
        }

        [Authorize]
        [HttpPost("craft-item")]
        public async Task<IActionResult> CraftItem(
            [FromBody] CraftItemDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<CraftItemCommand>(
                new CraftItemCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("upgrade-item")]
        public async Task<IActionResult> UpgradeItem(
            [FromBody] UpgradeItemDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<UpgradeItemCommand>(
                new UpgradeItemCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("buy-item")]
        public async Task<IActionResult> BuyItem(
            [FromBody] BuyItemDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<BuyItemCommand>(
                new BuyItemCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("sell-item")]
        public async Task<IActionResult> SellItem(
            [FromBody] SellItemDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<SellItemCommand>(
                new SellItemCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("drop-item")]
        public async Task<IActionResult> DropItem(
            [FromBody] DropItemDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<DropItemCommand>(
                new DropItemCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("destroy-world-object/{entityInstanceId}")]
        public async Task<IActionResult> DestroyWorldObject(
            [FromRoute] string entityInstanceId)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<DestroyWorldObjectCommand>(
                new DestroyWorldObjectCommand(userId, entityInstanceId)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("tutorial/complete/{step}")]
        public async Task<IActionResult> CompleteTutorialStep(
            [FromRoute] TutorialStep step)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<CompleteTutorialStepCommand>(
                new CompleteTutorialStepCommand(userId, step)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("tutorial/board-boat")]
        public async Task<IActionResult> BoardTutorialBoat()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var snapshot = await dispatcher.Send<BoardTutorialBoatCommand, SaveGameDTO>(
                new BoardTutorialBoatCommand(userId)
            );

            return Ok(snapshot);
        }

        [Authorize]
        [HttpPost("tutorial/finish-land")]
        public async Task<IActionResult> FinishTutorialLand()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var snapshot = await dispatcher.Send<FinishTutorialLandCommand, SaveGameDTO>(
                new FinishTutorialLandCommand(userId)
            );

            return Ok(snapshot);
        }

        [Authorize]
        [HttpPost("enter-hub/{hubRoomSpatialId}")]
        public async Task<IActionResult> EnterHub(
            [FromRoute] string hubRoomSpatialId)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var snapshot = await dispatcher.Send<EnterHubCommand, SaveGameDTO>(
                new EnterHubCommand(userId, hubRoomSpatialId)
            );

            return Ok(snapshot);
        }

        [Authorize]
        [HttpPut("appearance")]
        public async Task<IActionResult> UpdateAppearance(
            [FromBody] UpdatePlayerAppearanceDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<UpdateAppearanceCommand>(
                new UpdateAppearanceCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpGet("chats")]
        public async Task<ActionResult<List<ChatDTO>>> GetChats()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<FetchChatsCommand, List<ChatDTO>>(
                new FetchChatsCommand(userId)
            );

            return Ok(result);
        }

        [Authorize]
        [HttpGet("notifications")]
        public async Task<ActionResult<List<NotificationDTO>>> GetNotifications()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<FetchNotificationsCommand, List<NotificationDTO>>(
                new FetchNotificationsCommand(userId)
            );

            return Ok(result);
        }

        [Authorize]
        [HttpGet("top-players")]
        public async Task<ActionResult<List<TopPlayerDTO>>> GetTopPlayers(
            [FromQuery] TopPlayerQueryDTO dto)
        {
            var result = await dispatcher.Send<FetchTopPlayersCommand, List<TopPlayerDTO>>(
                new FetchTopPlayersCommand(dto)
            );

            return Ok(result);
        }

        [Authorize]
        [HttpPut("ownership")]
        public async Task<IActionResult> UpdateOwnership(
            [FromBody] UpdatePlayerOwnershipDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<UpdateOwnershipCommand>(
                new UpdateOwnershipCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpPost("use-item")]
        public async Task<IActionResult> UseItem(
            [FromBody] UseItemDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<UseItemCommand>(
                new UseItemCommand(userId, dto)
            );

            return NoContent();
        }

        [Authorize]
        [HttpGet("{version}")]
        public async Task<ActionResult<DefinitionSnapshotDTO?>> UserRefresh(
            string version)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<UserRefreshCommand, DefinitionSnapshotDTO?>(
                new UserRefreshCommand(userId, new UserRefreshDTO { DefinitionVersion = version })
            );

            return Ok(result);
        }
        #endregion
    }
}
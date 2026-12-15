using API.Helper;
using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Contract.DTO.Feature.Party.Command;
using Contract.DTO.Feature.Party.Response;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PartyController : ControllerBase
    {
        #region Attributes
        private readonly IDispatcher dispatcher;
        #endregion

        #region Properties
        #endregion

        public PartyController(
            IDispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
        }

        #region Methods
        [Authorize]
        [HttpGet]
        public async Task<ActionResult<List<PartyDTO>>> GetParties()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<FetchPartiesCommand, List<PartyDTO>>(
                new FetchPartiesCommand(userId));

            return Ok(result);
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<ActionResult<PartyDTO>> GetMyParty()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<FetchMyPartyCommand, PartyDTO?>(
                new FetchMyPartyCommand(userId));

            return result == null ? NoContent() : Ok(result);
        }

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<PartyDTO>> CreateParty(
            [FromBody] CreatePartyDTO dto)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<CreatePartyCommand, PartyDTO>(
                new CreatePartyCommand(userId, dto));

            return Ok(result);
        }

        [Authorize]
        [HttpPost("join/{code}")]
        public async Task<ActionResult<PartyDTO>> JoinParty(
            [FromRoute] string code)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            var result = await dispatcher.Send<JoinPartyCommand, PartyDTO>(
                new JoinPartyCommand(userId, code));

            return Ok(result);
        }

        [Authorize]
        [HttpPost("leave")]
        public async Task<IActionResult> LeaveParty()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<LeavePartyCommand>(
                new LeavePartyCommand(userId));

            return NoContent();
        }

        [Authorize]
        [HttpPost("kick/{targetUserId}")]
        public async Task<IActionResult> KickMember(
            [FromRoute] string targetUserId)
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<KickPartyMemberCommand>(
                new KickPartyMemberCommand(userId, targetUserId));

            return NoContent();
        }

        [Authorize]
        [HttpPost("start")]
        public async Task<IActionResult> StartRun()
        {
            var (userId, googleId, role) = ClaimReader.GetIdentity(User);

            await dispatcher.Send<StartPartyRunCommand>(
                new StartPartyRunCommand(userId));

            return NoContent();
        }
        #endregion
    }
}

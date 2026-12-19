using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using static Relay.Api.ServiceCollectionExtensions;

using Relay.Core.Extensions;
using Relay.Core.Features.Persons.Commands.SetDeputy;
using Relay.Core.Features.Persons.Commands.StorePersonGuid;
using Relay.Core.Features.Persons.Queries.CheckIsManager;
using Relay.Core.Features.Persons.Queries.CheckPersonExists;
using Relay.Core.Features.Persons.Queries.GetDeputy;
using Relay.Core.Features.Persons.Queries.GetPersonByGuid;
using Relay.Core.Features.Persons.Queries.SearchPeople;
using Relay.Core.Features.Persons.Contracts.Commands.SetDeputy;
using Relay.Core.Features.Persons.Contracts.Commands.StorePersonGuid;
using Relay.Core.Features.Persons.Contracts.Queries.CheckIsManager;
using Relay.Core.Features.Persons.Contracts.Queries.CheckPersonExists;
using Relay.Core.Features.Persons.Contracts.Queries.GetDeputy;
using Relay.Core.Features.Persons.Contracts.Queries.GetPersonByGuid;
using Relay.Core.Features.Persons.Contracts.Queries.SearchPeople;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/people")]
[Authorize]
public class PeopleV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet("{guid}")]
    [ProducesResponseType(typeof(GetPersonByGuidResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetPersonByGuidResponse>> GetByGuid(string guid, CancellationToken cancellationToken)
    {
        var query = new GetPersonByGuidQuery(guid);
        var response = await mediator.Send(query, cancellationToken);

        if (response.Person == null)
            return NoContent();

        return Ok(response);
    }

    [HttpGet("search")]
    [EnableRateLimiting(SearchRateLimitPolicy)]
    [ProducesResponseType(typeof(SearchPeopleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SearchPeopleResponse>> Search(
        [FromQuery] string value,
        [FromQuery] int maxResults = 10,
        [FromQuery] int primaryLocality = 0,
        CancellationToken cancellationToken = default)
    {
        var query = new SearchPeopleQuery(value, maxResults, primaryLocality);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("{departmentId}/manager")]
    [ProducesResponseType(typeof(CheckIsManagerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckIsManagerResponse>> IsManager(int departmentId, CancellationToken cancellationToken)
    {
        if (User.IsSuperAdmin())
        {
            return Ok(new CheckIsManagerResponse { IsManager = true });
        }

        var userGuid = User.GetGuid();
        var query = new CheckIsManagerQuery(departmentId, userGuid);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("exists")]
    [ProducesResponseType(typeof(CheckPersonExistsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckPersonExistsResponse>> Exists([FromQuery] string guid, CancellationToken cancellationToken)
    {
        var query = new CheckPersonExistsQuery(guid);
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }

    [HttpGet("deputy")]
    [ProducesResponseType(typeof(GetDeputyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetDeputyResponse>> GetDeputy([FromQuery] Guid userGuid, CancellationToken cancellationToken)
    {
        var query = new GetDeputyQuery(userGuid);
        var response = await mediator.Send(query, cancellationToken);

        if (response.Deputy == null)
            return NoContent();

        return Ok(response);
    }

    [HttpPost("deputy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SetDeputy([FromBody] SetDeputyRequest request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.GetGuid(), out var delegatorGuid))
            return Unauthorized();

        var command = new SetDeputyCommand(delegatorGuid, request.NewDeputy);
        await mediator.Send(command, cancellationToken);

        return Ok();
    }

    [HttpPost("store-guid")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> StoreGuid([FromBody] StorePersonGuidRequest request, CancellationToken cancellationToken)
    {
        _ = request;

        var command = new StorePersonGuidCommand(User.GetGuid());
        await mediator.Send(command, cancellationToken);

        return Created();
    }
}

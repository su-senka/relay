using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Tags.Queries.GetAllTags;
using Relay.Core.Features.Tags.Queries.SearchTagsByName;
using Relay.Core.Features.Tags.Contracts.Queries.GetAllTags;
using Relay.Core.Features.Tags.Contracts.Queries.SearchTagsByName;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tags")]
[Authorize]
public class TagsV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetAllTagsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAllTagsResponse>> GetAllTags(CancellationToken cancellationToken)
    {
        var query = new GetAllTagsQuery();
        var tags = await mediator.Send(query, cancellationToken);

        var response = new GetAllTagsResponse
        {
            Tags = tags
        };

        return Ok(response);
    }

    [HttpGet("search")]
    [ProducesResponseType(typeof(SearchTagsByNameResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SearchTagsByNameResponse>> SearchTagsByName(
        [FromQuery] string name,
        CancellationToken cancellationToken)
    {
        var query = new SearchTagsByNameQuery(name);
        var tags = await mediator.Send(query, cancellationToken);

        var response = new SearchTagsByNameResponse
        {
            Tags = tags
        };

        return Ok(response);
    }
}

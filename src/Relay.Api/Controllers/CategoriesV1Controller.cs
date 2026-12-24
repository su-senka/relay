using Asp.Versioning;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Categories.Commands.AddCategory;
using Relay.Core.Features.Categories.Commands.DeleteCategory;
using Relay.Core.Features.Categories.Commands.UpdateCategory;
using Relay.Core.Features.Categories.Queries.CheckCategoryHasAssignments;
using Relay.Core.Features.Categories.Queries.CheckCategoryNameExists;
using Relay.Core.Features.Categories.Queries.GetAllCategories;
using Relay.Core.Features.Categories.Contracts.Commands.AddCategory;
using Relay.Core.Features.Categories.Contracts.Commands.UpdateCategory;
using Relay.Core.Features.Categories.Contracts.Queries.CheckCategoryNameExists;
using Relay.Core.Features.Categories.Contracts.Queries.GetAllCategories;

namespace Relay.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/categories")]
[Authorize]
public class CategoriesV1Controller(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(GetAllCategoriesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GetAllCategoriesResponse>> GetAll(
        [FromQuery] int departmentId,
        CancellationToken cancellationToken)
    {
        var query = new GetAllCategoriesQuery(departmentId);
        var categories = await mediator.Send(query, cancellationToken);

        var response = new GetAllCategoriesResponse
        {
            Categories = categories
        };

        return Ok(response);
    }

    [HttpGet("exists")]
    [ProducesResponseType(typeof(CheckCategoryNameExistsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CheckCategoryNameExistsResponse>> Exists(
        [FromQuery] string name,
        [FromQuery] int departmentId,
        CancellationToken cancellationToken)
    {
        var query = new CheckCategoryNameExistsQuery(name, departmentId);
        var exists = await mediator.Send(query, cancellationToken);

        var response = new CheckCategoryNameExistsResponse
        {
            Exists = exists
        };

        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> Add(
        [FromBody] AddCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AddCategoryCommand(request.Name, request.DepartmentId);
        await mediator.Send(command, cancellationToken);

        return Created();
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> Update(
        [FromRoute] int id,
        [FromBody] UpdateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateCategoryCommand(id, request.Name, request.DepartmentId);
        await mediator.Send(command, cancellationToken);

        return Ok();
    }

    [HttpGet("{id:int}/has-assignments")]
    [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> HasAssignments([FromRoute] int id, CancellationToken cancellationToken)
        => Ok(new { hasAssignments = await mediator.Send(new CheckCategoryHasAssignmentsQuery(id), cancellationToken) });

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete([FromRoute] int id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteCategoryCommand(id), cancellationToken);
        return NoContent();
    }
}

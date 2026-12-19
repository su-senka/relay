using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Relay.Api.Controllers;

[Authorize]
[ApiController]
public class ApiController : ControllerBase;

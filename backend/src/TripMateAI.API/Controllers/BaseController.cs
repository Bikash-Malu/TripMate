using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>Shared by every controller: gives them the id of the signed-in user.</summary>
[ApiController]
public abstract class BaseController : ControllerBase
{
    private readonly ICurrentUser _currentUser;

    protected BaseController(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    protected Guid CurrentUserId => _currentUser.UserId!.Value;
}

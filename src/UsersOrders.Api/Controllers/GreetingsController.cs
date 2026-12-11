using Microsoft.AspNetCore.Mvc;

namespace UsersOrders.Api.Controllers;

[ApiController]
[Route("api/greetings")]
public class GreetingsController : ControllerBase
{
     [HttpGet]
     public string Get() => "Hello PAD";
}

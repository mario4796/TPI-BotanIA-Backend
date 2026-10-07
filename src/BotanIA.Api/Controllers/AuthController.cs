using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class AuthController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

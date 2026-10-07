using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class GuidanceController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class DevicesController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

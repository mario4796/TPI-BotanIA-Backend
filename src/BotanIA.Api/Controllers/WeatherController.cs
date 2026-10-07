using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class WeatherController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

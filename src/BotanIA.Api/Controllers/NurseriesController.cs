using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class NurseriesController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

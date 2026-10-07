using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class PlantsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

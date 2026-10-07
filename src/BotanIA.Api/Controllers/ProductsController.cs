using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers
{
    public class ProductsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}

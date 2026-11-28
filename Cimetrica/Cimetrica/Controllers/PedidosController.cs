using Microsoft.AspNetCore.Mvc;

namespace Cimetrica.Controllers
{
    public class PedidosController : Controller
    {
        public IActionResult Index()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("Rol")))
                return RedirectToAction("Login", "Acceso");

            return View();
        }
    }
}
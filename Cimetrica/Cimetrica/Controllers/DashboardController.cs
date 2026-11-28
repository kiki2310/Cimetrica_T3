using Microsoft.AspNetCore.Mvc;

namespace Cimetrica.Controllers
{
    public class DashboardController : Controller
    {
        public IActionResult Index()
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Finanzas") return RedirectToAction("Index", "Pedidos");

            return View();
        }
    }
}
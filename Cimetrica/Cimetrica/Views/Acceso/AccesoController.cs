using Microsoft.AspNetCore.Mvc;

namespace Cimetrica.Controllers 
{
    public class AccesoController : Controller
    {
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(string usuario, string password)
        {
            // simulacion sin bd
            if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(password) || usuario.ToLower() == "error")
            {
                // flujo alternativo
                ViewBag.Error = "Credenciales invalidas";
                return View();
            }

            // redirigir:
            return RedirectToAction("Index", "Home");
        }
    }
}
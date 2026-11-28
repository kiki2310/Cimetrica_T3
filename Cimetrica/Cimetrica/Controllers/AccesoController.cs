using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Cimetrica.Controllers
{
    public class AccesoController : Controller
    {
        private readonly string _cadenaSql;

        public AccesoController(IConfiguration config)
        {
            _cadenaSql = config.GetConnectionString("CadenaSQL")!;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(string usuario, string password)
        {
            if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Credenciales inválidas. Completa todos los campos.";
                return View();
            }

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                string query = @"SELECT IdUsuario, NombreCompleto, Usuario, Rol 
                                 FROM Usuarios 
                                 WHERE Usuario = @usuario AND Password = @password AND Activo = 1";

                SqlCommand cmd = new SqlCommand(query, con);
                cmd.Parameters.AddWithValue("@usuario", usuario.Trim());
                cmd.Parameters.AddWithValue("@password", password.Trim());

                con.Open();
                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    if (dr.Read())
                    {
                        int idUsuario = Convert.ToInt32(dr["IdUsuario"]);
                        string nombreCompleto = dr["NombreCompleto"].ToString()!;
                        string rol = dr["Rol"].ToString()!;

                        //guardar datos sesion
                        HttpContext.Session.SetInt32("IdUsuario", idUsuario);
                        HttpContext.Session.SetString("NombreCompleto", nombreCompleto);
                        HttpContext.Session.SetString("Rol", rol);

                        dr.Close();

                        //regitrar ultima hora de acceso (CU0)
                        SqlCommand cmdUpdate = new SqlCommand("UPDATE Usuarios SET UltimoAcceso = GETDATE() WHERE IdUsuario = @id", con);
                        cmdUpdate.Parameters.AddWithValue("@id", idUsuario);
                        cmdUpdate.ExecuteNonQuery();

                        //redireccion por rol
                        if (rol == "Admin" || rol == "Finanzas")
                        {
                            return RedirectToAction("Index", "Dashboard");
                        }
                        else
                        {
                            //vendedor y chofer directo a pedidos, no a la dashboar
                            return RedirectToAction("Index", "Pedidos");
                        }
                    }
                    else
                    {
                        ViewBag.Error = "Credenciales inválidas. Usuario o contraseña incorrectos.";
                        return View();
                    }
                }
            }
        }

        public IActionResult CerrarSesion()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Acceso");
        }
    }
}
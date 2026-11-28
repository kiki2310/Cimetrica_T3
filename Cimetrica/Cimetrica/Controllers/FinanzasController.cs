using Cimetrica.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Cimetrica.Controllers
{
    public class FinanzasController : Controller
    {
        private readonly string _cadenaSql;

        public FinanzasController(IConfiguration config)
        {
            _cadenaSql = config.GetConnectionString("CadenaSQL")!;
        }

        [HttpGet]
        public IActionResult Index()
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Finanzas") return RedirectToAction("Index", "Pedidos");

            List<MovFinanciero> historial = ObtenerHistorial();
            return View(historial);
        }

        [HttpPost]
        public IActionResult RegistrarEgreso(decimal monto, DateTime fecha, string descripcion, string categoria)
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Finanzas") return RedirectToAction("Index", "Pedidos");

            // Validación estricta: sin campos vacíos ni números negativos o cero
            if (monto <= 0 || fecha == default || string.IsNullOrWhiteSpace(descripcion) || string.IsNullOrWhiteSpace(categoria))
            {
                TempData["Error"] = "Error: Todos los campos son obligatorios y el monto debe ser mayor a $0.00.";
                return RedirectToAction("Index");
            }

            int? idUsuario = HttpContext.Session.GetInt32("IdUsuario");

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                string query = @"INSERT INTO MovFinancieros (Tipo, Monto, Fecha, Descripcion, Categoria, IdUsuario)
                                 VALUES ('Egreso', @monto, @fecha, @descripcion, @categoria, @idUsuario)";

                SqlCommand cmd = new SqlCommand(query, con);
                cmd.Parameters.AddWithValue("@monto", monto);
                cmd.Parameters.AddWithValue("@fecha", fecha.Date);
                cmd.Parameters.AddWithValue("@descripcion", descripcion.Trim());
                cmd.Parameters.AddWithValue("@categoria", categoria.Trim());
                cmd.Parameters.AddWithValue("@idUsuario", (object?)idUsuario ?? DBNull.Value);

                con.Open();
                cmd.ExecuteNonQuery();
            }

            TempData["Exito"] = "Egreso operativo registrado correctamente.";
            return RedirectToAction("Index");
        }

        private List<MovFinanciero> ObtenerHistorial()
        {
            List<MovFinanciero> lista = new List<MovFinanciero>();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                string query = @"SELECT IdMovimiento, Tipo, Monto, Fecha, Descripcion, Categoria 
                                 FROM MovFinancieros 
                                 ORDER BY Fecha DESC, IdMovimiento DESC";

                SqlCommand cmd = new SqlCommand(query, con);
                con.Open();

                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    while (dr.Read())
                    {
                        lista.Add(new MovFinanciero
                        {
                            IdMovimiento = Convert.ToInt32(dr["IdMovimiento"]),
                            Tipo = dr["Tipo"].ToString()!,
                            Monto = Convert.ToDecimal(dr["Monto"]),
                            Fecha = Convert.ToDateTime(dr["Fecha"]),
                            Descripcion = dr["Descripcion"].ToString()!,
                            Categoria = dr["Categoria"].ToString()!
                        });
                    }
                }
            }

            return lista;
        }
    }
}
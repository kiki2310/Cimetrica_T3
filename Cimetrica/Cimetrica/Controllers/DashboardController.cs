using Cimetrica.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Cimetrica.Controllers
{
    public class DashboardController : Controller
    {
        private readonly string _cadenaSql;

        public DashboardController(IConfiguration config)
        {
            _cadenaSql = config.GetConnectionString("CadenaSQL")!;
        }

        public IActionResult Index()
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Finanzas") return RedirectToAction("Index", "Pedidos");

            DashboardResumen resumen = new DashboardResumen();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                con.Open();

                string sqlAlertas = "SELECT COUNT(*) FROM Materiales WHERE Activo = 1 AND StockActual <= StockMinimo";
                using (SqlCommand cmd = new SqlCommand(sqlAlertas, con))
                {
                    resumen.AlertasInventarioCritico = Convert.ToInt32(cmd.ExecuteScalar());
                }

              
                string sqlPedidos = "SELECT COUNT(*) FROM Pedidos WHERE Estado IN ('Pendiente', 'En camino')";
                using (SqlCommand cmd = new SqlCommand(sqlPedidos, con))
                {
                    resumen.PedidosActivosPendientes = Convert.ToInt32(cmd.ExecuteScalar());
                }

                
                string sqlVentas = @"SELECT ISNULL(SUM(Monto), 0) 
                                     FROM MovFinancieros 
                                     WHERE Tipo = 'Ingreso' AND Fecha = CAST(GETDATE() AS DATE)";
                using (SqlCommand cmd = new SqlCommand(sqlVentas, con))
                {
                    resumen.TotalVentasDia = Convert.ToDecimal(cmd.ExecuteScalar());
                }

               
                string sqlClientes = "SELECT COUNT(*) FROM Clientes";
                using (SqlCommand cmd = new SqlCommand(sqlClientes, con))
                {
                    resumen.TotalClientesRegistrados = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }

            return View(resumen);
        }
    }
}
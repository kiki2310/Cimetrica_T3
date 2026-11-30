using Cimetrica.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Cimetrica.Controllers
{
    public class ClientesController : Controller
    {
        private readonly string _cadenaSql;

        public ClientesController(IConfiguration config)
        {
            _cadenaSql = config.GetConnectionString("CadenaSQL")!;
        }

        // Punto 12: Listado de clientes con búsqueda funcional por Nombre o RFC
        [HttpGet]
        public IActionResult Index(string? buscar)
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Vendedor") return RedirectToAction("Index", "Pedidos");

            ViewBag.Buscar = buscar;
            List<Cliente> clientes = ObtenerClientes(buscar);
            return View(clientes);
        }

        // Puntos 11 y 13: Alta de cliente incluyendo Dirección de Obra
        [HttpPost]
        public IActionResult Registrar(string nombreRazonSocial, string rfc, string telefono, string correo, string direccionObra)
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Vendedor") return RedirectToAction("Index", "Pedidos");

            // Validación de campos vacíos
            if (string.IsNullOrWhiteSpace(nombreRazonSocial) ||
                string.IsNullOrWhiteSpace(rfc) ||
                string.IsNullOrWhiteSpace(telefono) ||
                string.IsNullOrWhiteSpace(correo) ||
                string.IsNullOrWhiteSpace(direccionObra))
            {
                TempData["Error"] = "Error: Todos los campos (incluyendo la dirección de obra) son obligatorios.";
                return RedirectToAction("Index");
            }

            string rfcLimpio = rfc.Trim().ToUpper();

            if (rfcLimpio.Length < 12 || rfcLimpio.Length > 13)
            {
                TempData["Error"] = "Error: El RFC debe tener 12 caracteres (Persona Moral) o 13 caracteres (Persona Física).";
                return RedirectToAction("Index");
            }

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                con.Open();

                // Verificar que no exista el mismo RFC registrado
                string sqlExiste = "SELECT COUNT(*) FROM Clientes WHERE RFC = @rfc";
                using (SqlCommand cmdCheck = new SqlCommand(sqlExiste, con))
                {
                    cmdCheck.Parameters.AddWithValue("@rfc", rfcLimpio);
                    int existe = Convert.ToInt32(cmdCheck.ExecuteScalar());
                    if (existe > 0)
                    {
                        TempData["Error"] = $"Ya existe un cliente registrado con el RFC {rfcLimpio}.";
                        return RedirectToAction("Index");
                    }
                }

                string sqlInsert = @"INSERT INTO Clientes (NombreRazonSocial, RFC, Telefono, Correo, DireccionObra)
                                     VALUES (@nombre, @rfc, @telefono, @correo, @direccion)";

                using (SqlCommand cmd = new SqlCommand(sqlInsert, con))
                {
                    cmd.Parameters.AddWithValue("@nombre", nombreRazonSocial.Trim());
                    cmd.Parameters.AddWithValue("@rfc", rfcLimpio);
                    cmd.Parameters.AddWithValue("@telefono", telefono.Trim());
                    cmd.Parameters.AddWithValue("@correo", correo.Trim());
                    cmd.Parameters.AddWithValue("@direccion", direccionObra.Trim());
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["Exito"] = $"Cliente '{nombreRazonSocial.Trim()}' registrado correctamente.";
            return RedirectToAction("Index");
        }

        private List<Cliente> ObtenerClientes(string? buscar)
        {
            List<Cliente> lista = new List<Cliente>();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                string query = @"SELECT IdCliente, NombreRazonSocial, RFC, Telefono, Correo, DireccionObra, FechaRegistro 
                                 FROM Clientes ";

                if (!string.IsNullOrWhiteSpace(buscar))
                {
                    query += "WHERE NombreRazonSocial LIKE @filtro OR RFC LIKE @filtro ";
                }

                query += "ORDER BY IdCliente DESC";

                SqlCommand cmd = new SqlCommand(query, con);
                if (!string.IsNullOrWhiteSpace(buscar))
                {
                    cmd.Parameters.AddWithValue("@filtro", "%" + buscar.Trim() + "%");
                }

                con.Open();
                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    while (dr.Read())
                    {
                        lista.Add(new Cliente
                        {
                            IdCliente = Convert.ToInt32(dr["IdCliente"]),
                            NombreRazonSocial = dr["NombreRazonSocial"].ToString()!,
                            RFC = dr["RFC"].ToString()!,
                            Telefono = dr["Telefono"].ToString()!,
                            Correo = dr["Correo"].ToString()!,
                            DireccionObra = dr["DireccionObra"].ToString()!,
                            FechaRegistro = Convert.ToDateTime(dr["FechaRegistro"])
                        });
                    }
                }
            }

            return lista;
        }
    }
}
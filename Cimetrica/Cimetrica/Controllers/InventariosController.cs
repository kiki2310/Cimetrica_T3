using Cimetrica.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Cimetrica.Controllers
{
    public class InventariosController : Controller
    {
        private readonly string _cadenaSql;
        private static readonly string[] UnidadesValidas = { "m3", "Ton" };

        public InventariosController(IConfiguration config)
        {
            _cadenaSql = config.GetConnectionString("CadenaSQL")!;
        }

        // Admin y Vendedor pueden consultar; solo Admin puede registrar productos o entradas
        private IActionResult? ValidarAcceso(bool soloAdmin)
        {
            string? rol = HttpContext.Session.GetString("Rol");
            if (string.IsNullOrEmpty(rol)) return RedirectToAction("Login", "Acceso");
            if (rol != "Admin" && rol != "Vendedor") return RedirectToAction("Index", "Pedidos");
            if (soloAdmin && rol != "Admin")
            {
                TempData["Error"] = "Tu rol solo permite consultar el inventario.";
                return RedirectToAction("Index");
            }
            return null;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var redireccion = ValidarAcceso(soloAdmin: false);
            if (redireccion != null) return redireccion;

            ViewBag.EsAdmin = HttpContext.Session.GetString("Rol") == "Admin";
            return View(ObtenerMateriales());
        }

        // Punto 7: registrar nuevo producto
        [HttpPost]
        public IActionResult RegistrarProducto(string nombre, string categoria, string unidadMedida, decimal? precioUnitario, decimal? stockMinimo)
        {
            var redireccion = ValidarAcceso(soloAdmin: true);
            if (redireccion != null) return redireccion;

            if (string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(categoria) ||
                string.IsNullOrWhiteSpace(unidadMedida) || precioUnitario == null || stockMinimo == null)
            {
                TempData["Error"] = "Error: Todos los campos del producto son obligatorios.";
                return RedirectToAction("Index");
            }
            if (!UnidadesValidas.Contains(unidadMedida))
            {
                TempData["Error"] = "Error: La unidad de medida debe ser m3 o Ton.";
                return RedirectToAction("Index");
            }
            if (precioUnitario <= 0 || stockMinimo < 0)
            {
                TempData["Error"] = "Error: El precio debe ser mayor a $0.00 y el stock mínimo no puede ser negativo.";
                return RedirectToAction("Index");
            }

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                con.Open();

                // Evitar productos duplicados por nombre
                SqlCommand cmdExiste = new SqlCommand("SELECT COUNT(*) FROM Materiales WHERE Nombre = @nombre AND Activo = 1", con);
                cmdExiste.Parameters.AddWithValue("@nombre", nombre.Trim());
                if ((int)cmdExiste.ExecuteScalar() > 0)
                {
                    TempData["Error"] = $"Error: Ya existe un producto llamado \"{nombre.Trim()}\".";
                    return RedirectToAction("Index");
                }

                string query = @"INSERT INTO Materiales (Nombre, Categoria, UnidadMedida, PrecioUnitario, StockActual, StockMinimo, Activo)
                                 VALUES (@nombre, @categoria, @unidad, @precio, 0, @stockMinimo, 1)";

                SqlCommand cmd = new SqlCommand(query, con);
                cmd.Parameters.AddWithValue("@nombre", nombre.Trim());
                cmd.Parameters.AddWithValue("@categoria", categoria.Trim());
                cmd.Parameters.AddWithValue("@unidad", unidadMedida);
                cmd.Parameters.AddWithValue("@precio", precioUnitario.Value);
                cmd.Parameters.AddWithValue("@stockMinimo", stockMinimo.Value);
                cmd.ExecuteNonQuery();
            }

            TempData["Exito"] = $"Producto \"{nombre.Trim()}\" registrado correctamente con stock inicial en 0.";
            return RedirectToAction("Index");
        }

        // Punto 9: entrada de material (suma al stock actual)
        [HttpPost]
        public IActionResult RegistrarEntrada(int? idMaterial, decimal? cantidad)
        {
            var redireccion = ValidarAcceso(soloAdmin: true);
            if (redireccion != null) return redireccion;

            if (idMaterial == null || cantidad == null)
            {
                TempData["Error"] = "Error: Selecciona un material y captura la cantidad.";
                return RedirectToAction("Index");
            }
            if (cantidad <= 0)
            {
                TempData["Error"] = "Error: La cantidad de entrada debe ser mayor a 0.";
                return RedirectToAction("Index");
            }

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                // Suma atómica en la BD y devuelve el nuevo stock
                string query = @"UPDATE Materiales
                                 SET StockActual = StockActual + @cantidad
                                 OUTPUT inserted.Nombre, inserted.StockActual, inserted.UnidadMedida
                                 WHERE IdMaterial = @id AND Activo = 1";

                SqlCommand cmd = new SqlCommand(query, con);
                cmd.Parameters.AddWithValue("@cantidad", cantidad.Value);
                cmd.Parameters.AddWithValue("@id", idMaterial.Value);
                con.Open();

                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    if (!dr.Read())
                    {
                        TempData["Error"] = "Error: El material seleccionado no existe.";
                        return RedirectToAction("Index");
                    }

                    TempData["Exito"] = $"Entrada registrada: +{cantidad.Value:N2} {dr["UnidadMedida"]} de {dr["Nombre"]}. " +
                                        $"Stock actual: {Convert.ToDecimal(dr["StockActual"]):N2} {dr["UnidadMedida"]}.";
                }
            }

            return RedirectToAction("Index");
        }

        private List<Material> ObtenerMateriales()
        {
            List<Material> lista = new List<Material>();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                string query = @"SELECT IdMaterial, Nombre, Categoria, UnidadMedida, PrecioUnitario, StockActual, StockMinimo
                                 FROM Materiales
                                 WHERE Activo = 1
                                 ORDER BY Nombre";

                SqlCommand cmd = new SqlCommand(query, con);
                con.Open();

                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    while (dr.Read())
                    {
                        lista.Add(new Material
                        {
                            IdMaterial = Convert.ToInt32(dr["IdMaterial"]),
                            Nombre = dr["Nombre"].ToString()!,
                            Categoria = dr["Categoria"].ToString()!,
                            UnidadMedida = dr["UnidadMedida"].ToString()!,
                            PrecioUnitario = Convert.ToDecimal(dr["PrecioUnitario"]),
                            StockActual = Convert.ToDecimal(dr["StockActual"]),
                            StockMinimo = Convert.ToDecimal(dr["StockMinimo"])
                        });
                    }
                }
            }

            return lista;
        }
    }
}

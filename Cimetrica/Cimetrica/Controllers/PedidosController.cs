using Cimetrica.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Cimetrica.Controllers
{
    public class PedidosController : Controller
    {
        private readonly string _cadenaSql;

        public PedidosController(IConfiguration config)
        {
            _cadenaSql = config.GetConnectionString("CadenaSQL")!;
        }

        // Permisos por rol (3.1):
        //  Admin y Vendedor: crean pedidos, los entregan o cancelan
        //  Chofer: solo marca pedidos como entregados
        //  Finanzas: solo consulta
        private string? Rol => HttpContext.Session.GetString("Rol");
        private bool PuedeCrear => Rol == "Admin" || Rol == "Vendedor";
        private bool PuedeEntregar => Rol == "Admin" || Rol == "Vendedor" || Rol == "Chofer";
        private bool PuedeCancelar => Rol == "Admin" || Rol == "Vendedor";

        [HttpGet]
        public IActionResult Index()
        {
            if (string.IsNullOrEmpty(Rol)) return RedirectToAction("Login", "Acceso");

            ViewBag.PuedeCrear = PuedeCrear;
            ViewBag.PuedeEntregar = PuedeEntregar;
            ViewBag.PuedeCancelar = PuedeCancelar;

            if (PuedeCrear)
            {
                ViewBag.Clientes = ObtenerClientes();
                ViewBag.Materiales = ObtenerMateriales();
            }

            return View(ObtenerPedidos());
        }

        // Puntos 14 y 15: nuevo pedido con validación de stock y transacción automática
        [HttpPost]
        public IActionResult Crear(int? idCliente, int? idMaterial, decimal? cantidad)
        {
            if (string.IsNullOrEmpty(Rol)) return RedirectToAction("Login", "Acceso");
            if (!PuedeCrear)
            {
                TempData["Error"] = "Tu rol no permite registrar pedidos.";
                return RedirectToAction("Index");
            }

            if (idCliente == null || idMaterial == null || cantidad == null)
            {
                TempData["Error"] = "Error: Selecciona cliente, material y captura la cantidad.";
                return RedirectToAction("Index");
            }
            if (cantidad <= 0)
            {
                TempData["Error"] = "Error: La cantidad solicitada debe ser mayor a 0.";
                return RedirectToAction("Index");
            }

            int idUsuario = HttpContext.Session.GetInt32("IdUsuario") ?? 0;
            decimal cant = Math.Round(cantidad.Value, 2);

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        // Cliente
                        string? nombreCliente;
                        using (SqlCommand cmd = new SqlCommand("SELECT NombreRazonSocial FROM Clientes WHERE IdCliente = @id", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", idCliente.Value);
                            nombreCliente = cmd.ExecuteScalar() as string;
                        }
                        if (nombreCliente == null)
                        {
                            tx.Rollback();
                            TempData["Error"] = "Error: El cliente seleccionado no existe.";
                            return RedirectToAction("Index");
                        }

                        // Material: se bloquea la fila para que dos ventas simultáneas no vendan el mismo stock
                        string nombreMaterial, unidad;
                        decimal precio, stock;
                        using (SqlCommand cmd = new SqlCommand(
                            @"SELECT Nombre, UnidadMedida, PrecioUnitario, StockActual
                              FROM Materiales WITH (UPDLOCK, ROWLOCK)
                              WHERE IdMaterial = @id AND Activo = 1", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", idMaterial.Value);
                            using (SqlDataReader dr = cmd.ExecuteReader())
                            {
                                if (!dr.Read())
                                {
                                    dr.Close();
                                    tx.Rollback();
                                    TempData["Error"] = "Error: El material seleccionado no existe.";
                                    return RedirectToAction("Index");
                                }
                                nombreMaterial = dr["Nombre"].ToString()!;
                                unidad = dr["UnidadMedida"].ToString()!;
                                precio = Convert.ToDecimal(dr["PrecioUnitario"]);
                                stock = Convert.ToDecimal(dr["StockActual"]);
                            }
                        }

                        // Punto 14: bloquear la venta si no alcanza el stock
                        if (cant > stock)
                        {
                            tx.Rollback();
                            TempData["Error"] = $"Stock insuficiente de {nombreMaterial}: solicitaste {cant:N2} {unidad} " +
                                                $"y solo hay {stock:N2} {unidad} disponibles. El pedido no se registró.";
                            return RedirectToAction("Index");
                        }

                        decimal total = Math.Round(cant * precio, 2);

                        // Punto 15a: guardar como pedido pendiente
                        int idPedido;
                        using (SqlCommand cmd = new SqlCommand(
                            @"INSERT INTO Pedidos (IdCliente, IdMaterial, Cantidad, PrecioUnitario, Total, Estado, IdUsuarioVendedor)
                              OUTPUT inserted.IdPedido
                              VALUES (@cliente, @material, @cantidad, @precio, @total, 'Pendiente', @usuario)", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@cliente", idCliente.Value);
                            cmd.Parameters.AddWithValue("@material", idMaterial.Value);
                            cmd.Parameters.AddWithValue("@cantidad", cant);
                            cmd.Parameters.AddWithValue("@precio", precio);
                            cmd.Parameters.AddWithValue("@total", total);
                            cmd.Parameters.AddWithValue("@usuario", idUsuario);
                            idPedido = (int)cmd.ExecuteScalar();
                        }

                        // Punto 15b: descontar del inventario
                        using (SqlCommand cmd = new SqlCommand(
                            "UPDATE Materiales SET StockActual = StockActual - @cantidad WHERE IdMaterial = @id", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@cantidad", cant);
                            cmd.Parameters.AddWithValue("@id", idMaterial.Value);
                            cmd.ExecuteNonQuery();
                        }

                        // Punto 15c: registrar la venta como ingreso en finanzas
                        string descripcion = $"Venta {nombreMaterial} ({cant:0.##} {unidad}) - {nombreCliente} - Pedido #{idPedido}";
                        if (descripcion.Length > 250) descripcion = descripcion.Substring(0, 250);

                        using (SqlCommand cmd = new SqlCommand(
                            @"INSERT INTO MovFinancieros (Tipo, Monto, Fecha, Descripcion, Categoria, IdPedido, IdUsuario)
                              VALUES ('Ingreso', @monto, CAST(GETDATE() AS date), @descripcion, 'Venta', @pedido, @usuario)", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@monto", total);
                            cmd.Parameters.AddWithValue("@descripcion", descripcion);
                            cmd.Parameters.AddWithValue("@pedido", idPedido);
                            cmd.Parameters.AddWithValue("@usuario", idUsuario);
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        TempData["Exito"] = $"Pedido #{idPedido} registrado: {cant:N2} {unidad} de {nombreMaterial} para {nombreCliente} " +
                                            $"por ${total:N2}. Stock restante: {stock - cant:N2} {unidad}.";
                    }
                    catch (SqlException ex)
                    {
                        tx.Rollback();
                        TempData["Error"] = "Error al registrar el pedido; no se guardó ningún cambio. " + ex.Message;
                    }
                }
            }

            return RedirectToAction("Index");
        }

        // Punto 16: cambiar estado de un pedido activo a Entregado o Cancelado
        [HttpPost]
        public IActionResult CambiarEstado(int idPedido, string nuevoEstado)
        {
            if (string.IsNullOrEmpty(Rol)) return RedirectToAction("Login", "Acceso");

            bool permitido = nuevoEstado switch
            {
                "Entregado" => PuedeEntregar,
                "Cancelado" => PuedeCancelar,
                _ => false
            };
            if (!permitido)
            {
                TempData["Error"] = "Tu rol no permite realizar esa acción sobre el pedido.";
                return RedirectToAction("Index");
            }

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        // Solo cambia si sigue activo (evita entregar/cancelar dos veces)
                        int idMaterial;
                        decimal cantidad;
                        using (SqlCommand cmd = new SqlCommand(
                            @"UPDATE Pedidos SET Estado = @estado
                              OUTPUT inserted.IdMaterial, inserted.Cantidad
                              WHERE IdPedido = @id AND Estado IN ('Pendiente', 'En camino')", con, tx))
                        {
                            cmd.Parameters.AddWithValue("@estado", nuevoEstado);
                            cmd.Parameters.AddWithValue("@id", idPedido);
                            using (SqlDataReader dr = cmd.ExecuteReader())
                            {
                                if (!dr.Read())
                                {
                                    dr.Close();
                                    tx.Rollback();
                                    TempData["Error"] = $"El pedido #{idPedido} ya no está activo o no existe.";
                                    return RedirectToAction("Index");
                                }
                                idMaterial = Convert.ToInt32(dr["IdMaterial"]);
                                cantidad = Convert.ToDecimal(dr["Cantidad"]);
                            }
                        }

                        // Al cancelar se revierte la venta: regresa el material al stock y se quita el ingreso
                        if (nuevoEstado == "Cancelado")
                        {
                            using (SqlCommand cmd = new SqlCommand(
                                "UPDATE Materiales SET StockActual = StockActual + @cantidad WHERE IdMaterial = @id", con, tx))
                            {
                                cmd.Parameters.AddWithValue("@cantidad", cantidad);
                                cmd.Parameters.AddWithValue("@id", idMaterial);
                                cmd.ExecuteNonQuery();
                            }

                            using (SqlCommand cmd = new SqlCommand(
                                "DELETE FROM MovFinancieros WHERE IdPedido = @id AND Tipo = 'Ingreso'", con, tx))
                            {
                                cmd.Parameters.AddWithValue("@id", idPedido);
                                cmd.ExecuteNonQuery();
                            }
                        }

                        tx.Commit();
                        TempData["Exito"] = nuevoEstado == "Entregado"
                            ? $"Pedido #{idPedido} marcado como entregado."
                            : $"Pedido #{idPedido} cancelado. El material regresó al inventario y se eliminó el ingreso de la venta.";
                    }
                    catch (SqlException ex)
                    {
                        tx.Rollback();
                        TempData["Error"] = "Error al actualizar el pedido; no se guardó ningún cambio. " + ex.Message;
                    }
                }
            }

            return RedirectToAction("Index");
        }

        private List<Pedido> ObtenerPedidos()
        {
            List<Pedido> lista = new List<Pedido>();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                // Todos los activos + los últimos 50 cerrados
                string query = @"SELECT p.IdPedido, p.IdCliente, c.NombreRazonSocial, c.DireccionObra,
                                        p.IdMaterial, m.Nombre AS Material, m.UnidadMedida,
                                        p.Cantidad, p.PrecioUnitario, p.Total, p.Estado, p.FechaPedido,
                                        u.NombreCompleto AS Vendedor
                                 FROM Pedidos p
                                 INNER JOIN Clientes c ON c.IdCliente = p.IdCliente
                                 INNER JOIN Materiales m ON m.IdMaterial = p.IdMaterial
                                 INNER JOIN Usuarios u ON u.IdUsuario = p.IdUsuarioVendedor
                                 WHERE p.Estado IN ('Pendiente', 'En camino')
                                    OR p.IdPedido IN (SELECT TOP 50 IdPedido FROM Pedidos
                                                      WHERE Estado IN ('Entregado', 'Cancelado')
                                                      ORDER BY FechaPedido DESC)
                                 ORDER BY p.FechaPedido DESC";

                SqlCommand cmd = new SqlCommand(query, con);
                con.Open();

                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    while (dr.Read())
                    {
                        lista.Add(new Pedido
                        {
                            IdPedido = Convert.ToInt32(dr["IdPedido"]),
                            IdCliente = Convert.ToInt32(dr["IdCliente"]),
                            Cliente = dr["NombreRazonSocial"].ToString()!,
                            DireccionObra = dr["DireccionObra"].ToString()!,
                            IdMaterial = Convert.ToInt32(dr["IdMaterial"]),
                            Material = dr["Material"].ToString()!,
                            UnidadMedida = dr["UnidadMedida"].ToString()!,
                            Cantidad = Convert.ToDecimal(dr["Cantidad"]),
                            PrecioUnitario = Convert.ToDecimal(dr["PrecioUnitario"]),
                            Total = Convert.ToDecimal(dr["Total"]),
                            Estado = dr["Estado"].ToString()!,
                            FechaPedido = Convert.ToDateTime(dr["FechaPedido"]),
                            Vendedor = dr["Vendedor"].ToString()!
                        });
                    }
                }
            }

            return lista;
        }

        private List<Cliente> ObtenerClientes()
        {
            List<Cliente> lista = new List<Cliente>();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                SqlCommand cmd = new SqlCommand(
                    "SELECT IdCliente, NombreRazonSocial, RFC, DireccionObra FROM Clientes ORDER BY NombreRazonSocial", con);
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
                            DireccionObra = dr["DireccionObra"].ToString()!
                        });
                    }
                }
            }

            return lista;
        }

        private List<Material> ObtenerMateriales()
        {
            List<Material> lista = new List<Material>();

            using (SqlConnection con = new SqlConnection(_cadenaSql))
            {
                SqlCommand cmd = new SqlCommand(
                    @"SELECT IdMaterial, Nombre, UnidadMedida, PrecioUnitario, StockActual, StockMinimo
                      FROM Materiales WHERE Activo = 1 ORDER BY Nombre", con);
                con.Open();

                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    while (dr.Read())
                    {
                        lista.Add(new Material
                        {
                            IdMaterial = Convert.ToInt32(dr["IdMaterial"]),
                            Nombre = dr["Nombre"].ToString()!,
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

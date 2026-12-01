namespace Cimetrica.Models
{
    public class Pedido
    {
        public int IdPedido { get; set; }
        public int IdCliente { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public string DireccionObra { get; set; } = string.Empty;
        public int IdMaterial { get; set; }
        public string Material { get; set; } = string.Empty;
        public string UnidadMedida { get; set; } = string.Empty;
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Total { get; set; }
        public string Estado { get; set; } = string.Empty; // Pendiente, En camino, Entregado, Cancelado
        public DateTime FechaPedido { get; set; }
        public string Vendedor { get; set; } = string.Empty;

        public bool EstaActivo => Estado == "Pendiente" || Estado == "En camino";
    }
}

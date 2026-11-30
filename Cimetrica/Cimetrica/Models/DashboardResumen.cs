namespace Cimetrica.Models
{
    public class DashboardResumen
    {
        public int AlertasInventarioCritico { get; set; }
        public int PedidosActivosPendientes { get; set; }
        public decimal TotalVentasDia { get; set; }
        public int TotalClientesRegistrados { get; set; }
    }
}

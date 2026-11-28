namespace Cimetrica.Models
{
    public class MovFinanciero
    {
        public int IdMovimiento { get; set; }
        public string Tipo { get; set; } = string.Empty; // Ingreso o Egreso
        public decimal Monto { get; set; }
        public DateTime Fecha { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public string Categoria { get; set; } = string.Empty;
    }
}
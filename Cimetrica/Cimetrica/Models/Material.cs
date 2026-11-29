namespace Cimetrica.Models
{
    public class Material
    {
        public int IdMaterial { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Categoria { get; set; } = string.Empty;
        public string UnidadMedida { get; set; } = string.Empty; // m3 o Ton
        public decimal PrecioUnitario { get; set; }
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }

        // Punto 8: estado visual del stock
        // Crítico: por debajo del stock mínimo
        // Medio:   desde el mínimo hasta 1.5 veces el mínimo
        // Óptimo:  arriba de 1.5 veces el mínimo
        public string Estado
        {
            get
            {
                if (StockActual < StockMinimo) return "Crítico";
                if (StockActual <= StockMinimo * 1.5m) return "Medio";
                return "Óptimo";
            }
        }
    }
}

namespace Cimetrica.Models
{
    public class Cliente
    {
        public int IdCliente { get; set; }
        public string NombreRazonSocial { get; set; } = string.Empty;
        public string RFC { get; set; } = string.Empty;
        public string Telefono { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string DireccionObra { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; }
    }
}
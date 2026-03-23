namespace Clloxy.Models
{
    public class BusinessCatalogDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<ProductDto> Products { get; set; } = new();
    }

    public class ProductDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal? Price { get; set; }
        public string Currency { get; set; } = "USD";
        public string? ImageUrl { get; set; }
        public string? ProductCode { get; set; }
    }
}

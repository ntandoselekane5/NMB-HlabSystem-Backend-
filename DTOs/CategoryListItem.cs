namespace NMB_HlabSystem_Backend_.DTOs
{
    public class CategoryListItem
    {
        public int Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsArchived { get; set; }
    }
}

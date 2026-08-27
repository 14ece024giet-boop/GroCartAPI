using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models
{
    public class SearchSynonym
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Keyword { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string Synonyms { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
